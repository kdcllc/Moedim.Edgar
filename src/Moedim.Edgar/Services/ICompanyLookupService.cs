using Moedim.Edgar.Models.Companies;

namespace Moedim.Edgar.Services;

/// <summary>
/// Interface for looking up company information in SEC EDGAR
/// </summary>
public interface ICompanyLookupService
{
    /// <summary>
    /// Gets the CIK (Central Index Key) for a company from its trading symbol
    /// </summary>
    /// <param name="symbol">The trading symbol of the company</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>The CIK as a string</returns>
    Task<string> GetCikFromSymbolAsync(string symbol, CancellationToken cancellationToken = default);

    /// <summary>
    /// Finds the ticker entry for a trading symbol
    /// </summary>
    /// <param name="symbol">The trading symbol of the company</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>The ticker entry, or null when the symbol is not found</returns>
    Task<CompanyTicker?> FindTickerAsync(string symbol, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all company ticker entries
    /// </summary>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>The ticker entries</returns>
    Task<IReadOnlyList<CompanyTicker>> GetTickersAsync(CancellationToken cancellationToken = default);
}
