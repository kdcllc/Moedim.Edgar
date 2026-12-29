namespace Moedim.Edgar.Models.Fillings;

/// <summary>
/// One filing line from an EDGAR daily index file.
/// </summary>
public sealed class DailyIndexEntry
{
    /// <summary>
    /// Central Index Key of the filer.
    /// </summary>
    public long Cik { get; init; }

    /// <summary>
    /// Company name as listed.
    /// </summary>
    public string CompanyName { get; init; } = string.Empty;

    /// <summary>
    /// Form type (for example 10-K, 4).
    /// </summary>
    public string FormType { get; init; } = string.Empty;

    /// <summary>
    /// Date the filing was made.
    /// </summary>
    public DateOnly DateFiled { get; init; }

    /// <summary>
    /// Path as listed, for example edgar/data/320193/0000320193-24-000123.txt.
    /// </summary>
    public string FileName { get; init; } = string.Empty;

    /// <summary>
    /// Absolute https URL of the listed file.
    /// </summary>
    public string Url { get; init; } = string.Empty;

    /// <summary>
    /// Dashed accession number derived from FileName when it ends in an accession followed by .txt; otherwise null.
    /// </summary>
    public string? AccessionNumber { get; init; }
}
