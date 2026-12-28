using Moedim.Edgar.Client;
using Moedim.Edgar.Models.Data;
using Moedim.Edgar.Options;
using Moedim.Edgar.Services.Impl;

namespace Moedim.Edgar.UnitTests.Services;

public class FramesServiceTests
{
    private const string Url = "https://data.sec.gov/api/xbrl/frames/us-gaap/AccountsPayableCurrent/USD/CY2019Q1I.json";

    private const string FrameJson = """
        {"taxonomy":"us-gaap","tag":"AccountsPayableCurrent","ccp":"CY2019Q1I","uom":"USD",
         "label":"Accounts Payable, Current","description":"Carrying value of liabilities.","pts":2,
         "data":[
           {"accn":"0001104659-19-016320","cik":1750,"entityName":"AAR CORP.","loc":"US-IL","end":"2019-02-28","val":218600000},
           {"accn":"0000001800-19-000022","cik":1800,"entityName":"ABBOTT LABORATORIES","loc":"US-IL","start":null,"end":"2019-03-31","val":2879000000}
         ]}
        """;

    private readonly Mock<ISecEdgarClient> _client = new(MockBehavior.Strict);
    private readonly FramesService _service;

    public FramesServiceTests()
    {
        var options = Microsoft.Extensions.Options.Options.Create(new SecEdgarOptions
        {
            BaseApiUrl = "https://data.sec.gov/api/xbrl",
            UserAgent = "TestApp/1.0.0 (test@example.com)"
        });
        _service = new FramesService(_client.Object, options);
    }

    [Fact]
    public async Task GetFrameAsync_ValidArguments_RequestsExactUrlAndParsesResponse()
    {
        Respond(Url, FrameJson);

        var frame = await _service.GetFrameAsync("us-gaap", "AccountsPayableCurrent", "USD", FramePeriod.Instant(2019, 1));

        _client.Verify(x => x.GetAsync(Url, It.IsAny<CancellationToken>()), Times.Once);
        frame.Taxonomy.Should().Be("us-gaap");
        frame.Tag.Should().Be("AccountsPayableCurrent");
        frame.Ccp.Should().Be("CY2019Q1I");
        frame.Uom.Should().Be("USD");
        frame.Label.Should().Be("Accounts Payable, Current");
        frame.Description.Should().Be("Carrying value of liabilities.");
        frame.Pts.Should().Be(2);
        frame.Data.Should().HaveCount(2);
        frame.Data[0].Should().BeEquivalentTo(new FrameDataPoint
        {
            Accn = "0001104659-19-016320",
            Cik = 1750,
            EntityName = "AAR CORP.",
            Loc = "US-IL",
            Start = null,
            End = new DateTime(2019, 2, 28),
            Val = 218600000m
        });
        frame.Data[1].Start.Should().BeNull();
        frame.Data[1].Val.Should().Be(2879000000m);
    }

    [Fact]
    public async Task GetFrameAsync_PerShareUnit_RequestsHyphenatedUnitUrl()
    {
        const string url = "https://data.sec.gov/api/xbrl/frames/us-gaap/EarningsPerShareBasic/USD-per-shares/CY2019.json";
        Respond(url, """{"uom":"USD/shares","pts":0,"data":[]}""");

        var frame = await _service.GetFrameAsync("us-gaap", "EarningsPerShareBasic", "USD-per-shares", FramePeriod.Annual(2019));

        _client.Verify(x => x.GetAsync(url, It.IsAny<CancellationToken>()), Times.Once);
        frame.Data.Should().BeEmpty();
    }

    [Fact]
    public async Task GetFrameAsync_NullData_ReturnsEmptyData()
    {
        Respond(Url, """{"pts":0,"data":null}""");

        var frame = await GetValidFrameAsync();

        frame.Data.Should().BeEmpty();
    }

    [Theory]
    [InlineData("{not json")]
    [InlineData("<html>Service unavailable</html>")]
    [InlineData("null")]
    public async Task GetFrameAsync_MalformedJson_ThrowsSecEdgarException(string json)
    {
        Respond(Url, json);

        var exception = await Assert.ThrowsAsync<SecEdgarException>(GetValidFrameAsync);

        exception.Message.Should().Be("Unable to parse SEC frames JSON for us-gaap/AccountsPayableCurrent/USD/CY2019Q1I.");
    }

    [Theory]
    [InlineData("../x", "Revenue", "USD", "taxonomy")]
    [InlineData("US GAAP", "Revenue", "USD", "taxonomy")]
    [InlineData("us-gaap\n", "Revenue", "USD", "taxonomy")]
    [InlineData("us-gaap", "a/b", "USD", "tag")]
    [InlineData("us-gaap", "1abc", "USD", "tag")]
    [InlineData("us-gaap", "Revenue\n", "USD", "tag")]
    [InlineData("us-gaap", "Revenues\n", "USD", "tag")]
    [InlineData("us-gaap", "Revenue", "USD/x", "unit")]
    [InlineData("us-gaap", "Revenue", "USD\n", "unit")]
    [InlineData("us-gaap", "Revenue", "  ", "unit")]
    public async Task GetFrameAsync_InvalidSegment_ThrowsArgumentExceptionWithoutRequest(
        string taxonomy, string tag, string unit, string paramName)
    {
        var exception = await Assert.ThrowsAsync<ArgumentException>(
            () => _service.GetFrameAsync(taxonomy, tag, unit, FramePeriod.Annual(2019)));

        exception.ParamName.Should().Be(paramName);
        _client.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(null, "Revenue", "USD", "taxonomy")]
    [InlineData("us-gaap", null, "USD", "tag")]
    [InlineData("us-gaap", "Revenue", null, "unit")]
    public async Task GetFrameAsync_NullSegment_ThrowsArgumentNullExceptionWithoutRequest(
        string? taxonomy, string? tag, string? unit, string paramName)
    {
        var exception = await Assert.ThrowsAsync<ArgumentNullException>(
            () => _service.GetFrameAsync(taxonomy!, tag!, unit!, FramePeriod.Annual(2019)));

        exception.ParamName.Should().Be(paramName);
        _client.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GetFrameAsync_DefaultPeriod_ThrowsArgumentExceptionWithoutRequest()
    {
        var exception = await Assert.ThrowsAsync<ArgumentException>(
            () => _service.GetFrameAsync("us-gaap", "Revenue", "USD", default));

        exception.ParamName.Should().Be("period");
        _client.VerifyNoOtherCalls();
    }

    private Task<FrameQuery> GetValidFrameAsync() =>
        _service.GetFrameAsync("us-gaap", "AccountsPayableCurrent", "USD", FramePeriod.Instant(2019, 1));

    private void Respond(string url, string json) =>
        _client.Setup(x => x.GetAsync(url, It.IsAny<CancellationToken>())).ReturnsAsync(json);
}
