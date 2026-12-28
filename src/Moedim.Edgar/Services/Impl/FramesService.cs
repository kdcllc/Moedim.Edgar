using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moedim.Edgar.Client;
using Moedim.Edgar.Models.Data;
using Moedim.Edgar.Options;

namespace Moedim.Edgar.Services.Impl;

/// <summary>
/// Service for querying the SEC EDGAR XBRL Frames API
/// </summary>
/// <param name="client">The SEC EDGAR client</param>
/// <param name="options">The SEC EDGAR options</param>
/// <param name="logger">Optional logger</param>
public class FramesService(
    ISecEdgarClient client,
    IOptions<SecEdgarOptions> options,
    ILogger<FramesService>? logger = null) : IFramesService
{
    private static readonly Regex UnitPattern = new(@"\A[A-Za-z][A-Za-z0-9-]*\z", RegexOptions.CultureInvariant);

    private readonly ISecEdgarClient _client = client ?? throw new ArgumentNullException(nameof(client));
    private readonly SecEdgarOptions _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
    private readonly ILogger<FramesService>? _logger = logger;

    /// <inheritdoc/>
    public async Task<FrameQuery> GetFrameAsync(string taxonomy, string tag, string unit, FramePeriod period, CancellationToken cancellationToken = default)
    {
        CompanyConceptService.ValidateConcept(taxonomy, tag);
        CompanyConceptService.ValidateSegment(unit, UnitPattern, nameof(unit));

        string code = period.ToString();
        if (code.Length == 0)
            throw new ArgumentException("A period is required.", nameof(period));

        string url = $"{_options.BaseApiUrl}/frames/{taxonomy}/{tag}/{unit}/{code}.json";
        _logger?.LogDebug("Getting SEC frame: {Url}", url);

        string content = await _client.GetAsync(url, cancellationToken).ConfigureAwait(false);
        string message = $"Unable to parse SEC frames JSON for {taxonomy}/{tag}/{unit}/{code}.";

        try
        {
            return JsonSerializer.Deserialize<FrameQuery>(content) ?? throw new SecEdgarException(message);
        }
        catch (JsonException ex)
        {
            throw new SecEdgarException(message, ex);
        }
    }
}
