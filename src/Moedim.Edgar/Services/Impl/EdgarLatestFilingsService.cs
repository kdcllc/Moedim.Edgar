using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Extensions.Logging;
using Moedim.Edgar.Client;
using Moedim.Edgar.Models.Fillings;

namespace Moedim.Edgar.Services.Impl;

/// <summary>
/// Service implementation for searching latest SEC Edgar filings
/// </summary>
public partial class EdgarLatestFilingsService(ISecEdgarClient client, ILogger<EdgarLatestFilingsService>? logger = null) : IEdgarLatestFilingsService
{
    private readonly ISecEdgarClient _client = client ?? throw new ArgumentNullException(nameof(client));
    private readonly ILogger<EdgarLatestFilingsService>? _logger = logger;

    /// <inheritdoc/>
    public async Task<EdgarLatestFilingResult[]> SearchAsync(EdgarLatestFilingsQuery query, CancellationToken cancellationToken = default)
    {
        if (query == null) throw new ArgumentNullException(nameof(query));

        var url = BuildSearchUrl(query);
        _logger?.LogDebug("Searching latest Edgar filings: {Url}", url);

        var feed = await _client.GetAsync(url, cancellationToken);
        return ParseLatestFilings(feed);
    }

    private static readonly XNamespace Atom = "http://www.w3.org/2005/Atom";

    [GeneratedRegex(@"^\s*(?<form>.+?)\s+-\s+(?<name>.+?)\s+\((?<cik>\d{1,10})\)(?:\s+\([^)]*\))?\s*$")]
    private static partial Regex TitleRegex();

    [GeneratedRegex(@"Filed:\s*(\d{4}-\d{2}-\d{2})")]
    private static partial Regex FiledRegex();

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex TagRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    private static string BuildSearchUrl(EdgarLatestFilingsQuery query)
    {
        var type = string.IsNullOrWhiteSpace(query.FormType) ? string.Empty : Uri.EscapeDataString(query.FormType.Trim());

        var owner = query.OwnershipFilter switch
        {
            EdgarSearchOwnershipFilter.Exclude => "exclude",
            EdgarSearchOwnershipFilter.Only => "only",
            _ => "include"
        };

        var count = query.ResultsPerPage switch
        {
            EdgarSearchResultsPerPage.Entries10 => 10,
            EdgarSearchResultsPerPage.Entries20 => 20,
            EdgarSearchResultsPerPage.Entries40 => 40,
            EdgarSearchResultsPerPage.Entries80 => 80,
            EdgarSearchResultsPerPage.Entries100 => 100,
            _ => 40
        };

        return $"https://www.sec.gov/cgi-bin/browse-edgar?action=getcurrent&type={type}&company=&dateb=&owner={owner}&start=0&count={count}&output=atom";
    }

    private EdgarLatestFilingResult[] ParseLatestFilings(string feed)
    {
        XDocument doc;
        try
        {
            doc = XDocument.Parse(feed);
        }
        catch (XmlException ex)
        {
            throw new FormatException("The latest filings response is not well-formed Atom XML.", ex);
        }

        var results = new List<EdgarLatestFilingResult>();
        foreach (var entry in doc.Descendants(Atom + "entry"))
        {
            var title = (string?)entry.Element(Atom + "title") ?? string.Empty;
            var match = TitleRegex().Match(title);
            if (!match.Success || !long.TryParse(match.Groups["cik"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var cik))
            {
                _logger?.LogDebug("Skipping latest filings entry with unparsable title: {Title}", title);
                continue;
            }

            var summary = (string?)entry.Element(Atom + "summary") ?? string.Empty;
            var result = new EdgarLatestFilingResult
            {
                Filing = (string?)entry.Element(Atom + "category")?.Attribute("term"),
                EntityTitle = match.Groups["name"].Value.Trim(),
                EntityCik = cik,
                DocumentsUrl = (string?)entry.Element(Atom + "link")?.Attribute("href"),
                Description = WhitespaceRegex().Replace(TagRegex().Replace(summary, " "), " ").Trim()
            };

            var filed = FiledRegex().Match(TagRegex().Replace(summary, " "));
            if (filed.Success && DateTime.TryParseExact(filed.Groups[1].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                result.FilingDate = date;
            }

            results.Add(result);
        }

        return results.ToArray();
    }
}
