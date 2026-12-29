using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moedim.Edgar.Mcp.Tools;
using Moedim.Edgar.Mcp.Prompts;
using Moedim.Edgar.Options;

var builder = Host.CreateApplicationBuilder(args);

// Configure all logs to go to stderr (stdout is used for the MCP protocol messages).
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);

// Read and validate configuration before building the host, so problems are reported without a stack trace.
static string? ConfigurationError(string name, string? raw, int min, int max, out int value)
{
    return int.TryParse(raw, out value) && value >= min && value <= max
        ? null
        : $"Moedim.Edgar.Mcp configuration error: {name}='{raw}' must be an integer between {min} and {max}.";
}

var email = Environment.GetEnvironmentVariable("EDGAR_EMAIL");
if (string.IsNullOrWhiteSpace(email))
{
    await Console.Error.WriteLineAsync(
        "Moedim.Edgar.Mcp configuration error: EDGAR_EMAIL is required (a contact email for the SEC User-Agent).");
    return 1;
}

var requestsPerSecond = 8;
var rawRequestsPerSecond = Environment.GetEnvironmentVariable("EDGAR_MAX_REQUESTS_PER_SECOND");
if (rawRequestsPerSecond is not null && !int.TryParse(rawRequestsPerSecond, out requestsPerSecond))
{
    await Console.Error.WriteLineAsync(
        $"Moedim.Edgar.Mcp configuration error: EDGAR_MAX_REQUESTS_PER_SECOND='{rawRequestsPerSecond}' must be an integer.");
    return 1;
}

var retryCount = 3;
var rawRetryCount = Environment.GetEnvironmentVariable("EDGAR_MAX_RETRY_COUNT");
if (rawRetryCount is not null && ConfigurationError("EDGAR_MAX_RETRY_COUNT", rawRetryCount, 0, 10, out retryCount) is { } retryError)
{
    await Console.Error.WriteLineAsync(retryError);
    return 1;
}

// Default the SEC User-Agent version to the server's own version (without build metadata).
var defaultVersion = (Assembly.GetEntryAssembly()?
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
    ?? Assembly.GetEntryAssembly()?.GetName().Version?.ToString()
    ?? "0.0.0").Split('+')[0];

// Register Moedim.Edgar services with required configuration
builder.Services.AddSecEdgar(options =>
{
    options.AppName = Environment.GetEnvironmentVariable("EDGAR_APP_NAME") ?? "Moedim.Edgar.Mcp";
    options.AppVersion = Environment.GetEnvironmentVariable("EDGAR_APP_VERSION") ?? defaultVersion;
    options.Email = email;
    options.MaxRequestsPerSecond = requestsPerSecond;
    options.MaxRetryCount = retryCount;
});

// Add the MCP services: the transport to use (stdio) and the tools/prompts to register.
builder.Services
    .AddMcpServer()
    .WithStdioServerTransport()
    .WithTools<CompanyDataTools>()
    .WithTools<FilingSearchTools>()
    .WithTools<FilingDetailsTools>()
    .WithTools<FilingIndexTools>()
    .WithTools<OwnershipTools>()
    .WithTools<FullTextSearchTools>()
    .WithPrompts<EdgarPrompts>();

var app = builder.Build();

// Validate options before the host starts, so bad configuration is reported without a stack trace.
try
{
    _ = app.Services.GetRequiredService<IOptions<SecEdgarOptions>>().Value;
}
catch (OptionsValidationException ex)
{
    foreach (var failure in ex.Failures)
    {
        await Console.Error.WriteLineAsync(
            $"Moedim.Edgar.Mcp configuration error: {failure} Check EDGAR_EMAIL, EDGAR_APP_NAME, EDGAR_APP_VERSION, EDGAR_MAX_REQUESTS_PER_SECOND and EDGAR_MAX_RETRY_COUNT.");
    }

    app.Dispose();
    return 1;
}

await app.RunAsync();
return 0;
