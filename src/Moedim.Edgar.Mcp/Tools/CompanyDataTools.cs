using System.ComponentModel;
using Microsoft.Extensions.Logging;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Moedim.Edgar.Mcp.Tools.Results;
using Moedim.Edgar.Client;
using Moedim.Edgar.Models.Data;
using Moedim.Edgar.Services;

namespace Moedim.Edgar.Mcp.Tools;

/// <summary>
/// MCP tools for querying company financial data from SEC EDGAR.
/// Provides access to company facts and specific financial concepts.
/// </summary>
internal class CompanyDataTools
{
    private readonly ICompanyFactsService _companyFactsService;
    private readonly ICompanyConceptService _companyConceptService;
    private readonly ICompanyLookupService _companyLookupService;
    private readonly IFramesService _framesService;
    private readonly ILogger<CompanyDataTools> _logger;

    public CompanyDataTools(
        ICompanyFactsService companyFactsService,
        ICompanyConceptService companyConceptService,
        ICompanyLookupService companyLookupService,
        IFramesService framesService,
        ILogger<CompanyDataTools> logger)
    {
        _companyFactsService = companyFactsService;
        _companyConceptService = companyConceptService;
        _companyLookupService = companyLookupService;
        _framesService = framesService;
        _logger = logger;
    }

