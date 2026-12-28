using System.Net;

namespace Moedim.Edgar.Client;

/// <summary>
/// Represents a failed interaction with SEC EDGAR.
/// </summary>
public class SecEdgarException : InvalidOperationException
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SecEdgarException"/> class.
    /// </summary>
    /// <param name="message">The error message.</param>
    public SecEdgarException(string message)
        : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SecEdgarException"/> class.
    /// </summary>
    /// <param name="message">The error message.</param>
    /// <param name="inner">The underlying exception.</param>
    public SecEdgarException(string message, Exception inner)
        : base(message, inner)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SecEdgarException"/> class.
    /// </summary>
    /// <param name="message">The error message.</param>
    /// <param name="statusCode">The HTTP status code returned, if any.</param>
    /// <param name="requestUrl">The requested URL, if any.</param>
    /// <param name="inner">The underlying exception, if any.</param>
    public SecEdgarException(string message, HttpStatusCode? statusCode, string? requestUrl, Exception? inner = null)
        : base(message, inner)
    {
        StatusCode = statusCode;
        RequestUrl = requestUrl;
    }

    /// <summary>
    /// The HTTP status code returned by SEC, if any.
    /// </summary>
    public HttpStatusCode? StatusCode { get; }

    /// <summary>
    /// The requested URL, if any.
    /// </summary>
    public string? RequestUrl { get; }
}
