namespace Moedim.Edgar.Mcp.Tools.Results;

internal sealed record FilingFileItem(
    int Sequence, string? Description, string? DocumentType, string? DocumentName, string? Url, int SizeKB);

internal sealed record FilingDetailsResult(
    string? EntityName, long CIK, string? FormType, DateTime FilingDate, DateTime PeriodOfReport, DateTime Accepted,
    string AccessionNumber, List<FilingFileItem>? DocumentFormatFiles, List<FilingFileItem>? DataFiles);

internal sealed record FilingCikResult(string DocumentsUrl, long Cik);

internal sealed record FilingFilesResult(int TotalFiles, List<FilingFileItem>? Files);

internal sealed record FilingDocumentResult(string AccessionNumber, string Format, bool Truncated, string Content);

internal sealed record SectionPreviewItem(string AnchorId, string Title, string? Preview);

internal sealed record PreviewSectionsResult(int TotalSections, List<SectionPreviewItem> Sections);

internal sealed record SectionContentItem(string AnchorId, string? Title, string? Content);

internal sealed record FilingSectionsOutput(
    string AccessionNumber, bool Merged, string? MergedContent, List<SectionContentItem> Sections);
