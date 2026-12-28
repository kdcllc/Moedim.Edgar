---
title: "Moedim.Edgar feature-completeness gap analysis"
topic: library-completeness
date: 2026-12-28
status: adopted
recheck_by: 2027-06-30     # SEC endpoint status, MCP spec/SDK versions, form XML spec versions
shipped_in: []
goals: [edgar-2-0-foundations]
supersedes: []
memory: [20261228T143736Z-5579e073]
---

# Moedim.Edgar feature-completeness gap analysis

## Question

What is missing from Moedim.Edgar (library and MCP server) compared with the official SEC EDGAR
data surface, peer libraries, and current .NET and MCP practice? What should be added first?
Full report: `_memory/work/research/library-completeness/report.md`. Corrections against the
code: `_memory/work/research/library-completeness/review.md`.

## Load-bearing conclusions

- **Foundations before features.** Three foundational fixes come before any new parser: (1) replace `cgi-bin/browse-edgar` HTML
  scraping with official JSON, (2) enforce SEC fair access with a process-wide limiter and
  stop retrying 403s (code check: `RequestDelay` is only a retry delay, so today there is
  no request pacing at all), (3) retarget the library to net10.0 and Http.Resilience.
- **The current 403 retry is harmful.** `SecEdgarHttpPolicies.cs:33` retries `Forbidden` up to 10 times. SEC
  rate blocks arrive as 403 and clear only after 10 minutes below 10 req/s, so the retries prolong blocks.
- **JSON replacements exist for every scrape.** `company_tickers.json` replaces ticker→CIK. `submissions/CIK*.json`
  (plus overflow files) replaces company filing search and adds 8-K `items`. Archives `index.json`
  replaces filing-index HTML. Latest filings has no JSON API, so use the daily index or the getcurrent Atom feed behind an interface.
- **Open .NET niche.** No .NET library parses Form 4 or 13F or builds XBRL statements. edgartools (Python) is
  the bar to match.
- **MCP quick wins.** Annotate all 15 tools read-only/idempotent/open-world, and add structured output. Both need
  an MCP SDK upgrade from `0.4.0-preview.3`.
- **Section extraction is weaker than it looks.** It splits on `<h1>`–`<h6>` only and has no 10-K/10-Q Item map, so it needs
  heading-text fallback, TOC handling and an Item map including 1C.

## Per-question findings

Confidence: **high** = documented by an official source · **medium** = several
independent sources agree · **low** = inferred or single community source.

### Q1: Official EDGAR API surface

data.sec.gov documents four JSON APIs: submissions, companyconcept (taxonomies us-gaap,
ifrs-full, dei, srt), companyfacts, and frames (`CY####`, `CY####Q#`, `CY####Q#I`). No key, no
CORS [1]. Nightly bulk `companyfacts.zip`/`submissions.zip`; daily/full indexes [1][2] — high.
Ticker files on `www.sec.gov/files/` are widely used but have no published schema or cadence — medium.
EFTS full-text search works in practice but is undocumented and unversioned — medium.
`robots.txt` disallows `/cgi-bin`; no deprecation has been announced — high (robots.txt), low (enforcement).

### Q2: Fair access

At most 10 req/s per requester across all machines, with a declared User-Agent containing a company name and
contact email, and gzip [2] — high. Over-limit traffic is blocked (observed as 403) until
the rate stays below the threshold for 10 minutes. The SEC documents no 429 or `Retry-After` — medium. A fixed
per-call delay cannot bound concurrent MCP calls, so use a singleton `TokenBucketRateLimiter` in a
`DelegatingHandler` [4] — high (pattern), medium (8 req/s headroom choice).

### Q3: Peer matrix

edgartools has typed objects for 17+ forms, XBRL statements and standardization, DataFrames and an MCP server — high (own
README). sec-edgar-downloader 5.x uses the official API with pyrate-limiter — high. The only
JSON-API .NET peer is Edgar.Query 2.0.0: submissions, concept and facts, the ticker JSON, a 10 req/s limit and STJ — high. No .NET
peer has Form 4, 13F or statements — medium.

### Q4: Form parsers

Form 3/4/5 are `ownershipDocument` XML (watch for 1/0 vs true/false flags and footnote indirection). 13F-HR is an info
table conforming to `eis_13FDocument.xsd` (the value unit changed from thousands to dollars; find the file via `index.json`).
Schedule 13D/G XML has been mandatory since 2024-12-18 under new submission types, so parsers need two code paths. 8-K items
come from submissions metadata — high for formats; low for the specific spec version numbers.

### Q5: XBRL statements

companyfacts and frames exclude custom extensions and dimensional facts, so they suit KPI series and screening, not
faithful statements [1] — high. Faithful statements require the instance document plus presentation linkbase
(effort L) — medium. Deduplicate on the `frame`-bearing record or the latest `filed` value. `fy`/`fp` describe the
filing, not the fact. Watch for tag drift (e.g. Revenues → RevenueFromContract…) — medium.

