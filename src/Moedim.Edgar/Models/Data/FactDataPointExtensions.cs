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
    public static IReadOnlyList<FactDataPoint> Deduplicate(this IEnumerable<FactDataPoint> points) => throw new NotImplementedException("Implemented in 2.1 task 02");
}
