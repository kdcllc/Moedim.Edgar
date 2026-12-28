using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using Moedim.Edgar.Client;
using Moedim.Edgar.Models.Data;
using Moedim.Edgar.Options;
using Newtonsoft.Json.Linq;

namespace Moedim.Edgar.Services.Impl;

/// <summary>
/// Service for querying specific company concepts from SEC EDGAR
/// </summary>
/// <remarks>
/// Initializes a new instance of the CompanyConceptService class
/// </remarks>
/// <param name="client">The SEC EDGAR client</param>
/// <param name="options">The SEC EDGAR options</param>
public class CompanyConceptService(
    ISecEdgarClient client,
    IOptions<SecEdgarOptions> options) : ICompanyConceptService
{
    private static readonly Regex TaxonomyPattern = new(@"\A[a-z][a-z0-9-]*\z", RegexOptions.CultureInvariant);
    private static readonly Regex TagPattern = new(@"\A[A-Za-z][A-Za-z0-9_]*\z", RegexOptions.CultureInvariant);

    private readonly ISecEdgarClient _client = client ?? throw new ArgumentNullException(nameof(client));
    private readonly SecEdgarOptions _options = options?.Value ?? throw new ArgumentNullException(nameof(options));

    /// <summary>
    /// Queries a specific concept for a company
    /// </summary>
    /// <param name="cik">The Central Index Key of the company</param>
    /// <param name="tag">The XBRL tag to query</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>A CompanyConceptQuery containing the results</returns>
    public Task<CompanyConceptQuery> QueryAsync(int cik, string tag, CancellationToken cancellationToken = default) =>
        QueryAsync(cik, EdgarTaxonomy.UsGaap, tag, cancellationToken);

    /// <inheritdoc/>
    public async Task<CompanyConceptQuery> QueryAsync(int cik, string taxonomy, string tag, CancellationToken cancellationToken = default)
    {
        ValidateConcept(taxonomy, tag);
        if (cik <= 0)
            throw new ArgumentOutOfRangeException(nameof(cik), "CIK must be positive");

        string cikPortion = cik.ToString("0000000000");
        string url = $"{_options.BaseApiUrl}/companyconcept/CIK{cikPortion}/{taxonomy}/{tag}.json";

        string content = await _client.GetAsync(url, cancellationToken).ConfigureAwait(false);

        JObject jo = JObject.Parse(content);
        return CompanyConceptQuery.Parse(jo);
    }

    /// <summary>
    /// Validates the taxonomy and tag before they are placed in a request URL.
    /// </summary>
    internal static void ValidateConcept(string taxonomy, string tag)
    {
        ValidateSegment(taxonomy, TaxonomyPattern, nameof(taxonomy));
        ValidateSegment(tag, TagPattern, nameof(tag));
    }

    /// <summary>
    /// Throws when a URL segment is null, blank or does not match its pattern.
    /// </summary>
    internal static void ValidateSegment(string value, Regex pattern, string paramName)
    {
        ArgumentNullException.ThrowIfNull(value, paramName);
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException($"{char.ToUpperInvariant(paramName[0])}{paramName[1..]} cannot be empty", paramName);
        if (!pattern.IsMatch(value))
            throw new ArgumentException($"Invalid {paramName} value.", paramName);
    }
}
