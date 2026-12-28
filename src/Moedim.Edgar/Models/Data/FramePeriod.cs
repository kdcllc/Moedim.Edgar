using System.Globalization;
using System.Text.RegularExpressions;

namespace Moedim.Edgar.Models.Data;

/// <summary>
/// A calendar period of the SEC Frames API: annual (CY2019), quarterly (CY2019Q1) or instantaneous (CY2019Q1I).
/// </summary>
/// <remarks>
/// Create values with <see cref="Annual"/>, <see cref="Quarter(int, int)"/>, <see cref="Instant"/> or <see cref="TryParse"/>.
/// The <c>default</c> value is not a period and its <see cref="ToString"/> returns an empty string.
/// The year range is a typo guard, not an SEC limit.
/// </remarks>
public readonly record struct FramePeriod
{
    private const int MinYear = 2000;
    private const int MaxYear = 2100;

    private static readonly Regex Pattern = new(@"\ACY(?<year>[0-9]{4})(?:Q(?<quarter>[1-4])(?<instant>I)?)?\z", RegexOptions.CultureInvariant);

    private FramePeriod(int year, int? quarter, bool isInstant)
    {
        Year = year;
        QuarterNumber = quarter;
        IsInstant = isInstant;
    }

    /// <summary>
    /// Calendar year.
    /// </summary>
    public int Year { get; }

    /// <summary>
    /// Calendar quarter (1-4), or null for an annual period.
    /// </summary>
    public int? QuarterNumber { get; }

    /// <summary>
    /// Whether the period is a point in time at the end of a quarter.
    /// </summary>
    public bool IsInstant { get; }

    /// <summary>
    /// Creates an annual period, CY{year}.
    /// </summary>
    /// <param name="year">Calendar year, 2000-2100.</param>
    /// <returns>The period.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when year is out of range.</exception>
    public static FramePeriod Annual(int year) => new(ValidateYear(year), null, false);

    /// <summary>
    /// Creates a quarterly duration period, CY{year}Q{quarter}.
    /// </summary>
    /// <param name="year">Calendar year, 2000-2100.</param>
    /// <param name="quarter">Calendar quarter, 1-4.</param>
    /// <returns>The period.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when year or quarter is out of range.</exception>
    public static FramePeriod Quarter(int year, int quarter) => new(ValidateYear(year), ValidateQuarter(quarter), false);

    /// <summary>
    /// Creates an instantaneous period at the end of a quarter, CY{year}Q{quarter}I.
    /// </summary>
    /// <param name="year">Calendar year, 2000-2100.</param>
    /// <param name="quarter">Calendar quarter, 1-4.</param>
    /// <returns>The period.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when year or quarter is out of range.</exception>
    public static FramePeriod Instant(int year, int quarter) => new(ValidateYear(year), ValidateQuarter(quarter), true);

    /// <summary>
    /// Parses a case-sensitive period code: CY####, CY####Q# or CY####Q#I.
    /// </summary>
    /// <param name="value">The period code.</param>
    /// <param name="period">The parsed period, or the default value on failure.</param>
    /// <returns>True when the value is a valid period code.</returns>
    public static bool TryParse(string? value, out FramePeriod period)
    {
        period = default;
        if (value is null)
            return false;

        Match match = Pattern.Match(value);
        if (!match.Success)
            return false;

        int year = int.Parse(match.Groups["year"].Value, CultureInfo.InvariantCulture);
        if (year is < MinYear or > MaxYear)
            return false;

        int? quarter = match.Groups["quarter"].Success ? int.Parse(match.Groups["quarter"].Value, CultureInfo.InvariantCulture) : null;
        period = new FramePeriod(year, quarter, match.Groups["instant"].Success);
        return true;
    }

    /// <summary>
    /// Returns the period code used in Frames API URLs.
    /// </summary>
    /// <returns>The period code, or an empty string for the default value.</returns>
    public override string ToString()
    {
        if (Year == 0)
            return string.Empty;

        string code = string.Create(CultureInfo.InvariantCulture, $"CY{Year}");
        if (QuarterNumber is null)
            return code;

        return string.Create(CultureInfo.InvariantCulture, $"{code}Q{QuarterNumber}{(IsInstant ? "I" : string.Empty)}");
    }

    private static int ValidateYear(int year)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(year, MinYear);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(year, MaxYear);
        return year;
    }

    private static int ValidateQuarter(int quarter)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(quarter, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(quarter, 4);
        return quarter;
    }
}
