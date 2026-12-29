using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Extensions.Logging;
using Moedim.Edgar.Client;
using Moedim.Edgar.Models.Institutional;

namespace Moedim.Edgar.Services.Impl;

/// <summary>
/// Fetches and parses Form 13F-HR institutional holdings reports.
/// </summary>
/// <param name="client">The SEC EDGAR client</param>
/// <param name="filingIndex">The filing directory service</param>
/// <param name="logger">Optional logger</param>
public sealed class ThirteenFService(
    ISecEdgarClient client,
    IFilingIndexService filingIndex,
    ILogger<ThirteenFService>? logger = null) : IThirteenFService
{
    private readonly ISecEdgarClient _client = client ?? throw new ArgumentNullException(nameof(client));
    private readonly IFilingIndexService _filingIndex = filingIndex ?? throw new ArgumentNullException(nameof(filingIndex));
    private readonly ILogger<ThirteenFService>? _logger = logger;

    /// <inheritdoc/>
    public async Task<ThirteenFReport> GetReportAsync(long cik, string accessionNumber, CancellationToken cancellationToken = default)
    {
        EdgarPathValidator.ValidateCik(cik, nameof(cik));
        string dashed = EdgarPathValidator.NormalizeAccessionNumber(accessionNumber, nameof(accessionNumber));

        var index = await _filingIndex.GetFilingIndexAsync(cik, dashed, cancellationToken).ConfigureAwait(false);

        string? primary = null;
        string? table = null;
        string? tableUrl = null;
        XmlException? firstError = null;
        string? firstErrorUrl = null;

        foreach (var item in index.Items)
        {
            if (primary is not null && table is not null)
                break;
            if (item.Name.Contains('/') || !item.Name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
                continue;

            string xml = await _client.GetAsync(item.Url, cancellationToken).ConfigureAwait(false);
            string? root = null;
            try
            {
                root = XDocument.Parse(xml).Root?.Name.LocalName;
            }
            catch (XmlException ex)
            {
                _logger?.LogWarning(ex, "Skipping unparsable XML {Url} in 13F filing {Accession}", item.Url, dashed);
                firstError ??= ex;
                firstErrorUrl ??= item.Url;
            }

            if (primary is null && root == "edgarSubmission")
            {
                primary = xml;
            }
            else if (table is null && root == "informationTable")
            {
                table = xml;
                tableUrl = item.Url;
            }
        }

        if (firstError is not null && (primary is null || table is null))
        {
            string missing = primary is null ? "primary document" : "information table";
            throw new FormatException($"13F filing {dashed}: {firstErrorUrl} is not well-formed XML and the {missing} was not found.", firstError);
        }

        if (primary is null)
            throw new InvalidOperationException($"13F filing {dashed} has no primary document (edgarSubmission XML).");
        if (table is null)
            throw new InvalidOperationException($"13F filing {dashed} has no information table (informationTable XML).");

        _logger?.LogDebug("Parsing 13F filing {Accession}", dashed);
        var report = ParseReport(primary, table);
        return new ThirteenFReport
        {
            FormType = report.FormType,
            PeriodOfReport = report.PeriodOfReport,
            FilingManagerName = report.FilingManagerName,
            FilerCik = report.FilerCik,
            IsAmendment = report.IsAmendment,
            AmendmentType = report.AmendmentType,
            TableEntryTotal = report.TableEntryTotal,
            TableValueTotal = report.TableValueTotal,
            Holdings = report.Holdings,
            AccessionNumber = dashed,
            InformationTableUrl = tableUrl
        };
    }

    /// <inheritdoc/>
    public ThirteenFReport ParseReport(string primaryDocumentXml, string informationTableXml)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(primaryDocumentXml);
        ArgumentException.ThrowIfNullOrWhiteSpace(informationTableXml);

        var primary = Load(primaryDocumentXml, "edgarSubmission");
        var table = Load(informationTableXml, "informationTable");

        string formType = Text(primary, "headerData", "submissionType");
        var cover = Path(primary, "formData", "coverPage");
        var summary = Path(primary, "formData", "summaryPage");

        var holdings = table.Elements()
            .Where(e => e.Name.LocalName == "infoTable")
            .Select(MapHolding)
            .ToList();

        return new ThirteenFReport
        {
            FormType = formType,
            IsAmendment = formType.EndsWith("/A", StringComparison.OrdinalIgnoreCase),
            FilerCik = long.TryParse(Text(primary, "headerData", "filerInfo", "filer", "credentials", "cik"),
                NumberStyles.None, CultureInfo.InvariantCulture, out long cik) ? cik : null,
            PeriodOfReport = DateOnly.TryParseExact(Text(cover, "reportCalendarOrQuarter"), "MM-dd-yyyy",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var period) ? period : null,
            AmendmentType = NullIfEmpty(Text(cover, "amendmentInfo", "amendmentType")),
            FilingManagerName = Text(cover, "filingManager", "name"),
            TableEntryTotal = int.TryParse(Text(summary, "tableEntryTotal"), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out int entries) ? entries : null,
            TableValueTotal = decimal.TryParse(Text(summary, "tableValueTotal"), NumberStyles.Number,
                CultureInfo.InvariantCulture, out decimal total) ? total : null,
            Holdings = holdings
        };
    }

    private static ThirteenFHolding MapHolding(XElement row) => new()
    {
        NameOfIssuer = Text(row, "nameOfIssuer"),
        TitleOfClass = Text(row, "titleOfClass"),
        Cusip = Text(row, "cusip"),
        Figi = NullIfEmpty(Text(row, "figi")),
        Value = Dec(Text(row, "value")),
        SharesOrPrincipalAmount = Dec(Text(row, "shrsOrPrnAmt", "sshPrnamt")),
        SharesOrPrincipalType = Text(row, "shrsOrPrnAmt", "sshPrnamtType"),
        PutCall = NullIfEmpty(Text(row, "putCall")),
        InvestmentDiscretion = NullIfEmpty(Text(row, "investmentDiscretion")),
        OtherManager = NullIfEmpty(Text(row, "otherManager")),
        VotingSole = Lng(Text(row, "votingAuthority", "Sole")),
        VotingShared = Lng(Text(row, "votingAuthority", "Shared")),
        VotingNone = Lng(Text(row, "votingAuthority", "None"))
    };

    private static XElement Load(string xml, string expectedRoot)
    {
        XDocument doc;
        try
        {
            doc = XDocument.Parse(xml);
        }
        catch (XmlException ex)
        {
            throw new FormatException($"Unable to parse 13F XML (expected {expectedRoot}).", ex);
        }

        var root = doc.Root;
        if (root is null || root.Name.LocalName != expectedRoot)
            throw new FormatException($"13F XML root is '{root?.Name.LocalName}', expected '{expectedRoot}'.");
        return root;
    }

    private static XElement? Path(XElement? start, params string[] names)
    {
        var cur = start;
        foreach (string n in names)
        {
            cur = cur?.Elements().FirstOrDefault(e => e.Name.LocalName == n);
            if (cur is null)
                return null;
        }
        return cur;
    }

    private static string Text(XElement? start, params string[] names) => Path(start, names)?.Value.Trim() ?? string.Empty;

    private static string? NullIfEmpty(string s) => s.Length == 0 ? null : s;

    private static decimal Dec(string s) =>
        decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal d) ? d : 0m;

    private static long Lng(string s) =>
        long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out long n) ? n : 0L;
}
