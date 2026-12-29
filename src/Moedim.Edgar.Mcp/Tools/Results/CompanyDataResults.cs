namespace Moedim.Edgar.Mcp.Tools.Results;

internal sealed record CikLookupResult(string Symbol, string Cik);

internal sealed record CompanyFactSummary(string? Tag, string? Label, string? Description, int DataPointCount);

internal sealed record CompanyFactsResult(string? CompanyName, int CIK, int FactCount, List<CompanyFactSummary>? Facts);

internal sealed record ConceptDataPoint(
    decimal Value, int? FiscalYear, string Period, DateTime Filed, string? Form, string? Unit, string? AccessionNumber, string? Frame);

internal sealed record CompanyConceptResult(
    string? CompanyName, int CIK, string? Tag, string? Label, string? Description, int DataPointCount,
    List<ConceptDataPoint> RecentDataPoints);

internal sealed record FrameDataItem(
    long Cik, string EntityName, string? Location, DateTime? Start, DateTime End, decimal Value, string AccessionNumber);

internal sealed record FrameResult(
    string Taxonomy, string Tag, string Unit, string Period, string? Label, int Count, List<FrameDataItem> Data);

internal sealed record CommonConceptsResult(string[] IncomeStatement, string[] BalanceSheet, string[] CashFlow);
