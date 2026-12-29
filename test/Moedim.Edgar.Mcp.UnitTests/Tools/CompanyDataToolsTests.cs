using System.Text.Json;
using Microsoft.Extensions.Logging;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using Moedim.Edgar.Client;
using Moedim.Edgar.Mcp.Tools;
using Moedim.Edgar.Models.Data;
using Moedim.Edgar.Services;

namespace Moedim.Edgar.Mcp.UnitTests.Tools;

public class CompanyDataToolsTests
{
    private readonly Mock<IFramesService> _frames = new();
    private readonly Mock<ICompanyConceptService> _concepts = new();
    private readonly CapturingLogger<CompanyDataTools> _logger = new();

    private CompanyDataTools Create() => new(
        Mock.Of<ICompanyFactsService>(), _concepts.Object, Mock.Of<ICompanyLookupService>(), _frames.Object, _logger);

    private static string Text(CallToolResult result) => result.Content.OfType<TextContentBlock>().Single().Text;

    private static FrameQuery SampleFrame(int count) => new()
    {
        Taxonomy = "us-gaap", Tag = "Revenues", Ccp = "CY2023", Uom = "USD", Label = "Revenues", Pts = count,
        Data = Enumerable.Range(1, count).Select(i => new FrameDataPoint
        {
            Accn = $"0001-23-{i:000000}", Cik = i, EntityName = $"Co{i}", Loc = "US-CA",
            End = new DateTime(2023, 12, 31), Val = i * 100m
        }).ToArray()
    };

