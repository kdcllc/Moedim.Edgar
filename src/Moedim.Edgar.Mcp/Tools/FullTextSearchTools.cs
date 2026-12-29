using System.ComponentModel;
using System.Globalization;
using Microsoft.Extensions.Logging;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Moedim.Edgar.Client;
using Moedim.Edgar.Models.Search;
using Moedim.Edgar.Services;

namespace Moedim.Edgar.Mcp.Tools;

/// <summary>
/// MCP tools for SEC EDGAR full-text search.
/// </summary>
internal class FullTextSearchTools
{
    private readonly IFullTextSearchService _searchService;
    private readonly ILogger<FullTextSearchTools> _logger;

    public FullTextSearchTools(IFullTextSearchService searchService, ILogger<FullTextSearchTools> logger)
    {
        _searchService = searchService;
        _logger = logger;
    }

    [McpServerTool(Name = "search_full_text", Title = "Search Filings Full Text", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = true, UseStructuredContent = true, OutputSchemaType = typeof(FullTextSearchResult))]
    [Description("Searches the text of EDGAR filings (SEC full-text search, 2001 onward). NOTE: this uses an undocumented SEC endpoint that may change or stop working without notice. Returns up to one page of hits; pass NextFrom as 'from' to page.")]
    public async Task<CallToolResult> SearchFullText(
        [Description("The search phrase; use double quotes for exact phrases")] string query,
        [Description("Comma-separated form types to include (e.g., '10-K,8-K'); omit for all forms")] string? forms = null,
        [Description("Earliest filing date, yyyy-MM-dd; omit for no lower bound")] string? startDate = null,
        [Description("Latest filing date, yyyy-MM-dd; omit for no upper bound")] string? endDate = null,
        [Description("Comma-separated CIKs to restrict to (e.g., '320193,789019'); omit for all filers")] string? ciks = null,
        [Description("Zero-based result offset for paging")] int from = 0,
        CancellationToken cancellationToken = default)
    {
        var start = ParseDate(startDate, nameof(startDate));
        var end = ParseDate(endDate, nameof(endDate));
        var cikList = ParseCiks(ciks);
        var formList = string.IsNullOrWhiteSpace(forms)
            ? null
            : forms.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        try
        {
            _logger.LogInformation("Full-text search: {Query}", query);
            var result = await _searchService.SearchAsync(
                new FullTextSearchQuery
                {
                    Query = query,
                    Forms = formList,
                    StartDate = start,
                    EndDate = end,
                    Ciks = cikList,
                    From = from
                },
                cancellationToken);

            return ToolResults.Json(result);
        }
        catch (SecEdgarAccessDeniedException ex)
        {
            _logger.LogWarning("Error in full-text search: {ExceptionType}: {ExceptionMessage}", ex.GetType().Name, ex.Message);
            throw new McpException(AccessDeniedText.For(ex), ex);
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or InvalidOperationException && ex is not SecEdgarException)
        {
            _logger.LogWarning("Invalid argument in full-text search: {ExceptionType}: {ExceptionMessage}", ex.GetType().Name, ex.Message);
            throw new McpException($"Error: {ex.Message}", ex);
        }
        catch (Exception ex) when (ex is not McpException && !(ex is OperationCanceledException && cancellationToken.IsCancellationRequested))
        {
            _logger.LogError(ex, "Error in full-text search");
            throw new McpException($"Error: Failed to run full-text search. {ex.Message}", ex);
        }
    }

    private static DateOnly? ParseDate(string? value, string name)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : throw new McpException($"Error: {name} must be yyyy-MM-dd.");
    }

    private static List<long>? ParseCiks(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var result = new List<long>();
        foreach (var part in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!long.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var cik))
            {
                throw new McpException($"Error: ciks must be comma-separated numbers; '{part}' is not valid.");
            }

            result.Add(cik);
        }

        return result;
    }
}
