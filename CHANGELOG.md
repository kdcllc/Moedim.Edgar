# Changelog

All notable changes to Moedim.Edgar will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [2.3.0]

### Added

- Four services with models and DI registration: `IFilingIndexService` (filing folder index and daily index), `IOwnershipService` (Form 3/4/5 XML), `IThirteenFService` (13F-HR XML) and `IFullTextSearchService` (SEC full-text search)
- Five MCP tools: `get_filing_index`, `get_daily_index`, `get_insider_transactions`, `get_13f_holdings` and `search_full_text` (21 tools in total)
- Structured output (typed `structuredContent`) on all 21 MCP tools, next to the existing text output
- `templates/moedim-mcp`: a structured-output sample tool
- A GitHub Pages site (`docs/`, deployed by `pages.yml`)
- Library sample commands: `filing-index`, `daily-index`, `form4`, `13f` and `search`

### Changed

- Latest filings read the SEC Atom feed instead of scraping HTML; the public API is the same, and the form type is now URL-encoded; unparsable Atom entries are skipped
- BEHAVIOR CHANGE: latest filings throw `FormatException` for a malformed feed instead of returning an empty list
- MCP tool text output is unchanged

### Fixed

- SEC Archives requests for a missing object (SEC returns 403 AccessDenied from its S3 store) no longer open the 10-minute fair-access cooldown; they raise a not-found `SecEdgarException`, so `GetDailyIndexAsync` returns an empty list for weekends and holidays.

## [2.2.0]

### Added

- `EdgarPathValidator` (internal), the single path-segment validator shared by `CompanyConceptService` and `FramesService`
- An in-memory parsed ticker index (`CompanyTickerIndex`, internal) whose lifetime follows the cached ticker payload, so lookups no longer re-parse it
- Resilience pipeline timing uses the injected `TimeProvider` (`TimeProvider` is set on the Polly pipeline builder)
- `SecEdgarRateLimiter` has an internal constructor that takes a `System.Threading.RateLimiting.RateLimiter` (test seam); the public constructor is unchanged
- The MCP project exposes internals to the new `Moedim.Edgar.Mcp.UnitTests` test project
- `templates/moedim-mcp`: a CHANGELOG, a `Moedim.Mcp.Template.sln`, release scripts (`.github/scripts/changelog-section.sh`, `create-release.sh`), a changelog check on pull requests (bypass with the `skip-changelog` label) and a "Branching and releases" README section

### Changed

- BEHAVIOR CHANGE: MCP tool failures now return an error result with `isError: true` (a handled failure throws `McpException`); its text contains `Error: ...` and carries the SDK's `An error occurred invoking '<tool>': ` prefix
- BEHAVIOR CHANGE: the MCP server requires `EDGAR_EMAIL`. When it is unset the server prints a configuration error and exits with code 1, instead of using a placeholder email
- BEHAVIOR CHANGE: the MCP server validates `EDGAR_MAX_RETRY_COUNT` (integer, 0 to 10) and `EDGAR_MAX_REQUESTS_PER_SECOND` (integer, 1 to 10) at startup; an invalid value prints one line to stderr and exits with code 1
- BEHAVIOR CHANGE: `EDGAR_APP_VERSION` defaults to the server version (the informational version without build metadata) instead of `1.0.0`; the local build version fallback is `0.0.0-local`
- An unparsable cached ticker payload is logged at Warning, evicted and fetched once more instead of failing every lookup
- Options validation: the `UserAgent` rule no longer reports a second error when the `Email` is invalid and the `UserAgent` was generated from it
- MCP tool cancellation propagates: a cancelled token is not turned into a tool error result
- MCP tools log failures without the exception object for expected warnings; only unexpected failures log with the exception
- `templates/moedim-mcp`: the pull request and publish workflows run on `master` only (no `dev` branch), publish creates a GitHub Release from the CHANGELOG section, and the `SolutionName` template parameter is removed (the solution file is named after the project)
- Samples and docs: the MCP client sample no longer uses `EDGAR_REQUEST_DELAY_MS`, a pinned `1.0.0` version or a fallback email, and prints MCP error results; the library sample exits with code 1 after a handled error

