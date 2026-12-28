namespace Moedim.Edgar.Client;

/// <summary>
/// Shared cooldown that stops requests from being sent after SEC EDGAR denies access.
/// </summary>
/// <param name="timeProvider">The clock used to measure the cooldown.</param>
public sealed class SecEdgarAccessGate(TimeProvider timeProvider)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    private readonly Lock _lock = new();
    private DateTimeOffset _blockedUntil = DateTimeOffset.MinValue;

    /// <summary>
    /// Throws while the cooldown is active.
    /// </summary>
    /// <param name="url">The URL about to be requested.</param>
    /// <exception cref="SecEdgarAccessDeniedException">Requests are currently blocked.</exception>
    public void ThrowIfBlocked(string url)
    {
        DateTimeOffset blockedUntil;
        lock (_lock)
        {
            blockedUntil = _blockedUntil;
        }

        if (_timeProvider.GetUtcNow() < blockedUntil)
        {
            throw new SecEdgarAccessDeniedException(
                $"SEC EDGAR previously denied access; request for URL '{url}' was not sent. Requests are paused until {blockedUntil:O}.",
                url,
                isUndeclaredAutomatedTool: false,
                blockedUntil);
        }
    }

    /// <summary>
    /// Blocks requests for at least <paramref name="cooldown"/> from now. An active block is never shortened.
    /// </summary>
    /// <param name="cooldown">How long to stop sending requests.</param>
    /// <returns>The instant until which requests are blocked.</returns>
    public DateTimeOffset Block(TimeSpan cooldown)
    {
        var now = _timeProvider.GetUtcNow();
        var until = cooldown < DateTimeOffset.MaxValue - now ? now + cooldown : DateTimeOffset.MaxValue;

        lock (_lock)
        {
            if (until > _blockedUntil)
            {
                _blockedUntil = until;
            }

            return _blockedUntil;
        }
    }
}
