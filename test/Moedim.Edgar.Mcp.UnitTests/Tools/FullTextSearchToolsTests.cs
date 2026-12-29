using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol;
using Moedim.Edgar.Client;
using Moedim.Edgar.Mcp.Tools;
using Moedim.Edgar.Models.Search;
using Moedim.Edgar.Services;

namespace Moedim.Edgar.Mcp.UnitTests.Tools;

public class FullTextSearchToolsTests
{
    private static FullTextSearchResult Result(int? next = null) => new()
    {
        TotalHits = 250, TotalRelation = "eq", From = 0, NextFrom = next,
        Hits = [new FullTextSearchHit
        {
            AccessionNumber = "0001-24-000001", FileName = "a.htm", FormType = "10-K", FilingDate = new DateOnly(2024, 2, 1),
            Ciks = [320193], DisplayNames = ["Apple Inc."], Url = "https://x/a.htm"
        }]
    };

    private static Task<ModelContextProtocol.Protocol.CallToolResult> Call(AllToolsHost h, Dictionary<string, object?> args) =>
        h.Client.CallToolAsync("search_full_text", args).AsTask();

    [Fact]
    public async Task SearchFullText_AllFilters_ParsesCommaSeparatedValuesIntoQuery()
    {
        await using var host = await AllToolsHost.StartAsync();
        FullTextSearchQuery? captured = null;
        host.FullText.Setup(s => s.SearchAsync(It.IsAny<FullTextSearchQuery>(), It.IsAny<CancellationToken>()))
            .Callback<FullTextSearchQuery, CancellationToken>((q, _) => captured = q)
            .ReturnsAsync(Result(100));

        var result = await Call(host, new()
        {
            ["query"] = "\"going concern\"", ["forms"] = "10-K, 8-K,", ["startDate"] = "2023-01-01",
            ["endDate"] = "2023-12-31", ["ciks"] = "320193, 789019", ["from"] = 100
        });

        captured.Should().NotBeNull();
        captured!.Query.Should().Be("\"going concern\"");
        captured.Forms.Should().Equal("10-K", "8-K");
        captured.Ciks.Should().Equal(320193L, 789019L);
        captured.StartDate.Should().Be(new DateOnly(2023, 1, 1));
        captured.EndDate.Should().Be(new DateOnly(2023, 12, 31));
        captured.From.Should().Be(100);
        var s = result.StructuredContent!.Value;
        s.GetProperty("totalHits").GetInt64().Should().Be(250);
        s.GetProperty("hits")[0].GetProperty("accessionNumber").GetString().Should().Be("0001-24-000001");
    }

    [Fact]
    public async Task SearchFullText_NoOptionalFilters_PassesNullsAndPassesNextFromThrough()
    {
        await using var host = await AllToolsHost.StartAsync();
        FullTextSearchQuery? captured = null;
        host.FullText.Setup(s => s.SearchAsync(It.IsAny<FullTextSearchQuery>(), It.IsAny<CancellationToken>()))
            .Callback<FullTextSearchQuery, CancellationToken>((q, _) => captured = q)
            .ReturnsAsync(Result(100));

        var result = await Call(host, new() { ["query"] = "x" });

        captured!.Forms.Should().BeNull();
        captured.Ciks.Should().BeNull();
        captured.StartDate.Should().BeNull();
        captured.EndDate.Should().BeNull();
        captured.From.Should().Be(0);
        result.StructuredContent!.Value.GetProperty("nextFrom").GetInt32().Should().Be(100);
    }

