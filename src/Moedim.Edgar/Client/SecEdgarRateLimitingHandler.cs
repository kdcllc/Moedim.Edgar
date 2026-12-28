using System.Threading.RateLimiting;
using Microsoft.Extensions.Options;
using Moedim.Edgar.Options;

namespace Moedim.Edgar.Client;

/// <summary>
/// Token bucket shared by every SEC EDGAR request. A dedicated type, so a host application's own
/// <see cref="RateLimiter"/> registration is never picked up.
/// </summary>
public sealed class SecEdgarRateLimiter : IDisposable, IAsyncDisposable
{
    private readonly RateLimiter _limiter;

    /// <summary>
    /// Creates the shared limiter from the configured request rate.
    /// </summary>
    /// <param name="options">The SEC EDGAR options.</param>
    public SecEdgarRateLimiter(IOptions<SecEdgarOptions> options)
        : this(CreateLimiter((options ?? throw new ArgumentNullException(nameof(options))).Value.MaxRequestsPerSecond))
    {
    }

    /// <summary>
    /// Wraps a limiter this instance owns and disposes. Lets tests drive time deterministically.
    /// </summary>
    internal SecEdgarRateLimiter(RateLimiter limiter)
    {
        _limiter = limiter ?? throw new ArgumentNullException(nameof(limiter));
    }

    /// <summary>
    /// Waits for permission to send one request.
    /// </summary>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>A lease which is not acquired when the queue is full.</returns>
    public ValueTask<RateLimitLease> AcquireAsync(CancellationToken cancellationToken = default)
        => _limiter.AcquireAsync(1, cancellationToken);

    /// <summary>
    /// Gets a snapshot of the limiter counters.
    /// </summary>
    public RateLimiterStatistics? GetStatistics() => _limiter.GetStatistics();

    /// <inheritdoc />
    public void Dispose() => _limiter.Dispose();

    /// <inheritdoc />
    public ValueTask DisposeAsync() => _limiter.DisposeAsync();

    private static TokenBucketRateLimiter CreateLimiter(int requestsPerSecond) => new(new TokenBucketRateLimiterOptions
    {
        TokenLimit = requestsPerSecond,
        TokensPerPeriod = requestsPerSecond,
        ReplenishmentPeriod = TimeSpan.FromSeconds(1),
        AutoReplenishment = true,
        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
        QueueLimit = 1000
    });
}

/// <summary>
/// Applies the access cooldown and the rate limit to every request attempt.
/// </summary>
internal sealed class SecEdgarRateLimitingHandler(
    SecEdgarAccessGate accessGate,
    SecEdgarRateLimiter rateLimiter) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var url = request.RequestUri?.ToString() ?? string.Empty;
        accessGate.ThrowIfBlocked(url);

        using var lease = await rateLimiter.AcquireAsync(cancellationToken).ConfigureAwait(false);
        if (!lease.IsAcquired)
        {
            throw new SecEdgarException("SEC request rate-limit queue is full.", statusCode: null, url);
        }

        // Another request may have been denied while this one waited in the queue
        accessGate.ThrowIfBlocked(url);

        return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }
}
