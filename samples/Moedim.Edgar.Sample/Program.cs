using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Moedim.Edgar.Client;
using Moedim.Edgar.Services;
using Moedim.Edgar.Models.Fillings;
using Moedim.Edgar.Models.Search;

var host = Host.CreateDefaultBuilder(args)
    // The sample reports errors itself, so library and HTTP pipeline logs are turned off.
    .ConfigureLogging(logging => logging.ClearProviders())
    .ConfigureServices((context, services) =>
    {
        services.AddSecEdgar(options =>
        {
            options.AppName = "Moedim.Edgar.CLI";
            options.AppVersion = "1.0.0";
            options.Email = "cli@example.com";
            options.MaxRetryCount = 3;
            options.MaxRequestsPerSecond = 8; // SEC fair access ceiling is 10 req/s
        });
    })
    .Build();

// Create a scope to resolve services
using var scope = host.Services.CreateScope();
var companyLookupService = scope.ServiceProvider.GetRequiredService<ICompanyLookupService>();
var companyFactsService = scope.ServiceProvider.GetRequiredService<ICompanyFactsService>();
var companyConceptService = scope.ServiceProvider.GetRequiredService<ICompanyConceptService>();
var edgarSearchService = scope.ServiceProvider.GetRequiredService<IEdgarSearchService>();
var latestFilingsService = scope.ServiceProvider.GetRequiredService<IEdgarLatestFilingsService>();
var filingDetailsService = scope.ServiceProvider.GetRequiredService<IFilingDetailsService>();
var filingIndexService = scope.ServiceProvider.GetRequiredService<IFilingIndexService>();
var ownershipService = scope.ServiceProvider.GetRequiredService<IOwnershipService>();
var thirteenFService = scope.ServiceProvider.GetRequiredService<IThirteenFService>();
var fullTextSearchService = scope.ServiceProvider.GetRequiredService<IFullTextSearchService>();

// Parse command line arguments
if (args.Length == 0)
{
    Console.WriteLine("Moedim Edgar CLI - SEC Filing Service");
    Console.WriteLine();
    Console.WriteLine("Usage:");
    Console.WriteLine("  edgar-cli company <ticker|cik>              Get company information (CIK lookup)");
    Console.WriteLine("  edgar-cli filings <ticker|cik> [form]       Get company filings (e.g., 10-K, 10-Q)");
    Console.WriteLine("  edgar-cli filing-details <url>              Get filing details from documents URL");
    Console.WriteLine("  edgar-cli facts <cik>                       Get all company facts");
    Console.WriteLine("  edgar-cli concept <cik> <tag>               Get specific concept data (e.g., Revenues, Assets)");
    Console.WriteLine("  edgar-cli latest [form]                     Get latest filings across all companies");
    Console.WriteLine("  edgar-cli filing-index <cik> <accession>    List the files of a filing folder");
    Console.WriteLine("  edgar-cli daily-index <yyyy-MM-dd> [form]   List filings of a day from the daily index");
    Console.WriteLine("  edgar-cli form4 <cik> <accession>           Parse a Form 3/4/5 ownership filing");
    Console.WriteLine("  edgar-cli 13f <cik> <accession>             Parse a 13F-HR report (first 10 holdings)");
    Console.WriteLine("  edgar-cli search <query> [forms]            Full-text search (forms comma separated)");
    Console.WriteLine();
    Console.WriteLine("Examples:");
    Console.WriteLine("  edgar-cli company AAPL");
    Console.WriteLine("  edgar-cli filings MSFT 10-K");
    Console.WriteLine("  edgar-cli facts 320193");
    Console.WriteLine("  edgar-cli concept 320193 Revenues");
    Console.WriteLine("  edgar-cli latest 10-K");
    Console.WriteLine("  edgar-cli daily-index 2024-10-31 10-K");
    Console.WriteLine("  edgar-cli search \"going concern\" 10-K,10-Q");
    return;
}

var command = args[0].ToLower();

