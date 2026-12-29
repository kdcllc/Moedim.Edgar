namespace Moedim.Edgar.Models.Institutional;

/// <summary>
/// A parsed Form 13F-HR report with its information table.
/// </summary>
public sealed class ThirteenFReport
{
    /// <summary>
    /// Submission type, 13F-HR or 13F-HR/A.
    /// </summary>
    public string FormType { get; init; } = string.Empty;

    /// <summary>
    /// Report period end date.
    /// </summary>
    public DateOnly? PeriodOfReport { get; init; }

    /// <summary>
    /// Name of the institutional investment manager.
    /// </summary>
    public string FilingManagerName { get; init; } = string.Empty;

    /// <summary>
    /// Filer Central Index Key.
    /// </summary>
    public long? FilerCik { get; init; }

    /// <summary>
    /// Whether the report is an amendment.
    /// </summary>
    public bool IsAmendment { get; init; }

    /// <summary>
    /// Amendment type, when an amendment.
    /// </summary>
    public string? AmendmentType { get; init; }

    /// <summary>
    /// Entry total declared in the summary page.
    /// </summary>
    public int? TableEntryTotal { get; init; }

    /// <summary>
    /// Value total declared in the summary page.
    /// </summary>
    public decimal? TableValueTotal { get; init; }

    /// <summary>
    /// Information table holdings.
    /// </summary>
    public IReadOnlyList<ThirteenFHolding> Holdings { get; init; } = [];

    /// <summary>
    /// Dashed accession number, when known.
    /// </summary>
    public string? AccessionNumber { get; init; }

    /// <summary>
    /// URL of the information table XML, when known.
    /// </summary>
    public string? InformationTableUrl { get; init; }
}
