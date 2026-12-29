using System.ComponentModel;
using System.Globalization;
using Microsoft.Extensions.Logging;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Moedim.Edgar.Client;
using Moedim.Edgar.Models.Fillings;
using Moedim.Edgar.Services;

namespace Moedim.Edgar.Mcp.Tools;

/// <summary>Result of <c>get_daily_index</c>.</summary>
/// <param name="Date">The requested index date (yyyy-MM-dd).</param>
/// <param name="TotalEntries">Matching entries before truncation.</param>
/// <param name="Truncated">True when <paramref name="Entries"/> holds fewer than <paramref name="TotalEntries"/>.</param>
/// <param name="Entries">The returned entries.</param>
public record DailyIndexResult(string Date, int TotalEntries, bool Truncated, IReadOnlyList<DailyIndexEntryItem> Entries);

/// <summary>One filing in a daily index.</summary>
public record DailyIndexEntryItem(long Cik, string CompanyName, string FormType, string DateFiled, string? AccessionNumber, string Url);

/// <summary>
/// MCP tools for browsing EDGAR filing directories and daily indexes.
/// </summary>
internal class FilingIndexTools
{
    private readonly IFilingIndexService _filingIndexService;
    private readonly ILogger<FilingIndexTools> _logger;

    public FilingIndexTools(IFilingIndexService filingIndexService, ILogger<FilingIndexTools> logger)
    {
        _filingIndexService = filingIndexService;
        _logger = logger;
    }

    [McpServerTool(Name = "get_filing_index", Title = "Get Filing Index", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = true, UseStructuredContent = true, OutputSchemaType = typeof(FilingIndex))]
    [Description("Lists every file in a filing's EDGAR directory (name, type, size, last modified, URL). Use it to find the primary document, exhibits and XBRL files of a filing.")]
    public async Task<CallToolResult> GetFilingIndex(
        [Description("The Central Index Key (CIK) of the filer")] long cik,
        [Description("The filing accession number (e.g., '0000320193-23-000077')")] string accessionNumber,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Getting filing index for CIK: {CIK}, accession: {AccessionNumber}", cik, accessionNumber);
            var index = await _filingIndexService.GetFilingIndexAsync(cik, accessionNumber, cancellationToken);
            return ToolResults.Json(index);
        }
        catch (SecEdgarAccessDeniedException ex)
        {
            _logger.LogWarning("Error getting filing index for CIK: {CIK}: {ExceptionType}: {ExceptionMessage}", cik, ex.GetType().Name, ex.Message);
            throw new McpException(AccessDeniedText.For(ex), ex);
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or InvalidOperationException && ex is not SecEdgarException)
        {
            _logger.LogWarning("Invalid argument getting filing index for CIK: {CIK}: {ExceptionType}: {ExceptionMessage}", cik, ex.GetType().Name, ex.Message);
            throw new McpException($"Error: {ex.Message}", ex);
        }
        catch (Exception ex) when (ex is not McpException && !(ex is OperationCanceledException && cancellationToken.IsCancellationRequested))
        {
            _logger.LogError(ex, "Error getting filing index for CIK: {CIK}", cik);
            throw new McpException($"Error: Failed to retrieve filing index for CIK {cik}. {ex.Message}", ex);
        }
    }

    [McpServerTool(Name = "get_daily_index", Title = "Get Daily Index", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = true, UseStructuredContent = true, OutputSchemaType = typeof(DailyIndexResult))]
    [Description("Lists all filings made on one day from the EDGAR daily index, optionally for a single form type. Weekends and holidays have no index.")]
    public async Task<CallToolResult> GetDailyIndex(
        [Description("The filing date in yyyy-MM-dd format")] string date,
        [Description("Only return this form type (e.g., '8-K', '4'); omit for all forms")] string? formType = null,
        [Description("Maximum number of entries to return (1-1000)")] int maxResults = 100,
        CancellationToken cancellationToken = default)
    {
        if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            throw new McpException("Error: date must be yyyy-MM-dd.");
        }

        try
        {
            _logger.LogInformation("Getting daily index for {Date}, form: {FormType}", date, formType);
            var entries = await _filingIndexService.GetDailyIndexAsync(parsed, formType, cancellationToken);
            var limit = Math.Clamp(maxResults, 1, 1000);

            var result = new DailyIndexResult(
                parsed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                entries.Count,
                entries.Count > limit,
                entries.Take(limit).Select(e => new DailyIndexEntryItem(
                    e.Cik,
                    e.CompanyName,
                    e.FormType,
                    e.DateFiled.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    e.AccessionNumber,
                    e.Url)).ToList());

            return ToolResults.Json(result);
        }
        catch (SecEdgarAccessDeniedException ex)
        {
            _logger.LogWarning("Error getting daily index for {Date}: {ExceptionType}: {ExceptionMessage}", date, ex.GetType().Name, ex.Message);
            throw new McpException(AccessDeniedText.For(ex), ex);
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or InvalidOperationException && ex is not SecEdgarException)
        {
            _logger.LogWarning("Invalid argument getting daily index for {Date}: {ExceptionType}: {ExceptionMessage}", date, ex.GetType().Name, ex.Message);
            throw new McpException($"Error: {ex.Message}", ex);
        }
        catch (Exception ex) when (ex is not McpException && !(ex is OperationCanceledException && cancellationToken.IsCancellationRequested))
        {
            _logger.LogError(ex, "Error getting daily index for {Date}", date);
            throw new McpException($"Error: Failed to retrieve daily index for {date}. {ex.Message}", ex);
        }
    }
}
