namespace Moedim.Edgar.Models.Submissions;

/// <summary>
/// A single filing from a company's submissions.
/// </summary>
/// <param name="Cik">Central Index Key of the filer.</param>
/// <param name="AccessionNumber">Accession number.</param>
/// <param name="FilingDate">Date the filing was submitted.</param>
/// <param name="ReportDate">Period of report, if any.</param>
/// <param name="AcceptanceDateTime">When SEC accepted the filing, if known.</param>
/// <param name="Form">Form type.</param>
/// <param name="PrimaryDocument">Primary document file name.</param>
/// <param name="PrimaryDocDescription">Primary document description.</param>
/// <param name="Items">Item numbers reported by the filing.</param>
/// <param name="IsXbrl">Whether the filing includes XBRL.</param>
/// <param name="IsInlineXbrl">Whether the filing includes inline XBRL.</param>
public sealed record SubmissionFiling(
    long Cik,
    string AccessionNumber,
    DateTime FilingDate,
    DateTime? ReportDate,
    DateTimeOffset? AcceptanceDateTime,
    string Form,
    string PrimaryDocument,
    string PrimaryDocDescription,
    IReadOnlyList<string> Items,
    bool IsXbrl,
    bool IsInlineXbrl);
