using Moedim.Edgar.Client;
using Moedim.Edgar.Models.Submissions;
using Moedim.Edgar.Services.Impl;

namespace Moedim.Edgar.UnitTests.Services;

public class SubmissionsServiceTests
{
    private const long Cik = 320193;
    private const string MainUrl = "https://data.sec.gov/submissions/CIK0000320193.json";
    private const string File1 = "CIK0000320193-submissions-001.json";
    private const string File2 = "CIK0000320193-submissions-002.json";
    private const string BaseUrl = "https://data.sec.gov/submissions/";

    private const string MainJson = """
        {"cik":"320193","name":"Apple Inc.","filings":{
          "recent":{"accessionNumber":["r-1","r-2"],"form":["8-K","10-Q"],"filingDate":["2024-11-01"],
                    "items":["2.02,9.01"],"isXBRL":[1,0]},
          "files":[{"name":"CIK0000320193-submissions-001.json"},{"name":"CIK0000320193-submissions-002.json"}]}}
        """;

    private readonly Mock<ISecEdgarClient> _client = new(MockBehavior.Strict);
    private readonly SubmissionsService _service;

    public SubmissionsServiceTests()
    {
        _service = new SubmissionsService(_client.Object);
        Respond(MainUrl, MainJson);
        Respond(BaseUrl + File1, """{"accessionNumber":["a-1","a-2"]}""");
        Respond(BaseUrl + File2, """{"accessionNumber":["b-1"]}""");
    }

    [Fact]
    public void Constructor_NullClient_ThrowsArgumentNullException()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => new SubmissionsService(null!));

        exception.ParamName.Should().Be("client");
    }

    [Fact]
    public async Task GetSubmissionsAsync_ShortCik_RequestsTenDigitUrlAndParsesColumns()
    {
        var result = await _service.GetSubmissionsAsync(Cik);

        _client.Verify(x => x.GetAsync(MainUrl, It.IsAny<CancellationToken>()), Times.Once);
        result.Name.Should().Be("Apple Inc.");
        var filings = result.Filings.Recent.ToFilings(Cik).ToList();
        filings.Should().HaveCount(2);
        filings[0].Items.Should().Equal("2.02", "9.01");
        filings[0].IsXbrl.Should().BeTrue();
        filings[1].IsXbrl.Should().BeFalse();
        filings[1].FilingDate.Should().Be(DateTime.MinValue);
        filings[1].Items.Should().BeEmpty();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task GetSubmissionsAsync_NonPositiveCik_ThrowsArgumentOutOfRangeException(long cik)
    {
        var exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _service.GetSubmissionsAsync(cik));

        exception.ParamName.Should().Be("cik");
        _client.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("{not json")]
    [InlineData("<html>Service unavailable</html>")]
    [InlineData("null")]
    public async Task GetSubmissionsAsync_MalformedJson_ThrowsSecEdgarException(string json)
    {
        Respond(MainUrl, json);

        var exception = await Assert.ThrowsAsync<SecEdgarException>(() => _service.GetSubmissionsAsync(Cik));

        exception.Message.Should().Be("Unable to parse SEC submissions JSON for CIK 320193");
    }

    [Fact]
    public async Task GetOverflowFilingsAsync_PlainFileName_RequestsFileUnderSubmissions()
    {
        var result = await _service.GetOverflowFilingsAsync(File1);

        result.AccessionNumber.Should().Equal("a-1", "a-2");
        _client.Verify(x => x.GetAsync(BaseUrl + File1, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("../x")]
    [InlineData("..")]
    [InlineData("a/b")]
    [InlineData("a\\b")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task GetOverflowFilingsAsync_UnsafeFileName_ThrowsArgumentExceptionWithoutRequest(string? fileName)
    {
        var exception = await Assert.ThrowsAsync<ArgumentException>(() => _service.GetOverflowFilingsAsync(fileName!));

        exception.ParamName.Should().Be("fileName");
        _client.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GetOverflowFilingsAsync_MalformedJson_ThrowsSecEdgarException()
    {
        Respond(BaseUrl + File1, "[");

        var exception = await Assert.ThrowsAsync<SecEdgarException>(() => _service.GetOverflowFilingsAsync(File1));

        exception.Message.Should().Contain(File1);
    }

    [Fact]
    public async Task GetAllFilingsAsync_WithOverflowFiles_YieldsRecentThenFilesInOrder()
    {
        var accessions = new List<string>();

        await foreach (var filing in _service.GetAllFilingsAsync(Cik))
        {
            filing.Cik.Should().Be(Cik);
            accessions.Add(filing.AccessionNumber);
        }

        accessions.Should().Equal("r-1", "r-2", "a-1", "a-2", "b-1");
    }

    [Theory]
    [InlineData(1, 0)] // cancelled inside the recent filings
    [InlineData(2, 0)] // cancelled before the first overflow file is requested
    [InlineData(3, 1)] // cancelled inside an overflow file
    public async Task GetAllFilingsAsync_Cancelled_StopsWithoutFurtherFilingsOrRequests(int takeBeforeCancel, int fileRequests)
    {
        using var cts = new CancellationTokenSource();
        var seen = 0;

        var act = async () =>
        {
            await foreach (var _ in _service.GetAllFilingsAsync(Cik, cts.Token))
            {
                if (++seen == takeBeforeCancel)
                {
                    cts.Cancel();
                }
            }
        };

        await act.Should().ThrowAsync<OperationCanceledException>();
        seen.Should().Be(takeBeforeCancel);
        _client.Verify(
            x => x.GetAsync(It.Is<string>(u => u.Contains("-submissions-")), It.IsAny<CancellationToken>()),
            Times.Exactly(fileRequests));
    }

    private void Respond(string url, string json) =>
        _client.Setup(x => x.GetAsync(url, It.IsAny<CancellationToken>())).ReturnsAsync(json);
}
