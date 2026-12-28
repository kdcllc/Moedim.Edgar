using Moedim.Edgar.Models.Submissions;

namespace Moedim.Edgar.Services;

/// <summary>
/// Interface for reading company submissions from SEC EDGAR
/// </summary>
public interface ISubmissionsService
{
    /// <summary>
    /// Gets the submissions document for a company
    /// </summary>
    /// <param name="cik">Central Index Key of the company</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>The company submissions, including recent filings</returns>
    Task<CompanySubmissions> GetSubmissionsAsync(long cik, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets older filings from an overflow file listed in a submissions document
    /// </summary>
    /// <param name="fileName">The overflow file name</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>The filings in the file, stored by column</returns>
    Task<SubmissionFilingColumns> GetOverflowFilingsAsync(string fileName, CancellationToken cancellationToken = default);

    /// <summary>
    /// Enumerates all filings of a company, both recent and older
    /// </summary>
    /// <param name="cik">Central Index Key of the company</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>An asynchronous sequence of filings</returns>
    IAsyncEnumerable<SubmissionFiling> GetAllFilingsAsync(long cik, CancellationToken cancellationToken = default);
}
