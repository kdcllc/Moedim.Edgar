using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Moedim.Edgar.Client;
using Moedim.Edgar.Models.Companies;

namespace Moedim.Edgar.Services.Impl;

/// <summary>
/// Service implementation for company lookups in SEC Edgar
/// </summary>
public class CompanyLookupService : ICompanyLookupService
{
    private const string TickerFileUrl = "https://www.sec.gov/files/company_tickers.json";
    private const string CacheKey = "sec:company_tickers";
    private const int CikLength = 10;
    private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(24);

    private readonly ISecEdgarClient _client;
    private readonly ICacheService _cache;
    private readonly CompanyTickerIndex _index;
    private readonly ILogger<CompanyLookupService>? _logger;

    /// <summary>
    /// Creates the service with its own parsed-ticker index.
    /// </summary>
    /// <param name="client">The SEC EDGAR client</param>
    /// <param name="cache">The cache for the ticker file</param>
    /// <param name="logger">Optional logger</param>
    public CompanyLookupService(
        ISecEdgarClient client,
        ICacheService cache,
        ILogger<CompanyLookupService>? logger = null)
        : this(client, cache, new CompanyTickerIndex(), logger)
    {
    }

    /// <summary>
    /// Creates the service with the shared parsed-ticker index registered in DI.
    /// </summary>
    internal CompanyLookupService(
        ISecEdgarClient client,
        ICacheService cache,
        CompanyTickerIndex index,
        ILogger<CompanyLookupService>? logger)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        _index = index ?? throw new ArgumentNullException(nameof(index));
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task<string> GetCikFromSymbolAsync(string symbol, CancellationToken cancellationToken = default)
    {
        ThrowIfMissing(symbol);

        var trimmed = symbol.Trim();
        if (trimmed.Length <= CikLength && trimmed.All(char.IsAsciiDigit))
        {
            return trimmed.PadLeft(CikLength, '0');
        }

        var ticker = await FindTickerAsync(trimmed, cancellationToken);

        return ticker?.PaddedCik
            ?? throw new InvalidOperationException($"No matching ticker symbol in the SEC database for '{symbol}'.");
    }

    /// <inheritdoc/>
    public async Task<CompanyTicker?> FindTickerAsync(string symbol, CancellationToken cancellationToken = default)
    {
        ThrowIfMissing(symbol);

        // SEC writes share classes with a dash (BRK-B).
        var normalized = symbol.Trim().ToUpperInvariant().Replace('.', '-');
        var tickers = await GetTickersAsync(cancellationToken);

        return tickers.FirstOrDefault(t => string.Equals(t.Ticker, normalized, StringComparison.OrdinalIgnoreCase));
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<CompanyTicker>> GetTickersAsync(CancellationToken cancellationToken = default)
    {
        var cached = await _cache.GetAsync<string>(CacheKey);
        if (cached is not null)
        {
            if (_index.TryGet(cached, out var indexed))
            {
                return indexed;
            }

            try
            {
                var parsed = Parse(cached);
                _index.Set(cached, parsed);
                return parsed;
            }
            catch (SecEdgarException ex) when (ex.InnerException is JsonException)
            {
                _logger?.LogWarning(ex, "Cached SEC company ticker file is invalid; evicting it and downloading again.");
                _index.Clear();
                await _cache.RemoveAsync(CacheKey);
            }
        }

        _logger?.LogDebug("Downloading SEC company ticker file from {Url}", TickerFileUrl);

        var json = await _client.GetAsync(TickerFileUrl, cancellationToken);

        // Parse before caching so a bad response is never stored.
        var tickers = Parse(json);
        await _cache.SetAsync(CacheKey, json, CacheDuration);
        _index.Set(json, tickers);

        return tickers;
    }

    private static void ThrowIfMissing(string symbol)
    {
        if (string.IsNullOrWhiteSpace(symbol))
        {
            throw new ArgumentException("Symbol is required", nameof(symbol));
        }
    }

    private static IReadOnlyList<CompanyTicker> Parse(string json)
    {
        try
        {
            var entries = JsonSerializer.Deserialize<Dictionary<string, TickerEntry>>(json)
                ?? throw new JsonException("The ticker file is empty.");

            return [.. entries.Values.Select(e => e is { Ticker: not null, Title: not null }
                ? new CompanyTicker(e.Cik, e.Ticker, e.Title)
                : throw new JsonException("The ticker file contains an incomplete entry."))];
        }
        catch (JsonException ex)
        {
            throw new SecEdgarException("Unable to parse SEC company ticker file.", ex);
        }
    }

    private sealed record TickerEntry(
        [property: JsonPropertyName("cik_str"), JsonRequired] long Cik,
        [property: JsonPropertyName("ticker")] string? Ticker,
        [property: JsonPropertyName("title")] string? Title);
}
