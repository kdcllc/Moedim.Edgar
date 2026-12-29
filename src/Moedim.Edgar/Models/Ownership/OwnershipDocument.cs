namespace Moedim.Edgar.Models.Ownership;

/// <summary>
/// A parsed Section 16 ownership document (Form 3, 4, 5 and their amendments).
/// </summary>
public sealed class OwnershipDocument
{
    /// <summary>
    /// Schema version of the XML document.
    /// </summary>
    public string SchemaVersion { get; init; } = string.Empty;

    /// <summary>
    /// Document type, for example 4 or 4/A.
    /// </summary>
    public string DocumentType { get; init; } = string.Empty;

    /// <summary>
    /// Period of report, when present.
    /// </summary>
    public DateOnly? PeriodOfReport { get; init; }

    /// <summary>
    /// Whether the reporting owner is no longer subject to Section 16.
    /// </summary>
    public bool? NotSubjectToSection16 { get; init; }

    /// <summary>
    /// The issuer of the securities.
    /// </summary>
    public OwnershipIssuer Issuer { get; init; } = new();

    /// <summary>
    /// Reporting owners.
    /// </summary>
    public IReadOnlyList<ReportingOwner> ReportingOwners { get; init; } = [];

    /// <summary>
    /// Non-derivative transactions (Table I).
    /// </summary>
    public IReadOnlyList<NonDerivativeTransaction> NonDerivativeTransactions { get; init; } = [];

    /// <summary>
    /// Non-derivative holdings (Table I).
    /// </summary>
    public IReadOnlyList<NonDerivativeHolding> NonDerivativeHoldings { get; init; } = [];

    /// <summary>
    /// Derivative transactions (Table II).
    /// </summary>
    public IReadOnlyList<DerivativeTransaction> DerivativeTransactions { get; init; } = [];

    /// <summary>
    /// Derivative holdings (Table II).
    /// </summary>
    public IReadOnlyList<DerivativeHolding> DerivativeHoldings { get; init; } = [];

    /// <summary>
    /// Footnotes referenced by the tables.
    /// </summary>
    public IReadOnlyList<OwnershipFootnote> Footnotes { get; init; } = [];

    /// <summary>
    /// Free-text remarks.
    /// </summary>
    public string? Remarks { get; init; }

    /// <summary>
    /// Dashed accession number of the filing, when known.
    /// </summary>
    public string? AccessionNumber { get; init; }

    /// <summary>
    /// URL the XML was read from, when known.
    /// </summary>
    public string? SourceUrl { get; init; }
}
