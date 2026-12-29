using System.IO.Pipelines;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Moedim.Edgar.Mcp.Tools;
using Moedim.Edgar.Models.Data;
using Moedim.Edgar.Models.Fillings;
using Moedim.Edgar.Services;

namespace Moedim.Edgar.Mcp.UnitTests.Tools;

/// <summary>Structured output of the 16 original tools through the real MCP SDK (in-memory client/server).</summary>
public class StructuredOutputTests : IAsyncLifetime
{
    private static readonly string[] AllTools =
    [
        "get_cik_from_symbol", "get_company_facts", "get_company_concept", "get_frame", "list_common_concepts",
        "search_company_filings", "get_latest_filings", "get_next_filings_page", "list_common_form_types",
        "get_filing_details", "get_cik_from_filing", "get_document_format_files", "get_data_files",
        "get_filing_document", "preview_filing_sections", "get_filing_sections"
    ];

    private readonly Mock<IFramesService> _frames = new();
    private readonly Mock<ICompanyLookupService> _lookup = new();
    private readonly Mock<IEdgarSearchService> _search = new();
    private readonly Mock<IFilingDetailsService> _details = new();
    private readonly Mock<IEdgarLatestFilingsService> _latest = new();
    private IHost? _host;
    private McpClient? _client;

    public async Task InitializeAsync()
    {
        var c2s = new Pipe();
        var s2c = new Pipe();
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddSingleton(_frames.Object);
        builder.Services.AddSingleton(Mock.Of<ICompanyFactsService>());
        builder.Services.AddSingleton(Mock.Of<ICompanyConceptService>());
        builder.Services.AddSingleton(_lookup.Object);
        builder.Services.AddSingleton(_search.Object);
        builder.Services.AddSingleton(_latest.Object);
        builder.Services.AddSingleton(_details.Object);
        builder.Services.AddMcpServer()
            .WithStreamServerTransport(c2s.Reader.AsStream(), s2c.Writer.AsStream())
            .WithTools<CompanyDataTools>()
            .WithTools<FilingSearchTools>()
            .WithTools<FilingDetailsTools>();
        _host = builder.Build();
        await _host.StartAsync();
        _client = await McpClient.CreateAsync(new StreamClientTransport(c2s.Writer.AsStream(), s2c.Reader.AsStream()));
    }

    public async Task DisposeAsync()
    {
        if (_client is not null) await _client.DisposeAsync();
        if (_host is not null)
        {
            await _host.StopAsync();
            _host.Dispose();
        }
    }

    private static string Lit(string lf) => lf.Replace("\n", Environment.NewLine);

    private static string Text(CallToolResult r) => r.Content.OfType<TextContentBlock>().Single().Text;

    private static string[] Camel(JsonElement obj) => obj.EnumerateObject().Select(p => p.Name).ToArray();

    private static string[] CamelOfText(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.EnumerateObject()
            .Select(p => JsonNamingPolicy.CamelCase.ConvertName(p.Name)).ToArray();
    }

    private async Task<Dictionary<string, JsonElement>> ListSchemas()
    {
        var tools = await _client!.ListToolsAsync();
        return tools.ToDictionary(t => t.Name, t => t.ProtocolTool.OutputSchema ?? default);
    }

    [Fact]
    public async Task ListTools_AllSixteenExistingTools_DeclareObjectOutputSchema()
    {
        var schemas = await ListSchemas();

        foreach (var name in AllTools)
        {
            schemas.Should().ContainKey(name);
            var schema = schemas[name];
            schema.ValueKind.Should().Be(JsonValueKind.Object, name);
            schema.GetProperty("type").GetString().Should().Be("object", name);
            schema.TryGetProperty("properties", out _).Should().BeTrue(name);
        }
    }

