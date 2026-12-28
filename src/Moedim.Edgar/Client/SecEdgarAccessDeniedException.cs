using System.Net;

namespace Moedim.Edgar.Client;

/// <summary>
/// Thrown when SEC EDGAR denies access (HTTP 403).
/// </summary>
public class SecEdgarAccessDeniedException : SecEdgarException
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SecEdgarAccessDeniedException"/> class.
    /// </summary>
    /// <param name="message">The error message.</param>
    /// <param name="requestUrl">The requested URL, if any.</param>
    /// <param name="isUndeclaredAutomatedTool">Whether SEC classified the caller as an undeclared automated tool.</param>
    /// <param name="blockedUntil">When requests may be attempted again, if known.</param>
    public SecEdgarAccessDeniedException(
        string message,
        string? requestUrl,
        bool isUndeclaredAutomatedTool,
        DateTimeOffset? blockedUntil)
        : base(message, HttpStatusCode.Forbidden, requestUrl)
    {
        IsUndeclaredAutomatedTool = isUndeclaredAutomatedTool;
        BlockedUntil = blockedUntil;
    }

    /// <summary>
    /// Whether SEC classified the caller as an undeclared automated tool.
    /// </summary>
    public bool IsUndeclaredAutomatedTool { get; }

    /// <summary>
    /// When requests may be attempted again, if known.
    /// </summary>
    public DateTimeOffset? BlockedUntil { get; }
}
