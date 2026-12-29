namespace Moedim.Edgar.Models.Ownership;

/// <summary>
/// A reporting owner named in an ownership document.
/// </summary>
public sealed class ReportingOwner
{
    /// <summary>
    /// Owner Central Index Key.
    /// </summary>
    public long Cik { get; init; }

    /// <summary>
    /// Owner name.
    /// </summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>
    /// Address line 1.
    /// </summary>
    public string? Street1 { get; init; }

    /// <summary>
    /// Address line 2.
    /// </summary>
    public string? Street2 { get; init; }

    /// <summary>
    /// City.
    /// </summary>
    public string? City { get; init; }

    /// <summary>
    /// State or province.
    /// </summary>
    public string? State { get; init; }

    /// <summary>
    /// Postal code.
    /// </summary>
    public string? ZipCode { get; init; }

    /// <summary>
    /// Owner is a director.
    /// </summary>
    public bool IsDirector { get; init; }

    /// <summary>
    /// Owner is an officer.
    /// </summary>
    public bool IsOfficer { get; init; }

    /// <summary>
    /// Owner holds ten percent or more.
    /// </summary>
    public bool IsTenPercentOwner { get; init; }

    /// <summary>
    /// Owner has another relationship.
    /// </summary>
    public bool IsOther { get; init; }

    /// <summary>
    /// Officer title, when an officer.
    /// </summary>
    public string? OfficerTitle { get; init; }

    /// <summary>
    /// Description of another relationship.
    /// </summary>
    public string? OtherText { get; init; }
}
