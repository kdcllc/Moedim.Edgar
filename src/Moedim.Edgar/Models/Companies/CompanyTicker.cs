namespace Moedim.Edgar.Models.Companies;

/// <summary>
/// A company ticker entry from SEC EDGAR.
/// </summary>
/// <param name="Cik">Central Index Key of the company.</param>
/// <param name="Ticker">Trading symbol.</param>
/// <param name="Title">Company name.</param>
public sealed record CompanyTicker(long Cik, string Ticker, string Title)
{
    /// <summary>
    /// The CIK zero-padded to 10 digits.
    /// </summary>
    public string PaddedCik => Cik.ToString("D10");
}
