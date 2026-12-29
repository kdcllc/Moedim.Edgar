namespace Moedim.Edgar.Models.Fillings;

/// <summary>
/// One file or folder inside a filing directory listing.
/// </summary>
public sealed class FilingIndexItem
{
    /// <summary>
    /// File or folder name.
    /// </summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>
    /// Entry type as reported by SEC (for example file type or folder icon).
    /// </summary>
    public string Type { get; init; } = string.Empty;

    /// <summary>
    /// Size in bytes, when reported.
    /// </summary>
    public long? Size { get; init; }

    /// <summary>
    /// Last modification time, when reported.
    /// </summary>
    public DateTime? LastModified { get; init; }

    /// <summary>
    /// Absolute https URL of the entry.
    /// </summary>
    public string Url { get; init; } = string.Empty;
}