try
{
    switch (command)
    {
        case "company":
            if (args.Length < 2)
            {
                Console.WriteLine("Error: Please provide a ticker or CIK");
                Environment.ExitCode = 1;
                return;
            }
            await GetCompanyInfo(companyLookupService, args[1]);
            break;

        case "filings":
            if (args.Length < 2)
            {
                Console.WriteLine("Error: Please provide a ticker or CIK");
                Environment.ExitCode = 1;
                return;
            }
            var formType = args.Length > 2 ? args[2] : null;
            await GetFilings(edgarSearchService, args[1], formType);
            break;

        case "filing-details":
            if (args.Length < 2)
            {
                Console.WriteLine("Error: Please provide a filing documents URL");
                Console.WriteLine("Usage: filing-details <documents-url>");
                Environment.ExitCode = 1;
                return;
            }
            await GetFilingDetails(filingDetailsService, args[1]);
            break;

        case "facts":
            if (args.Length < 2)
            {
                Console.WriteLine("Error: Please provide a CIK");
                Console.WriteLine("Usage: facts <cik>");
                Console.WriteLine("Example: facts 320193");
                Environment.ExitCode = 1;
                return;
            }
            if (!int.TryParse(args[1], out var factsCik))
            {
                Console.WriteLine("Error: CIK must be a number");
                Environment.ExitCode = 1;
                return;
            }
            await GetCompanyFacts(companyFactsService, factsCik);
            break;

        case "concept":
            if (args.Length < 3)
            {
                Console.WriteLine("Error: Please provide CIK and concept tag");
                Console.WriteLine("Usage: concept <cik> <tag>");
                Console.WriteLine("Example: concept 320193 Revenues");
                Environment.ExitCode = 1;
                return;
            }
            if (!int.TryParse(args[1], out var conceptCik))
            {
                Console.WriteLine("Error: CIK must be a number");
                Environment.ExitCode = 1;
                return;
            }
            await GetCompanyConcept(companyConceptService, conceptCik, args[2]);
            break;

        case "latest":
            var latestFormType = args.Length > 1 ? args[1] : null;
            await GetLatestFilings(latestFilingsService, latestFormType);
            break;

        case "filing-index":
        case "form4":
        case "13f":
            if (args.Length < 3 || !long.TryParse(args[1], out var filingCik))
            {
                Console.WriteLine($"Usage: {command} <cik> <accession>");
                Environment.ExitCode = 1;
                return;
            }
            if (command == "filing-index")
                await GetFilingIndex(filingIndexService, filingCik, args[2]);
            else if (command == "form4")
                await GetOwnership(ownershipService, filingCik, args[2]);
            else
                await GetThirteenF(thirteenFService, filingCik, args[2]);
            break;

        case "daily-index":
            if (args.Length < 2 || !DateOnly.TryParse(args[1], out var indexDate))
            {
                Console.WriteLine("Usage: daily-index <yyyy-MM-dd> [form]");
                Environment.ExitCode = 1;
                return;
            }
            await GetDailyIndex(filingIndexService, indexDate, args.Length > 2 ? args[2] : null);
            break;

        case "search":
            if (args.Length < 2)
            {
                Console.WriteLine("Usage: search <query> [forms]");
                Environment.ExitCode = 1;
                return;
            }
            await SearchFullText(fullTextSearchService, args[1], args.Length > 2 ? args[2] : null);
            break;

        default:
            Console.WriteLine($"Unknown command: {command}");
            Environment.ExitCode = 1;
            break;
    }
}
catch (SecEdgarAccessDeniedException ex)
{
    Environment.ExitCode = 1;
    Console.WriteLine($"SEC denied access: {ex.Message}");
    Console.WriteLine(ex.IsUndeclaredAutomatedTool
        ? "SEC classified this client as an undeclared automated tool. Set AppName, AppVersion and a real contact Email."
        : "Check that your contact Email is real and that you stay under 10 requests per second.");
    if (ex.BlockedUntil is { } blockedUntil)
        Console.WriteLine($"Do not retry before {blockedUntil:u}.");
}
catch (Exception ex)
{
    Environment.ExitCode = 1;
    Console.WriteLine($"Error: {ex.Message}");
}

