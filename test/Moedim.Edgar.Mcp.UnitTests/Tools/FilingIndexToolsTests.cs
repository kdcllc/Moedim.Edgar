using System.Text.Json;
using Moedim.Edgar.Client;
using Moedim.Edgar.Models.Fillings;

namespace Moedim.Edgar.Mcp.UnitTests.Tools;

public class FilingIndexToolsTests
{
    private static DailyIndexEntry Entry(int i) => new()
    {
        Cik = 1000 + i, CompanyName = $"Co{i}", FormType = "8-K", DateFiled = new DateOnly(2024, 1, 2),
        FileName = $"edgar/data/{i}.txt", Url = $"https://x/{i}", AccessionNumber = $"0001-24-{i:D6}"
    };

    private static Task<ModelContextProtocol.Protocol.CallToolResult> Daily(AllToolsHost h, string date, int? max = null)
    {
        var args = new Dictionary<string, object?> { ["date"] = date };
        if (max is not null) args["maxResults"] = max;
        return h.Client.CallToolAsync("get_daily_index", args).AsTask();
    }

    [Fact]
    public async Task GetFilingIndex_Success_MapsItemsIntoStructuredContent()
    {
        await using var host = await AllToolsHost.StartAsync();
        host.FilingIndex.Setup(s => s.GetFilingIndexAsync(320193, "0000320193-23-000077", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FilingIndex
            {
                DirectoryName = "/Archives/edgar/data/320193/000032019323000077",
                ParentDirectory = "/Archives/edgar/data/320193",
                Items = [new FilingIndexItem { Name = "a.htm", Type = "text.gif", Size = 2048, Url = "https://x/a.htm" }]
            });

        var result = await host.Client.CallToolAsync("get_filing_index",
            new Dictionary<string, object?> { ["cik"] = 320193, ["accessionNumber"] = "0000320193-23-000077" });

        result.IsError.Should().NotBe(true);
        var s = result.StructuredContent!.Value;
        s.GetProperty("directoryName").GetString().Should().EndWith("000032019323000077");
        s.GetProperty("items").GetArrayLength().Should().Be(1);
        s.GetProperty("items")[0].GetProperty("name").GetString().Should().Be("a.htm");
        s.GetProperty("items")[0].GetProperty("size").GetInt64().Should().Be(2048);
        AllToolsHost.Text(result).Should().Contain("\"Name\": \"a.htm\"");
    }

    [Fact]
    public async Task GetFilingIndex_InvalidArgument_ReturnsErrorResultWithMessage()
    {
        await using var host = await AllToolsHost.StartAsync();
        host.FilingIndex.Setup(s => s.GetFilingIndexAsync(It.IsAny<long>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ArgumentException("bad accession"));

        var result = await host.Client.CallToolAsync("get_filing_index",
            new Dictionary<string, object?> { ["cik"] = 1, ["accessionNumber"] = "x" });

        result.IsError.Should().BeTrue();
        AllToolsHost.Text(result).Should().Contain("Error: bad accession");
    }

    [Fact]
    public async Task GetFilingIndex_AccessDenied_ReturnsGuidanceText()
    {
        await using var host = await AllToolsHost.StartAsync();
        host.FilingIndex.Setup(s => s.GetFilingIndexAsync(It.IsAny<long>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SecEdgarAccessDeniedException("403", null, true, null));

        var result = await host.Client.CallToolAsync("get_filing_index",
            new Dictionary<string, object?> { ["cik"] = 1, ["accessionNumber"] = "x" });

        result.IsError.Should().BeTrue();
        AllToolsHost.Text(result).Should().Contain("EDGAR_APP_NAME").And.Contain("EDGAR_EMAIL");
    }

    [Fact]
    public async Task GetDailyIndex_UnexpectedFailure_ReturnsWrappedError()
    {
        await using var host = await AllToolsHost.StartAsync();
        host.FilingIndex.Setup(s => s.GetDailyIndexAsync(It.IsAny<DateOnly>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("net down"));

        var result = await Daily(host, "2024-01-02");

        result.IsError.Should().BeTrue();
        AllToolsHost.Text(result).Should().Contain("Error: Failed to retrieve daily index for 2024-01-02");
    }

    [Fact]
    public async Task GetDailyIndex_AccessDeniedWithBlockedUntil_ReturnsRateLimitGuidance()
    {
        await using var host = await AllToolsHost.StartAsync();
        host.FilingIndex.Setup(s => s.GetDailyIndexAsync(It.IsAny<DateOnly>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SecEdgarAccessDeniedException("403", null, false, new DateTimeOffset(2024, 1, 2, 3, 4, 5, TimeSpan.Zero)));

        var result = await Daily(host, "2024-01-02");

        result.IsError.Should().BeTrue();
        AllToolsHost.Text(result).Should().Contain("rate-limited this client until 2024-01-02 03:04:05Z");
    }

    [Theory]
    [InlineData("01/02/2024")]
    [InlineData("2024-13-40")]
    [InlineData("")]
    public async Task GetDailyIndex_BadDate_ReturnsErrorWithoutCallingService(string date)
    {
        await using var host = await AllToolsHost.StartAsync();

        var result = await Daily(host, date);

        result.IsError.Should().BeTrue();
        AllToolsHost.Text(result).Should().Contain("Error: date must be yyyy-MM-dd.");
        host.FilingIndex.Verify(s => s.GetDailyIndexAsync(It.IsAny<DateOnly>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-5, 1)]
    [InlineData(5000, 1000)]
    public async Task GetDailyIndex_MaxResultsOutOfRange_ClampsAndReportsTruncation(int requested, int expectedReturned)
    {
        await using var host = await AllToolsHost.StartAsync();
        host.FilingIndex.Setup(s => s.GetDailyIndexAsync(new DateOnly(2024, 1, 2), "8-K", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Enumerable.Range(0, 1500).Select(Entry).ToList());
        var args = new Dictionary<string, object?> { ["date"] = "2024-01-02", ["formType"] = "8-K", ["maxResults"] = requested };

        var result = await host.Client.CallToolAsync("get_daily_index", args);

        var s = result.StructuredContent!.Value;
        s.GetProperty("entries").GetArrayLength().Should().Be(expectedReturned);
        s.GetProperty("totalEntries").GetInt32().Should().Be(1500);
        s.GetProperty("truncated").GetBoolean().Should().BeTrue();
        s.GetProperty("date").GetString().Should().Be("2024-01-02");
        s.GetProperty("entries")[0].GetProperty("cik").GetInt64().Should().Be(1000);
        s.GetProperty("entries")[0].GetProperty("dateFiled").GetString().Should().Be("2024-01-02");
    }

    [Fact]
    public async Task GetDailyIndex_EntriesEqualLimit_NotTruncated()
    {
        await using var host = await AllToolsHost.StartAsync();
        host.FilingIndex.Setup(s => s.GetDailyIndexAsync(It.IsAny<DateOnly>(), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Enumerable.Range(0, 3).Select(Entry).ToList());

        var result = await Daily(host, "2024-01-02", 3);

        var s = result.StructuredContent!.Value;
        s.GetProperty("truncated").GetBoolean().Should().BeFalse();
        s.GetProperty("totalEntries").GetInt32().Should().Be(3);
        s.GetProperty("entries").GetArrayLength().Should().Be(3);
    }

    [Fact]
    public async Task GetDailyIndex_NoEntries_ReturnsEmptyListNotTruncated()
    {
        await using var host = await AllToolsHost.StartAsync();
        host.FilingIndex.Setup(s => s.GetDailyIndexAsync(It.IsAny<DateOnly>(), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<DailyIndexEntry>());

        var result = await Daily(host, "2024-01-06");

        var s = result.StructuredContent!.Value;
        s.GetProperty("entries").ValueKind.Should().Be(JsonValueKind.Array);
        s.GetProperty("entries").GetArrayLength().Should().Be(0);
        s.GetProperty("truncated").GetBoolean().Should().BeFalse();
    }
}
