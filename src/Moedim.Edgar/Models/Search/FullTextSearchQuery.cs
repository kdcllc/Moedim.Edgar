namespace Moedim.Edgar.Models.Search;

/// <summary>
/// A full-text search request.
/// </summary>
public sealed class FullTextSearchQuery
{
    /// <summary>
    /// Search text.
    /// </summary>
    public required string Query { get; init; }

    /// <summary>
    /// Form types to include; null means all forms.
    /// </summary>
    public IReadOnlyList<string>? Forms { get; init; }

    /// <summary>
    /// Earliest filing date; null means no lower bound.
    /// </summary>
    public DateOnly? StartDate { get; init; }

    /// <summary>
    /// Latest filing date; null means no upper bound.
    /// </summary>
    public DateOnly? EndDate { get; init; }

    /// <summary>
    /// Filer CIKs to include; null means all filers.
    /// </summary>
    public IReadOnlyList<long>? Ciks { get; init; }

    /// <summary>
    /// Zero-based offset of the first hit.
    /// </summary>
    public int From { get; init; }
}