    [Fact]
    public async Task SearchFullText_BlankForms_TreatedAsNoFilter()
    {
        await using var host = await AllToolsHost.StartAsync();
        FullTextSearchQuery? captured = null;
        host.FullText.Setup(s => s.SearchAsync(It.IsAny<FullTextSearchQuery>(), It.IsAny<CancellationToken>()))
            .Callback<FullTextSearchQuery, CancellationToken>((q, _) => captured = q)
            .ReturnsAsync(Result());

        var result = await Call(host, new() { ["query"] = "x", ["forms"] = "  ", ["ciks"] = "" });

        captured!.Forms.Should().BeNull();
        captured.Ciks.Should().BeNull();
        result.StructuredContent!.Value.TryGetProperty("nextFrom", out var next).Should().BeTrue();
        next.ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null);
    }

    [Theory]
    [InlineData("startDate", "01/02/2023", "startDate must be yyyy-MM-dd")]
    [InlineData("endDate", "2023-02-30", "endDate must be yyyy-MM-dd")]
    [InlineData("ciks", "320193,abc", "'abc' is not valid")]
    [InlineData("ciks", "-5", "'-5' is not valid")]
    public async Task SearchFullText_InvalidInput_ReturnsErrorWithoutCallingService(string arg, string value, string expected)
    {
        await using var host = await AllToolsHost.StartAsync();

        var result = await Call(host, new() { ["query"] = "x", [arg] = value });

        result.IsError.Should().BeTrue();
        AllToolsHost.Text(result).Should().Contain("Error:").And.Contain(expected);
        host.FullText.Verify(s => s.SearchAsync(It.IsAny<FullTextSearchQuery>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SearchFullText_AccessDenied_ReturnsGuidance()
    {
        await using var host = await AllToolsHost.StartAsync();
        host.FullText.Setup(s => s.SearchAsync(It.IsAny<FullTextSearchQuery>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SecEdgarAccessDeniedException("403", null, true, null));

        var result = await Call(host, new() { ["query"] = "x" });

        result.IsError.Should().BeTrue();
        AllToolsHost.Text(result).Should().Contain("EDGAR_APP_NAME");
    }

    [Fact]
    public async Task SearchFullText_InvalidOperation_ReturnsErrorWithServiceMessage()
    {
        await using var host = await AllToolsHost.StartAsync();
        host.FullText.Setup(s => s.SearchAsync(It.IsAny<FullTextSearchQuery>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Unexpected search payload"));

        var result = await Call(host, new() { ["query"] = "x" });

        result.IsError.Should().BeTrue();
        AllToolsHost.Text(result).Should().Contain("Error:").And.Contain("Unexpected search payload");
    }

    [Fact]
    public async Task SearchFullText_UnexpectedFailure_ReturnsWrappedError()
    {
        await using var host = await AllToolsHost.StartAsync();
        host.FullText.Setup(s => s.SearchAsync(It.IsAny<FullTextSearchQuery>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("net"));

        var result = await Call(host, new() { ["query"] = "x" });

        result.IsError.Should().BeTrue();
        AllToolsHost.Text(result).Should().Contain("Error: Failed to run full-text search");
    }

    [Fact]
    public async Task SearchFullText_CallerCancelled_PropagatesOperationCanceledNotMcpException()
    {
        var service = new Mock<IFullTextSearchService>();
        service.Setup(s => s.SearchAsync(It.IsAny<FullTextSearchQuery>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException());
        var tools = new FullTextSearchTools(service.Object, NullLogger<FullTextSearchTools>.Instance);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = () => tools.SearchFullText("x", cancellationToken: cts.Token);

        var thrown = await act.Should().ThrowAsync<OperationCanceledException>();
        thrown.Which.Should().NotBeAssignableTo<McpException>();
    }

    [Fact]
    public async Task SearchFullText_OperationCanceledWithoutCallerCancel_BecomesMcpException()
    {
        var service = new Mock<IFullTextSearchService>();
        service.Setup(s => s.SearchAsync(It.IsAny<FullTextSearchQuery>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException("timeout"));
        var tools = new FullTextSearchTools(service.Object, NullLogger<FullTextSearchTools>.Instance);

        var act = () => tools.SearchFullText("x");

        (await act.Should().ThrowAsync<McpException>()).Which.Message.Should().Contain("Error:");
    }
}
