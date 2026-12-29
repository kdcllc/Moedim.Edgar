# Moedim.Edgar.Mcp Tools & Prompts Documentation

This MCP server exposes 21 tools and 6 guided prompts for accessing and analyzing SEC EDGAR data through the Model Context Protocol.

## Table of Contents

- [Tools (21 total)](#tools)
  - [Company Data Tools (5)](#-company-data-tools-5-tools)
  - [Filing Search Tools (4)](#-filing-search-tools-4-tools)
  - [Filing Details Tools (7)](#-filing-details-tools-7-tools)
  - [Filing Index, Ownership and Full-Text Search Tools (5)](#-filing-index-ownership-and-full-text-search-tools-5-tools)
- [Tool annotations](#tool-annotations)
- [Prompts (6 total)](#prompts)
  - [Analysis Workflows](#analysis-workflows)
- [Configuration](#-configuration)
- [Usage Examples](#-usage-examples)
- [Resources](#-related-resources)

---

# Tools

## 📊 Company Data Tools (5 tools)

Tools for retrieving company financial facts and concepts from SEC EDGAR.

### 1. `get_cik_from_symbol`

Convert a stock ticker symbol to a CIK number.

**Parameters:**

- `symbol` (string, required): Stock ticker symbol (e.g., "AAPL", "MSFT", "TSLA")

**Returns:** CIK number as text (`CIK for <symbol>: <cik>`). Structured content: `symbol`, `cik`.

**Example:**

```json
{
  "symbol": "AAPL"
}
```

---

### 2. `get_company_facts`

Get all financial facts for a company by CIK.

**Parameters:**

- `cik` (integer, required): Company CIK number

**Returns:** A JSON summary (`CompanyName`, `CIK`, `FactCount`, `Facts`). Structured content: `companyName`, `cik`, `factCount` and `facts` (first 10, each with `tag`, `label`, `description`, `dataPointCount`).

**Example:**

```json
{
  "cik": 320193
}
```

---

### 3. `get_company_concept`

Get historical data for a specific financial concept (e.g., revenue, assets).

**Parameters:**

- `cik` (integer, required): Company CIK number
- `tag` (string, required): Concept tag (e.g., "Revenues", "Assets", "NetIncomeLoss")
- `taxonomy` (string, optional): XBRL taxonomy (default: `us-gaap`; e.g., "ifrs-full", "dei", "srt")
- `deduplicate` (boolean, optional): Remove repeats of the same fact across filings, grouped by unit, start and end (default: `false`)

**Returns:** `CompanyName`, `CIK`, `Tag`, `Label`, `Description`, `DataPointCount` and `RecentDataPoints` (the 5 most recently filed), each with `Value`, `FiscalYear`, `Period`, `Filed`, `Form`, `Unit`, `AccessionNumber` and `Frame`. With `deduplicate`, the count and data points reflect the deduplicated list. Structured content uses the same fields in camelCase (`companyName`, `cik`, `recentDataPoints`, ...).

**Example:**

```json
{
  "cik": 320193,
  "tag": "Revenues",
  "taxonomy": "us-gaap",
  "deduplicate": true
}
```

---

### 4. `list_common_concepts`

List commonly used financial concepts for reference.

**Parameters:** None

**Returns:** Common US-GAAP concepts. Structured content: `incomeStatement`, `balanceSheet`, `cashFlow` (string arrays).

**Categories:**

- Income Statement concepts (Revenues, NetIncomeLoss, etc.)
- Balance Sheet concepts (Assets, Liabilities, Equity)
- Cash Flow concepts (Operating, Investing, Financing activities)
- Per Share metrics (EPS, Book Value)

---

### 5. `get_frame`

Get one XBRL fact per filer for a calendar period (SEC Frames API), to compare companies on a single concept.

**Parameters:**

- `tag` (string, required): Concept tag (e.g., "Revenues", "Assets")
- `year` (integer, required): Calendar year (2000–2100)
- `unit` (string, optional): Unit of measure (default: `USD`; e.g., "shares", "USD-per-shares")
- `quarter` (integer, optional): Calendar quarter 1–4 (default: none, an annual period)
- `instant` (boolean, optional): Point-in-time value at the end of the quarter; only valid with `quarter` (default: `false`)
- `taxonomy` (string, optional): XBRL taxonomy (default: `us-gaap`)
- `maxResults` (integer, optional): Data points to return (default: 25, clamped to 1–200)

**Returns:** `Taxonomy`, `Tag`, `Unit`, `Period`, `Label`, `Count` (number of data points reported by SEC) and `Data` (largest `Value` first), each with `Cik`, `EntityName`, `Location`, `Start`, `End`, `Value` and `AccessionNumber`. Structured content uses the same fields in camelCase.

An invalid argument returns an error result (`isError: true`) whose text contains `Error: …`.

**Example:**

```json
{
  "tag": "Assets",
  "year": 2023,
  "quarter": 4,
  "instant": true,
  "maxResults": 10
}
```

**Annotations:** read-only, non-destructive, idempotent, open-world (calls SEC EDGAR).

---

## 🔍 Filing Search Tools (4 tools)

Tools for searching and discovering SEC filings.

### 6. `search_company_filings`

Search for a company's filings with flexible filtering options.

**Parameters:**

- `symbol` (string, required): Stock ticker symbol or CIK number
- `formType` (string, optional): Filing form type (e.g., "10-K", "10-Q", "8-K")
- `maxResults` (integer, optional): Page size (default: 10, clamped to 1–100)
- `filedAfter` (string, optional): Only filings filed after this date (yyyy-MM-dd; default: no bound)
- `priorTo` (string, optional): Only filings filed prior to this date (yyyy-MM-dd; default: no bound)
- `ownership` (string, optional): Ownership filings (forms 3/4/5): `include`, `exclude` (default) or `only`

**Returns:**

- `TotalResults`: number of filings in this page
- `HasMore`: whether another page is available
- `NextCursor`: opaque token for `get_next_filings_page` (null on the last page)
- `Filings`: each with `FormType`, `FilingDate`, `Description`, `AccessionNumber`, `DocumentsUrl`, `PrimaryDocumentUrl`, `InteractiveDataUrl`, `Items` and `IsXbrl`

An invalid date or `ownership` value returns an error result (`isError: true`) whose text contains `Error: …`.

**Example:**

```json
{
  "symbol": "AAPL",
  "formType": "10-K",
  "filedAfter": "2023-01-01",
  "priorTo": "2023-12-31",
  "ownership": "exclude"
}
```

---

### 7. `get_latest_filings`

Get the most recent filings across all companies.

**Parameters:**

- `formType` (string, optional): Filing form type (e.g., "10-K", "10-Q", "8-K")

**Returns:** `ResultCount` and `Filings`, each with `CompanyName`, `CIK`, `FormType`, `FilingDate`, `Description` and `DocumentsUrl`. Structured content uses the same fields in camelCase (`resultCount`, `filings`, `companyName`, ...).

**Example:**

```json
{
  "formType": "8-K"
}
```

---

### 8. `get_next_filings_page`

Get the next page of search results from a previous search.

**Parameters:**

- `cursor` (string, required): Opaque token taken from the `NextCursor` field of a previous result. Pass it unchanged; do not build or edit it.

**Returns:** Next page of results, in the same shape as `search_company_filings`. An invalid cursor returns an error result (`isError: true`) whose text contains `Error: Invalid search cursor`. Structured content: `totalResults`, `hasMore`, `nextCursor` and `filings`.

**Example:**

```json
{
  "cursor": "<NextCursor value from the previous response>"
}
```

---

### 9. `list_common_form_types`

List commonly used SEC form types with descriptions.

**Parameters:** None

**Returns:** Common SEC forms with descriptions. Structured content: `annualReports`, `quarterlyReports`, `currentReports`, `ownership`, `proxyStatements`, `registration`, each a list of `form` and `description`.

**Categories:**

- Annual/Quarterly Reports (10-K, 10-Q)
- Current Events (8-K)
- Proxy Statements (DEF 14A)
- Registration Statements (S-1, S-3)
- And more...

---

## 📄 Filing Details Tools (7 tools)

Tools for accessing detailed filing information, documents, and intelligent section extraction.

### 10. `get_filing_details`

Get comprehensive details about a specific filing.

**Parameters:**

- `documentsUrl` (string, required): Filing documents URL (the `DocumentsUrl` of a search result)

**Returns:** Filing details. Structured content: `entityName`, `cik`, `formType`, `filingDate`, `periodOfReport`, `accepted`, `accessionNumber`, `documentFormatFiles` and `dataFiles` (each with `sequence`, `description`, `documentType`, `documentName`, `url`, `sizeKB`).

**Example:**

```json
{
  "documentsUrl": "https://www.sec.gov/Archives/edgar/data/320193/000032019323000077/0000320193-23-000077-index.htm"
}
```

---

### 11. `get_cik_from_filing`

Extract the company CIK from a filing documents URL.

**Parameters:**

- `documentsUrl` (string, required): Filing documents URL (the `DocumentsUrl` of a search result)

**Returns:** CIK as text (`CIK: <cik>`). Structured content: `documentsUrl`, `cik`.

**Example:**

```json
{
  "documentsUrl": "https://www.sec.gov/Archives/edgar/data/320193/000032019323000077/0000320193-23-000077-index.htm"
}
```

---

### 12. `get_document_format_files`

Get all document format files (HTML, XBRL, etc.) from a filing.

**Parameters:**

- `documentsUrl` (string, required): Filing documents URL (the `DocumentsUrl` of a search result)

**Returns:** Document files with URLs, sizes and descriptions. Structured content: `totalFiles` and `files` (`sequence`, `description`, `documentType`, `documentName`, `url`, `sizeKB`).

**File Types:**

- Primary documents (10-K, 10-Q, 8-K HTML/XML)
- XBRL instance documents
- Exhibits
- Supporting documents

**Example:**

```json
{
  "documentsUrl": "https://www.sec.gov/Archives/edgar/data/320193/000032019323000077/0000320193-23-000077-index.htm"
}
```

---

### 13. `get_data_files`

Get structured data files (XML, JSON, XBRL) from a filing.

**Parameters:**

- `documentsUrl` (string, required): Filing documents URL (the `DocumentsUrl` of a search result)

**Returns:** Data files for programmatic access. Structured content: `totalFiles` and `files` (same fields as `get_document_format_files`).

**Data File Types:**

- XBRL data files (.xml)
- Financial statements in iXBRL
- Company data in JSON format
- Schema and taxonomy files

**Example:**

```json
{
  "documentsUrl": "https://www.sec.gov/Archives/edgar/data/320193/000032019323000077/0000320193-23-000077-index.htm"
}
```

---

### 14. `get_filing_document`

Download the complete content of a SEC filing document in markdown or HTML format.

**Parameters:**

- `accessionNumber` (string, required): Filing accession number (format: 0000000000-00-000000)
- `tickerOrCik` (string, optional): Company ticker symbol or CIK to help locate the filing
- `format` (string, optional): Output format - 'markdown' (default, clean text) or 'html' (raw HTML)

**Returns:** Filing content in the requested format as text. Structured content: `accessionNumber`, `format`, `truncated` and `content` (the same text).

**Warning:** Filings can be very large (10-50MB for 10-K forms). For targeted analysis, use `preview_filing_sections` and `get_filing_sections` instead.

**Example:**

```json
{
  "accessionNumber": "0000320193-23-000077",
  "tickerOrCik": "AAPL",
  "format": "markdown"
}
```

---

### 15. `preview_filing_sections`

Preview all available sections in a SEC filing WITHOUT retrieving full content. Returns section IDs, titles, and brief snippets.

**CRITICAL:** This does NOT return full section content - only headers and previews. Use this FIRST to discover what sections are available, then call `get_filing_sections` with the anchor IDs to retrieve actual full content.

**Parameters:**

- `accessionNumber` (string, required): Filing accession number
- `tickerOrCik` (string, optional): Company ticker symbol or CIK

**Returns:** Table of contents with section IDs, titles and brief snippets. Structured content: `totalSections` and `sections` (`anchorId`, `title`, `preview`).

**Workflow:**

1. Call `preview_filing_sections` to see available sections
2. Identify which anchor IDs contain information you need
3. Call `get_filing_sections` with those anchor IDs to get full content

**Example:**

```json
{
  "accessionNumber": "0000320193-23-000077",
  "tickerOrCik": "AAPL"
}
```

**Example Response:**

```json
{
  "TotalSections": 5,
  "Sections": [
    {
      "AnchorId": "part_i",
      "Title": "PART I",
      "Preview": "Item 1. Business Apple Inc. designs..."
    },
    {
      "AnchorId": "item_1a_risk_factors",
      "Title": "ITEM 1A. RISK FACTORS",
      "Preview": "Investing in our securities involves risk..."
    }
  ]
}
```

---

### 16. `get_filing_sections`

Retrieve FULL CONTENT of specific filing sections by anchor IDs in clean markdown format by default.

**IMPORTANT:** You must call `preview_filing_sections` first to get the anchor IDs. This tool retrieves actual section content based on the IDs you provide.

**Parameters:**

- `accessionNumber` (string, required): Filing accession number
- `anchorIds` (array of strings, required): List of section IDs to retrieve (from `preview_filing_sections`)
- `tickerOrCik` (string, optional): Company ticker symbol or CIK
- `merge` (boolean, optional): If true, combines all sections into single content block. If false, returns sections separately.
- `format` (string, optional): Output format - 'markdown' (default) or 'html'

**Returns:** Full content of the specified sections (a JSON array, or merged text with `merge`). Structured content is always an object: `accessionNumber`, `merged`, `mergedContent` and `sections` (`anchorId`, `title`, `content`).

**Use Cases:**

- Extract specific sections for analysis (e.g., Risk Factors, MD&A)
- Retrieve multiple related sections
- Get merged content from multiple sections
- Access raw HTML sections if needed

**Example:**

```json
{
  "accessionNumber": "0000320193-23-000077",
  "anchorIds": ["item_1a_risk_factors", "item_7_managements_discussion_analysis"],
  "merge": true,
  "format": "markdown"
}
```

---

## 🗂️ Filing Index, Ownership and Full-Text Search Tools (5 tools)

Added in 2.3.0. All five return structured content.

### 17. `get_filing_index`

List every file in a filing's EDGAR directory.

**Parameters:**

- `cik` (integer, required): CIK of the filer
- `accessionNumber` (string, required): Filing accession number

**Returns:** `directoryName`, `parentDirectory` and `items` (`name`, `type`, `size`, `lastModified`, `url`).

---

### 18. `get_daily_index`

List all filings made on one day from the EDGAR daily index.

**Parameters:**

- `date` (string, required): `yyyy-MM-dd`; anything else returns `Error: date must be yyyy-MM-dd.`
- `formType` (string, optional): Only this form type; default all
- `maxResults` (integer, optional): 1-1000 (clamped), default 100

**Returns:** `date`, `totalEntries` (before truncation), `truncated` and `entries` (`cik`, `companyName`, `formType`, `dateFiled`, `accessionNumber`, `url`).

---

### 19. `get_insider_transactions`

Parse a Form 3, 4 or 5 insider ownership filing.

**Parameters:**

- `cik` (integer, required): CIK the filing is stored under
- `accessionNumber` (string, required): Filing accession number

**Returns:** `issuer`, `reportingOwners`, `nonDerivativeTransactions`, `nonDerivativeHoldings`, `derivativeTransactions`, `derivativeHoldings`, `footnotes`, `remarks`, `accessionNumber` and `sourceUrl`.

---

### 20. `get_13f_holdings`

Parse a Form 13F-HR institutional holdings report.

**Parameters:**

- `cik` (integer, required): CIK of the filing manager
- `accessionNumber` (string, required): Filing accession number
- `maxHoldings` (integer, optional): 1-5000 (clamped), default 200

**Returns:** report cover fields (`formType`, `periodOfReport`, `filingManagerName`, `filerCik`, `isAmendment`, `amendmentType`, `tableEntryTotal`, `tableValueTotal`), `totalHoldings`, `truncated`, `valueUnitNote` (values are in whole dollars for filings made on or after 2023-01-03 and in thousands of dollars for earlier filings; the filing date decides, not the period) and `holdings`.

---

### 21. `search_full_text`

Search the text of EDGAR filings. Uses an undocumented SEC endpoint that may change without notice.

**Parameters:**

- `query` (string, required): Search phrase
- `forms` (string, optional): Comma-separated form types; default all
- `startDate`, `endDate` (string, optional): `yyyy-MM-dd`; default unbounded
- `ciks` (string, optional): Comma-separated CIKs; default all filers
- `from` (integer, optional): Result offset, default 0

**Returns:** `totalHits`, `totalRelation`, `from`, `nextFrom` and `hits`. Invalid dates or CIKs return an `Error:` result.

---

## Structured output

Every tool returns `structuredContent` and declares an `outputSchema` (camelCase property names) in addition to its text content block. The text block is unchanged from 2.2, so existing clients keep working. The fields of each tool are listed under its **Returns** entry.

## Tool annotations

Every tool declares a `title` and the MCP behavior hints `readOnlyHint: true`, `destructiveHint: false` and `idempotentHint: true`. `openWorldHint` is `true` for tools that call SEC EDGAR and `false` for `list_common_concepts` and `list_common_form_types`, which return static data.

Failures are returned as MCP error results (`isError: true`) whose text contains `Error: …`. The SDK adds `An error occurred invoking '<tool>': ` in front of the message. Cancellation is not reported as a tool error.

When SEC denies access, tools return an error result with this text: either to set `EDGAR_APP_NAME` / `EDGAR_EMAIL` (undeclared automated tool), or the time until which the client is rate-limited.

---

## 🔧 Configuration

The MCP server requires SEC EDGAR configuration via environment variables. `EDGAR_EMAIL` is required: without it the server prints a configuration error and exits with code 1.

```bash
# Required
EDGAR_EMAIL="your.name@your-domain.com"   # Contact email sent in the SEC User-Agent

# Optional
EDGAR_APP_NAME="Your App Name"            # default: Moedim.Edgar.Mcp
EDGAR_APP_VERSION="1.0.0"                 # default: the server version
EDGAR_MAX_REQUESTS_PER_SECOND=8           # Max SEC requests per second (default: 8, range: 1-10)
EDGAR_MAX_RETRY_COUNT=3                   # Max retry attempts (default: 3, range: 0-10)
```

## 🚀 Usage Examples

### Example 1: Analyze Company Financials

```
1. get_cik_from_symbol(symbol: "AAPL")
2. get_company_facts(cik: 320193)
3. get_company_concept(cik: 320193, tag: "Revenues")
```

### Example 2: Find Recent Quarterly Reports

```
1. search_company_filings(symbol: "MSFT", formType: "10-Q")
2. get_filing_details(documentsUrl: "...")
3. get_data_files(documentsUrl: "...")
```

### Example 3: Track Latest Company Activity

```
1. search_company_filings(symbol: "TSLA", formType: "8-K", maxResults: 20)
2. Page with get_next_filings_page(cursor: NextCursor) if HasMore
3. get_filing_details for interesting filings
```

### Example 4: Extract Specific Filing Sections (NEW)

```
1. preview_filing_sections(accessionNumber: "0000320193-23-000077")
2. Review available sections and their anchor IDs
3. get_filing_sections(accessionNumber: "0000320193-23-000077",
                       anchorIds: ["item_1a_risk_factors", "item_7_managements_discussion_analysis"],
                       merge: true)
4. Analyze the extracted sections
```

### Example 5: Download Complete Filing as Markdown (NEW)

```
1. get_filing_document(accessionNumber: "0000320193-23-000077", format: "markdown")
2. Process clean markdown text with LLM
```

## 📋 Common Financial Concepts

### Income Statement

- `Revenues` - Total revenue
- `NetIncomeLoss` - Net income/loss
- `OperatingIncomeLoss` - Operating income
- `GrossProfit` - Gross profit
- `CostOfRevenue` - Cost of goods sold

### Balance Sheet

- `Assets` - Total assets
- `Liabilities` - Total liabilities
- `StockholdersEquity` - Shareholders equity
- `AssetsCurrent` - Current assets
- `LiabilitiesCurrent` - Current liabilities

### Cash Flow

- `NetCashProvidedByUsedInOperatingActivities` - Operating cash flow
- `NetCashProvidedByUsedInInvestingActivities` - Investing cash flow
- `NetCashProvidedByUsedInFinancingActivities` - Financing cash flow

### Per Share Metrics

- `EarningsPerShareBasic` - Basic EPS
- `EarningsPerShareDiluted` - Diluted EPS
- `CommonStockSharesOutstanding` - Shares outstanding

## 📝 Common SEC Forms

- **10-K**: Annual report with comprehensive financial information
- **10-Q**: Quarterly report with unaudited financial statements
- **8-K**: Current events report (acquisitions, executive changes, etc.)
- **DEF 14A**: Proxy statement for shareholder meetings
- **S-1**: Initial registration for new securities
- **S-3**: Simplified registration for seasoned issuers
- **4**: Insider trading report
- **13F**: Institutional investment manager holdings
- **144**: Notice of proposed sale of securities

## 🔗 Related Resources

- [SEC EDGAR API Documentation](https://www.sec.gov/edgar/sec-api-documentation)
- [XBRL US GAAP Taxonomy](https://xbrl.us/xbrl-taxonomy/2024-us-gaap/)
- [Model Context Protocol](https://modelcontextprotocol.io/)

---

# Prompts

The MCP server provides 6 pre-built prompts that guide LLMs through structured financial analysis workflows. These prompts automatically chain together the appropriate tools to accomplish complex analysis tasks.

## Analysis Workflows

### 1. `comprehensive-company-analysis`

**Purpose:** Complete company analysis covering financial performance, risks, strategy, and operations.

**Parameters:**
- `ticker` (string, required): Company ticker symbol
- `focusAreas` (string, optional): Areas to focus on (default: "financial performance, risks, strategy, operations")
- `timePeriod` (string, optional): Time period to analyze (default: "latest")

**Workflow:**
1. Retrieves company facts and basic information
2. Gathers relevant filings (10-K, 10-Q, 8-K)
3. Previews and extracts targeted sections
4. Analyzes trends across multiple periods
5. Synthesizes findings into structured report

**Output:** Structured report with summary, findings table, and actionable implications with citations.

**Example Usage:**
```
Use comprehensive-company-analysis prompt for AAPL focusing on "growth strategy, competitive risks"
```

---

### 2. `business-value-assessment`

**Purpose:** Four-lens viability assessment (Growth, Efficiency, Resilience, Technology) with GREEN/YELLOW/RED scorecard.

**Parameters:**
- `ticker` (string, required): Company ticker symbol
- `formType` (string, optional): Filing type to analyze (default: "10-Q")
- `compareToPeriodsAgo` (string, optional): Number of periods to compare (default: "4")

**Workflow:**
1. Gathers filings for trend comparison
2. Extracts MD&A, financial statements, risk factors
3. Builds metrics dashboard
4. Assesses viability across four lenses
5. Generates color-coded scorecard

**Four Lenses:**
- **Growth**: Revenue trends, diversification, customer base
- **Efficiency**: Margins, cost structure, working capital
- **Resilience**: Liquidity, leverage, free cash flow
- **Technology**: R&D investment, innovation, competitive moat

**Output:** Summary verdict, metrics table with trend indicators, scorecard with justifications, and flagged issues.

**Example Usage:**
```
Use business-value-assessment prompt for MSFT with 10-K filings comparing 3 periods
```

---

### 3. `compare-peers`

**Purpose:** Multi-company comparison with differentiator matrix.

**Parameters:**
- `tickers` (string, required): Comma-separated list of ticker symbols
- `comparisonFocus` (string, optional): Focus areas for comparison (default: "all")
- `formType` (string, optional): Filing type to use (default: "10-K")

**Workflow:**
1. Retrieves company facts for all tickers
2. Gathers aligned filings
3. Extracts parallel sections (business, risks, financials, MD&A)
4. Builds comparison matrix
5. Identifies differentiators

**Output:** Summary of leaders/laggards, comparison table with key metrics, and insights on differentiators.

**Example Usage:**
```
Use compare-peers prompt for "AAPL,MSFT,GOOGL" focusing on "innovation and profitability"
```

---

### 4. `query-filing`

**Purpose:** Extract specific information from a filing using intelligent section matching.

**Parameters:**
- `ticker` (string, required): Company ticker symbol
- `accessionNumber` (string, required): Filing accession number
- `query` (string, required): What information to extract

**Workflow:**
1. Previews available sections
2. Matches query to relevant sections intelligently
3. Retrieves matched section content
4. Scans for specific query details

**Section Matching:**
- Financials → Item 8/Financial Statements
- Risks → Item 1A/Risk Factors
- Business → Item 1
- Performance → MD&A/Item 7
- Legal → Item 3

**Output:** Direct answer with supporting quotes and citations.

**Example Usage:**
```
Use query-filing prompt for TSLA filing 0001318605-24-000008 asking "What are the main supply chain risks?"
```

---

### 5. `track-changes`

**Purpose:** Monitor how specific disclosure sections evolve across multiple periods with implication scoring.

**Parameters:**
- `ticker` (string, required): Company ticker symbol
- `sectionFocus` (string, required): Section to track (e.g., "Risk Factors", "MD&A")
- `formType` (string, optional): Filing type (default: "10-K")
- `periods` (string, optional): Number of periods to track (default: "3")

**Workflow:**
1. Gathers historical filings
2. Extracts target sections from each period
3. Performs chronological comparison
4. Scores implications (+1/0/-1)
5. Identifies trends

**Output:** Timeline table with changes, implications, and scores, plus summary of evolution.

**Example Usage:**
```
Use track-changes prompt for NVDA tracking "Risk Factors" in 10-K over 4 periods
```

---

### 6. `discover-filings`

**Purpose:** Discover relevant filings based on search criteria using strategy-based selection.

**Parameters:**
- `searchGoal` (string, required): What you're trying to find
- `tickers` (string, optional): Target companies (if known)

**Workflow:**
1. Defines search criteria (companies, forms, dates, limits)
2. Selects appropriate search tool(s)
3. Executes search strategy
4. Filters by relevance
5. Prepares for content extraction

**Available Strategies:**
- Specific company recent filings → `search_company_filings`
- Latest across market → `get_latest_filings`

**Output:** Search strategy execution with filtered results and next steps.

**Example Usage:**
```
Use discover-filings prompt to find "recent cybersecurity incident disclosures in tech sector"
```

---

## Using Prompts

Prompts are invoked through your MCP client (e.g., Claude Desktop, VS Code Copilot). The LLM will:

1. Understand the analysis goal from your request
2. Select the appropriate prompt template
3. Execute the structured workflow
4. Chain together the necessary tools
5. Present findings in the specified format

**Benefits:**
- Consistent analysis methodology
- Automatic tool chaining
- Structured outputs
- Best practices built-in
- Reduces need for prompt engineering

---

## 🔗 Related Resources

- [SEC EDGAR API Documentation](https://www.sec.gov/edgar/sec-api-documentation)
- [XBRL US GAAP Taxonomy](https://xbrl.us/xbrl-taxonomy/2024-us-gaap/)
- [Model Context Protocol](https://modelcontextprotocol.io/)
