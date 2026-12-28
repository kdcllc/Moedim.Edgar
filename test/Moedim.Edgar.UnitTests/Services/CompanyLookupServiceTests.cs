using System.Text.Json;
using Moedim.Edgar.Client;
using Moedim.Edgar.Services;
using Moedim.Edgar.Services.Impl;

namespace Moedim.Edgar.UnitTests.Services;

public class CompanyLookupServiceTests
{
    private const string Url = "https://www.sec.gov/files/company_tickers.json";
    private const string CacheKey = "sec:company_tickers";

    private const string Json = """
        {"0":{"cik_str":320193,"ticker":"AAPL","title":"Apple Inc."},
         "1":{"cik_str":1067983,"ticker":"BRK-B","title":"BERKSHIRE HATHAWAY INC"}}
        """;

    private readonly Mock<ISecEdgarClient> _clientMock = new();
    private readonly Mock<ICacheService> _cacheMock = new();
    private readonly CompanyLookupService _service;

    public CompanyLookupServiceTests()
    {
        _clientMock.Setup(x => x.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Json);
        _service = new CompanyLookupService(_clientMock.Object, _cacheMock.Object);
    }

    [Fact]
    public void Constructor_NullClient_ThrowsArgumentNullException()
    {
        var exception = Assert.Throws<ArgumentNullException>(() =>
            new CompanyLookupService(null!, _cacheMock.Object));

        exception.ParamName.Should().Be("client");
    }

    [Fact]
    public void Constructor_NullCache_ThrowsArgumentNullException()
    {
        var exception = Assert.Throws<ArgumentNullException>(() =>
            new CompanyLookupService(_clientMock.Object, null!));

        exception.ParamName.Should().Be("cache");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GetCikFromSymbolAsync_MissingSymbol_ThrowsArgumentException(string? symbol)
    {
        var exception = await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.GetCikFromSymbolAsync(symbol!));

        exception.ParamName.Should().Be("symbol");
        _clientMock.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task FindTickerAsync_MissingSymbol_ThrowsArgumentException(string? symbol)
    {
        var exception = await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.FindTickerAsync(symbol!));

        exception.ParamName.Should().Be("symbol");
        _clientMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GetCikFromSymbolAsync_ValidSymbol_ReturnsPaddedCikFromTickerFile()
    {
        using var cts = new CancellationTokenSource();

        var result = await _service.GetCikFromSymbolAsync("AAPL", cts.Token);

        result.Should().Be("0000320193");
        _clientMock.Verify(x => x.GetAsync(Url, cts.Token), Times.Once);
        _clientMock.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("aapl", "AAPL")]
    [InlineData("  AaPl ", "AAPL")]
    [InlineData("brk.b", "BRK-B")]
    [InlineData("BRK.B", "BRK-B")]
    public async Task FindTickerAsync_UnnormalizedSymbol_ReturnsMatch(string symbol, string expected)
    {
        var result = await _service.FindTickerAsync(symbol);

        result.Should().NotBeNull();
        result!.Ticker.Should().Be(expected);
    }

    [Fact]
    public async Task FindTickerAsync_UnknownSymbol_ReturnsNull()
    {
        var result = await _service.FindTickerAsync("NOPE");

        result.Should().BeNull();
    }

    [Fact]
    public async Task GetTickersAsync_ValidFile_ReturnsAllEntries()
    {
        var result = await _service.GetTickersAsync();

        result.Should().HaveCount(2);
        result[0].Cik.Should().Be(320193);
        result[0].Ticker.Should().Be("AAPL");
        result[0].Title.Should().Be("Apple Inc.");
    }

    [Theory]
    [InlineData("320193", "0000320193")]
    [InlineData(" 320193 ", "0000320193")]
    [InlineData("1234567890", "1234567890")]
    public async Task GetCikFromSymbolAsync_NumericCik_ReturnsPaddedWithoutHttpCall(string input, string expected)
    {
        var result = await _service.GetCikFromSymbolAsync(input);

        result.Should().Be(expected);
        _clientMock.VerifyNoOtherCalls();
        _cacheMock.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("INVALID")]
    [InlineData("12345678901")]
    public async Task GetCikFromSymbolAsync_NoMatchingTicker_ThrowsInvalidOperationException(string symbol)
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.GetCikFromSymbolAsync(symbol));

        exception.Message.Should().Be($"No matching ticker symbol in the SEC database for '{symbol}'.");
    }

    [Fact]
    public async Task GetCikFromSymbolAsync_CacheHit_DoesNotCallClient()
    {
        _cacheMock.Setup(x => x.GetAsync<string>(CacheKey)).ReturnsAsync(Json);

        var result = await _service.GetCikFromSymbolAsync("AAPL");

        result.Should().Be("0000320193");
        _clientMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GetTickersAsync_CacheMiss_CachesRawJsonFor24Hours()
    {
        await _service.GetTickersAsync();

        _cacheMock.Verify(x => x.SetAsync(CacheKey, Json, TimeSpan.FromHours(24)), Times.Once);
    }

    [Theory]
    [InlineData("<html>not json</html>")]
    [InlineData("null")]
    [InlineData("""{"0":null}""")]
    [InlineData("""{"0":{"ticker":"AAPL","title":"Apple Inc."}}""")]
    [InlineData("""{"0":{"cik_str":320193,"title":"Apple Inc."}}""")]
    public async Task GetTickersAsync_MalformedJson_ThrowsSecEdgarExceptionWithoutCaching(string json)
    {
        _clientMock.Setup(x => x.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(json);

        var exception = await Assert.ThrowsAsync<SecEdgarException>(() => _service.GetTickersAsync());

        exception.Message.Should().Be("Unable to parse SEC company ticker file.");
        exception.InnerException.Should().BeOfType<JsonException>();
        _cacheMock.Verify(
            x => x.SetAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<TimeSpan>()),
            Times.Never);
    }
}
