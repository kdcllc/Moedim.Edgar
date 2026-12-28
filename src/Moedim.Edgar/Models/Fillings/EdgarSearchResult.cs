namespace Moedim.Edgar.Models.Fillings;

/// <summary>
/// Represents a single result from an SEC Edgar search
/// </summary>
public class EdgarSearchResult : EdgarFiling
{
    /// <summary>
    /// URL to interactive data viewer (if available)
    /// </summary>
    public string? InteractiveDataUrl { get; set; }

    /// <summary>
    /// Accession number of the filing
    /// </summary>
    public string? AccessionNumber { get; set; }

    /// <summary>
    /// Period of report
    /// </summary>
    public DateTime? ReportDate { get; set; }

    /// <summary>
    /// When SEC accepted the filing
    /// </summary>
    public DateTimeOffset? AcceptanceDateTime { get; set; }

    /// <summary>
    /// Primary document file name
    /// </summary>
    public string? PrimaryDocument { get; set; }

    /// <summary>
    /// URL to the primary document
    /// </summary>
    public string? PrimaryDocumentUrl { get; set; }

    /// <summary>
    /// Item numbers reported by the filing
    /// </summary>
    public IReadOnlyList<string> Items { get; set; } = Array.Empty<string>();

    /// <summary>
    /// Whether the filing includes XBRL
    /// </summary>
    public bool IsXbrl { get; set; }

    /// <summary>
    /// Whether the filing includes inline XBRL
    /// </summary>
    public bool IsInlineXbrl { get; set; }
}
