using Moedim.Edgar.Models.Institutional;

namespace Moedim.Edgar.Services;

/// <summary>
/// Fetches and parses Form 13F-HR institutional holdings reports.
/// </summary>
public interface IThirteenFService
{
    /// <summary>
    /// Fetches the primary document and information table of a 13F filing and parses them.
    /// </summary>
    /// <param name="cik">The filer's Central Index Key</param>
    /// <param name="accessionNumber">The accession number, dashed or 18 digits</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>The parsed report</returns>
    /// <exception cref="ArgumentException">An argument is null, blank or malformed.</exception>
    /// <exception cref="FormatException">The SEC response cannot be parsed.</exception>
    /// <exception cref="InvalidOperationException">The SEC response is missing required data.</exception>
    /// <exception cref="Moedim.Edgar.Client.SecEdgarAccessDeniedException">SEC denied access (fair-access block).</exception>
    /// <exception cref="ArgumentOutOfRangeException">The CIK is out of range.</exception>
    Task<ThirteenFReport> GetReportAsync(long cik, string accessionNumber, CancellationToken cancellationToken = default);

    /// <summary>
    /// Parses 13F XML without any network access.
    /// </summary>
    /// <param name="primaryDocumentXml">The primary document XML</param>
    /// <param name="informationTableXml">The information table XML</param>
    /// <returns>The parsed report</returns>
    /// <exception cref="ArgumentException">Either XML is null or blank.</exception>
    /// <exception cref="FormatException">The XML is malformed.</exception>
    /// <exception cref="InvalidOperationException">Required elements are missing.</exception>
    ThirteenFReport ParseReport(string primaryDocumentXml, string informationTableXml);
}
