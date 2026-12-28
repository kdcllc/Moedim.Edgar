namespace Moedim.Edgar.Models.Data;

/// <summary>
/// Extensions over <see cref="FactDataPoint"/> sequences.
/// </summary>
public static class FactDataPointExtensions
{
    /// <summary>
    /// Removes repeats of the same fact across filings.
    /// </summary>
    /// <remarks>
    /// Data points are grouped by (Unit, Start, End). Within a group the data point with a non-null Frame is preferred,
    /// otherwise the one with the latest Filed date is taken. Results are ordered by Unit, then End, then Start.
    /// </remarks>
    /// <param name="points">The data points</param>
    /// <returns>One data point per group</returns>
    /// <exception cref="ArgumentNullException">Thrown when points is null</exception>
    public static IReadOnlyList<FactDataPoint> Deduplicate(this IEnumerable<FactDataPoint> points)
    {
        ArgumentNullException.ThrowIfNull(points);

        // OrderBy is stable, so a tie keeps the first encountered data point
        return points
            .GroupBy(p => (p.Unit, p.Start, p.End))
            .Select(group => group
                .OrderByDescending(p => p.Frame is not null)
                .ThenByDescending(p => p.Filed)
                .First())
            .OrderBy(p => p.Unit, StringComparer.Ordinal)
            .ThenBy(p => p.End)
            .ThenBy(p => p.Start)
            .ToList();
    }
}
