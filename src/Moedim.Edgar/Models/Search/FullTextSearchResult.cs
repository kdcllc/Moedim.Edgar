namespace Moedim.Edgar.Models.Search;

/// <summary>
/// A page of full-text search results.
/// </summary>
public sealed class FullTextSearchResult
{
    /// <summary>
    /// Total number of matching documents.
    /// </summary>
    public long TotalHits { get; init; }

    /// <summary>
    /// eq when TotalHits is exact, gte when it is a lower bound.
    /// </summary>
    public string TotalRelation { get; init; } = string.Empty;

    /// <summary>
    /// Offset of the first hit on this page.
    /// </summary>
    public int From { get; init; }

    /// <summary>
    /// Offset of the next page; null when there is no further page.
    /// </summary>
    public int? NextFrom { get; init; }

    /// <summary>
    /// Hits on this page.
    /// </summary>
    public IReadOnlyList<FullTextSearchHit> Hits { get; init; } = [];
}
