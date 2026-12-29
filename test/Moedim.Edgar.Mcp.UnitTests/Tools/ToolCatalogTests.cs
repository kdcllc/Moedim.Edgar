using System.IO.Pipelines;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Moedim.Edgar.Mcp.Tools;
using Moedim.Edgar.Services;

namespace Moedim.Edgar.Mcp.UnitTests.Tools;

/// <summary>In-memory MCP client/server hosting all 21 tools with mocked services.</summary>
internal sealed class AllToolsHost : IAsyncDisposable
{
    public Mock<IFilingIndexService> FilingIndex { get; } = new();
    public Mock<IOwnershipService> Ownership { get; } = new();
    public Mock<IThirteenFService> ThirteenF { get; } = new();
    public Mock<IFullTextSearchService> FullText { get; } = new();
    public McpClient Client { get; private set; } = null!;
    private IHost _host = null!;

    public static async Task<AllToolsHost> StartAsync()
    {
        var h = new AllToolsHost();
        var c2s = new Pipe();
        var s2c = new Pipe();
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddSingleton(Mock.Of<IFramesService>());
        builder.Services.AddSingleton(Mock.Of<ICompanyFactsService>());
        builder.Services.AddSingleton(Mock.Of<ICompanyConceptService>());
        builder.Services.AddSingleton(Mock.Of<ICompanyLookupService>());
        builder.Services.AddSingleton(Mock.Of<IEdgarSearchService>());
        builder.Services.AddSingleton(Mock.Of<IEdgarLatestFilingsService>());
        builder.Services.AddSingleton(Mock.Of<IFilingDetailsService>());
        builder.Services.AddSingleton(h.FilingIndex.Object);
        builder.Services.AddSingleton(h.Ownership.Object);
        builder.Services.AddSingleton(h.ThirteenF.Object);
        builder.Services.AddSingleton(h.FullText.Object);
        builder.Services.AddMcpServer()
            .WithStreamServerTransport(c2s.Reader.AsStream(), s2c.Writer.AsStream())
            .WithTools<CompanyDataTools>()
            .WithTools<FilingSearchTools>()
            .WithTools<FilingDetailsTools>()
            .WithTools<FilingIndexTools>()
            .WithTools<OwnershipTools>()
            .WithTools<FullTextSearchTools>();
        h._host = builder.Build();
        await h._host.StartAsync();
        h.Client = await McpClient.CreateAsync(new StreamClientTransport(c2s.Writer.AsStream(), s2c.Reader.AsStream()));
        return h;
    }

    public static string Text(CallToolResult r) => string.Join("|", r.Content.OfType<TextContentBlock>().Select(t => t.Text));

    public async ValueTask DisposeAsync()
    {
        await Client.DisposeAsync();
        await _host.StopAsync();
        _host.Dispose();
    }
}

public class ToolCatalogTests
{
    private static readonly string[] NewTools =
        ["get_filing_index", "get_daily_index", "get_insider_transactions", "get_13f_holdings", "search_full_text"];

    [Fact]
    public async Task ListTools_AllToolsRegistered_ReturnsExactlyTwentyOneIncludingNewFive()
    {
        await using var host = await AllToolsHost.StartAsync();

        var tools = await host.Client.ListToolsAsync();

        tools.Should().HaveCount(21);
        tools.Select(t => t.Name).Should().OnlyHaveUniqueItems().And.Contain(NewTools);
    }

    [Fact]
    public async Task ListTools_EveryTool_IsReadOnlyNonDestructiveWithObjectOutputSchema()
    {
        await using var host = await AllToolsHost.StartAsync();

        var tools = await host.Client.ListToolsAsync();

        foreach (var tool in tools)
        {
            var p = tool.ProtocolTool;
            p.Annotations.Should().NotBeNull(tool.Name);
            p.Annotations!.ReadOnlyHint.Should().BeTrue(tool.Name);
            p.Annotations.DestructiveHint.Should().BeFalse(tool.Name);
            p.OutputSchema.Should().NotBeNull(tool.Name);
            p.OutputSchema!.Value.ValueKind.Should().Be(System.Text.Json.JsonValueKind.Object, tool.Name);
            p.OutputSchema.Value.GetProperty("type").GetString().Should().Be("object", tool.Name);
        }
    }
}
