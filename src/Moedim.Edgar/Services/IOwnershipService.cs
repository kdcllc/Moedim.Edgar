using Moedim.Edgar.Models.Ownership;

namespace Moedim.Edgar.Services;

/// <summary>
/// Fetches and parses Section 16 ownership documents (Forms 3, 4, 5).
/// </summary>
public interface IOwnershipService
{
    /// <summary>
    /// Fetches the ownership XML of a filing and parses it.
    /// </summary>
    /// <param name="cik">The filer's Central Index Key</param>
    /// <param name="accessionNumber">The accession number, dashed or 18 digits</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>The parsed document</returns>
    /// <exception cref="ArgumentException">An argument is null, blank or malformed.</exception>
    /// <exception cref="FormatException">The SEC response cannot be parsed.</exception>
    /// <exception cref="InvalidOperationException">The SEC response is missing required data.</exception>
    /// <exception cref="Moedim.Edgar.Client.SecEdgarAccessDeniedException">SEC denied access (fair-access block).</exception>
    /// <exception cref="ArgumentOutOfRangeException">The CIK is out of range.</exception>
    Task<OwnershipDocument> GetOwnershipDocumentAsync(long cik, string accessionNumber, CancellationToken cancellationToken = default);

    /// <summary>
    /// Parses ownership XML without any network access.
    /// </summary>
    /// <param name="xml">The ownership document XML</param>
    /// <returns>The parsed document</returns>
    /// <exception cref="ArgumentException">The XML is null or blank.</exception>
    /// <exception cref="FormatException">The XML is malformed or not an ownership document.</exception>
    /// <exception cref="InvalidOperationException">Required elements are missing.</exception>
    OwnershipDocument ParseOwnershipDocument(string xml);
}
