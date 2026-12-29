using System.Text.RegularExpressions;

namespace Moedim.Edgar.Services.Impl;

/// <summary>
/// Validates values before they are placed in an SEC request URL path.
/// </summary>
internal static class EdgarPathValidator
{
    private static readonly Regex TaxonomyPattern = new(@"\A[a-z][a-z0-9-]*\z", RegexOptions.CultureInvariant);
    private static readonly Regex TagPattern = new(@"\A[A-Za-z][A-Za-z0-9_]*\z", RegexOptions.CultureInvariant);

    private static readonly Regex DashedAccessionPattern = new(@"\A[0-9]{10}-[0-9]{2}-[0-9]{6}\z", RegexOptions.CultureInvariant);
    private static readonly Regex PlainAccessionPattern = new(@"\A[0-9]{18}\z", RegexOptions.CultureInvariant);

    /// <summary>
    /// Validates the taxonomy and tag before they are placed in a request URL.
    /// </summary>
    internal static void ValidateConcept(string taxonomy, string tag)
    {
        ValidateSegment(taxonomy, TaxonomyPattern, nameof(taxonomy));
        ValidateSegment(tag, TagPattern, nameof(tag));
    }

    /// <summary>
    /// Throws when a CIK is not a positive number of at most ten digits.
    /// </summary>
    internal static void ValidateCik(long cik, string paramName)
    {
        if (cik <= 0 || cik > 9_999_999_999)
            throw new ArgumentOutOfRangeException(paramName, cik, "CIK must be between 1 and 9999999999.");
    }

    /// <summary>
    /// Validates an accession number (dashed or 18 digits) and returns the dashed form.
    /// </summary>
    internal static string NormalizeAccessionNumber(string accessionNumber, string paramName)
    {
        if (string.IsNullOrWhiteSpace(accessionNumber))
            throw new ArgumentException($"{char.ToUpperInvariant(paramName[0])}{paramName[1..]} cannot be empty", paramName);
        var trimmed = accessionNumber.Trim();
        if (DashedAccessionPattern.IsMatch(trimmed))
            return trimmed;
        if (PlainAccessionPattern.IsMatch(trimmed))
            return $"{trimmed[..10]}-{trimmed[10..12]}-{trimmed[12..]}";
        throw new ArgumentException($"Invalid {paramName} value.", paramName);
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