### Fixed

- `templates/moedim-mcp/src/Moedim.Mcp.Template/Program.cs` did not compile (missing `using Microsoft.Extensions.DependencyInjection;`)
- Mcp.Client README listed a nonexistent `get_primary_document_url` tool and wrong tool counts; MCP README and QUICKSTART tool counts now match `TOOLS.md`
- Root README "Extract Specific Sections" sample was missing `using Moedim.Edgar.Models.Fillings;`

## [2.1.0]

### Added

- `ICompanyConceptService.QueryAsync(cik, taxonomy, tag)` and the `EdgarTaxonomy` constants (UsGaap, IfrsFull, Dei, Srt)
- `IFramesService` / `FramesService` with `FramePeriod` and `FrameQuery` for the SEC XBRL Frames API
- `FactDataPoint.AccessionNumber`, `Frame` and `Unit`
- `Deduplicate()` for fact data points
- MCP `get_frame` tool (the server now has 16 tools)
- MCP `get_company_concept` parameters `taxonomy` and `deduplicate`; its output adds Unit, AccessionNumber and Frame

### Changed

- The two-argument `QueryAsync(cik, tag)` now validates the tag; a tag that does not match `\A[A-Za-z][A-Za-z0-9_]*\z` throws `ArgumentException`
- `ICompanyConceptService` has a new member, which breaks external implementers of the interface (CS0535)
- Retry-After date math uses the injected `TimeProvider`
- Search reads filings through `ISubmissionsService.GetAllFilingsAsync`

## [2.0.0]

### Breaking Changes

- The library targets `net10.0` only
- `EdgarSearchResponse.NextPageUrl` is renamed to `NextCursor` (an opaque token, not a URL)
- `IEdgarSearchService.NextPageAsync(nextPageUrl)` is now `NextPageAsync(cursor)`
- `EdgarSearchQuery.ResultsPerPage` is replaced by `PageSize` (1 to 1000, default 40)
- HTTP 403 is no longer retried
- Every HTTP 403 opens a shared cooldown (`AccessDeniedCooldown`, default 10 minutes) during which no requests are sent
- `SecEdgarClient` throws `SecEdgarException` or `SecEdgarAccessDeniedException` (both are `InvalidOperationException`)
- `FilingDetailsService` no longer swallows `SecEdgarAccessDeniedException`
- The default User-Agent is now `{AppName}/{AppVersion} {Email}`; a User-Agent must contain an email and no URL
- Polly v7 is replaced by `Microsoft.Extensions.Http.Resilience`
- `ModelContextProtocol` is upgraded to 2.5.0
- The MCP `GetNextFilingsPage` tool takes `cursor`
- The MCP `SearchCompanyFilings` output returns `NextCursor` instead of `NextPageUrl`
- The MCP `search_company_filings` `maxResults` parameter is now the page size (default 10, clamped to 1-100)
- The MCP server no longer reads `EDGAR_REQUEST_DELAY_MS`; use `EDGAR_MAX_REQUESTS_PER_SECOND`
- `RequestDelay` is obsolete and ignored; unless `RetryDelay` is set, the default retry base delay is now `TimeoutDelay` (2 s) instead of `RequestDelay` (250 ms)
- The `CompanyLookupService` constructor now requires `ICacheService`
- The `SecEdgarClient` constructor now takes `SecEdgarAccessGate`

### Added

