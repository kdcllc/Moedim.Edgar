using Moedim.Edgar.Models.Data;

namespace Moedim.Edgar.Services;

/// <summary>
/// Interface for querying the SEC EDGAR XBRL Frames API
/// </summary>
public interface IFramesService
{
    /// <summary>
    /// Gets one fact per filer for a calendar period, from
    /// <c>https://data.sec.gov/api/xbrl/frames/{taxonomy}/{tag}/{unit}/{period}.json</c>
    /// </summary>
    /// <param name="taxonomy">The XBRL taxonomy, see <see cref="EdgarTaxonomy"/></param>
    /// <param name="tag">The XBRL tag</param>
    /// <param name="unit">The unit of measure (e.g., USD, USD-per-shares)</param>
    /// <param name="period">The calendar period</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>The frame data</returns>
    Task<FrameQuery> GetFrameAsync(string taxonomy, string tag, string unit, FramePeriod period, CancellationToken cancellationToken = default);
}
