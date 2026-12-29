namespace Moedim.Edgar.Models.Ownership;

/// <summary>
/// A non-derivative securities transaction (Table I).
/// </summary>
public sealed class NonDerivativeTransaction
{
    /// <summary>
    /// Title of the security.
    /// </summary>
    public string SecurityTitle { get; init; } = string.Empty;

    /// <summary>
    /// Transaction date.
    /// </summary>
    public DateOnly? TransactionDate { get; init; }

    /// <summary>
    /// Form type the transaction is reported on.
    /// </summary>
    public string? FormType { get; init; }

    /// <summary>
    /// Transaction code (for example P, S, A, M).
    /// </summary>
    public string? TransactionCode { get; init; }

    /// <summary>
    /// Whether an equity swap was involved.
    /// </summary>
    public bool? EquitySwapInvolved { get; init; }

    /// <summary>
    /// Number of shares or units transacted.
    /// </summary>
    public decimal? Shares { get; init; }

    /// <summary>
    /// Price per share or unit.
    /// </summary>
    public decimal? PricePerShare { get; init; }

    /// <summary>
    /// A for acquired or D for disposed.
    /// </summary>
    public string? AcquiredDisposedCode { get; init; }

    /// <summary>
    /// Shares owned after the transaction.
    /// </summary>
    public decimal? SharesOwnedFollowingTransaction { get; init; }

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
