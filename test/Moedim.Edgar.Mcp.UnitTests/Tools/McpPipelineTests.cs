using System.IO.Pipelines;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Moedim.Edgar.Client;
using Moedim.Edgar.Mcp.Tools;
using Moedim.Edgar.Models.Data;
using Moedim.Edgar.Services;

namespace Moedim.Edgar.Mcp.UnitTests.Tools;

/// <summary>Runs tools through the real MCP SDK (in-memory client/server over pipes).</summary>
public class McpPipelineTests : IAsyncLifetime
{
    private readonly Mock<IFramesService> _frames = new();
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
        builder.Services.AddSingleton(Mock.Of<ICompanyLookupService>());
        builder.Services.AddMcpServer()
            .WithStreamServerTransport(c2s.Reader.AsStream(), s2c.Writer.AsStream())
            .WithTools<CompanyDataTools>();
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

    private static string Text(CallToolResult r) => string.Join("|", r.Content.OfType<TextContentBlock>().Select(t => t.Text));

    private Task<CallToolResult> CallFrame() => _client!.CallToolAsync("get_frame",
        new Dictionary<string, object?> { ["tag"] = "Assets", ["year"] = 2023 }).AsTask();

    [Fact]
    public async Task AccessDenied_ReturnsIsErrorResultContainingErrorText()
    {
        _frames.Setup(f => f.GetFrameAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<FramePeriod>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SecEdgarAccessDeniedException("403", null, true, null));

        var result = await CallFrame();

        result.IsError.Should().BeTrue();
        Text(result).Should().Contain("Error:").And.Contain("undeclared automated tool");
    }

    [Fact]
    public async Task HttpTimeoutWithLiveToken_ReturnsIsErrorResultContainingError()
    {
        _frames.Setup(f => f.GetFrameAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<FramePeriod>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TaskCanceledException("The request was canceled due to the configured HttpClient.Timeout"));

        var result = await CallFrame();

        result.IsError.Should().BeTrue();
        Text(result).Should().Contain("Error:").And.Contain("Failed to retrieve frame");
    }

    [Fact]
    public async Task Success_ReturnsNonErrorResultWithJson()
    {
        _frames.Setup(f => f.GetFrameAsync("us-gaap", "Assets", "USD", FramePeriod.Annual(2023), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FrameQuery { Tag = "Assets", Uom = "USD", Ccp = "CY2023", Pts = 1 });

        var result = await CallFrame();

        (result.IsError ?? false).Should().BeFalse();
        Text(result).Should().Contain("\"Period\": \"CY2023\"");
    }
}
