using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Moedim.Edgar.Client;
using Moedim.Edgar.Models.Search;

namespace Moedim.Edgar.Services.Impl;

/// <summary>
/// Full-text search over EDGAR filings using the efts.sec.gov search-index JSON API.
/// </summary>
/// <remarks>
/// Requests go through <see cref="ISecEdgarClient"/>, so an efts.sec.gov 403 opens the shared
/// fair-access cooldown for all services; this is accepted because SEC fair-access is process-wide.
/// </remarks>
/// <param name="client">The SEC EDGAR client</param>
/// <param name="logger">Optional logger</param>
/// <param name="timeProvider">Optional time provider (defaults to system time)</param>
public sealed class FullTextSearchService(
    ISecEdgarClient client,
    ILogger<FullTextSearchService>? logger = null,
    TimeProvider? timeProvider = null) : IFullTextSearchService
{
    private const string BaseUrl = "https://efts.sec.gov/LATEST/search-index";
    private const int SecWindow = 10000;

    private readonly ISecEdgarClient _client = client ?? throw new ArgumentNullException(nameof(client));
    private readonly ILogger<FullTextSearchService>? _logger = logger;
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    /// <inheritdoc/>
    public async Task<FullTextSearchResult> SearchAsync(FullTextSearchQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (string.IsNullOrWhiteSpace(query.Query))
            throw new ArgumentException("A query is required.", nameof(query));
        if (query.From < 0)
            throw new ArgumentOutOfRangeException(nameof(query), "From must not be negative.");
        if (query.StartDate is { } s && query.EndDate is { } e && s > e)
            throw new ArgumentException("StartDate must not be after EndDate.", nameof(query));
        if (query.Ciks is not null && query.Ciks.Any(c => c <= 0))
            throw new ArgumentOutOfRangeException(nameof(query), "CIKs must be positive.");

        string url = BuildUrl(query);
        _logger?.LogDebug("Running SEC full-text search: {Url}", url);

        string content = await _client.GetAsync(url, cancellationToken).ConfigureAwait(false);
        return Parse(content, query.From);
    }

    private string BuildUrl(FullTextSearchQuery query)
    {
        var sb = new StringBuilder(BaseUrl).Append("?q=").Append(Uri.EscapeDataString(query.Query.Trim()));

        var forms = query.Forms?
            .Where(f => !string.IsNullOrWhiteSpace(f))
            .Select(f => Uri.EscapeDataString(f.Trim()))
            .ToList();
        if (forms is { Count: > 0 })
        {
            sb.Append("&forms=").Append(string.Join(",", forms));
        }

        if (query.StartDate is not null || query.EndDate is not null)
        {
            var start = query.StartDate ?? new DateOnly(2001, 1, 1);
            var end = query.EndDate ?? DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);
            sb.Append("&dateRange=custom&startdt=").Append(start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
              .Append("&enddt=").Append(end.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }

        if (query.Ciks is { Count: > 0 })
        {
            sb.Append("&ciks=").Append(string.Join(",", query.Ciks.Select(c => c.ToString("D10", CultureInfo.InvariantCulture))));
        }

        if (query.From > 0)
        {
            sb.Append("&from=").Append(query.From.ToString(CultureInfo.InvariantCulture));
        }

        return sb.ToString();
    }

    private FullTextSearchResult Parse(string content, int from)
    {
        try
        {
            using var doc = JsonDocument.Parse(content);
            if (doc.RootElement.ValueKind != JsonValueKind.Object ||
                !doc.RootElement.TryGetProperty("hits", out var hitsEl) ||
                hitsEl.ValueKind != JsonValueKind.Object)
            {
                throw new FormatException("SEC full-text search response is missing 'hits'.");
            }

            long total = 0;
            string relation = string.Empty;
            if (hitsEl.TryGetProperty("total", out var totalEl) && totalEl.ValueKind == JsonValueKind.Object)
            {
                if (totalEl.TryGetProperty("value", out var v) && v.ValueKind == JsonValueKind.Number)
                    total = v.GetInt64();
                if (totalEl.TryGetProperty("relation", out var r) && r.ValueKind == JsonValueKind.String)
                    relation = r.GetString() ?? string.Empty;
            }

            var hits = new List<FullTextSearchHit>();
            int rawCount = 0;
            if (hitsEl.TryGetProperty("hits", out var arr) && arr.ValueKind == JsonValueKind.Array)
            {
                rawCount = arr.GetArrayLength();
                foreach (var item in arr.EnumerateArray())
                {
                    var hit = ParseHit(item);
                    if (hit is null)
                        _logger?.LogDebug("Skipping full-text hit without a parsable _id.");
                    else
                        hits.Add(hit);
                }
            }

            int? nextFrom = null;
            long next = (long)from + rawCount;
            if (rawCount > 0 && next < total && next < SecWindow)
                nextFrom = (int)next;

            return new FullTextSearchResult
            {
                TotalHits = total,
                TotalRelation = relation,
                From = from,
                NextFrom = nextFrom,
                Hits = hits
            };
        }
        catch (JsonException ex)
        {
            throw new FormatException("Unable to parse SEC full-text search JSON.", ex);
        }
    }

    private static FullTextSearchHit? ParseHit(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object ||
            !item.TryGetProperty("_id", out var idEl) || idEl.ValueKind != JsonValueKind.String)
            return null;

        string id = idEl.GetString() ?? string.Empty;
        int colon = id.IndexOf(':');
        if (colon <= 0 || colon == id.Length - 1)
            return null;

        string accession = id[..colon];
        string fileName = id[(colon + 1)..];

        JsonElement src = default;
        bool hasSrc = item.TryGetProperty("_source", out src) && src.ValueKind == JsonValueKind.Object;

        var ciks = new List<long>();
        var names = new List<string>();
        string? form = null, rootForm = null, fileType = null, fileDesc = null;
        DateOnly? filed = null, period = null;

        if (hasSrc)
        {
            form = Str(src, "form");
            fileType = Str(src, "file_type");
            fileDesc = Str(src, "file_description");
            filed = Date(src, "file_date");
            period = Date(src, "period_ending");

            if (src.TryGetProperty("root_forms", out var rf) && rf.ValueKind == JsonValueKind.Array && rf.GetArrayLength() > 0 &&
                rf[0].ValueKind == JsonValueKind.String)
                rootForm = rf[0].GetString();

            if (src.TryGetProperty("ciks", out var ck) && ck.ValueKind == JsonValueKind.Array)
            {
                foreach (var c in ck.EnumerateArray())
                {
                    if (c.ValueKind == JsonValueKind.String && long.TryParse(c.GetString(), NumberStyles.None, CultureInfo.InvariantCulture, out long l))
                        ciks.Add(l);
                    else if (c.ValueKind == JsonValueKind.Number && c.TryGetInt64(out long n))
                        ciks.Add(n);
                }
            }

            if (src.TryGetProperty("display_names", out var dn) && dn.ValueKind == JsonValueKind.Array)
            {
                foreach (var d in dn.EnumerateArray())
                {
                    if (d.ValueKind == JsonValueKind.String && d.GetString() is { } name)
                        names.Add(name);
                }
            }
        }

        string url = ciks.Count > 0
            ? $"https://www.sec.gov/Archives/edgar/data/{ciks[0].ToString(CultureInfo.InvariantCulture)}/{accession.Replace("-", string.Empty)}/{fileName}"
            : string.Empty;

        return new FullTextSearchHit
        {
            AccessionNumber = accession,
            FileName = fileName,
            FormType = form,
            RootForm = rootForm,
            FilingDate = filed,
            PeriodEnding = period,
            Ciks = ciks,
            DisplayNames = names,
            FileType = fileType,
            FileDescription = fileDesc,
            Url = url
        };
    }

    private static string? Str(JsonElement el, string name) =>
        el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;

    private static DateOnly? Date(JsonElement el, string name) =>
        Str(el, name) is { } s && DateOnly.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;
}
