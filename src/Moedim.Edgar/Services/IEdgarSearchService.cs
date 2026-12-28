using Moedim.Edgar.Models.Fillings;

namespace Moedim.Edgar.Services;

/// <summary>
/// Interface for searching SEC EDGAR filings by company
/// </summary>
public interface IEdgarSearchService
{
    /// <summary>
    /// Searches for filings by company symbol or CIK
    /// </summary>
    /// <param name="query">The search query parameters</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>A search response containing filing results and pagination information</returns>
    Task<EdgarSearchResponse> SearchAsync(EdgarSearchQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the next page of search results
    /// </summary>
    /// <param name="cursor">Opaque token taken from <see cref="EdgarSearchResponse.NextCursor"/></param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>A search response containing the next page of filing results</returns>
    Task<EdgarSearchResponse> NextPageAsync(string cursor, CancellationToken cancellationToken = default);

    /// <summary>
    /// Enumerates every result matching the query, across all pages
    /// </summary>
    /// <param name="query">The search query parameters</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>An asynchronous sequence of filing results</returns>
    IAsyncEnumerable<EdgarSearchResult> SearchAllAsync(EdgarSearchQuery query, CancellationToken cancellationToken = default);
}
