using System.ComponentModel;
using System.Globalization;
using Microsoft.Extensions.Logging;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Moedim.Edgar.Mcp.Tools.Results;
using Moedim.Edgar.Client;
using Moedim.Edgar.Models.Fillings;
using Moedim.Edgar.Services;

namespace Moedim.Edgar.Mcp.Tools;

/// <summary>
/// MCP tools for searching SEC EDGAR filings.
/// Provides access to latest filings and company-specific filing searches.
/// </summary>
internal class FilingSearchTools
{
    private readonly IEdgarSearchService _searchService;
    private readonly IEdgarLatestFilingsService _latestFilingsService;
    private readonly ILogger<FilingSearchTools> _logger;

    public FilingSearchTools(
        IEdgarSearchService searchService,
        IEdgarLatestFilingsService latestFilingsService,
        ILogger<FilingSearchTools> logger)
    {
        _searchService = searchService;
        _latestFilingsService = latestFilingsService;
        _logger = logger;
    }

    [McpServerTool(Title = "Search Company Filings", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = true, UseStructuredContent = true, OutputSchemaType = typeof(SearchFilingsResult))]
    [Description("Searches for SEC filings by company symbol or CIK. Returns paginated results with filing metadata including dates, forms, and document URLs.")]
    public async Task<CallToolResult> SearchCompanyFilings(
        [Description("Company stock symbol (e.g., 'AAPL') or CIK number")] string symbol,
        [Description("Optional: Filter by form type (e.g., '10-K', '10-Q', '8-K', '13F')")] string? formType = null,
        [Description("Optional: Page size, 1-100 (default: 10)")] int maxResults = 10,
        [Description("Optional: Only filings filed after this date (yyyy-MM-dd)")] string? filedAfter = null,
        [Description("Optional: Only filings filed prior to this date (yyyy-MM-dd)")] string? priorTo = null,
        [Description("Optional: Ownership filings (forms 3/4/5): 'include', 'exclude' (default) or 'only'")] string? ownership = "exclude",
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Searching filings for: {Symbol}, Form: {Form}", symbol, formType);

            if (!TryParseDate(filedAfter, out var filedAfterDate))
            {
                throw new McpException($"Error: Invalid filedAfter '{filedAfter}'. Use the yyyy-MM-dd format.");
            }

            if (!TryParseDate(priorTo, out var priorToDate))
            {
                throw new McpException($"Error: Invalid priorTo '{priorTo}'. Use the yyyy-MM-dd format.");
            }

            EdgarSearchOwnershipFilter? ownershipFilter = ownership?.ToLowerInvariant() switch
            {
                null or "" or "exclude" => EdgarSearchOwnershipFilter.Exclude,
                "include" => EdgarSearchOwnershipFilter.Include,
                "only" => EdgarSearchOwnershipFilter.Only,
                _ => null
            };

            if (ownershipFilter is null)
            {
                throw new McpException($"Error: Invalid ownership '{ownership}'. Use 'include', 'exclude' or 'only'.");
            }

            var query = new EdgarSearchQuery
            {
                Symbol = symbol,
                FilingType = formType,
                FiledAfter = filedAfterDate,
                PriorTo = priorToDate,
                OwnershipFilter = ownershipFilter.Value,
                PageSize = Math.Clamp(maxResults, 1, 100)
            };

            var response = await _searchService.SearchAsync(query, cancellationToken);

            return SerializeSearchResponse(response);
        }
        catch (SecEdgarAccessDeniedException ex)
        {
            _logger.LogWarning("Error searching filings for: {Symbol}: {ExceptionType}: {ExceptionMessage}", symbol, ex.GetType().Name, ex.Message);
            throw new McpException(AccessDeniedText.For(ex), ex);
        }
        catch (Exception ex) when (ex is not McpException && !(ex is OperationCanceledException && cancellationToken.IsCancellationRequested))
        {
            _logger.LogError(ex, "Error searching filings for: {Symbol}", symbol);
            throw new McpException($"Error: Failed to search filings for {symbol}. {ex.Message}", ex);
        }
    }

    [McpServerTool(Title = "Get Latest Filings", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = true, UseStructuredContent = true, OutputSchemaType = typeof(LatestFilingsResult))]
    [Description("Retrieves the latest SEC filings across all companies. Useful for monitoring recent regulatory activity.")]
    public async Task<CallToolResult> GetLatestFilings(
        [Description("Optional: Filter by form type (e.g., '10-K', '10-Q', '8-K')")] string? formType = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Fetching latest filings, Form: {Form}", formType);

            var query = new EdgarLatestFilingsQuery
            {
                FormType = formType
            };

            var results = await _latestFilingsService.SearchAsync(query, cancellationToken);

            var summary = new LatestFilingsResult(
                results?.Length ?? 0,
                results?.Select(r => new LatestFilingItem(
                    r.EntityTitle,
                    r.EntityCik,
                    r.Filing,
                    r.FilingDate,
                    r.Description,
                    r.DocumentsUrl)).ToList());

            return ToolResults.Json(summary);
        }
        catch (SecEdgarAccessDeniedException ex)
        {
            _logger.LogWarning("Error fetching latest filings: {ExceptionType}: {ExceptionMessage}", ex.GetType().Name, ex.Message);
            throw new McpException(AccessDeniedText.For(ex), ex);
        }
        catch (Exception ex) when (ex is not McpException && !(ex is OperationCanceledException && cancellationToken.IsCancellationRequested))
        {
            _logger.LogError(ex, "Error fetching latest filings");
            throw new McpException($"Error: Failed to retrieve latest filings. {ex.Message}", ex);
        }
    }

    [McpServerTool(Title = "Get Next Filings Page", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = true, UseStructuredContent = true, OutputSchemaType = typeof(SearchFilingsResult))]
    [Description("Gets the next page of filing search results using the cursor from a previous search.")]
    public async Task<CallToolResult> GetNextFilingsPage(
        [Description("The opaque NextCursor token returned from a previous search")] string cursor,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Fetching next page of results");

            var response = await _searchService.NextPageAsync(cursor, cancellationToken);

            return SerializeSearchResponse(response);
        }
        catch (ArgumentException ex) when (ex.ParamName == "cursor")
        {
            _logger.LogWarning("Invalid search cursor: {ExceptionType}: {ExceptionMessage}", ex.GetType().Name, ex.Message);
            throw new McpException("Error: Invalid search cursor. Pass the NextCursor value from a previous search unchanged.", ex);
        }
        catch (SecEdgarAccessDeniedException ex)
        {
            _logger.LogWarning("Error fetching next page: {ExceptionType}: {ExceptionMessage}", ex.GetType().Name, ex.Message);
            throw new McpException(AccessDeniedText.For(ex), ex);
        }
        catch (Exception ex) when (ex is not McpException && !(ex is OperationCanceledException && cancellationToken.IsCancellationRequested))
        {
            _logger.LogError(ex, "Error fetching next page");
            throw new McpException($"Error: Failed to retrieve next page of results. {ex.Message}", ex);
        }
    }

    [McpServerTool(Title = "List Common Form Types", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true, OutputSchemaType = typeof(CommonFormTypesResult))]
    [Description("Lists common SEC form types and their purposes. Useful for understanding what type of information each filing contains.")]
    public CallToolResult ListCommonFormTypes()
    {
        var forms = new CommonFormTypesResult(
            new FormTypeInfo[]
            {
                new FormTypeInfo("10-K", "Annual report with comprehensive financial information"),
                new FormTypeInfo("20-F", "Annual report for foreign private issuers")
            },
            new FormTypeInfo[]
            {
                new FormTypeInfo("10-Q", "Quarterly report with unaudited financial statements"),
                new FormTypeInfo("6-K", "Report of foreign private issuer")
            },
            new FormTypeInfo[]
            {
                new FormTypeInfo("8-K", "Current report for material events or corporate changes")
            },
            new FormTypeInfo[]
            {
                new FormTypeInfo("13F", "Quarterly holdings report for institutional investment managers"),
                new FormTypeInfo("13D", "Beneficial ownership report (>5% stake)"),
                new FormTypeInfo("13G", "Beneficial ownership report (passive investors)"),
                new FormTypeInfo("4", "Statement of changes in beneficial ownership")
            },
            new FormTypeInfo[]
            {
                new FormTypeInfo("DEF 14A", "Definitive proxy statement"),
                new FormTypeInfo("DEFA14A", "Additional proxy soliciting materials")
            },
            new FormTypeInfo[]
            {
                new FormTypeInfo("S-1", "Registration statement for securities"),
                new FormTypeInfo("S-3", "Simplified registration form"),
                new FormTypeInfo("S-4", "Registration for business combinations")
            }
        );

        return ToolResults.Json(forms);
    }

    private static bool TryParseDate(string? value, out DateTime? date)
    {
        date = null;

        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        if (!DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            return false;
        }

        date = parsed;
        return true;
    }

    private static CallToolResult SerializeSearchResponse(EdgarSearchResponse response)
    {
        var summary = new SearchFilingsResult(
            response.Results.Length,
            response.HasNextPage,
            response.NextCursor,
            response.Results.Select(result => new SearchFilingItem(
                result.Filing,
                result.FilingDate,
                result.Description,
                result.AccessionNumber,
                result.DocumentsUrl,
                result.PrimaryDocumentUrl,
                result.InteractiveDataUrl,
                result.Items,
                result.IsXbrl)).ToList());

        return ToolResults.Json(summary);
    }
}
