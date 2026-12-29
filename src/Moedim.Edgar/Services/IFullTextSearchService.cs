using Moedim.Edgar.Models.Search;

namespace Moedim.Edgar.Services;

/// <summary>
/// Searches the text of EDGAR filings.
/// </summary>
/// <remarks>
/// This uses the undocumented JSON API behind SEC full-text search (<c>efts.sec.gov</c>) and may change without notice.
/// Requests share the SEC client pipeline, so an <c>efts.sec.gov</c> 403 opens the shared fair-access cooldown for all services.
/// </remarks>
public interface IFullTextSearchService
{
    /// <summary>
    /// Runs a full-text search.
    /// </summary>
    /// <param name="query">The search request</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>One page of results</returns>
    /// <exception cref="ArgumentException">An argument is null, blank or malformed.</exception>
    /// <exception cref="FormatException">The SEC response cannot be parsed.</exception>
    /// <exception cref="InvalidOperationException">The SEC response is missing required data.</exception>
    /// <exception cref="Moedim.Edgar.Client.SecEdgarAccessDeniedException">SEC denied access (fair-access block).</exception>
    Task<FullTextSearchResult> SearchAsync(FullTextSearchQuery query, CancellationToken cancellationToken = default);
}
