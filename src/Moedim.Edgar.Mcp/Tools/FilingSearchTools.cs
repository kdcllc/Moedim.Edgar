using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using ModelContextProtocol;
using ModelContextProtocol.Server;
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

    [McpServerTool(Title = "Search Company Filings", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = true)]
    [Description("Searches for SEC filings by company symbol or CIK. Returns paginated results with filing metadata including dates, forms, and document URLs.")]
    public async Task<string> SearchCompanyFilings(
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

    [McpServerTool(Title = "Get Latest Filings", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = true)]
    [Description("Retrieves the latest SEC filings across all companies. Useful for monitoring recent regulatory activity.")]
    public async Task<string> GetLatestFilings(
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

            var summary = new
            {
                ResultCount = results?.Length ?? 0,
                Filings = results?.Select(r => new
                {
                    CompanyName = r.EntityTitle,
                    CIK = r.EntityCik,
                    FormType = r.Filing,
                    FilingDate = r.FilingDate,
                    Description = r.Description,
                    DocumentsUrl = r.DocumentsUrl
                }).ToList()
            };

            return JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true });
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

    [McpServerTool(Title = "Get Next Filings Page", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = true)]
    [Description("Gets the next page of filing search results using the cursor from a previous search.")]
    public async Task<string> GetNextFilingsPage(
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

    [McpServerTool(Title = "List Common Form Types", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Lists common SEC form types and their purposes. Useful for understanding what type of information each filing contains.")]
    public string ListCommonFormTypes()
    {
        var forms = new
        {
            AnnualReports = new[]
            {
                new { Form = "10-K", Description = "Annual report with comprehensive financial information" },
                new { Form = "20-F", Description = "Annual report for foreign private issuers" }
            },
            QuarterlyReports = new[]
            {
                new { Form = "10-Q", Description = "Quarterly report with unaudited financial statements" },
                new { Form = "6-K", Description = "Report of foreign private issuer" }
            },
            CurrentReports = new[]
            {
                new { Form = "8-K", Description = "Current report for material events or corporate changes" }
            },
            Ownership = new[]
            {
                new { Form = "13F", Description = "Quarterly holdings report for institutional investment managers" },
                new { Form = "13D", Description = "Beneficial ownership report (>5% stake)" },
                new { Form = "13G", Description = "Beneficial ownership report (passive investors)" },
                new { Form = "4", Description = "Statement of changes in beneficial ownership" }
            },
            ProxyStatements = new[]
            {
                new { Form = "DEF 14A", Description = "Definitive proxy statement" },
                new { Form = "DEFA14A", Description = "Additional proxy soliciting materials" }
            },
            Registration = new[]
            {
                new { Form = "S-1", Description = "Registration statement for securities" },
                new { Form = "S-3", Description = "Simplified registration form" },
                new { Form = "S-4", Description = "Registration for business combinations" }
            }
        };

        return JsonSerializer.Serialize(forms, new JsonSerializerOptions { WriteIndented = true });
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

    private static string SerializeSearchResponse(EdgarSearchResponse response)
    {
        var summary = new
        {
            TotalResults = response.Results.Length,
            HasMore = response.HasNextPage,
            NextCursor = response.NextCursor,
            Filings = response.Results.Select(result => new
            {
                FormType = result.Filing,
                FilingDate = result.FilingDate,
                Description = result.Description,
                AccessionNumber = result.AccessionNumber,
                DocumentsUrl = result.DocumentsUrl,
                PrimaryDocumentUrl = result.PrimaryDocumentUrl,
                InteractiveDataUrl = result.InteractiveDataUrl,
                Items = result.Items,
                IsXbrl = result.IsXbrl
            }).ToList()
        };

        return JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true });
    }
}
