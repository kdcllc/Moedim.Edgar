namespace Moedim.Edgar.Options;

/// <summary>
/// Configuration options for SEC EDGAR client
/// </summary>
public class SecEdgarOptions
{
    /// <summary>
    /// User agent information required by SEC
    /// </summary>
    public string? UserAgent { get; set; }

    /// <summary>
    /// Base URL for SEC EDGAR API (default: https://data.sec.gov/api/xbrl)
    /// </summary>
    public string BaseApiUrl { get; set; } = "https://data.sec.gov/api/xbrl";

    /// <summary>
    /// Obsolete and ignored; request pacing is controlled by <see cref="MaxRequestsPerSecond"/>.
    /// </summary>
    [Obsolete("RequestDelay never paced requests; use MaxRequestsPerSecond. Will be removed in 3.0.")]
    public TimeSpan RequestDelay { get; set; } = TimeSpan.FromMilliseconds(250);

    /// <summary>
    /// Delay after throttling or errors (default: 2 seconds)
    /// </summary>
    public TimeSpan TimeoutDelay { get; set; } = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Maximum number of retry attempts (default: 10)
    /// </summary>
    public int MaxRetryCount { get; set; } = 10;

    /// <summary>
    /// Optional override for HTTP retry attempts. Falls back to <see cref="MaxRetryCount"/> when not set.
    /// </summary>
    public int? RetryCountOverride { get; set; }

    /// <summary>
    /// Optional fixed delay between retries when no Retry-After header exists.
    /// Defaults to <see cref="TimeoutDelay"/>.
    /// </summary>
    public TimeSpan? RetryDelay { get; set; }

    /// <summary>
    /// Whether to use exponential backoff for retries (default: false).
    /// </summary>
    public bool UseExponentialBackoff { get; set; }

    /// <summary>
    /// Multiplier applied to the base retry delay when exponential backoff is enabled (default: 2x).
    /// </summary>
    public double RetryBackoffMultiplier { get; set; } = 2d;

    /// <summary>
    /// Application name for user agent
    /// </summary>
    public string? AppName { get; set; }

    /// <summary>
    /// Application version for user agent
    /// </summary>
    public string? AppVersion { get; set; }

    /// <summary>
    /// Contact email for user agent
    /// </summary>
    public string? Email { get; set; }

    /// <summary>
    /// Maximum number of requests sent per second (default: 8).
    /// SEC fair access rules set a ceiling of 10 req/s.
    /// </summary>
    public int MaxRequestsPerSecond { get; set; } = 8;

    /// <summary>
    /// How long to stop sending requests after SEC denies access (default: 10 minutes).
    /// </summary>
    public TimeSpan AccessDeniedCooldown { get; set; } = TimeSpan.FromMinutes(10);
}
