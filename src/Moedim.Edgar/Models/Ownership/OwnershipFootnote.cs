namespace Moedim.Edgar.Models.Ownership;

/// <summary>
/// A footnote in an ownership document.
/// </summary>
public sealed class OwnershipFootnote
{
    /// <summary>
    /// Footnote identifier, for example F1.
    /// </summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>
    /// Footnote text.
    /// </summary>
    public string Text { get; init; } = string.Empty;
}