    // ---- R9: get_frame ----
    [Fact]
    public async Task GetFrame_OrdersDescendingByValueAndMapsFields()
    {
        _frames.Setup(f => f.GetFrameAsync("us-gaap", "Revenues", "USD", FramePeriod.Annual(2023), It.IsAny<CancellationToken>()))
            .ReturnsAsync(SampleFrame(3));

        var json = Text(await Create().GetFrame("Revenues", 2023));

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        root.GetProperty("Unit").GetString().Should().Be("USD");
        root.GetProperty("Period").GetString().Should().Be("CY2023");
        root.GetProperty("Count").GetInt32().Should().Be(3);
        var data = root.GetProperty("Data");
        data.GetArrayLength().Should().Be(3);
        data[0].GetProperty("EntityName").GetString().Should().Be("Co3");
        data[0].GetProperty("Value").GetDecimal().Should().Be(300m);
        data[0].GetProperty("AccessionNumber").GetString().Should().Be("0001-23-000003");
        data[0].GetProperty("Location").GetString().Should().Be("US-CA");
        data[2].GetProperty("Cik").GetInt64().Should().Be(1);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-5, 1)]
    [InlineData(2, 2)]
    [InlineData(25, 25)]
    [InlineData(1000, 200)]
    public async Task GetFrame_ClampsMaxResults(int requested, int expected)
    {
        _frames.Setup(f => f.GetFrameAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<FramePeriod>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(SampleFrame(250));

        var json = Text(await Create().GetFrame("Revenues", 2023, maxResults: requested));

        using var doc = JsonDocument.Parse(json);
        doc.RootElement.GetProperty("Data").GetArrayLength().Should().Be(expected);
    }

    [Fact]
    public async Task GetFrame_QuarterAndInstantSelectPeriod()
    {
        _frames.Setup(f => f.GetFrameAsync("us-gaap", "Assets", "USD", FramePeriod.Instant(2023, 2), It.IsAny<CancellationToken>()))
            .ReturnsAsync(SampleFrame(1)).Verifiable();

        await Create().GetFrame("Assets", 2023, quarter: 2, instant: true);

        _frames.Verify();
    }

    [Fact]
    public async Task GetFrame_InstantWithoutQuarter_ThrowsMcpException()
    {
        var act = () => Create().GetFrame("Assets", 2023, instant: true);

        (await act.Should().ThrowAsync<McpException>()).WithMessage("Error: instant requires quarter");
    }

    [Fact]
    public async Task GetFrame_InvalidYear_ThrowsMcpExceptionWithError()
    {
        var act = () => Create().GetFrame("Assets", 1900);

        var ex = await act.Should().ThrowAsync<McpException>();
        ex.Which.Message.Should().StartWith("Error:");
    }

    // ---- R9: get_company_concept ----
    private static CompanyConceptQuery SampleConcept() => new()
    {
        CIK = 320193, EntityName = "Apple Inc.",
        Result = new Fact
        {
            Tag = "Revenues", Label = "Revenues", Description = "d",
            DataPoints =
            [
                new() { Unit = "USD", End = new DateTime(2022, 12, 31), Start = new DateTime(2022, 1, 1), Value = 1m, Filed = new DateTime(2023, 2, 1), AccessionNumber = "old" },
                new() { Unit = "USD", End = new DateTime(2022, 12, 31), Start = new DateTime(2022, 1, 1), Value = 1m, Filed = new DateTime(2024, 2, 1), Frame = "CY2022", AccessionNumber = "framed" },
                new() { Unit = "USD", End = new DateTime(2023, 12, 31), Start = new DateTime(2023, 1, 1), Value = 2m, Filed = new DateTime(2024, 2, 1), AccessionNumber = "new" },
            ]
        }
    };

    [Fact]
    public async Task GetCompanyConcept_MapsFieldsAndOrdersByFiledDescending()
    {
        _concepts.Setup(c => c.QueryAsync(320193, "us-gaap", "Revenues", It.IsAny<CancellationToken>())).ReturnsAsync(SampleConcept());

        var json = Text(await Create().GetCompanyConcept(320193, "Revenues"));

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        root.GetProperty("CompanyName").GetString().Should().Be("Apple Inc.");
        root.GetProperty("DataPointCount").GetInt32().Should().Be(3);
        var recent = root.GetProperty("RecentDataPoints");
        recent[recent.GetArrayLength() - 1].GetProperty("AccessionNumber").GetString().Should().Be("old");
        recent[0].GetProperty("Filed").GetDateTime().Should().Be(new DateTime(2024, 2, 1));
    }

    [Fact]
    public async Task GetCompanyConcept_Deduplicate_KeepsFramedPointPerPeriod()
    {
        _concepts.Setup(c => c.QueryAsync(320193, "us-gaap", "Revenues", It.IsAny<CancellationToken>())).ReturnsAsync(SampleConcept());

        var json = Text(await Create().GetCompanyConcept(320193, "Revenues", deduplicate: true));

        using var doc = JsonDocument.Parse(json);
        doc.RootElement.GetProperty("DataPointCount").GetInt32().Should().Be(2);
        var accns = doc.RootElement.GetProperty("RecentDataPoints").EnumerateArray()
            .Select(e => e.GetProperty("AccessionNumber").GetString()).ToList();
        accns.Should().BeEquivalentTo(["framed", "new"]);
        accns.Should().NotContain("old");
    }

    [Fact]
    public async Task GetCompanyConcept_CapsRecentDataPointsAtFive()
    {
        var concept = SampleConcept();
        concept.Result!.DataPoints = Enumerable.Range(1, 9)
            .Select(i => new FactDataPoint { Unit = "USD", End = new DateTime(2000 + i, 12, 31), Filed = new DateTime(2000 + i, 1, 1) }).ToArray();
        _concepts.Setup(c => c.QueryAsync(1, "us-gaap", "T", It.IsAny<CancellationToken>())).ReturnsAsync(concept);

        var json = Text(await Create().GetCompanyConcept(1, "T"));

        using var doc = JsonDocument.Parse(json);
        doc.RootElement.GetProperty("DataPointCount").GetInt32().Should().Be(9);
        doc.RootElement.GetProperty("RecentDataPoints").GetArrayLength().Should().Be(5);
    }

    [Fact]
    public async Task GetCompanyConcept_ArgumentException_BecomesMcpExceptionWithError()
    {
        _concepts.Setup(c => c.QueryAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ArgumentException("bad tag"));

        var act = () => Create().GetCompanyConcept(1, "../x");

        (await act.Should().ThrowAsync<McpException>()).WithMessage("Error: bad tag*");
    }

    // ---- R10: error semantics ----
    [Fact]
    public async Task AccessDenied_Undeclared_ThrowsMcpExceptionWithExactText()
    {
        var denied = new SecEdgarAccessDeniedException("403", "https://x", true, null);
        _frames.Setup(f => f.GetFrameAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<FramePeriod>(), It.IsAny<CancellationToken>())).ThrowsAsync(denied);

        var act = () => Create().GetFrame("Assets", 2023);

        var ex = await act.Should().ThrowAsync<McpException>();
        ex.Which.Message.Should().Be("Error: SEC denied access to an undeclared automated tool; set EDGAR_APP_NAME / EDGAR_EMAIL.");
        ex.Which.InnerException.Should().BeSameAs(denied);
    }

    [Fact]
    public async Task AccessDenied_RateLimitedWithBlockedUntil_ThrowsMcpExceptionWithExactText()
    {
        var until = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        _concepts.Setup(c => c.QueryAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SecEdgarAccessDeniedException("403", null, false, until));

        var act = () => Create().GetCompanyConcept(1, "Assets");

        (await act.Should().ThrowAsync<McpException>())
            .WithMessage($"Error: SEC rate-limited this client until {until:u}");
    }

    [Fact]
    public async Task AccessDenied_RateLimitedWithoutBlockedUntil_UsesRetryLaterText()
    {
        _frames.Setup(f => f.GetFrameAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<FramePeriod>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SecEdgarAccessDeniedException("403", null, false, null));

        var act = () => Create().GetFrame("Assets", 2023);

        (await act.Should().ThrowAsync<McpException>()).WithMessage("Error: SEC rate-limited this client. Retry later.");
    }

    [Fact]
    public async Task GenericFailure_ThrowsMcpExceptionWithErrorPrefixAndInner()
    {
        var boom = new InvalidOperationException("boom");
        _frames.Setup(f => f.GetFrameAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<FramePeriod>(), It.IsAny<CancellationToken>())).ThrowsAsync(boom);

        var act = () => Create().GetFrame("Assets", 2023);

        var ex = await act.Should().ThrowAsync<McpException>();
        ex.Which.Message.Should().StartWith("Error: Failed to retrieve frame").And.Contain("boom");
        ex.Which.InnerException.Should().BeSameAs(boom);
        _logger.Entries.Should().ContainSingle(e => e.Level == LogLevel.Error && ReferenceEquals(e.Exception, boom));
    }

    [Fact]
    public async Task Cancellation_WithCancelledToken_PropagatesOperationCanceledException()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        _frames.Setup(f => f.GetFrameAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<FramePeriod>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException(cts.Token));

        var act = () => Create().GetFrame("Assets", 2023, cancellationToken: cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task HttpTimeout_TaskCanceledWithLiveToken_BecomesMcpExceptionWithError()
    {
        _frames.Setup(f => f.GetFrameAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<FramePeriod>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TaskCanceledException("HttpClient.Timeout elapsed"));

        var act = () => Create().GetFrame("Assets", 2023, cancellationToken: CancellationToken.None);

        var ex = await act.Should().ThrowAsync<McpException>();
        ex.Which.Message.Should().StartWith("Error: Failed to retrieve frame");
    }

    // ---- R12: handled-error logging ----
    [Fact]
    public async Task AccessDenied_LogsWarningWithNullException()
    {
        _frames.Setup(f => f.GetFrameAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<FramePeriod>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SecEdgarAccessDeniedException("403", null, true, null));

        var act = () => Create().GetFrame("Assets", 2023);
        await act.Should().ThrowAsync<McpException>();

        _logger.Entries.Should().Contain(e => e.Level == LogLevel.Warning && e.Exception == null);
        _logger.Entries.Should().NotContain(e => e.Level == LogLevel.Error);
    }
}
