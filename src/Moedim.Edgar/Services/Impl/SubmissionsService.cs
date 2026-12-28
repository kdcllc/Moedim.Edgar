using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Moedim.Edgar.Client;
using Moedim.Edgar.Models.Submissions;

namespace Moedim.Edgar.Services.Impl;

/// <summary>
/// Reads company submissions from data.sec.gov
/// </summary>
public class SubmissionsService(ISecEdgarClient client, ILogger<SubmissionsService>? logger = null) : ISubmissionsService
{
    private const string BaseUrl = "https://data.sec.gov/submissions/";

    private readonly ISecEdgarClient _client = client ?? throw new ArgumentNullException(nameof(client));
    private readonly ILogger<SubmissionsService>? _logger = logger;

    /// <inheritdoc/>
    public async Task<CompanySubmissions> GetSubmissionsAsync(long cik, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cik);

        return await GetJsonAsync<CompanySubmissions>($"CIK{cik:D10}.json", $"{cik}", cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<SubmissionFilingColumns> GetOverflowFilingsAsync(string fileName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(fileName)
            || fileName.Contains('/')
            || fileName.Contains('\\')
            || fileName.Contains("..", StringComparison.Ordinal))
        {
            throw new ArgumentException("A plain submissions file name is required.", nameof(fileName));
        }

        return await GetJsonAsync<SubmissionFilingColumns>(fileName, $"overflow file {fileName}", cancellationToken);
    }

    /// <inheritdoc/>
    public IAsyncEnumerable<SubmissionFiling> GetAllFilingsAsync(long cik, CancellationToken cancellationToken = default) =>
        EnumerateFilingsAsync(this, cik, cancellationToken);

    /// <summary>
    /// Yields recent filings, then each overflow file in order. A file is requested only when enumeration reaches it.
    /// </summary>
    internal static async IAsyncEnumerable<SubmissionFiling> EnumerateFilingsAsync(
        ISubmissionsService submissions,
        long cik,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var document = await submissions.GetSubmissionsAsync(cik, cancellationToken);

        foreach (var filing in document.Filings.Recent.ToFilings(cik))
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return filing;
        }

        foreach (var file in document.Filings.Files)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var columns = await submissions.GetOverflowFilingsAsync(file.Name, cancellationToken);

            foreach (var filing in columns.ToFilings(cik))
            {
                cancellationToken.ThrowIfCancellationRequested();
                yield return filing;
            }
        }
    }

    private async Task<T> GetJsonAsync<T>(string fileName, string subject, CancellationToken cancellationToken)
        where T : class
    {
        var url = BaseUrl + fileName;
        _logger?.LogDebug("Getting SEC submissions: {Url}", url);

        var json = await _client.GetAsync(url, cancellationToken);
        var message = $"Unable to parse SEC submissions JSON for CIK {subject}";

        try
        {
            return JsonSerializer.Deserialize<T>(json) ?? throw new SecEdgarException(message);
        }
        catch (JsonException ex)
        {
            throw new SecEdgarException(message, ex);
        }
    }
}
