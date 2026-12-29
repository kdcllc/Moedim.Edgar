namespace Moedim.Edgar.Models.Ownership;

/// <summary>
/// A non-derivative securities holding (Table I).
/// </summary>
public sealed class NonDerivativeHolding
{
    /// <summary>
    /// Title of the security.
    /// </summary>
    public string SecurityTitle { get; init; } = string.Empty;

    /// <summary>
    /// Shares owned.
    /// </summary>
    public decimal? SharesOwned { get; init; }

    /// <summary>
    /// D for direct or I for indirect ownership.
    /// </summary>
    public string? DirectOrIndirectOwnership { get; init; }

    /// <summary>
    /// Nature of indirect ownership.
    /// </summary>
    public string? NatureOfOwnership { get; init; }

    /// <summary>
    /// Identifiers of referenced footnotes.
    /// </summary>
    public IReadOnlyList<string> FootnoteIds { get; init; } = [];
}
