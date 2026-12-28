using Moedim.Edgar.Client;
using Moedim.Edgar.Services;
using Moedim.Edgar.Services.Impl;

namespace Moedim.Edgar.UnitTests.Services;

public class CompanyTickerLookupEdgeCaseTests
{
    private const string Url = "https://www.sec.gov/files/company_tickers.json";

    private const string Json = """
        {"0":{"cik_str":320193,"ticker":"AAPL","title":"Apple Inc."},
         "1":{"cik_str":1067983,"ticker":"BRK-B","title":"BERKSHIRE HATHAWAY INC"}}
        """;

    private readonly Mock<ISecEdgarClient> _client = new();
    private readonly CompanyLookupService _service;

    public CompanyTickerLookupEdgeCaseTests()
    {
        Respond(Json);
        _service = new CompanyLookupService(_client.Object, new Mock<ICacheService>().Object);
    }

    [Fact]
    public async Task GetCikFromSymbolAsync_LowercaseDottedShareClass_MatchesDashedTicker()
    {
        (await _service.GetCikFromSymbolAsync("brk.b")).Should().Be("0001067983");
        (await _service.FindTickerAsync("brk.b"))!.Ticker.Should().Be("BRK-B");
    }

    [Theory]
    [InlineData("  aapl  ")]
    [InlineData("\tAAPL\r\n")]
    public async Task GetCikFromSymbolAsync_SurroundingWhitespace_IsTrimmed(string symbol)
    {
        (await _service.GetCikFromSymbolAsync(symbol)).Should().Be("0000320193");
    }

    [Theory]
    [InlineData(" 320193 ", "0000320193")]
    [InlineData("1234567890", "1234567890")]
    public async Task GetCikFromSymbolAsync_UpToTenDigits_PadsWithoutDownloading(string input, string expected)
    {
        (await _service.GetCikFromSymbolAsync(input)).Should().Be(expected);

        _client.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GetCikFromSymbolAsync_ElevenDigits_IsLookedUpAsTicker()
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.GetCikFromSymbolAsync("12345678901"));

        exception.Message.Should().Contain("'12345678901'");
        _client.Verify(x => x.GetAsync(Url, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetCikFromSymbolAsync_EmptyTickerFile_ThrowsNotFound()
    {
        Respond("{}");

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.GetCikFromSymbolAsync("AAPL"));

        exception.Message.Should().Contain("No matching ticker symbol");
        (await _service.FindTickerAsync("AAPL")).Should().BeNull();
    }

    private void Respond(string json) =>
        _client.Setup(x => x.GetAsync(Url, It.IsAny<CancellationToken>())).ReturnsAsync(json);
}
