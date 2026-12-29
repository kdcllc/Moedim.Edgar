using System.ComponentModel;
using Microsoft.Extensions.Logging;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Moedim.Edgar.Client;
using Moedim.Edgar.Models.Institutional;
using Moedim.Edgar.Models.Ownership;
using Moedim.Edgar.Services;

namespace Moedim.Edgar.Mcp.Tools;

/// <summary>Result of <c>get_13f_holdings</c>: the report cover fields and the (possibly truncated) holdings.</summary>
public record ThirteenFHoldingsResult(
    string FormType,
    string? PeriodOfReport,
    string FilingManagerName,
    long? FilerCik,
    bool IsAmendment,
    string? AmendmentType,
    int? TableEntryTotal,
    decimal? TableValueTotal,
    string? AccessionNumber,
    string? InformationTableUrl,
    int TotalHoldings,
    bool Truncated,
    string ValueUnitNote,
    IReadOnlyList<ThirteenFHolding> Holdings);

/// <summary>
/// MCP tools for insider (Forms 3/4/5) and institutional (13F) ownership filings.
/// </summary>
internal class OwnershipTools
{
    private const string ValueUnitNote =
        "Holding values are as reported in the filing. The parser does not rescale. Filings made on or after 2023-01-03 report value in whole dollars; earlier filings report thousands of dollars. The filing date decides, not PeriodOfReport (a report for the period ending 2022-12-31 filed in 2023 is in dollars), so check the filing date before comparing values across reports.";

    private readonly IOwnershipService _ownershipService;
    private readonly IThirteenFService _thirteenFService;
    private readonly ILogger<OwnershipTools> _logger;

    public OwnershipTools(IOwnershipService ownershipService, IThirteenFService thirteenFService, ILogger<OwnershipTools> logger)
    {
        _ownershipService = ownershipService;
        _thirteenFService = thirteenFService;
        _logger = logger;
    }

    [McpServerTool(Name = "get_insider_transactions", Title = "Get Insider Transactions", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = true, UseStructuredContent = true, OutputSchemaType = typeof(OwnershipDocument))]
    [Description("Parses a Form 3, 4 or 5 insider ownership filing: issuer, reporting owners, derivative and non-derivative transactions and holdings, footnotes and remarks.")]
    public async Task<CallToolResult> GetInsiderTransactions(
        [Description("The Central Index Key (CIK) of the issuer or reporting owner the filing is stored under")] long cik,
        [Description("The filing accession number (e.g., '0001127602-23-012345')")] string accessionNumber,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Getting insider transactions for CIK: {CIK}, accession: {AccessionNumber}", cik, accessionNumber);
            var document = await _ownershipService.GetOwnershipDocumentAsync(cik, accessionNumber, cancellationToken);
            return ToolResults.Json(document);
        }
        catch (SecEdgarAccessDeniedException ex)
        {
            _logger.LogWarning("Error getting insider transactions for CIK: {CIK}: {ExceptionType}: {ExceptionMessage}", cik, ex.GetType().Name, ex.Message);
            throw new McpException(AccessDeniedText.For(ex), ex);
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or InvalidOperationException && ex is not SecEdgarException)
        {
            _logger.LogWarning("Invalid argument getting insider transactions for CIK: {CIK}: {ExceptionType}: {ExceptionMessage}", cik, ex.GetType().Name, ex.Message);
            throw new McpException($"Error: {ex.Message}", ex);
        }
        catch (Exception ex) when (ex is not McpException && !(ex is OperationCanceledException && cancellationToken.IsCancellationRequested))
        {
            _logger.LogError(ex, "Error getting insider transactions for CIK: {CIK}", cik);
            throw new McpException($"Error: Failed to retrieve insider transactions for CIK {cik}. {ex.Message}", ex);
        }
    }

    [McpServerTool(Name = "get_13f_holdings", Title = "Get 13F Holdings", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = true, UseStructuredContent = true, OutputSchemaType = typeof(ThirteenFHoldingsResult))]
    [Description("Parses a Form 13F-HR institutional holdings filing: cover fields plus the information table of holdings (largest reports can have thousands of rows).")]
    public async Task<CallToolResult> Get13FHoldings(
        [Description("The Central Index Key (CIK) of the filing manager")] long cik,
        [Description("The filing accession number of the 13F report")] string accessionNumber,
        [Description("Maximum number of holdings to return (1-5000)")] int maxHoldings = 200,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Getting 13F holdings for CIK: {CIK}, accession: {AccessionNumber}", cik, accessionNumber);
            var report = await _thirteenFService.GetReportAsync(cik, accessionNumber, cancellationToken);
            var limit = Math.Clamp(maxHoldings, 1, 5000);

            var result = new ThirteenFHoldingsResult(
                report.FormType,
                report.PeriodOfReport?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                report.FilingManagerName,
                report.FilerCik,
                report.IsAmendment,
                report.AmendmentType,
                report.TableEntryTotal,
                report.TableValueTotal,
                report.AccessionNumber,
                report.InformationTableUrl,
                report.Holdings.Count,
                report.Holdings.Count > limit,
                ValueUnitNote,
                report.Holdings.Take(limit).ToList());

            return ToolResults.Json(result);
        }
        catch (SecEdgarAccessDeniedException ex)
        {
            _logger.LogWarning("Error getting 13F holdings for CIK: {CIK}: {ExceptionType}: {ExceptionMessage}", cik, ex.GetType().Name, ex.Message);
            throw new McpException(AccessDeniedText.For(ex), ex);
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or InvalidOperationException && ex is not SecEdgarException)
        {
            _logger.LogWarning("Invalid argument getting 13F holdings for CIK: {CIK}: {ExceptionType}: {ExceptionMessage}", cik, ex.GetType().Name, ex.Message);
            throw new McpException($"Error: {ex.Message}", ex);
        }
        catch (Exception ex) when (ex is not McpException && !(ex is OperationCanceledException && cancellationToken.IsCancellationRequested))
        {
            _logger.LogError(ex, "Error getting 13F holdings for CIK: {CIK}", cik);
            throw new McpException($"Error: Failed to retrieve 13F holdings for CIK {cik}. {ex.Message}", ex);
        }
    }
}
