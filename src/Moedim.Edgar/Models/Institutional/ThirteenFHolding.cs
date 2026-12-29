namespace Moedim.Edgar.Models.Institutional;

/// <summary>
/// One information table row of a Form 13F report.
/// </summary>
public sealed class ThirteenFHolding
{
    /// <summary>
    /// Name of the issuer.
    /// </summary>
    public string NameOfIssuer { get; init; } = string.Empty;

    /// <summary>
    /// Title of the class.
    /// </summary>
    public string TitleOfClass { get; init; } = string.Empty;

    /// <summary>
    /// CUSIP identifier.
    /// </summary>
    public string Cusip { get; init; } = string.Empty;

    /// <summary>
    /// FIGI identifier, when reported.
    /// </summary>
    public string? Figi { get; init; }

    /// <summary>
    /// Market value as reported by SEC. SEC reports it in whole dollars for filings since 2023-01-03 and in thousands before; the parser does not rescale.
    /// </summary>
    public decimal Value { get; init; }

    /// <summary>
    /// Shares or principal amount.
    /// </summary>
    public decimal SharesOrPrincipalAmount { get; init; }

    /// <summary>
    /// SH for shares or PRN for principal.
    /// </summary>
    public string SharesOrPrincipalType { get; init; } = string.Empty;

    /// <summary>
    /// Put or Call, when applicable.
    /// </summary>
    public string? PutCall { get; init; }

    /// <summary>
    /// Investment discretion (SOLE, DFND, OTR).
    /// </summary>
    public string? InvestmentDiscretion { get; init; }

    /// <summary>
    /// Other manager reference.
    /// </summary>
    public string? OtherManager { get; init; }

    /// <summary>
    /// Sole voting authority.
    /// </summary>
    public long VotingSole { get; init; }

    /// <summary>
    /// Shared voting authority.
    /// </summary>
    public long VotingShared { get; init; }

    /// <summary>
    /// No voting authority.
    /// </summary>
    public long VotingNone { get; init; }
}
