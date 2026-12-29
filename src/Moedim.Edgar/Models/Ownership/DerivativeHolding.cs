namespace Moedim.Edgar.Models.Ownership;

/// <summary>
/// A derivative securities holding (Table II).
/// </summary>
public sealed class DerivativeHolding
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

    /// <summary>
    /// Conversion or exercise price.
    /// </summary>
    public decimal? ConversionOrExercisePrice { get; init; }

    /// <summary>
    /// Date exercisable.
    /// </summary>
    public DateOnly? ExerciseDate { get; init; }

    /// <summary>
    /// Expiration date.
    /// </summary>
    public DateOnly? ExpirationDate { get; init; }

    /// <summary>
    /// Title of the underlying security.
    /// </summary>
    public string? UnderlyingSecurityTitle { get; init; }

    /// <summary>
    /// Shares or amount of the underlying security.
    /// </summary>
    public decimal? UnderlyingSecurityShares { get; init; }
}