static async Task GetCompanyInfo(ICompanyLookupService service, string tickerOrCik)
{
    Console.WriteLine($"Looking up company: {tickerOrCik}...");

    var company = await service.FindTickerAsync(tickerOrCik);

    if (company != null)
    {
        Console.WriteLine();
        Console.WriteLine($"Ticker: {company.Ticker}");
        Console.WriteLine($"Title: {company.Title}");
        Console.WriteLine($"CIK: {company.PaddedCik}");
        return;
    }

    // Not a known ticker: a numeric CIK is still accepted and zero-padded
    var cik = await service.GetCikFromSymbolAsync(tickerOrCik);

    if (string.IsNullOrEmpty(cik))
    {
        Console.WriteLine("Company not found");
        return;
    }

    Console.WriteLine();
    Console.WriteLine($"Symbol/Ticker: {tickerOrCik}");
    Console.WriteLine($"CIK: {cik}");
}

static async Task GetFilings(IEdgarSearchService service, string tickerOrCik, string? formType)
{
    var typeDesc = formType ?? "all types";
    Console.WriteLine($"Fetching {typeDesc} filings for {tickerOrCik}...");

    var query = new EdgarSearchQuery
    {
        Symbol = tickerOrCik,
        FilingType = formType,
        PageSize = 10
    };

    var response = await service.SearchAsync(query);

    if (response.Results == null || response.Results.Length == 0)
    {
        Console.WriteLine("No filings found");
        return;
    }

    PrintFilings("First page", response.Results);

    if (response.HasNextPage && response.NextCursor is { } cursor)
    {
        var nextPage = await service.NextPageAsync(cursor);
        PrintFilings("Next page", nextPage.Results ?? []);
    }

    Console.WriteLine("Streaming with SearchAllAsync (first 5 matches):");

    var count = 0;
    await foreach (var filing in service.SearchAllAsync(query))
    {
        Console.WriteLine($"  {filing.FilingDate:yyyy-MM-dd} {filing.Filing} {filing.AccessionNumber}");
        if (++count == 5)
            break;
    }
}

static void PrintFilings(string heading, IReadOnlyCollection<EdgarSearchResult> filings)
{
    Console.WriteLine();
    Console.WriteLine($"{heading}: {filings.Count} filing(s)");
    Console.WriteLine();

    foreach (var filing in filings)
    {
        Console.WriteLine($"Form: {filing.Filing}");
        Console.WriteLine($"  Filed: {filing.FilingDate:yyyy-MM-dd}");
        Console.WriteLine($"  Description: {filing.Description}");
        if (!string.IsNullOrEmpty(filing.DocumentsUrl))
            Console.WriteLine($"  URL: {filing.DocumentsUrl}");
        Console.WriteLine();
    }
}

static async Task GetFilingDetails(IFilingDetailsService service, string documentsUrl)
{
    Console.WriteLine($"Fetching filing details from {documentsUrl}...");

    var details = await service.GetFilingDetailsAsync(documentsUrl);

    if (details == null)
    {
        Console.WriteLine("Filing details not found");
        return;
    }

    Console.WriteLine();
    Console.WriteLine("Filing Details:");
    Console.WriteLine($"  Entity: {details.EntityName} (CIK: {details.EntityCik})");
    Console.WriteLine($"  Form Type: {details.Form}");
    Console.WriteLine($"  Accession: {details.AccessionNumberP1}-{details.AccessionNumberP2}-{details.AccessionNumberP3}");
    Console.WriteLine($"  Filing Date: {details.FilingDate:yyyy-MM-dd}");
    Console.WriteLine($"  Period of Report: {details.PeriodOfReport:yyyy-MM-dd}");
    Console.WriteLine($"  Accepted: {details.Accepted:yyyy-MM-dd HH:mm:ss}");
    Console.WriteLine();

    if (details.DocumentFormatFiles?.Length > 0)
    {
        Console.WriteLine($"Document Format Files ({details.DocumentFormatFiles.Length}):");
        foreach (var doc in details.DocumentFormatFiles.Take(10))
        {
            Console.WriteLine($"  [{doc.Sequence}] {doc.Description}");
            Console.WriteLine($"      File: {doc.DocumentName} ({doc.DocumentType}, {doc.Size:N0} bytes)");
        }
        Console.WriteLine();
    }

    if (details.DataFiles?.Length > 0)
    {
        Console.WriteLine($"Data Files ({details.DataFiles.Length}):");
        foreach (var file in details.DataFiles.Take(10))
        {
            Console.WriteLine($"  [{file.Sequence}] {file.Description}");
            Console.WriteLine($"      File: {file.DocumentName} ({file.DocumentType})");
        }
    }
}

