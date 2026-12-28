using Moedim.Edgar.Models.Companies;

namespace Moedim.Edgar.Services.Impl;

/// <summary>
/// Keeps the parsed ticker list together with the raw payload it was built from, so a cached
/// payload is parsed once until it changes.
/// </summary>
internal sealed class CompanyTickerIndex
{
    private sealed record Snapshot(string Payload, IReadOnlyList<CompanyTicker> Tickers);

    private volatile Snapshot? _snapshot;

    /// <summary>
    /// Returns the parsed tickers when <paramref name="payload"/> equals the one the index was built from.
    /// </summary>
    internal bool TryGet(string payload, out IReadOnlyList<CompanyTicker> tickers)
    {
        var snapshot = _snapshot;
        if (snapshot is not null && string.Equals(snapshot.Payload, payload, StringComparison.Ordinal))
        {
            tickers = snapshot.Tickers;
            return true;
        }

        tickers = [];
        return false;
    }

    /// <summary>
    /// Replaces the index with the tickers parsed from <paramref name="payload"/>.
    /// </summary>
    internal void Set(string payload, IReadOnlyList<CompanyTicker> tickers) => _snapshot = new Snapshot(payload, tickers);

    /// <summary>
    /// Drops the index.
    /// </summary>
    internal void Clear() => _snapshot = null;
}
