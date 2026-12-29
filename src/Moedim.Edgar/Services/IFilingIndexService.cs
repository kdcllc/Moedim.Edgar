using Moedim.Edgar.Models.Fillings;

namespace Moedim.Edgar.Services;

/// <summary>
/// Reads EDGAR Archives directory listings and daily index files.
/// </summary>
public interface IFilingIndexService
{
    /// <summary>
    /// Gets the directory listing of a filing from <c>https://www.sec.gov/Archives/edgar/data/{cik}/{accession}/index.json</c>.
    /// </summary>
    /// <param name="cik">The filer's Central Index Key</param>
    /// <param name="accessionNumber">The accession number, dashed or 18 digits</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>The directory listing</returns>
    /// <exception cref="ArgumentException">An argument is null, blank or malformed.</exception>
    /// <exception cref="FormatException">The SEC response cannot be parsed.</exception>
    /// <exception cref="InvalidOperationException">The SEC response is missing required data.</exception>
    /// <exception cref="Moedim.Edgar.Client.SecEdgarAccessDeniedException">SEC denied access (fair-access block).</exception>
    /// <exception cref="ArgumentOutOfRangeException">The CIK is out of range.</exception>
    Task<FilingIndex> GetFilingIndexAsync(long cik, string accessionNumber, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the filings listed in the EDGAR daily index for a date.
    /// </summary>
    /// <param name="date">The filing date</param>
    /// <param name="formType">Form type to keep; null returns all forms</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>The matching index entries</returns>
    /// <exception cref="ArgumentException">An argument is null, blank or malformed.</exception>
    /// <exception cref="FormatException">The SEC response cannot be parsed.</exception>
    /// <exception cref="InvalidOperationException">The SEC response is missing required data.</exception>
    /// <exception cref="Moedim.Edgar.Client.SecEdgarAccessDeniedException">SEC denied access (fair-access block).</exception>
    Task<IReadOnlyList<DailyIndexEntry>> GetDailyIndexAsync(DateOnly date, string? formType = null, CancellationToken cancellationToken = default);
}