static async Task GetCompanyFacts(ICompanyFactsService service, int cik)
{
    Console.WriteLine($"Fetching all facts for CIK {cik}...");

    var facts = await service.QueryAsync(cik);

    if (facts == null)
    {
        Console.WriteLine("No facts found");
        return;
    }

    Console.WriteLine();
    Console.WriteLine($"Entity: {facts.EntityName} (CIK: {facts.CIK})");
    Console.WriteLine($"Total Facts: {facts.Facts?.Length ?? 0}");
    Console.WriteLine();

    if (facts.Facts?.Length > 0)
    {
        Console.WriteLine("Sample Facts (first 20):");
        foreach (var fact in facts.Facts.Take(20))
        {
            var dataPointCount = fact.DataPoints?.Length ?? 0;
            Console.WriteLine($"  - {fact.Label ?? "N/A"}");
            Console.WriteLine($"    Tag: {fact.Tag}, Data Points: {dataPointCount}");

            if (dataPointCount > 0)
            {
                var recent = fact.DataPoints!.Where(dp => dp.Value != 0)
                    .OrderByDescending(dp => dp.Filed)
                    .FirstOrDefault();

                if (recent != null)
                {
                    Console.WriteLine($"    Latest: ${recent.Value:N0} (Period: {recent.End:yyyy-MM-dd})");
                }
            }
        }
    }
}

static async Task GetCompanyConcept(ICompanyConceptService service, int cik, string tag)
{
    Console.WriteLine($"Fetching {tag} for CIK {cik}...");

    var concept = await service.QueryAsync(cik, tag);

    if (concept?.Result == null)
    {
        Console.WriteLine($"Concept '{tag}' not found");
        return;
    }

    Console.WriteLine();
    Console.WriteLine($"Entity: {concept.EntityName} (CIK: {concept.CIK})");
    Console.WriteLine($"Concept: {concept.Result.Label} ({concept.Result.Tag})");
    Console.WriteLine($"Description: {concept.Result.Description}");
    Console.WriteLine($"Total Data Points: {concept.Result.DataPoints?.Length ?? 0}");
    Console.WriteLine();

    if (concept.Result.DataPoints?.Length > 0)
    {
        var recentPoints = concept.Result.DataPoints
            .Where(dp => dp.End != default && dp.Value != 0)
            .OrderByDescending(dp => dp.Filed)
            .Take(10);

        Console.WriteLine("Recent Filings:");
        foreach (var dp in recentPoints)
        {
            Console.WriteLine($"  Period: {dp.End:yyyy-MM-dd}");
            Console.WriteLine($"    Value: ${dp.Value:N0}");
            Console.WriteLine($"    Filed: {dp.Filed:yyyy-MM-dd}");
            Console.WriteLine($"    Form: {dp.FromForm}");
        }
    }
}

static async Task GetLatestFilings(IEdgarLatestFilingsService service, string? formType)
{
    var typeDesc = formType ?? "all forms";
    Console.WriteLine($"Fetching latest filings ({typeDesc})...");

    var query = new EdgarLatestFilingsQuery
    {
        FormType = formType,
        ResultsPerPage = EdgarSearchResultsPerPage.Entries40,
        OwnershipFilter = EdgarSearchOwnershipFilter.Exclude
    };

    var results = await service.SearchAsync(query);

    if (results == null || results.Length == 0)
    {
        Console.WriteLine("No filings found");
        return;
    }

    Console.WriteLine();
    Console.WriteLine($"Latest {results.Length} filing(s):");
    Console.WriteLine();

    foreach (var filing in results.Take(20))
    {
        Console.WriteLine($"Company: {filing.EntityTitle}");
        Console.WriteLine($"  CIK: {filing.EntityCik}");
        Console.WriteLine($"  Form: {filing.Filing}");
        Console.WriteLine($"  Filed: {filing.FilingDate:yyyy-MM-dd}");
        if (!string.IsNullOrEmpty(filing.Description))
            Console.WriteLine($"  Description: {filing.Description}");
        Console.WriteLine();
    }
}

