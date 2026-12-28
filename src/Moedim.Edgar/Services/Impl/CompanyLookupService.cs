using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Moedim.Edgar.Client;
using Moedim.Edgar.Models.Companies;

namespace Moedim.Edgar.Services.Impl;

/// <summary>
/// Service implementation for company lookups in SEC Edgar
/// </summary>
public class CompanyLookupService(
    ISecEdgarClient client,
    ICacheService cache,
    ILogger<CompanyLookupService>? logger = null) : ICompanyLookupService
{
    private const string TickerFileUrl = "https://www.sec.gov/files/company_tickers.json";
    private const string CacheKey = "sec:company_tickers";
    private const int CikLength = 10;
    private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(24);

    private readonly ISecEdgarClient _client = client ?? throw new ArgumentNullException(nameof(client));
    private readonly ICacheService _cache = cache ?? throw new ArgumentNullException(nameof(cache));
    private readonly ILogger<CompanyLookupService>? _logger = logger;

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
            return Parse(cached);
        }

        _logger?.LogDebug("Downloading SEC company ticker file from {Url}", TickerFileUrl);

        var json = await _client.GetAsync(TickerFileUrl, cancellationToken);

        // Parse before caching so a bad response is never stored.
        var tickers = Parse(json);
        await _cache.SetAsync(CacheKey, json, CacheDuration);

        return tickers;
    }

    private static void ThrowIfMissing(string symbol)
    {
        if (string.IsNullOrWhiteSpace(symbol))
        {
            throw new ArgumentException("Symbol is required", nameof(symbol));
        }
    }

    private static List<CompanyTicker> Parse(string json)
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
