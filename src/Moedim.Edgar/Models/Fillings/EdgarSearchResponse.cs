namespace Moedim.Edgar.Models.Fillings;

/// <summary>
/// Response from an SEC Edgar search
/// </summary>
public class EdgarSearchResponse
{
    /// <summary>
    /// Search results
    /// </summary>
    public EdgarSearchResult[] Results { get; set; } = Array.Empty<EdgarSearchResult>();

    /// <summary>
    /// Opaque token for the next page of results (if available)
    /// </summary>
    public string? NextCursor { get; set; }

    /// <summary>
    /// Whether there is a next page available
    /// </summary>
    public bool HasNextPage => !string.IsNullOrEmpty(NextCursor);
}
