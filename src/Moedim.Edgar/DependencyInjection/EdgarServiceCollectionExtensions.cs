using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moedim.Edgar.Client;
using Moedim.Edgar.Client.Impl;
using Moedim.Edgar.Options;
using Moedim.Edgar.Services;
using Moedim.Edgar.Services.Impl;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Extension methods for configuring SEC EDGAR services in dependency injection
/// </summary>
public static class EdgarServiceCollectionExtensions
{
    /// <summary>
    /// Adds SEC EDGAR client services to the service collection
    /// </summary>
    /// <param name="services">The service collection to add services to</param>
    /// <param name="configureOptions">Action to configure SEC EDGAR options</param>
    /// <param name="cacheDirectoryName"></param>
    /// <returns>The service collection for chaining</returns>
    public static IServiceCollection AddSecEdgar(
        this IServiceCollection services,
        Action<SecEdgarOptions> configureOptions,
        string cacheDirectoryName = ".edgar_cache")
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configureOptions);

        services.AddOptions<SecEdgarOptions>()
                .Configure<IConfiguration>((options, configuration) =>
                {
                    configuration.GetSection("SecEdgar").Bind(options);
                    configureOptions(options);
                })
                .Validate(o => !string.IsNullOrWhiteSpace(o.AppName), "AppName is required for SEC user agent identification.")
                .Validate(o => !string.IsNullOrWhiteSpace(o.AppVersion), "AppVersion is required for SEC user agent identification.")
                .Validate(HasValidEmail, "Email is required for SEC user agent identification and must contain '@'.")
                .Validate(o => !o.RetryCountOverride.HasValue || o.RetryCountOverride.Value >= 0, "RetryCountOverride cannot be negative.")
                .Validate(o => o.RetryBackoffMultiplier > 0, "RetryBackoffMultiplier must be greater than zero.")
                .Validate(o => !o.RetryDelay.HasValue || o.RetryDelay.Value > TimeSpan.Zero, "RetryDelay must be greater than zero when specified.")
                .Validate(o => o.MaxRequestsPerSecond is >= 1 and <= 10, "MaxRequestsPerSecond must be between 1 and 10 (SEC fair-access limit is 10 requests/second).")
                .Validate(o => o.AccessDeniedCooldown > TimeSpan.Zero, "AccessDeniedCooldown must be greater than zero.")
                .Validate(o => DerivedUserAgents.TryGetValue(o, out _) && !HasValidEmail(o) || IsDeclaredUserAgent(o.UserAgent), "UserAgent must contain a contact email and must not contain a URL (SEC fair-access policy).")
                .PostConfigure(options =>
                {
                    if (options.UserAgent is null)
                    {
                        options.UserAgent = $"{options.AppName}/{options.AppVersion} {options.Email}";
                        DerivedUserAgents.AddOrUpdate(options, null!);
                    }
                })
                .ValidateOnStart();

        // Register caching service
        services.TryAddSingleton<ICacheService>(sp =>
        {
            var logger = sp.GetService<ILogger<LocalFileCache>>();
            return new LocalFileCache(cacheDirectoryName, logger);
        });

        services.TryAddTransient<ICompanyFactsService, CompanyFactsService>();
        services.TryAddTransient<ICompanyConceptService, CompanyConceptService>();
        services.TryAddTransient<ICompanyLookupService>(sp => new CompanyLookupService(
            sp.GetRequiredService<ISecEdgarClient>(),
            sp.GetRequiredService<ICacheService>(),
            sp.GetRequiredService<CompanyTickerIndex>(),
            sp.GetService<ILogger<CompanyLookupService>>()));
        services.TryAddTransient<IEdgarLatestFilingsService, EdgarLatestFilingsService>();
        services.TryAddTransient<IEdgarSearchService, EdgarSearchService>();
        services.TryAddTransient<IFilingDetailsService, FilingDetailsService>();
        services.TryAddTransient<IFramesService, FramesService>();
        services.TryAddTransient<ISubmissionsService, SubmissionsService>();
        services.TryAddTransient<IFilingIndexService, FilingIndexService>();
        services.TryAddTransient<IOwnershipService, OwnershipService>();
        services.TryAddTransient<IThirteenFService, ThirteenFService>();
        services.TryAddTransient<IFullTextSearchService>(sp => new FullTextSearchService(
            sp.GetRequiredService<ISecEdgarClient>(),
            sp.GetService<ILogger<FullTextSearchService>>(),
            sp.GetRequiredService<TimeProvider>()));

        // Request pacing and 403 cooldown state is shared by every client instance
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<SecEdgarAccessGate>();
        services.TryAddSingleton<SecEdgarRateLimiter>();
        services.TryAddSingleton<CompanyTickerIndex>();

        // A second AddSecEdgar call must not stack another retry and rate-limit handler
        if (services.Any(d => d.ServiceType == typeof(HttpPipelineMarker)))
        {
            return services;
        }

        services.AddSingleton<HttpPipelineMarker>();

        // Configure named HttpClient for SEC Edgar
        var httpClientBuilder = services.AddHttpClient<ISecEdgarClient, SecEdgarClient>((sp, client) =>
        {
            var options = sp.GetRequiredService<IOptions<SecEdgarOptions>>().Value;

            // The SEC format "App/1.0 email" is not a valid RFC product list, so skip header validation
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", options.UserAgent);
            client.DefaultRequestHeaders.Add("Accept", "*/*");
            client.Timeout = TimeSpan.FromSeconds(30);
        })
        .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
        });

        // Registration order is outer to inner: the rate limiter must run on every retry attempt
        httpClientBuilder.AddResilienceHandler("sec-edgar", (builder, context) =>
        {
            var options = context.ServiceProvider.GetRequiredService<IOptions<SecEdgarOptions>>().Value;
            var logger = context.ServiceProvider.GetRequiredService<ILogger<SecEdgarClient>>();
            var timeProvider = context.ServiceProvider.GetRequiredService<TimeProvider>();
            builder.TimeProvider = timeProvider;
            SecEdgarHttpPolicies.ConfigureRetry(builder, options, logger, timeProvider);
        });

        httpClientBuilder.AddHttpMessageHandler(sp => new SecEdgarRateLimitingHandler(
            sp.GetRequiredService<SecEdgarAccessGate>(),
            sp.GetRequiredService<SecEdgarRateLimiter>()));

        return services;
    }

    // Marks options whose UserAgent was derived, so a bad Email is reported once, not twice
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SecEdgarOptions, object> DerivedUserAgents = new();

    private static bool HasValidEmail(SecEdgarOptions o) => !string.IsNullOrWhiteSpace(o.Email) && o.Email.Contains('@');

    private static bool IsDeclaredUserAgent(string? userAgent)
    {
        return userAgent is not null
            && userAgent.Contains('@')
            && !userAgent.Contains("http://", StringComparison.OrdinalIgnoreCase)
            && !userAgent.Contains("https://", StringComparison.OrdinalIgnoreCase);
    }

    private sealed class HttpPipelineMarker;
}
