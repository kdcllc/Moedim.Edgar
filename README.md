# Moedim.Edgar

C# .NET library for accessing the Security Exchange Commission's EDGAR database with modern async/await patterns and dependency injection support.

[![Build Status](https://img.shields.io/badge/build-passing-brightgreen)](https://github.com/kdcllc/Moedim.Edgar/actions)
[![NuGet](https://img.shields.io/badge/nuget-v2.3.0-blue)](https://www.nuget.org/packages/Moedim.Edgar)
[![License](https://img.shields.io/badge/license-MIT-green)](LICENSE)

![Stand With Israel](https://raw.githubusercontent.com/kdcllc/Moedim.Mapper/main/img/IStandWithIsrael.png)

> "Moedim" is a Hebrew word that translates to "feast" or "appointed time."
> "Appointed times" refers to HaShem's festivals in Vayikra/Leviticus 23rd.
> The feasts are "signals and signs" to help us know what is on the heart of HaShem.

Documentation site: https://kdcllc.github.io/Moedim.Edgar/

## Features

- **Modern HTTP Client** - Uses IHttpClientFactory for efficient and reliable HTTP communication
- **Dependency Injection** - First-class support for Microsoft.Extensions.DependencyInjection
- **Type-Safe Models** - Strongly-typed models for SEC EDGAR data structures
- **Async/Await** - Fully asynchronous API throughout
- **Retry Logic** - Built-in retry mechanism for handling rate limiting and transient failures
- **Configurable** - Flexible options pattern for customizing behavior
- **Well-Documented** - Comprehensive XML documentation on all public APIs
- **.NET 10** - Targets net10.0
- **📄 Document Retrieval** - Download complete SEC filings as clean Markdown or HTML
- **✂️ Intelligent Section Extraction** - Parse and extract specific sections from filings (Risk Factors, MD&A, etc.)
- **🔍 Section Preview** - Browse filing sections before downloading full content
- **📊 XBRL Frames and Taxonomies** - Compare companies with the SEC Frames API, query non-us-gaap taxonomies, and deduplicate fact data points
- **💾 Built-in Caching** - Automatic caching to reduce API calls and improve performance
- **🗂️ Filing Indexes** - List a filing's EDGAR directory (Archives `index.json`) and read the daily index
- **🧾 Insider Transactions** - Parse Section 16 ownership filings (Forms 3, 4, 5)
- **🏦 13F Holdings** - Parse Form 13F-HR institutional holdings reports
- **🔎 Full-Text Search** - Search the text of EDGAR filings (uses an undocumented SEC endpoint)
- **🤖 MCP Server** - Model Context Protocol server for LLM integration (included in Moedim.Edgar.Mcp package)

## Hire me

Please send [email](mailto:info@kingdavidconsulting.com) if you consider to **hire me**.

[![buymeacoffee](https://www.buymeacoffee.com/assets/img/custom_images/orange_img.png)](https://www.buymeacoffee.com/vyve0og)

## Give a Star! :star:

If you like or are using this project to learn or start your solution, please give it a star. Thanks!

## Installation

```bash
dotnet add package Moedim.Edgar
```

### Project Template (Moedim base)

```bash
# install the template locally from the repo root
dotnet new install ./templates

# scaffold a Moedim-style library with shared build/versioning defaults
dotnet new moedim-template -n MyMoedimLib \
    --Author "Your Name" \
    --Company "Your Company" \
    --RepositoryUrl "https://github.com/your/repo" \
    --PackageDescription "My Moedim-based library"

cd MyMoedimLib
dotnet restore
dotnet test
```

### Project Template (Moedim MCP server)

```bash
# install the template locally from the repo root
dotnet new install ./templates

# scaffold an MCP server repo
dotnet new moedim-mcp -n MyMcpServer \
    --Author "Your Name" \
    --Company "Your Company" \
    --RepositoryUrl "https://github.com/your/repo" \
    --PackageDescription "My MCP server" \
    --PackageId "My.Mcp.Server" \
    --ServerName "io.github.yourname/mcp-server" \
    --ServerVersion "1.0.0"

cd MyMcpServer
dotnet restore
dotnet run --project src/MyMcpServer/MyMcpServer.csproj
```

The generated repo includes master-only CI, a CHANGELOG check and GitHub Releases created from CHANGELOG sections (see the template README's "Branching and releases").

### MCP Server for AI Integration

For AI assistant integration via Model Context Protocol (MCP), install the companion MCP server package:

```bash
# Install via dnx (recommended)
dnx Moedim.Edgar.Mcp --version 2.3.0 --yes
```

The MCP server provides:

- **21 tools** for accessing SEC EDGAR data (company facts, filing search, document retrieval, section extraction, filing and daily indexes, insider transactions, 13F holdings, full-text search)
- **6 guided prompts** for structured analysis workflows (company assessment, peer comparison, change tracking, and more)

See [src/Moedim.Edgar.Mcp/README.md](src/Moedim.Edgar.Mcp/README.md) for full documentation.

## Quick Start

### 1. Configure Services

```csharp
using Microsoft.Extensions.DependencyInjection;

services.AddSecEdgar(options =>
{
    options.AppName = "YourCompany";
    options.AppVersion = "1.0.0";
    options.Email = "your@email.com";
    options.MaxRequestsPerSecond = 8;
    options.MaxRetryCount = 3;
});
```

### 2. Use the Services

```csharp
using Moedim.Edgar.Models.Data;
using Moedim.Edgar.Services;

public class FinancialDataService
{
    private readonly ICompanyFactsService _companyFactsService;
    private readonly ICompanyConceptService _companyConceptService;

    public FinancialDataService(
        ICompanyFactsService companyFactsService,
        ICompanyConceptService companyConceptService)
    {
        _companyFactsService = companyFactsService;
        _companyConceptService = companyConceptService;
    }

    public async Task<CompanyFactsQuery> GetCompanyFactsAsync(int cik)
    {
        return await _companyFactsService.QueryAsync(cik);
    }

    public async Task<CompanyConceptQuery> GetRevenueDataAsync(int cik)
    {
        return await _companyConceptService.QueryAsync(cik, "Revenues");
    }
}
```

## Usage Examples

### Retrieve Company Facts

```csharp
// Get all facts for a company (e.g., Apple Inc. - CIK: 320193)
var facts = await companyFactsService.QueryAsync(320193);

// Access company information
Console.WriteLine($"Company: {facts.EntityName}");
Console.WriteLine($"CIK: {facts.CIK}");

// Iterate through facts
foreach (var fact in facts.Facts ?? [])
{
    Console.WriteLine($"Concept: {fact.Label}");
    Console.WriteLine($"Data points: {fact.DataPoints?.Length ?? 0}");
}
```

### Query Specific Concepts

```csharp
// Get specific financial concept (e.g., Revenues)
var revenues = await companyConceptService.QueryAsync(320193, "Revenues");

// Access data points
foreach (var dataPoint in revenues.Result?.DataPoints ?? [])
{
    Console.WriteLine($"Period: {dataPoint.Period}");
    Console.WriteLine($"Value: {dataPoint.Value:C}");
    Console.WriteLine($"Filed: {dataPoint.Filed:d}");
}
```

### Download Filing Documents (NEW)

```csharp
// Get complete filing as clean Markdown
var markdown = await filingDetailsService.GetFilingDocumentAsync(
    accessionNumber: "0000320193-23-000077",
    tickerOrCik: "AAPL",
    format: "markdown"
);

// Or get as HTML
var html = await filingDetailsService.GetFilingDocumentAsync(
    accessionNumber: "0000320193-23-000077",
    format: "html"
);
```

### Extract Specific Sections (NEW)

```csharp
using Moedim.Edgar.Models.Fillings;
using Moedim.Edgar.Services;

// First, preview available sections
var previewRequest = new FilingSectionsRequest { PreviewOnly = true };
var preview = await filingDetailsService.GetFilingSectionsAsync(
    accessionNumber: "0000320193-23-000077",
    request: previewRequest
);

// Display available sections
foreach (var section in preview.Preview)
{
    Console.WriteLine($"{section.AnchorTargetId}: {section.Label}");
}

// Then, get specific sections
var sectionsRequest = new FilingSectionsRequest
{
    PreviewOnly = false,
    AnchorIds = new[] { "item_1a_risk_factors", "item_7_managements_discussion_analysis" },
    Merge = true, // Combine sections into single content
    Format = "markdown"
};

var result = await filingDetailsService.GetFilingSectionsAsync(
    accessionNumber: "0000320193-23-000077",
    request: sectionsRequest
);

Console.WriteLine(result.MergedContent); // Clean markdown of selected sections
```

## New in 2.1

### Taxonomies, Frames and Deduplication

```csharp
using Moedim.Edgar.Models.Data;
using Moedim.Edgar.Services;

// Query a concept from a taxonomy other than us-gaap
int ifrsFilerCik = /* CIK of a company that reports under IFRS */ 0;
CompanyConceptQuery ifrs = await companyConceptService.QueryAsync(ifrsFilerCik, EdgarTaxonomy.IfrsFull, "Revenue");

// One fact per filer for a period (SEC Frames API)
FrameQuery frame = await framesService.GetFrameAsync(
    EdgarTaxonomy.UsGaap, "AccountsPayableCurrent", "USD", FramePeriod.Instant(2019, 1));
Console.WriteLine($"{frame.Pts} data points");

// Collapse duplicate reports of the same period
IReadOnlyList<FactDataPoint> unique = (ifrs.Result?.DataPoints ?? []).Deduplicate();
```

`Deduplicate()` groups by unit, start and end, and prefers a frame-bearing point, then the latest filing. The two-argument `QueryAsync(cik, tag)` still queries us-gaap, and now rejects tags that are not letters, digits and underscores starting with a letter. Adding a member to `ICompanyConceptService` breaks external implementers of that interface. See [CHANGELOG.md](CHANGELOG.md).

## New in 2.0

The library targets `net10.0`. See [CHANGELOG.md](CHANGELOG.md) for breaking changes and migration notes.

### Ticker Lookup

`ICompanyLookupService` reads the SEC `company_tickers.json` file, which is cached for 24 hours.

```csharp
CompanyTicker? apple = await companyLookupService.FindTickerAsync("AAPL");
Console.WriteLine($"{apple?.Title}: {apple?.PaddedCik}");

IReadOnlyList<CompanyTicker> tickers = await companyLookupService.GetTickersAsync();

// 10-digit, zero-padded CIK
string cik = await companyLookupService.GetCikFromSymbolAsync("AAPL");
```

`CompanyTicker` is in the `Moedim.Edgar.Models.Companies` namespace.

### Filing Search and Paging

`IEdgarSearchService` searches the SEC submissions JSON. `PageSize` accepts 1 to 1000 (default 40).

```csharp
var query = new EdgarSearchQuery
{
    Symbol = "AAPL",
    FilingType = "10-K",
    FiledAfter = new DateTime(2020, 1, 1),
    PageSize = 10
};

// Cursor paging
var page = await edgarSearchService.SearchAsync(query);
if (page.NextCursor is { } cursor)
{
    page = await edgarSearchService.NextPageAsync(cursor);
}

// Or stream every match
await foreach (var filing in edgarSearchService.SearchAllAsync(query))
{
    Console.WriteLine($"{filing.FilingDate:yyyy-MM-dd} {filing.AccessionNumber} {filing.PrimaryDocumentUrl}");
}
```

Each result also carries `ReportDate`, `AcceptanceDateTime`, `PrimaryDocument`, `Items`, `IsXbrl` and `IsInlineXbrl`. `EdgarSearchQuery` is in the `Moedim.Edgar.Models.Fillings` namespace.

### Fair Access and Access Denied

- Every request, including retries, passes through a shared rate limiter (`MaxRequestsPerSecond`).
- HTTP 403 is never retried. It throws `SecEdgarAccessDeniedException` and opens a cooldown (`AccessDeniedCooldown`, default 10 minutes) during which no requests are sent.
- Exception: an Archives (`www.sec.gov/Archives/`) 403 whose body is SEC's S3 `AccessDenied` XML means the file does not exist. It raises `SecEdgarException` (NotFound) and does not open the cooldown.

```csharp
try
{
    await companyFactsService.QueryAsync(320193);
}
catch (SecEdgarAccessDeniedException ex) // Moedim.Edgar.Client
{
    Console.WriteLine($"{ex.Message} Blocked until: {ex.BlockedUntil}");
}
```

## Configuration Options

```csharp
services.AddSecEdgar(options =>
{
    // Required: SEC requires identification
    options.AppName = "YourCompany";
    options.AppVersion = "1.0.0";
    options.Email = "your@email.com";

    // Optional: Requests per second, 1 to 10 (default: 8)
    options.MaxRequestsPerSecond = 8;

    // Optional: Pause after SEC denies access with HTTP 403 (default: 10 minutes)
    options.AccessDeniedCooldown = TimeSpan.FromMinutes(10);

    // Optional: Delay after throttling or errors (default: 2 seconds)
    options.TimeoutDelay = TimeSpan.FromSeconds(1);

    // Optional: Maximum attempts, including the initial call (default: 10)
    options.MaxRetryCount = 3;

    // Optional: Override retry behavior
    options.RetryCountOverride = 5; // replaces MaxRetryCount when set
    options.RetryDelay = TimeSpan.FromSeconds(1); // used when no Retry-After header is returned (default: TimeoutDelay)
    options.UseExponentialBackoff = true; // multiply delay after each retry (default: false)
    options.RetryBackoffMultiplier = 1.5; // growth factor for exponential strategy (default: 2)
});
```

Network errors and HTTP 408, 429 and 5xx responses are retried; HTTP 403 is not. The default User-Agent is `{AppName}/{AppVersion} {Email}`; a custom `UserAgent` must contain an email address and no URL. `RequestDelay` is obsolete and ignored.

## Requirements

- .NET 10.0 or later
- C# 11 or later (for consuming projects)
- Visual Studio 2022 or Rider (for best IDE support)

## Project Structure

- **Moedim.Edgar** - Core library with services, models, and extensions
  - `Services/` - SEC EDGAR client and service implementations
  - `Models/` - Data models and query types
  - `DependencyInjection/` - Dependency injection extensions
- **Moedim.Edgar.Mcp** - Model Context Protocol server for AI assistant integration
  - `Tools/` - MCP tool implementations (21 tools)
  - `Prompts/` - Guided analysis workflows (6 prompts)
  - See [src/Moedim.Edgar.Mcp/README.md](src/Moedim.Edgar.Mcp/README.md) for details

## API Documentation

### Core Services

- **ISecEdgarClient** - Low-level HTTP client for SEC EDGAR API
- **ICompanyFactsService** - Service for retrieving all company facts
- **ICompanyConceptService** - Service for querying specific financial concepts
- **IFramesService** - Service for querying XBRL frames (one fact per filer for a period)
- **ICompanyLookupService** - Service for looking up company CIK from ticker symbol
- **IEdgarSearchService** - Service for searching company filings
- **ISubmissionsService** - Service for reading the SEC submissions JSON
- **IEdgarLatestFilingsService** - Service for retrieving latest filings
- **IFilingDetailsService** - Service for retrieving filing details, documents, and sections
- **IFilingIndexService** - Service for reading EDGAR Archives directory listings and daily index files
- **IOwnershipService** - Service for fetching and parsing Section 16 ownership documents (Forms 3, 4, 5)
- **IThirteenFService** - Service for fetching and parsing Form 13F-HR institutional holdings reports
- **IFullTextSearchService** - Service for searching the text of EDGAR filings (undocumented SEC endpoint that may change without notice)
- **ICacheService** - Service for caching SEC EDGAR data (implemented as LocalFileCache)

### New Features (v1.1.0)

#### Document Retrieval

The `IFilingDetailsService` now supports downloading complete filing documents in Markdown or HTML format:

```csharp
Task<string?> GetFilingDocumentAsync(
    string accessionNumber,
    string? tickerOrCik = null,
    string? format = null,
    CancellationToken cancellationToken = default);
```

- **accessionNumber**: The SEC accession number (e.g., "0000320193-23-000077")
- **tickerOrCik**: Optional ticker symbol or CIK to help locate the filing
- **format**: "markdown" (default) or "html"
- **Returns**: Complete filing content in the requested format

#### Section Extraction

Extract specific sections from filings using a two-step workflow:

##### Step 1: Preview Sections

```csharp
Task<FilingSectionsResult?> GetFilingSectionsAsync(
    string accessionNumber,
    FilingSectionsRequest request,
    string? tickerOrCik = null,
    CancellationToken cancellationToken = default);
```

With `request.PreviewOnly = true`, returns section IDs and titles without full content.

##### Step 2: Get Full Sections

With `request.PreviewOnly = false` and specific `request.AnchorIds`, returns full content of selected sections.

**FilingSectionsRequest Properties:**

- `PreviewOnly` - Return only section metadata
- `AnchorIds` - List of section IDs to retrieve
- `Format` - "markdown" (default) or "html"
- `Merge` - Combine all sections into single content block

#### Caching

Built-in caching reduces API calls and improves performance:

- Automatic caching of filing documents (24 hours)
- Cached section parsing results
- Local file-based cache by default
- Cache directory: `.edgar_cache` in temp folder

### Data Models

- **CompanyFactsQuery** - Container for all company facts
- **CompanyConceptQuery** - Container for specific concept data
- **Fact** - Individual fact with label, value, and metadata
- **FactDataPoint** - Time-series data point for a fact (carries Unit, AccessionNumber and Frame)
- **FactDataPointExtensions** - `Deduplicate()` for fact data points
- **FrameQuery** / **FrameDataPoint** - Result of a frames query and its per-filer data points
- **FramePeriod** - Annual, quarter or instant period for a frames query
- **EdgarTaxonomy** - Taxonomy name constants (UsGaap, IfrsFull, Dei, Srt)
- **FiscalPeriod** - Enumeration of fiscal periods (Q1, Q2, Q3, Q4, FY)

## Contributing

Contributions are welcome! Please feel free to submit a Pull Request.

## License

This project is licensed under the MIT License - see the LICENSE file for details.

## Acknowledgments

Built with:

- [IHttpClientFactory](https://docs.microsoft.com/en-us/dotnet/architecture/microservices/implement-resilient-applications/use-httpclientfactory-to-implement-resilient-http-requests)
- [Microsoft.Extensions.DependencyInjection](https://docs.microsoft.com/en-us/dotnet/core/extensions/dependency-injection)
- [Newtonsoft.Json](https://www.newtonsoft.com/json)

## Version History

See [CHANGELOG.md](CHANGELOG.md) for version history and release notes.

## Resources

- [SEC EDGAR API Documentation](https://www.sec.gov/edgar/sec-api-documentation)
- [SEC Company Search](https://www.sec.gov/cgi-bin/browse-edgar)

