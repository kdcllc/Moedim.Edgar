using System.Globalization;
using System.Text.Json.Serialization;

namespace Moedim.Edgar.Models.Submissions;

/// <summary>
/// The SEC submissions document for a company.
/// </summary>
public class CompanySubmissions
{
    private SubmissionFilingsIndex _filings = new();
    private string[] _tickers = [];
    private string[] _exchanges = [];
    private FormerName[] _formerNames = [];

    /// <summary>
    /// Central Index Key as returned by SEC.
    /// </summary>
    [JsonPropertyName("cik")]
    public string Cik { get; set; } = string.Empty;

    /// <summary>
    /// Entity name.
    /// </summary>
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Entity type.
    /// </summary>
    [JsonPropertyName("entityType")]
    public string? EntityType { get; set; }

    /// <summary>
    /// Standard Industrial Classification code.
    /// </summary>
    [JsonPropertyName("sic")]
    public string? Sic { get; set; }

    /// <summary>
    /// Description of the SIC code.
    /// </summary>
    [JsonPropertyName("sicDescription")]
    public string? SicDescription { get; set; }

    /// <summary>
    /// Trading symbols.
    /// </summary>
    [JsonPropertyName("tickers")]
    public string[] Tickers
    {
        get => _tickers;
        set => _tickers = value ?? [];
    }

    /// <summary>
    /// Exchanges, aligned with the tickers.
    /// </summary>
    [JsonPropertyName("exchanges")]
    public string[] Exchanges
    {
        get => _exchanges;
        set => _exchanges = value ?? [];
    }

    /// <summary>
    /// Fiscal year end as MMdd.
    /// </summary>
    [JsonPropertyName("fiscalYearEnd")]
    public string? FiscalYearEnd { get; set; }

    /// <summary>
    /// Previous entity names.
    /// </summary>
    [JsonPropertyName("formerNames")]
    public FormerName[] FormerNames
    {
        get => _formerNames;
        set => _formerNames = value ?? [];
    }

    /// <summary>
    /// Recent filings and references to older ones.
    /// </summary>
    [JsonPropertyName("filings")]
    public SubmissionFilingsIndex Filings
    {
        get => _filings;
        set => _filings = value ?? new();
    }
}

/// <summary>
/// A previous name of an entity.
/// </summary>
public class FormerName
{
    /// <summary>
    /// The former name.
    /// </summary>
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// When the name took effect.
    /// </summary>
    [JsonPropertyName("from")]
    public string? From { get; set; }

    /// <summary>
    /// When the name stopped being used.
    /// </summary>
    [JsonPropertyName("to")]
    public string? To { get; set; }
}

/// <summary>
/// The filings section of a submissions document.
/// </summary>
public class SubmissionFilingsIndex
{
    private SubmissionFilingColumns _recent = new();
    private SubmissionFilesEntry[] _files = [];

    /// <summary>
    /// Most recent filings, stored by column.
    /// </summary>
    [JsonPropertyName("recent")]
    public SubmissionFilingColumns Recent
    {
        get => _recent;
        set => _recent = value ?? new();
    }

    /// <summary>
    /// Additional files holding older filings.
    /// </summary>
    [JsonPropertyName("files")]
    public SubmissionFilesEntry[] Files
    {
        get => _files;
        set => _files = value ?? [];
    }
}

/// <summary>
/// Filings stored as parallel columns, one array per field.
/// </summary>
public class SubmissionFilingColumns
{
    private string[] _accessionNumber = [];
    private string[] _filingDate = [];
    private string[] _reportDate = [];
    private string[] _acceptanceDateTime = [];
    private string[] _form = [];
    private string[] _items = [];
    private string[] _primaryDocument = [];
    private string[] _primaryDocDescription = [];
    private int[] _isXbrl = [];
    private int[] _isInlineXbrl = [];

    /// <summary>
    /// Accession numbers.
    /// </summary>
    [JsonPropertyName("accessionNumber")]
    public string[] AccessionNumber
    {
        get => _accessionNumber;
        set => _accessionNumber = value ?? [];
    }

    /// <summary>
    /// Filing dates (yyyy-MM-dd).
    /// </summary>
    [JsonPropertyName("filingDate")]
    public string[] FilingDate
    {
        get => _filingDate;
        set => _filingDate = value ?? [];
    }

