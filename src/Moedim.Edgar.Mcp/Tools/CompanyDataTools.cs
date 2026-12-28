using System.ComponentModel;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using ModelContextProtocol;
using ModelContextProtocol.Server;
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

    [McpServerTool(Title = "Get CIK from Symbol", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = true)]
    [Description("Looks up a company's CIK (Central Index Key) from its trading symbol. The CIK is required for most other EDGAR operations.")]
    public async Task<string> GetCikFromSymbol(
        [Description("The stock trading symbol (e.g., 'AAPL', 'MSFT', 'TSLA')")] string symbol,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Looking up CIK for symbol: {Symbol}", symbol);
            var cik = await _companyLookupService.GetCikFromSymbolAsync(symbol, cancellationToken);
            return $"CIK for {symbol}: {cik}";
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

    [McpServerTool(Title = "Get Company Facts", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = true)]
    [Description("Retrieves all financial facts for a company from SEC EDGAR. Returns comprehensive financial data including US-GAAP concepts, custom company facts, and historical data points.")]
    public async Task<string> GetCompanyFacts(
        [Description("The Central Index Key (CIK) of the company. Can be obtained using GetCikFromSymbol.")] int cik,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Querying company facts for CIK: {CIK}", cik);
            var facts = await _companyFactsService.QueryAsync(cik, cancellationToken);

            var summary = new
            {
                CompanyName = facts.EntityName,
                CIK = facts.CIK,
                FactCount = facts.Facts?.Length ?? 0,
                Facts = facts.Facts?.Take(10).Select(f => new
                {
                    f.Tag,
                    f.Label,
                    f.Description,
                    DataPointCount = f.DataPoints?.Length ?? 0
                }).ToList()
            };

            return JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true });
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

    [McpServerTool(Title = "Get Company Concept", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = true)]
    [Description("Retrieves a specific financial concept (like Revenues, Assets, NetIncome) for a company. Returns historical data points for the requested XBRL tag.")]
    public async Task<string> GetCompanyConcept(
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

            var summary = new
            {
                CompanyName = concept.EntityName,
                CIK = concept.CIK,
                Tag = concept.Result?.Tag,
                Label = concept.Result?.Label,
                Description = concept.Result?.Description,
                DataPointCount = dataPoints.Count,
                RecentDataPoints = dataPoints.OrderByDescending(dp => dp.Filed)
                    .Take(5)
                    .Select(dp => new
                    {
                        dp.Value,
                        dp.FiscalYear,
                        Period = dp.Period.ToString(),
                        dp.Filed,
                        Form = dp.FromForm,
                        dp.Unit,
                        dp.AccessionNumber,
                        dp.Frame
                    }).ToList()
            };

            return JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true });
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

    [McpServerTool(Title = "Get XBRL frame", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = true)]
    [Description("Retrieves one XBRL fact per filer for a calendar period (SEC Frames API), to compare companies on a single concept. Returns the largest values first.")]
    public async Task<string> GetFrame(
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

            var summary = new
            {
                frame.Taxonomy,
                frame.Tag,
                Unit = frame.Uom,
                Period = frame.Ccp,
                frame.Label,
                Count = frame.Pts,
                Data = frame.Data.OrderByDescending(dp => dp.Val)
                    .Take(Math.Clamp(maxResults, 1, 200))
                    .Select(dp => new
                    {
                        dp.Cik,
                        dp.EntityName,
                        Location = dp.Loc,
                        dp.Start,
                        dp.End,
                        Value = dp.Val,
                        AccessionNumber = dp.Accn
                    }).ToList()
            };

            return JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true });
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

    [McpServerTool(Title = "List Common XBRL Concepts", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Lists common XBRL financial concepts that can be queried. Useful for discovering available financial metrics.")]
    public string ListCommonConcepts()
    {
        var concepts = new
        {
            IncomeStatement = new[]
            {
                "Revenues",
                "CostOfRevenue",
                "GrossProfit",
                "OperatingIncomeLoss",
                "NetIncomeLoss",
                "EarningsPerShareBasic",
                "EarningsPerShareDiluted"
            },
            BalanceSheet = new[]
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
            CashFlow = new[]
            {
                "NetCashProvidedByUsedInOperatingActivities",
                "NetCashProvidedByUsedInInvestingActivities",
                "NetCashProvidedByUsedInFinancingActivities",
                "CashAndCashEquivalentsAtCarryingValue"
            }
        };

        return JsonSerializer.Serialize(concepts, new JsonSerializerOptions { WriteIndented = true });
    }
}
