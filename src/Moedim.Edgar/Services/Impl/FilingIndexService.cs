using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Moedim.Edgar.Client;
using Moedim.Edgar.Models.Fillings;

namespace Moedim.Edgar.Services.Impl;

/// <summary>
/// Reads EDGAR Archives directory listings (<c>index.json</c>) and daily index files.
/// </summary>
/// <param name="client">The SEC EDGAR client</param>
/// <param name="logger">Optional logger</param>
public sealed partial class FilingIndexService(
    ISecEdgarClient client,
    ILogger<FilingIndexService>? logger = null) : IFilingIndexService
{
    private const string ArchivesUrl = "https://www.sec.gov/Archives/";

    private readonly ISecEdgarClient _client = client ?? throw new ArgumentNullException(nameof(client));
    private readonly ILogger<FilingIndexService>? _logger = logger;

    [GeneratedRegex(@"(?<![0-9])([0-9]{10}-[0-9]{2}-[0-9]{6})\.txt\z", RegexOptions.CultureInvariant)]
    private static partial Regex AccessionFileRegex();

    /// <inheritdoc/>
    public async Task<FilingIndex> GetFilingIndexAsync(long cik, string accessionNumber, CancellationToken cancellationToken = default)
    {
        EdgarPathValidator.ValidateCik(cik, nameof(cik));
        string dashed = EdgarPathValidator.NormalizeAccessionNumber(accessionNumber, nameof(accessionNumber));
        string folder = $"{ArchivesUrl}edgar/data/{cik.ToString(CultureInfo.InvariantCulture)}/{dashed.Replace("-", string.Empty)}";
        string url = $"{folder}/index.json";
        _logger?.LogDebug("Getting filing index: {Url}", url);

        string content = await _client.GetAsync(url, cancellationToken).ConfigureAwait(false);

        try
        {
            using var doc = JsonDocument.Parse(content);
            if (doc.RootElement.ValueKind != JsonValueKind.Object
                || !doc.RootElement.TryGetProperty("directory", out var dir)
                || dir.ValueKind != JsonValueKind.Object)
            {
                throw new FormatException($"SEC filing index at {url} has no 'directory' object.");
            }

            var items = new List<FilingIndexItem>();
            if (dir.TryGetProperty("item", out var arr) && arr.ValueKind == JsonValueKind.Array)
            {
                foreach (var el in arr.EnumerateArray())
                {
                    if (el.ValueKind != JsonValueKind.Object)
                        continue;
                    string name = GetString(el, "name") ?? string.Empty;
                    items.Add(new FilingIndexItem
                    {
                        Name = name,
                        Type = GetString(el, "type") ?? string.Empty,
                        Size = ParseSize(el),
                        LastModified = ParseDate(GetString(el, "last-modified")),
                        Url = $"{folder}/{name}"
                    });
                }
            }

            return new FilingIndex
            {
                DirectoryName = GetString(dir, "name") ?? string.Empty,
                ParentDirectory = GetString(dir, "parent-dir"),
                Items = items
            };
        }
        catch (JsonException ex)
        {
            throw new FormatException($"Unable to parse SEC filing index JSON at {url}.", ex);
        }
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<DailyIndexEntry>> GetDailyIndexAsync(DateOnly date, string? formType = null, CancellationToken cancellationToken = default)
    {
        int quarter = (date.Month - 1) / 3 + 1;
        string url = $"{ArchivesUrl}edgar/daily-index/{date.Year:D4}/QTR{quarter}/master.{date:yyyyMMdd}.idx";
        _logger?.LogDebug("Getting daily index: {Url}", url);

        string content;
        try
        {
            content = await _client.GetAsync(url, cancellationToken).ConfigureAwait(false);
        }
        catch (SecEdgarException ex) when (ex is not SecEdgarAccessDeniedException && ex.StatusCode == HttpStatusCode.NotFound)
        {
            _logger?.LogDebug("No daily index for {Date} (404)", date);
            return [];
        }

        string? filter = string.IsNullOrWhiteSpace(formType) ? null : formType.Trim();
        var entries = new List<DailyIndexEntry>();
        bool pastHeader = false;

        foreach (string raw in content.Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            if (!pastHeader)
            {
                if (line.Length >= 3 && line.All(c => c == '-'))
                    pastHeader = true;
                continue;
            }

            if (string.IsNullOrWhiteSpace(line))
                continue;

            var entry = ParseLine(line);
            if (entry is null)
            {
                _logger?.LogDebug("Skipping malformed daily index line: {Line}", line);
                continue;
            }

            if (filter is null || string.Equals(entry.FormType, filter, StringComparison.OrdinalIgnoreCase))
                entries.Add(entry);
        }

        return entries;
    }

    private static DailyIndexEntry? ParseLine(string line)
    {
        string[] parts = line.Split('|');
        if (parts.Length != 5)
            return null;

        if (!long.TryParse(parts[0].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out long cik))
            return null;

        string dateText = parts[3].Trim();
        if (!DateOnly.TryParseExact(dateText, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var filed)
            && !DateOnly.TryParseExact(dateText, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out filed))
        {
            return null;
        }

        string fileName = parts[4].Trim();
        string formType = parts[2].Trim();
        if (fileName.Length == 0 || formType.Length == 0)
            return null;

        var match = AccessionFileRegex().Match(fileName);
        return new DailyIndexEntry
        {
            Cik = cik,
            CompanyName = parts[1].Trim(),
            FormType = formType,
            DateFiled = filed,
            FileName = fileName,
            Url = ArchivesUrl + fileName,
            AccessionNumber = match.Success ? match.Groups[1].Value : null
        };
    }

    private static string? GetString(JsonElement el, string name) =>
        el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;

    private static long? ParseSize(JsonElement el)
    {
        if (!el.TryGetProperty("size", out var p))
            return null;
        return p.ValueKind switch
        {
            JsonValueKind.Number when p.TryGetInt64(out long n) => n,
            JsonValueKind.String when long.TryParse(p.GetString()?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out long n) => n,
            _ => null
        };
    }

    private static DateTime? ParseDate(string? text) =>
        DateTime.TryParseExact(text, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;
}
