namespace Moedim.Edgar.Models.Fillings;

/// <summary>
/// A directory listing of an EDGAR Archives folder (for example a filing's index).
/// </summary>
public sealed class FilingIndex
{
    /// <summary>
    /// Name of the directory as reported by SEC.
    /// </summary>
    public string DirectoryName { get; init; } = string.Empty;

    /// <summary>
    /// Parent directory path, when reported.
    /// </summary>
    public string? ParentDirectory { get; init; }

    /// <summary>
    /// Files and folders in the directory.
    /// </summary>
    public IReadOnlyList<FilingIndexItem> Items { get; init; } = [];
}
