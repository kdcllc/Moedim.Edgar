using Moedim.Edgar.Client;
using Moedim.Edgar.Services;
using Moedim.Edgar.Services.Impl;

namespace Moedim.Edgar.UnitTests.Services;

public class CompanyTickerCacheTests
{
    private const string Url = "https://www.sec.gov/files/company_tickers.json";
    private const string Good = """{"0":{"cik_str":320193,"ticker":"AAPL","title":"Apple Inc."}}""";
    private const string Other = """{"0":{"cik_str":789019,"ticker":"MSFT","title":"Microsoft"}}""";

    private readonly Mock<ISecEdgarClient> _client = new();
    private readonly Mock<ICacheService> _cache = new();
    private readonly CompanyLookupService _service;

    public CompanyTickerCacheTests()
    {
        _service = new CompanyLookupService(_client.Object, _cache.Object, new CompanyTickerIndex(), null);
    }

    private void Cached(string? payload) =>
        _cache.Setup(c => c.GetAsync<string>(It.IsAny<string>())).ReturnsAsync(payload);

    [Fact]
    public async Task CorruptCachedPayload_RemovesEntryAndRefetchesOnce()
    {
        Cached("this is not json");
        _client.Setup(c => c.GetAsync(Url, It.IsAny<CancellationToken>())).ReturnsAsync(Good);

        var tickers = await _service.GetTickersAsync();

        tickers.Should().ContainSingle().Which.Ticker.Should().Be("AAPL");
        _cache.Verify(c => c.RemoveAsync(It.IsAny<string>()), Times.Once);
        _client.Verify(c => c.GetAsync(Url, It.IsAny<CancellationToken>()), Times.Once);
        _cache.Verify(c => c.SetAsync(It.IsAny<string>(), Good, It.IsAny<TimeSpan>()), Times.Once);
    }

    [Fact]
    public async Task CorruptCachedPayloadAndInvalidRefetch_SurfacesErrorWithoutLooping()
    {
        Cached("this is not json");
        _client.Setup(c => c.GetAsync(Url, It.IsAny<CancellationToken>())).ReturnsAsync("<html>also bad</html>");

        var ex = await Assert.ThrowsAsync<SecEdgarException>(() => _service.GetTickersAsync());

        ex.Message.Should().Be("Unable to parse SEC company ticker file.");
        _client.Verify(c => c.GetAsync(Url, It.IsAny<CancellationToken>()), Times.Once);
        _cache.Verify(c => c.RemoveAsync(It.IsAny<string>()), Times.Once);
        _cache.Verify(c => c.SetAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<TimeSpan>()), Times.Never);
    }

    [Fact]
    public async Task SamePayloadTwice_ParsesOnce_ReturnsSameIndexedList()
    {
        Cached(Good);

        var first = await _service.GetTickersAsync();
        var second = await _service.GetTickersAsync();

        second.Should().BeSameAs(first);
        _client.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ChangedPayload_RebuildsIndex()
    {
        Cached(Good);
        var first = await _service.GetTickersAsync();

        Cached(Other);
        var second = await _service.GetTickersAsync();

        second.Should().NotBeSameAs(first);
        second.Should().ContainSingle().Which.Ticker.Should().Be("MSFT");
        (await _service.GetCikFromSymbolAsync("MSFT")).Should().Be("0000789019");
    }

    [Fact]
    public void Index_TryGetWithDifferentPayload_MissesAndClearDropsSnapshot()
    {
        var index = new CompanyTickerIndex();
        index.Set("a", []);

        index.TryGet("a", out _).Should().BeTrue();
        index.TryGet("b", out var miss).Should().BeFalse();
        miss.Should().BeEmpty();

        index.Clear();
        index.TryGet("a", out _).Should().BeFalse();
    }
}