- Ticker-file lookup: `FindTickerAsync` and `GetTickersAsync`
- `ISubmissionsService` over the SEC submissions JSON
- `IEdgarSearchService.SearchAllAsync` to stream every matching filing
- `EdgarSearchResult` fields: `AccessionNumber`, `ReportDate`, `AcceptanceDateTime`, `PrimaryDocument`, `PrimaryDocumentUrl`, `Items`, `IsXbrl`, `IsInlineXbrl`
- `EdgarSearchQuery.FiledAfter`
- `SecEdgarOptions.MaxRequestsPerSecond` and `AccessDeniedCooldown`
- MCP tool annotations
- `EDGAR_MAX_REQUESTS_PER_SECOND` environment variable for the MCP server
- `filedAfter`, `priorTo` and `ownership` (default `exclude`) parameters on the MCP `search_company_filings` tool

### Changed

- Company lookup and filing search use the official SEC JSON instead of `cgi-bin` scraping
- Filings with an unparseable date are excluded when any date bound (`PriorTo` or `FiledAfter`) is set
- All request attempts, including retries, share a token-bucket rate limiter
- Responses are requested with gzip/deflate compression
- The console sample turns off framework logging, so a failed command prints only its own error output

### Fixed

- MCP tool count documentation (15 tools)
- The packed `.mcp/server.json` carries the real package version and declares the MCP server environment variables (`EDGAR_EMAIL` required)
- Invalid MCP server configuration prints a one-line error to stderr and exits with code 1 instead of crashing with stack traces

### Migration

```csharp
// 1.x: new EdgarSearchQuery { Symbol = "AAPL", ResultsPerPage = EdgarSearchResultsPerPage.Entries40 }
//      response = await search.NextPageAsync(response.NextPageUrl);
var response = await search.SearchAsync(new EdgarSearchQuery { Symbol = "AAPL", PageSize = 40 });
if (response.NextCursor is { } cursor)
    response = await search.NextPageAsync(cursor);
```

## [1.1.0]

### Added

- **Filing Document Retrieval** - New `GetFilingDocument` method to download full SEC filing content in markdown or HTML format
- **Filing Section Preview** - New `PreviewFilingSections` method to preview available sections in a filing without downloading full content
- **Filing Section Retrieval** - New `GetFilingSections` method to retrieve specific sections by anchor IDs
- **Caching System** - Added `LocalFileCache` implementation for caching SEC EDGAR data to improve performance and reduce API calls
- **Filing Processor** - New `FilingProcessor` for processing HTML content into structured sections
- **New Models** - Added `FilingSectionsRequest`, `FilingSectionsResult`, `HtmlSlice`, and `SectionPreview` models for structured data handling
- **MCP Server Enhancements** - Added filing details tools and prompts to the MCP server (17 tools and 6 prompts total)
- **MCP Client Sample** - New sample project demonstrating MCP client implementation

### Changed

- Enhanced `FilingDetailsService` to utilize caching and markdown conversion
- Updated dependency injection to register caching service
- Improved sample applications with comprehensive examples
- Updated README with expanded documentation and usage examples

### Fixed

- Performance improvements through intelligent caching strategy
- Better error handling in filing retrieval operations

## [1.0.0] - 2025-11-18

### Added

- Initial release of Moedim.Edgar
- SEC EDGAR API client with IHttpClientFactory support
- Company Facts service for retrieving financial data
- Company Concept service for specific concept queries
- Dependency injection extensions for easy integration
- Type-safe models for EDGAR data structures
- Support for .NET 8.0
- Comprehensive XML documentation on public APIs
- Modern async/await patterns throughout

### Features

- **Modern HTTP Client** - Uses IHttpClientFactory for efficient HTTP communication
- **Dependency Injection** - First-class DI support with extension methods
- **Type-Safe Models** - Strongly-typed models for EDGAR data
- **Async/Await** - Fully asynchronous API
- **Configurable** - Flexible options pattern for configuration
- **Well-Documented** - XML documentation on all public APIs

[1.0.0]: https://github.com/kdcllc/Moedim.Edgar/releases/tag/v1.0.0