static async Task GetFilingIndex(IFilingIndexService service, long cik, string accession)
{
    Console.WriteLine($"Fetching filing index for CIK {cik}, accession {accession}...");

    var index = await service.GetFilingIndexAsync(cik, accession);

    Console.WriteLine();
    Console.WriteLine($"Directory: {index.DirectoryName} ({index.Items.Count} item(s))");
    foreach (var item in index.Items.Take(20))
        Console.WriteLine($"  {item.Name} ({item.Type}, {item.Size?.ToString("N0") ?? "n/a"} bytes)");
}

static async Task GetDailyIndex(IFilingIndexService service, DateOnly date, string? formType)
{
    Console.WriteLine($"Fetching daily index for {date:yyyy-MM-dd} ({formType ?? "all forms"})...");

    var entries = await service.GetDailyIndexAsync(date, formType);

    Console.WriteLine();
    Console.WriteLine($"{entries.Count} filing(s). First 20:");
    foreach (var entry in entries.Take(20))
        Console.WriteLine($"  {entry.FormType,-8} {entry.CompanyName} (CIK {entry.Cik}) {entry.AccessionNumber}");
}

static async Task GetOwnership(IOwnershipService service, long cik, string accession)
{
    Console.WriteLine($"Fetching ownership document for CIK {cik}, accession {accession}...");

    var doc = await service.GetOwnershipDocumentAsync(cik, accession);

    Console.WriteLine();
    Console.WriteLine($"Form {doc.DocumentType}, period {doc.PeriodOfReport:yyyy-MM-dd}");
    Console.WriteLine($"Issuer: {doc.Issuer.Name} ({doc.Issuer.TradingSymbol}, CIK {doc.Issuer.Cik})");
    foreach (var owner in doc.ReportingOwners)
        Console.WriteLine($"Reporting owner: {owner.Name} {owner.OfficerTitle}");
    Console.WriteLine($"Non-derivative transactions: {doc.NonDerivativeTransactions.Count}, holdings: {doc.NonDerivativeHoldings.Count}");
    Console.WriteLine($"Derivative transactions: {doc.DerivativeTransactions.Count}, holdings: {doc.DerivativeHoldings.Count}");
    foreach (var t in doc.NonDerivativeTransactions.Take(10))
        Console.WriteLine($"  {t.TransactionDate:yyyy-MM-dd} {t.TransactionCode} {t.SecurityTitle}: {t.Shares:N0} @ {t.PricePerShare:N2}");
}

static async Task GetThirteenF(IThirteenFService service, long cik, string accession)
{
    Console.WriteLine($"Fetching 13F report for CIK {cik}, accession {accession}...");

    var report = await service.GetReportAsync(cik, accession);

    Console.WriteLine();
    Console.WriteLine($"{report.FormType} by {report.FilingManagerName}, period {report.PeriodOfReport:yyyy-MM-dd}");
    Console.WriteLine($"Holdings: {report.Holdings.Count}, total value: {report.TableValueTotal:N0}");
    foreach (var h in report.Holdings.Take(10))
        Console.WriteLine($"  {h.NameOfIssuer} ({h.Cusip}): {h.SharesOrPrincipalAmount:N0} {h.SharesOrPrincipalType}, value {h.Value:N0}");
}

static async Task SearchFullText(IFullTextSearchService service, string query, string? forms)
{
    Console.WriteLine($"Searching filings for \"{query}\"...");

    var result = await service.SearchAsync(new FullTextSearchQuery
    {
        Query = query,
        Forms = forms?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
    });

    Console.WriteLine();
    Console.WriteLine($"{result.TotalHits:N0} hit(s) ({result.TotalRelation}). First {result.Hits.Count}:");
    foreach (var hit in result.Hits.Take(20))
        Console.WriteLine($"  {hit.FilingDate:yyyy-MM-dd} {hit.FormType} {string.Join(", ", hit.DisplayNames)} {hit.Url}");
}