### Q6: Section extraction

The 10-K map must include Item 1C Cybersecurity (FY ≥ 2023-12-15), which is iXBRL-tagged from FY ≥ 2024-12-15 —
high. Key the map by form and part (10-Q Item 2 is MD&A; 10-K Item 2 is Properties) — high.
Techniques: TOC anchors, heading regex on normalized text, skipping the TOC, ordering constraints,
following "incorporated by reference", and returning confidence/method metadata — low/medium (community).

### Q7: .NET modernization

.NET 8 and 9 reached end of support on 2026-11-10; .NET 10 LTS runs until 2028-11-14 [3] — high.
Http.Polly is documented as deprecated in favor of Http.Resilience [5] — high (despite NuGet metadata not flagging it).
Newtonsoft is not AOT/trim-safe; STJ source generation is — high. HybridCache is GA, with stampede
protection per instance — high. Built-in `System.Net.Http` metrics and tracing — high.

### Q8: MCP

The current spec is 2026-07-28: stateless (no initialize handshake, no session ID); Tasks moved to an extension;
Roots, Sampling and Logging deprecated [6] — high. `outputSchema`/`structuredContent` and annotations apply — high.
C# SDK attribute names (`ReadOnly`, `Idempotent`, `OpenWorld`, `UseStructuredContent`) — low
(third-party blogs; verify against the SDK). Remote Streamable HTTP hosting needs a shared limiter and cache first — medium.

### Q9: Priority (report's ranking, adjusted in review)

1. Fair-access core (limiter, stop retrying 403, User-Agent validation, gzip). 2. Ticker file service. 3. Submissions JSON
with `IAsyncEnumerable` paging. 4. net10 + Http.Resilience (+ STJ, HybridCache). 5. MCP annotations
and structured output (after the SDK upgrade). 6. Frames + concept taxonomy parameter + dedup helper. 7. `index.json`,
daily index and Atom latest filings. 8. Form 4. 9. 13F. 10. EFTS full-text search.
P2: 13D/G, XBRL statements and standardization, hardened sections, Form D, bulk/FSDS, OpenTelemetry,
MCP resources/completions/HTTP.

## Decisions

- **Adopted:** goal `edgar-2-0-foundations` (2.0 foundations): fair-access core (token-bucket limiter, every 403 opens a cooldown, never retried), ticker file lookup, submissions-JSON search with cursor paging, net10 + Http.Resilience, MCP SDK 2.5.0 with tool annotations, version-stamped server.json. User choices: 2.0 major, net10.0 only, foundations-only scope, STJ for new models only.
- **Rejected:** paid/keyed APIs (sec-api) as dependencies (comparison only).

## Open questions

- Breaking-change budget: 2.0 major version, or 1.x with `[Obsolete]` shims? (`EdgarSearchQuery`/`NextPageAsync(url)`
  have scraping-shaped contracts.)
- Target frameworks: net10.0 only, or net10.0;net8.0?
- Timing of the Newtonsoft → STJ migration (AOT; breaking if models expose Newtonsoft types).
- Does SEC ever return 429/503 with `Retry-After`? Needs controlled testing.
- Is ReverseMarkdown trim/AOT-safe?
- Current official Ownership, 13F and Form D XML spec versions.

## Sources

1. [EDGAR Application Programming Interfaces](https://www.sec.gov/search-filings/edgar-application-programming-interfaces) — SEC, accessed 2026-12-28
2. [Accessing EDGAR Data](https://sec.gov/search-filings/edgar-search-assistance/accessing-edgar-data) — SEC, accessed 2026-12-28
3. [.NET 8 and .NET 9 End of Support](https://devblogs.microsoft.com/dotnet/dotnet-8-9-end-of-support/) — Microsoft, accessed 2026-12-28
4. [HTTP rate limiter (DelegatingHandler + TokenBucketRateLimiter)](https://learn.microsoft.com/dotnet/core/extensions/http-ratelimiter) — Microsoft Learn, accessed 2026-12-28
5. [Build resilient HTTP apps](https://learn.microsoft.com/dotnet/core/resilience/http-resilience) — Microsoft Learn, accessed 2026-12-28
6. [MCP 2026-07-28 changelog](https://modelcontextprotocol.io/specification/2026-07-28/changelog) — modelcontextprotocol.io, accessed 2026-12-28
7. [edgartools README](https://github.com/dgunning/edgartools/blob/main/README.md) — GitHub, accessed 2026-12-28
8. [Sec.Edgar / Edgar.Query](https://github.com/kkartavenka/Sec.Edgar) — GitHub, accessed 2026-12-28
9. [EDGAR Ownership XML Technical Specification](https://www.sec.gov/info/edgar/ownershipxmltechspec.htm) — SEC, accessed 2026-12-28
10. [Schedule 13D/13G XML Technical Specification v2.1](https://www.sec.gov/file/schedule-13d-13g-tech-specs-21) — SEC, accessed 2026-12-28
