using System.Buffers.Text;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Moedim.Edgar.Models.Fillings;
using Moedim.Edgar.Models.Submissions;

namespace Moedim.Edgar.Services.Impl;

/// <summary>
/// Service implementation for searching SEC Edgar filings using the submissions data
/// </summary>
public class EdgarSearchService(
    ISubmissionsService submissions,
    ICompanyLookupService lookup,
    ILogger<EdgarSearchService>? logger = null) : IEdgarSearchService
{
    private const int CursorVersion = 1;
    private const int MaxPageSize = 1000;

    private static readonly HashSet<string> OwnershipForms =
        new(["3", "4", "5", "3/A", "4/A", "5/A"], StringComparer.OrdinalIgnoreCase);

    private readonly ISubmissionsService _submissions = submissions ?? throw new ArgumentNullException(nameof(submissions));
    private readonly ICompanyLookupService _lookup = lookup ?? throw new ArgumentNullException(nameof(lookup));
    private readonly ILogger<EdgarSearchService>? _logger = logger;

    /// <inheritdoc/>
    public async Task<EdgarSearchResponse> SearchAsync(EdgarSearchQuery query, CancellationToken cancellationToken = default)
    {
        var state = await CreateStateAsync(query, cancellationToken);
        return await GetPageAsync(state, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<EdgarSearchResponse> NextPageAsync(string cursor, CancellationToken cancellationToken = default)
    {
        var state = DecodeCursor(cursor);
        return await GetPageAsync(state, cancellationToken);
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<EdgarSearchResult> SearchAllAsync(
        EdgarSearchQuery query,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var state = await CreateStateAsync(query, cancellationToken);

        await foreach (var filing in FindMatchesAsync(state, cancellationToken))
        {
            yield return ToResult(filing);
        }
    }

    private async Task<SearchState> CreateStateAsync(EdgarSearchQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (string.IsNullOrWhiteSpace(query.Symbol))
            throw new ArgumentException("Symbol is required", nameof(query));
        if (query.PageSize is < 1 or > MaxPageSize)
            throw new ArgumentOutOfRangeException(nameof(query), query.PageSize, "PageSize must be between 1 and 1000.");

        var cik = await _lookup.GetCikFromSymbolAsync(query.Symbol, cancellationToken);

        return new SearchState(
            CursorVersion,
            long.Parse(cik, CultureInfo.InvariantCulture),
            query.FilingType,
            query.PriorTo?.Date,
            query.FiledAfter?.Date,
            query.OwnershipFilter,
            query.PageSize,
            Skip: 0);
    }

    private async Task<EdgarSearchResponse> GetPageAsync(SearchState state, CancellationToken cancellationToken)
    {
        _logger?.LogDebug("Searching filings for CIK {Cik}, skipping {Skip}", state.Cik, state.Skip);

        var results = new List<EdgarSearchResult>();
        var skipped = 0;
        string? nextCursor = null;

        await foreach (var filing in FindMatchesAsync(state, cancellationToken))
        {
            if (skipped < state.Skip)
            {
                skipped++;
                continue;
            }

            // One match beyond the page proves there is a next page
            if (results.Count == state.PageSize)
            {
                nextCursor = EncodeCursor(state with { Skip = state.Skip + state.PageSize });
                break;
            }

            results.Add(ToResult(filing));
        }

        return new EdgarSearchResponse { Results = [.. results], NextCursor = nextCursor };
    }

    private async IAsyncEnumerable<SubmissionFiling> FindMatchesAsync(
        SearchState state,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (var filing in SubmissionsService.EnumerateFilingsAsync(_submissions, state.Cik, cancellationToken))
        {
            if (IsMatch(filing, state))
            {
                yield return filing;
            }
        }
    }

    private static bool IsMatch(SubmissionFiling filing, SearchState state)
    {
        if (!string.IsNullOrWhiteSpace(state.Form)
            && !filing.Form.Equals(state.Form, StringComparison.OrdinalIgnoreCase)
            && !filing.Form.StartsWith(state.Form + "/", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        // DateTime.MinValue means the date is unknown, so it cannot satisfy either bound
        if (filing.FilingDate == DateTime.MinValue && (state.PriorTo.HasValue || state.FiledAfter.HasValue))
        {
            return false;
        }

        if (filing.FilingDate > state.PriorTo || filing.FilingDate < state.FiledAfter)
        {
            return false;
        }

        return state.Ownership switch
        {
            EdgarSearchOwnershipFilter.Exclude => !OwnershipForms.Contains(filing.Form),
            EdgarSearchOwnershipFilter.Only => OwnershipForms.Contains(filing.Form),
            _ => true
        };
    }

    private static EdgarSearchResult ToResult(SubmissionFiling filing)
    {
        var folder = $"https://www.sec.gov/Archives/edgar/data/{filing.Cik}/{filing.AccessionNumber.Replace("-", "")}";

        return new EdgarSearchResult
        {
            Filing = filing.Form,
            Description = filing.PrimaryDocDescription,
            FilingDate = filing.FilingDate,
            AccessionNumber = filing.AccessionNumber,
            ReportDate = filing.ReportDate,
            AcceptanceDateTime = filing.AcceptanceDateTime,
            PrimaryDocument = filing.PrimaryDocument,
            Items = filing.Items,
            IsXbrl = filing.IsXbrl,
            IsInlineXbrl = filing.IsInlineXbrl,
            DocumentsUrl = $"{folder}/{filing.AccessionNumber}-index.htm",
            PrimaryDocumentUrl = string.IsNullOrEmpty(filing.PrimaryDocument) ? null : $"{folder}/{filing.PrimaryDocument}",
            InteractiveDataUrl = filing.IsXbrl
                ? $"https://www.sec.gov/cgi-bin/viewer?action=view&cik={filing.Cik}&accession_number={filing.AccessionNumber}&xbrl_type=v"
                : null
        };
    }

    private static string EncodeCursor(SearchState state) =>
        Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(state));

    private static SearchState DecodeCursor(string cursor)
    {
        const string message = "Invalid search cursor.";

        if (string.IsNullOrWhiteSpace(cursor))
            throw new ArgumentException(message, nameof(cursor));

        SearchState? state;
        try
        {
            state = JsonSerializer.Deserialize<SearchState>(Base64Url.DecodeFromChars(cursor));
        }
        catch (Exception ex) when (ex is FormatException or JsonException)
        {
            throw new ArgumentException(message, nameof(cursor), ex);
        }

        if (state is not { Version: CursorVersion, Cik: > 0, PageSize: >= 1 and <= MaxPageSize, Skip: >= 0 }
            || !Enum.IsDefined(state.Ownership))
        {
            throw new ArgumentException(message, nameof(cursor));
        }

        return state;
    }

    private sealed record SearchState(
        [property: JsonPropertyName("v")] int Version,
        [property: JsonPropertyName("cik")] long Cik,
        [property: JsonPropertyName("form")] string? Form,
        [property: JsonPropertyName("priorTo")] DateTime? PriorTo,
        [property: JsonPropertyName("filedAfter")] DateTime? FiledAfter,
        [property: JsonPropertyName("ownership")] EdgarSearchOwnershipFilter Ownership,
        [property: JsonPropertyName("pageSize")] int PageSize,
        [property: JsonPropertyName("skip")] int Skip);
}
