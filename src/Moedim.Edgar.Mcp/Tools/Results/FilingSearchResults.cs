namespace Moedim.Edgar.Mcp.Tools.Results;

internal sealed record SearchFilingItem(
    string? FormType, DateTime FilingDate, string? Description, string? AccessionNumber, string? DocumentsUrl,
    string? PrimaryDocumentUrl, string? InteractiveDataUrl, IReadOnlyList<string> Items, bool IsXbrl);

internal sealed record SearchFilingsResult(int TotalResults, bool HasMore, string? NextCursor, List<SearchFilingItem> Filings);

internal sealed record LatestFilingItem(
    string? CompanyName, long CIK, string? FormType, DateTime FilingDate, string? Description, string? DocumentsUrl);

internal sealed record LatestFilingsResult(int ResultCount, List<LatestFilingItem>? Filings);

internal sealed record FormTypeInfo(string Form, string Description);

internal sealed record CommonFormTypesResult(
    FormTypeInfo[] AnnualReports, FormTypeInfo[] QuarterlyReports, FormTypeInfo[] CurrentReports,
    FormTypeInfo[] Ownership, FormTypeInfo[] ProxyStatements, FormTypeInfo[] Registration);
