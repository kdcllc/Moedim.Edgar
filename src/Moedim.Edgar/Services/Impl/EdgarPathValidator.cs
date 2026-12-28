using System.Text.RegularExpressions;

namespace Moedim.Edgar.Services.Impl;

/// <summary>
/// Validates values before they are placed in an SEC request URL path.
/// </summary>
internal static class EdgarPathValidator
{
    private static readonly Regex TaxonomyPattern = new(@"\A[a-z][a-z0-9-]*\z", RegexOptions.CultureInvariant);
    private static readonly Regex TagPattern = new(@"\A[A-Za-z][A-Za-z0-9_]*\z", RegexOptions.CultureInvariant);

    /// <summary>
    /// Validates the taxonomy and tag before they are placed in a request URL.
    /// </summary>
    internal static void ValidateConcept(string taxonomy, string tag)
    {
        ValidateSegment(taxonomy, TaxonomyPattern, nameof(taxonomy));
        ValidateSegment(tag, TagPattern, nameof(tag));
    }

    /// <summary>
    /// Throws when a URL segment is null, blank or does not match its pattern.
    /// </summary>
    internal static void ValidateSegment(string value, Regex pattern, string paramName)
    {
        ArgumentNullException.ThrowIfNull(value, paramName);
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException($"{char.ToUpperInvariant(paramName[0])}{paramName[1..]} cannot be empty", paramName);
        if (!pattern.IsMatch(value))
            throw new ArgumentException($"Invalid {paramName} value.", paramName);
    }
}
