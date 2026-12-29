using System.Net;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moedim.Edgar.Options;

namespace Moedim.Edgar.Client.Impl;

/// <summary>
/// SEC EDGAR API client implementation using HttpClient
/// </summary>
/// <remarks>
/// Initializes a new instance of the SecEdgarClient class
/// </remarks>
/// <param name="httpClient">The HTTP client</param>
/// <param name="options">The SEC EDGAR options</param>
/// <param name="logger">The logger</param>
/// <param name="accessGate">The shared cooldown gate, blocked when SEC denies access</param>
public class SecEdgarClient(
    HttpClient httpClient,
    IOptions<SecEdgarOptions> options,
    ILogger<SecEdgarClient> logger,
    SecEdgarAccessGate accessGate) : ISecEdgarClient
{
    private const string UndeclaredToolMarker = "Undeclared Automated Tool";
    private readonly HttpClient _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
    private readonly ILogger<SecEdgarClient> _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    private readonly SecEdgarOptions _options = (options ?? throw new ArgumentNullException(nameof(options))).Value
        ?? throw new ArgumentNullException(nameof(options), "Options value cannot be null");
    private readonly SecEdgarAccessGate _accessGate = accessGate ?? throw new ArgumentNullException(nameof(accessGate));

    /// <inheritdoc />
    public async Task<string> GetAsync(string url, CancellationToken cancellationToken = default)
    {
        using var response = await ExecuteRequestAsync(url, cancellationToken).ConfigureAwait(false);
        return await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<Stream> GetStreamAsync(string url, CancellationToken cancellationToken = default)
    {
        var response = await ExecuteRequestAsync(url, cancellationToken).ConfigureAwait(false);
        return await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<HttpResponseMessage> ExecuteRequestAsync(string url, CancellationToken cancellationToken)
    {
        _logger.LogDebug("Preparing SEC request for URL: {Url}", url);

        using var request = new HttpRequestMessage(HttpMethod.Get, url);

        HttpResponseMessage response;
        try
        {
            response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error executing SEC request for URL: {Url}", url);
            throw;
        }

        if (response.StatusCode != HttpStatusCode.OK)
        {
            using (response)
            {
                throw await CreateFailureAsync(response, url, cancellationToken).ConfigureAwait(false);
            }
        }

        _logger.LogDebug("SEC request for URL: {Url} succeeded", url);
        return response;
    }

    private async Task<SecEdgarException> CreateFailureAsync(
        HttpResponseMessage response,
        string url,
        CancellationToken cancellationToken)
    {
        _logger.LogError(
            "SEC request for URL {Url} failed with status code {StatusCode}.",
            url,
            response.StatusCode);

        if (response.StatusCode != HttpStatusCode.Forbidden)
        {
            return new SecEdgarException(
                $"Unable to get data for URL '{url}'. SEC returned status code {(int)response.StatusCode} ({response.StatusCode}).",
                response.StatusCode,
                url);
        }

        // Read the body before deciding whether to block. A cancelled read blocks first (conservative),
        // then propagates; any other read failure is treated as an empty body and blocks.
        var body = string.Empty;
        try
        {
            body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            _accessGate.Block(_options.AccessDeniedCooldown);
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Unable to read the 403 response body for URL: {Url}", url);
        }

        // SEC Archives is backed by an S3 store that answers a request for a missing key with 403 and an
        // S3 AccessDenied XML body, not 404. Real rate blocks are HTML pages, so only that exact shape on an
        // Archives URL is treated as not found and must not open the fair-access cooldown.
        if (IsArchivesMissingObject(url, body))
        {
            _logger.LogWarning(
                "SEC Archives returned 403 AccessDenied for a missing object at {Url}; treated as not found",
                url);
            return new SecEdgarException(
                $"SEC Archives object not found at '{url}' (SEC returned 403 AccessDenied for a missing object).",
                HttpStatusCode.NotFound,
                url);
        }

        var blockedUntil = _accessGate.Block(_options.AccessDeniedCooldown);

        var isUndeclared = body.Contains(UndeclaredToolMarker, StringComparison.OrdinalIgnoreCase);
        var message = $"SEC EDGAR denied access (403) for URL '{url}'. Requests are paused until {blockedUntil:O}.";
        if (isUndeclared)
        {
            message += " SEC classified this client as an undeclared automated tool: check that AppName/Email produce"
                + " a declared User-Agent per SEC fair-access policy and that requests stay under 10/s.";
        }

        return new SecEdgarAccessDeniedException(message, url, isUndeclared, blockedUntil);
    }

    private static bool IsArchivesMissingObject(string url, string body)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || !string.Equals(uri.Host, "www.sec.gov", StringComparison.OrdinalIgnoreCase)
            || !uri.AbsolutePath.StartsWith("/Archives/", StringComparison.Ordinal))
        {
            return false;
        }

        var trimmed = body.Trim();
        return (trimmed.StartsWith("<?xml", StringComparison.Ordinal) || trimmed.StartsWith("<Error>", StringComparison.Ordinal))
            && trimmed.Contains("<Code>AccessDenied</Code>", StringComparison.Ordinal)
            && trimmed.Contains("<RequestId>", StringComparison.Ordinal)
            && !trimmed.Contains(UndeclaredToolMarker, StringComparison.OrdinalIgnoreCase);
    }
}
