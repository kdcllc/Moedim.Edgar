namespace Moedim.Edgar.Models.Ownership;

/// <summary>
/// The issuer named in an ownership document.
/// </summary>
public sealed class OwnershipIssuer
{
    /// <summary>
    /// Issuer Central Index Key.
    /// </summary>
    public long Cik { get; init; }

    /// <summary>
    /// Issuer name.
    /// </summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>
    /// Issuer trading symbol.
    /// </summary>
    public string? TradingSymbol { get; init; }
}
