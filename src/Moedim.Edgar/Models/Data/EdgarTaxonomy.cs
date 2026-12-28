namespace Moedim.Edgar.Models.Data;

/// <summary>
/// XBRL taxonomy names accepted by the SEC EDGAR XBRL APIs.
/// </summary>
public static class EdgarTaxonomy
{
    /// <summary>
    /// US Generally Accepted Accounting Principles taxonomy.
    /// </summary>
    public const string UsGaap = "us-gaap";

    /// <summary>
    /// International Financial Reporting Standards taxonomy.
    /// </summary>
    public const string IfrsFull = "ifrs-full";

    /// <summary>
    /// SEC Document and Entity Information taxonomy.
    /// </summary>
    public const string Dei = "dei";

    /// <summary>
    /// SEC Reporting Taxonomy.
    /// </summary>
    public const string Srt = "srt";
}