    [McpServerTool(Title = "Get CIK from Symbol", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = true, UseStructuredContent = true, OutputSchemaType = typeof(CikLookupResult))]
    [Description("Looks up a company's CIK (Central Index Key) from its trading symbol. The CIK is required for most other EDGAR operations.")]
    public async Task<CallToolResult> GetCikFromSymbol(
        [Description("The stock trading symbol (e.g., 'AAPL', 'MSFT', 'TSLA')")] string symbol,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Looking up CIK for symbol: {Symbol}", symbol);
            var cik = await _companyLookupService.GetCikFromSymbolAsync(symbol, cancellationToken);
            return ToolResults.Text($"CIK for {symbol}: {cik}", new CikLookupResult(symbol, cik));
        }
        catch (SecEdgarAccessDeniedException ex)
        {
            _logger.LogWarning("Error looking up CIK for symbol: {Symbol}: {ExceptionType}: {ExceptionMessage}", symbol, ex.GetType().Name, ex.Message);
            throw new McpException(AccessDeniedText.For(ex), ex);
        }
        catch (Exception ex) when (ex is not McpException && !(ex is OperationCanceledException && cancellationToken.IsCancellationRequested))
        {
            _logger.LogError(ex, "Error looking up CIK for symbol: {Symbol}", symbol);
            throw new McpException($"Error: Failed to lookup CIK for {symbol}. {ex.Message}", ex);
        }
    }

    [McpServerTool(Title = "Get Company Facts", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = true, UseStructuredContent = true, OutputSchemaType = typeof(CompanyFactsResult))]
    [Description("Retrieves all financial facts for a company from SEC EDGAR. Returns comprehensive financial data including US-GAAP concepts, custom company facts, and historical data points.")]
    public async Task<CallToolResult> GetCompanyFacts(
        [Description("The Central Index Key (CIK) of the company. Can be obtained using GetCikFromSymbol.")] int cik,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Querying company facts for CIK: {CIK}", cik);
            var facts = await _companyFactsService.QueryAsync(cik, cancellationToken);

            var summary = new CompanyFactsResult(
                facts.EntityName,
                facts.CIK,
                facts.Facts?.Length ?? 0,
                facts.Facts?.Take(10).Select(f => new CompanyFactSummary(
                    f.Tag,
                    f.Label,
                    f.Description,
                    f.DataPoints?.Length ?? 0)).ToList());

            return ToolResults.Json(summary);
        }
        catch (SecEdgarAccessDeniedException ex)
        {
            _logger.LogWarning("Error querying company facts for CIK: {CIK}: {ExceptionType}: {ExceptionMessage}", cik, ex.GetType().Name, ex.Message);
            throw new McpException(AccessDeniedText.For(ex), ex);
        }
        catch (Exception ex) when (ex is not McpException && !(ex is OperationCanceledException && cancellationToken.IsCancellationRequested))
        {
            _logger.LogError(ex, "Error querying company facts for CIK: {CIK}", cik);
            throw new McpException($"Error: Failed to retrieve company facts for CIK {cik}. {ex.Message}", ex);
        }
    }

    [McpServerTool(Title = "Get Company Concept", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = true, UseStructuredContent = true, OutputSchemaType = typeof(CompanyConceptResult))]
    [Description("Retrieves a specific financial concept (like Revenues, Assets, NetIncome) for a company. Returns historical data points for the requested XBRL tag.")]
    public async Task<CallToolResult> GetCompanyConcept(
        [Description("The Central Index Key (CIK) of the company")] int cik,
        [Description("The XBRL tag name (e.g., 'Revenues', 'Assets', 'NetIncomeLoss', 'EarningsPerShareBasic')")] string tag,
        [Description("The XBRL taxonomy (e.g., 'us-gaap', 'ifrs-full', 'dei', 'srt')")] string taxonomy = "us-gaap",
        [Description("Remove repeats of the same fact across filings (grouped by unit, start and end)")] bool deduplicate = false,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Querying concept {Tag} for CIK: {CIK}", tag, cik);
            var concept = await _companyConceptService.QueryAsync(cik, taxonomy, tag, cancellationToken);

            IReadOnlyList<FactDataPoint> dataPoints = concept.Result?.DataPoints ?? [];
            if (deduplicate)
            {
                dataPoints = dataPoints.Deduplicate();
            }

            var summary = new CompanyConceptResult(
                concept.EntityName,
                concept.CIK,
                concept.Result?.Tag,
                concept.Result?.Label,
                concept.Result?.Description,
                dataPoints.Count,
                dataPoints.OrderByDescending(dp => dp.Filed)
                    .Take(5)
                    .Select(dp => new ConceptDataPoint(
                        dp.Value,
                        dp.FiscalYear,
                        dp.Period.ToString(),
                        dp.Filed,
                        dp.FromForm,
                        dp.Unit,
                        dp.AccessionNumber,
                        dp.Frame)).ToList());

            return ToolResults.Json(summary);
        }
        catch (SecEdgarAccessDeniedException ex)
        {
            _logger.LogWarning("Error querying concept {Tag} for CIK: {CIK}: {ExceptionType}: {ExceptionMessage}", tag, cik, ex.GetType().Name, ex.Message);
            throw new McpException(AccessDeniedText.For(ex), ex);
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning("Invalid argument querying concept {Tag} for CIK: {CIK}: {ExceptionType}: {ExceptionMessage}", tag, cik, ex.GetType().Name, ex.Message);
            throw new McpException($"Error: {ex.Message}", ex);
        }
        catch (Exception ex) when (ex is not McpException && !(ex is OperationCanceledException && cancellationToken.IsCancellationRequested))
        {
            _logger.LogError(ex, "Error querying concept {Tag} for CIK: {CIK}", tag, cik);
            throw new McpException($"Error: Failed to retrieve concept '{tag}' for CIK {cik}. {ex.Message}", ex);
        }
    }

    [McpServerTool(Title = "Get XBRL frame", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = true, UseStructuredContent = true, OutputSchemaType = typeof(FrameResult))]
    [Description("Retrieves one XBRL fact per filer for a calendar period (SEC Frames API), to compare companies on a single concept. Returns the largest values first.")]
    public async Task<CallToolResult> GetFrame(
        [Description("The XBRL tag name (e.g., 'Revenues', 'Assets', 'NetIncomeLoss')")] string tag,
        [Description("Calendar year (2000-2100)")] int year,
        [Description("Unit of measure (e.g., 'USD', 'shares', 'USD-per-shares')")] string unit = "USD",
        [Description("Calendar quarter (1-4); omit for an annual period")] int? quarter = null,
        [Description("Point-in-time value at the end of the quarter (e.g., balance sheet items); requires quarter")] bool instant = false,
        [Description("The XBRL taxonomy (e.g., 'us-gaap', 'ifrs-full', 'dei', 'srt')")] string taxonomy = "us-gaap",
        [Description("Maximum number of data points to return (1-200)")] int maxResults = 25,
        CancellationToken cancellationToken = default)
    {
        if (instant && quarter is null)
        {
            throw new McpException("Error: instant requires quarter");
        }

        try
        {
            var period = quarter is not { } q
                ? FramePeriod.Annual(year)
                : instant ? FramePeriod.Instant(year, q) : FramePeriod.Quarter(year, q);

            _logger.LogInformation("Querying frame {Taxonomy}/{Tag}/{Unit}/{Period}", taxonomy, tag, unit, period);
            var frame = await _framesService.GetFrameAsync(taxonomy, tag, unit, period, cancellationToken);

            var summary = new FrameResult(
                frame.Taxonomy,
                frame.Tag,
                frame.Uom,
                frame.Ccp,
                frame.Label,
                frame.Pts,
                frame.Data.OrderByDescending(dp => dp.Val)
                    .Take(Math.Clamp(maxResults, 1, 200))
                    .Select(dp => new FrameDataItem(
                        dp.Cik,
                        dp.EntityName,
                        dp.Loc,
                        dp.Start,
                        dp.End,
                        dp.Val,
                        dp.Accn)).ToList());

            return ToolResults.Json(summary);
        }
        catch (SecEdgarAccessDeniedException ex)
        {
            _logger.LogWarning("Error querying frame for tag: {Tag}: {ExceptionType}: {ExceptionMessage}", tag, ex.GetType().Name, ex.Message);
            throw new McpException(AccessDeniedText.For(ex), ex);
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning("Invalid argument querying frame for tag: {Tag}: {ExceptionType}: {ExceptionMessage}", tag, ex.GetType().Name, ex.Message);
            throw new McpException($"Error: {ex.Message}", ex);
        }
        catch (Exception ex) when (ex is not McpException && !(ex is OperationCanceledException && cancellationToken.IsCancellationRequested))
        {
            _logger.LogError(ex, "Error querying frame for tag: {Tag}", tag);
            throw new McpException($"Error: Failed to retrieve frame for '{tag}'. {ex.Message}", ex);
        }
    }

    [McpServerTool(Title = "List Common XBRL Concepts", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true, OutputSchemaType = typeof(CommonConceptsResult))]
    [Description("Lists common XBRL financial concepts that can be queried. Useful for discovering available financial metrics.")]
    public CallToolResult ListCommonConcepts()
    {
        var concepts = new CommonConceptsResult(
            new[]
            {
                "Revenues",
                "CostOfRevenue",
                "GrossProfit",
                "OperatingIncomeLoss",
                "NetIncomeLoss",
                "EarningsPerShareBasic",
                "EarningsPerShareDiluted"
            },
            new[]
            {
                "Assets",
                "AssetsCurrent",
                "Liabilities",
                "LiabilitiesCurrent",
                "StockholdersEquity",
                "Cash",
                "AccountsReceivable",
                "Inventory",
                "PropertyPlantAndEquipmentNet"
            },
            new[]
            {
                "NetCashProvidedByUsedInOperatingActivities",
                "NetCashProvidedByUsedInInvestingActivities",
                "NetCashProvidedByUsedInFinancingActivities",
                "CashAndCashEquivalentsAtCarryingValue"
            }
        );

        return ToolResults.Json(concepts);
    }
}