    [Fact]
    public async Task GetFrame_Success_StructuredPropertiesMatchSchemaAndText()
    {
        _frames.Setup(f => f.GetFrameAsync("us-gaap", "Assets", "USD", FramePeriod.Annual(2023), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FrameQuery { Taxonomy = "us-gaap", Tag = "Assets", Uom = "USD", Ccp = "CY2023", Pts = 0 });
        var schemas = await ListSchemas();

        var result = await _client!.CallToolAsync("get_frame",
            new Dictionary<string, object?> { ["tag"] = "Assets", ["year"] = 2023 });

        result.StructuredContent.Should().NotBeNull();
        var structured = result.StructuredContent!.Value;
        structured.ValueKind.Should().Be(JsonValueKind.Object);
        Camel(structured).Should().BeEquivalentTo(CamelOfText(Text(result)));
        schemas["get_frame"].GetProperty("properties").EnumerateObject().Select(p => p.Name)
            .Should().BeEquivalentTo(Camel(structured));
        Text(result).Should().Be(
            "{\n  \"Taxonomy\": \"us-gaap\",\n  \"Tag\": \"Assets\",\n  \"Unit\": \"USD\",\n  \"Period\": \"CY2023\",\n  \"Label\": null,\n  \"Count\": 0,\n  \"Data\": []\n}"
                .Replace("\n", Environment.NewLine));
    }

    [Fact]
    public async Task ListCommonFormTypes_Success_StructuredPropertiesMatchTextGroups()
    {
        var schemas = await ListSchemas();

        var result = await _client!.CallToolAsync("list_common_form_types");

        var structured = result.StructuredContent!.Value;
        Camel(structured).Should().BeEquivalentTo(CamelOfText(Text(result)));
        schemas["list_common_form_types"].GetProperty("properties").EnumerateObject().Select(p => p.Name)
            .Should().BeEquivalentTo(Camel(structured));
        Text(result).Should().Contain("\"AnnualReports\": [").And.Contain("\"Form\": \"10-K\"");
    }

    [Fact]
    public async Task GetFilingSections_Success_StructuredIsObjectAndTextStaysArray()
    {
        _details.Setup(d => d.GetFilingSectionsAsync("0001-23-000001", It.IsAny<FilingSectionsRequest>(), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FilingSectionsResult
            {
                Sections = [new HtmlSlice { AnchorTargetId = "a1", Label = "Item 1", Content = "body" }]
            });
        var schemas = await ListSchemas();

        var result = await _client!.CallToolAsync("get_filing_sections",
            new Dictionary<string, object?> { ["accessionNumber"] = "0001-23-000001", ["anchorIds"] = new[] { "a1" } });

        var structured = result.StructuredContent!.Value;
        structured.ValueKind.Should().Be(JsonValueKind.Object);
        schemas["get_filing_sections"].GetProperty("properties").EnumerateObject().Select(p => p.Name)
            .Should().BeEquivalentTo(Camel(structured));
        structured.GetProperty("sections")[0].GetProperty("anchorId").GetString().Should().Be("a1");
        var text = Text(result);
        text.Should().Be(Lit("[\n  {\n    \"AnchorId\": \"a1\",\n    \"Title\": \"Item 1\",\n    \"Content\": \"body\"\n  }\n]"));
    }

    [Fact]
    public async Task GetCikFromSymbol_Success_TextVerbatimAndStructuredCarriesInputs()
    {
        _lookup.Setup(l => l.GetCikFromSymbolAsync("AAPL", It.IsAny<CancellationToken>())).ReturnsAsync("0000320193");
        var schemas = await ListSchemas();

        var result = await _client!.CallToolAsync("get_cik_from_symbol", new Dictionary<string, object?> { ["symbol"] = "AAPL" });

        Text(result).Should().Be("CIK for AAPL: 0000320193");
        var structured = result.StructuredContent!.Value;
        Camel(structured).Should().BeEquivalentTo(["symbol", "cik"]);
        schemas["get_cik_from_symbol"].GetProperty("properties").EnumerateObject().Select(p => p.Name)
            .Should().BeEquivalentTo(Camel(structured));
    }

    [Fact]
    public async Task GetCikFromSymbol_ServiceFails_IsErrorWithoutStructuredContent()
    {
        _lookup.Setup(l => l.GetCikFromSymbolAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("boom"));

        var result = await _client!.CallToolAsync("get_cik_from_symbol", new Dictionary<string, object?> { ["symbol"] = "X" });

        result.IsError.Should().BeTrue();
        result.StructuredContent.Should().BeNull();
        Text(result).Should().Contain("Error: Failed to lookup CIK for X");
    }

    [Fact]
    public async Task GetLatestFilings_OneResult_TextMatchesPre23Literal()
    {
        _latest.Setup(l => l.SearchAsync(It.IsAny<EdgarLatestFilingsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new EdgarLatestFilingResult
            {
                EntityTitle = "Acme", EntityCik = 123, Filing = "8-K", FilingDate = new DateTime(2024, 1, 2),
                Description = "d", DocumentsUrl = "https://x/d"
            }]);

        var result = await _client!.CallToolAsync("get_latest_filings");

        Text(result).Should().Be(Lit("{\n  \"ResultCount\": 1,\n  \"Filings\": [\n    {\n      \"CompanyName\": \"Acme\",\n      \"CIK\": 123,\n      \"FormType\": \"8-K\",\n      \"FilingDate\": \"2024-01-02T00:00:00\",\n      \"Description\": \"d\",\n      \"DocumentsUrl\": \"https://x/d\"\n    }\n  ]\n}"));
        result.StructuredContent!.Value.GetProperty("filings")[0].GetProperty("cik").GetInt64().Should().Be(123);
    }

    [Fact]
    public async Task SearchCompanyFilings_OneResult_TextMatchesPre23Literal()
    {
        _search.Setup(x => x.SearchAsync(It.IsAny<EdgarSearchQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EdgarSearchResponse
            {
                Results = [new EdgarSearchResult
                {
                    Filing = "10-K", FilingDate = new DateTime(2024, 1, 2), Description = "d", AccessionNumber = "0001-24-000001",
                    DocumentsUrl = "https://x/d", PrimaryDocumentUrl = "https://x/p", InteractiveDataUrl = "https://x/i",
                    Items = ["2.02"], IsXbrl = true
                }]
            });

        var result = await _client!.CallToolAsync("search_company_filings", new Dictionary<string, object?> { ["symbol"] = "AAPL" });

        Text(result).Should().Be(Lit("{\n  \"TotalResults\": 1,\n  \"HasMore\": false,\n  \"NextCursor\": null,\n  \"Filings\": [\n    {\n      \"FormType\": \"10-K\",\n      \"FilingDate\": \"2024-01-02T00:00:00\",\n      \"Description\": \"d\",\n      \"AccessionNumber\": \"0001-24-000001\",\n      \"DocumentsUrl\": \"https://x/d\",\n      \"PrimaryDocumentUrl\": \"https://x/p\",\n      \"InteractiveDataUrl\": \"https://x/i\",\n      \"Items\": [\n        \"2.02\"\n      ],\n      \"IsXbrl\": true\n    }\n  ]\n}"));
        result.StructuredContent!.Value.GetProperty("filings")[0].GetProperty("isXbrl").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task GetDocumentFormatFiles_OneFile_TextMatchesPre23Literal()
    {
        _details.Setup(d => d.GetDocumentFormatFilesAsync("https://x/docs", It.IsAny<CancellationToken>()))
            .ReturnsAsync([new FilingDocument { Sequence = 1, Description = "d", DocumentType = "10-K", DocumentName = "a.htm", Url = "https://x/a.htm", Size = 2048 }]);

        var result = await _client!.CallToolAsync("get_document_format_files", new Dictionary<string, object?> { ["documentsUrl"] = "https://x/docs" });

        Text(result).Should().Be(Lit("{\n  \"TotalFiles\": 1,\n  \"Files\": [\n    {\n      \"Sequence\": 1,\n      \"Description\": \"d\",\n      \"DocumentType\": \"10-K\",\n      \"DocumentName\": \"a.htm\",\n      \"Url\": \"https://x/a.htm\",\n      \"SizeKB\": 2\n    }\n  ]\n}"));
        result.StructuredContent!.Value.GetProperty("files")[0].GetProperty("sizeKB").GetInt32().Should().Be(2);
    }
}
