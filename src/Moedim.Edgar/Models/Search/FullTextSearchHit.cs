namespace Moedim.Edgar.Models.Search;

/// <summary>
/// One full-text search hit.
/// </summary>
public sealed class FullTextSearchHit
{
    /// <summary>
    /// Dashed accession number.
    /// </summary>
    public string AccessionNumber { get; init; } = string.Empty;

    /// <summary>
    /// Name of the matched file.
    /// </summary>
    public string FileName { get; init; } = string.Empty;

    /// <summary>
    /// Form type.
    /// </summary>
    public string? FormType { get; init; }

    /// <summary>
    /// Root form type.
    /// </summary>
    public string? RootForm { get; init; }

    /// <summary>
    /// Filing date.
    /// </summary>
    public DateOnly? FilingDate { get; init; }

    /// <summary>
    /// Period ending date.
    /// </summary>
    public DateOnly? PeriodEnding { get; init; }

    /// <summary>
    /// Filer CIKs.
    /// </summary>
    public IReadOnlyList<long> Ciks { get; init; } = [];

    /// <summary>
    /// Filer display names.
    /// </summary>
    public IReadOnlyList<string> DisplayNames { get; init; } = [];

    /// <summary>
    /// File type.
    /// </summary>
    public string? FileType { get; init; }

    /// <summary>
    /// File description.
    /// </summary>
    public string? FileDescription { get; init; }

    /// <summary>
    /// Absolute Archives URL of the matched file.
    /// </summary>
    public string Url { get; init; } = string.Empty;
}