    /// <summary>
    /// Report period dates (yyyy-MM-dd), possibly empty.
    /// </summary>
    [JsonPropertyName("reportDate")]
    public string[] ReportDate
    {
        get => _reportDate;
        set => _reportDate = value ?? [];
    }

    /// <summary>
    /// Acceptance timestamps.
    /// </summary>
    [JsonPropertyName("acceptanceDateTime")]
    public string[] AcceptanceDateTime
    {
        get => _acceptanceDateTime;
        set => _acceptanceDateTime = value ?? [];
    }

    /// <summary>
    /// Form types.
    /// </summary>
    [JsonPropertyName("form")]
    public string[] Form
    {
        get => _form;
        set => _form = value ?? [];
    }

    /// <summary>
    /// Comma-separated item numbers.
    /// </summary>
    [JsonPropertyName("items")]
    public string[] Items
    {
        get => _items;
        set => _items = value ?? [];
    }

    /// <summary>
    /// Primary document file names.
    /// </summary>
    [JsonPropertyName("primaryDocument")]
    public string[] PrimaryDocument
    {
        get => _primaryDocument;
        set => _primaryDocument = value ?? [];
    }

    /// <summary>
    /// Primary document descriptions.
    /// </summary>
    [JsonPropertyName("primaryDocDescription")]
    public string[] PrimaryDocDescription
    {
        get => _primaryDocDescription;
        set => _primaryDocDescription = value ?? [];
    }

    /// <summary>
    /// XBRL flags (1 or 0).
    /// </summary>
    [JsonPropertyName("isXBRL")]
    public int[] IsXbrl
    {
        get => _isXbrl;
        set => _isXbrl = value ?? [];
    }

    /// <summary>
    /// Inline XBRL flags (1 or 0).
    /// </summary>
    [JsonPropertyName("isInlineXBRL")]
    public int[] IsInlineXbrl
    {
        get => _isInlineXbrl;
        set => _isInlineXbrl = value ?? [];
    }

    /// <summary>
    /// Combines the columns by index into filings.
    /// </summary>
    /// <param name="cik">Central Index Key to assign to each filing.</param>
    /// <returns>One filing per row. Values missing from shorter columns take their defaults.</returns>
    public IEnumerable<SubmissionFiling> ToFilings(long cik)
    {
        var count = new[]
        {
            AccessionNumber.Length, FilingDate.Length, ReportDate.Length, AcceptanceDateTime.Length, Form.Length,
            Items.Length, PrimaryDocument.Length, PrimaryDocDescription.Length, IsXbrl.Length, IsInlineXbrl.Length
        }.Max();

        for (var i = 0; i < count; i++)
        {
            yield return new SubmissionFiling(
                cik,
                Text(AccessionNumber, i),
                ParseDate(Text(FilingDate, i)) ?? default,
                ParseDate(Text(ReportDate, i)),
                ParseTimestamp(Text(AcceptanceDateTime, i)),
                Text(Form, i),
                Text(PrimaryDocument, i),
                Text(PrimaryDocDescription, i),
                Text(Items, i).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
                Flag(IsXbrl, i),
                Flag(IsInlineXbrl, i));
        }
    }

    private static string Text(string[] column, int index) =>
        index < column.Length ? column[index] ?? string.Empty : string.Empty;

    private static bool Flag(int[] column, int index) => index < column.Length && column[index] == 1;

    private static DateTime? ParseDate(string value) =>
        DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : null;

    private static DateTimeOffset? ParseTimestamp(string value) =>
        DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var timestamp)
            ? timestamp
            : null;
}

/// <summary>
/// A reference to a file holding older filings.
/// </summary>
public class SubmissionFilesEntry
{
    /// <summary>
    /// File name.
    /// </summary>
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Number of filings in the file.
    /// </summary>
    [JsonPropertyName("filingCount")]
    public int FilingCount { get; set; }

    /// <summary>
    /// Earliest filing date in the file.
    /// </summary>
    [JsonPropertyName("filingFrom")]
    public string? FilingFrom { get; set; }

    /// <summary>
    /// Latest filing date in the file.
    /// </summary>
    [JsonPropertyName("filingTo")]
    public string? FilingTo { get; set; }
}
