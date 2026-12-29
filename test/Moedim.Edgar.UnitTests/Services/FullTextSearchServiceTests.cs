using Microsoft.Extensions.Time.Testing;
using Moedim.Edgar.Client;
using Moedim.Edgar.Models.Search;
using Moedim.Edgar.Services.Impl;

namespace Moedim.Edgar.UnitTests.Services;

public class FullTextSearchServiceTests
{
    private const string Base = "https://efts.sec.gov/LATEST/search-index?q=";

    private readonly Mock<ISecEdgarClient> _client = new(MockBehavior.Strict);
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 3, 5, 12, 0, 0, TimeSpan.Zero));
    private readonly FullTextSearchService _service;

    public FullTextSearchServiceTests()
    {
        _service = new FullTextSearchService(_client.Object, null, _time);
    }

    private static string Json(long total, int hitCount, string relation = "eq")
    {
        var hits = string.Join(",", Enumerable.Range(0, hitCount).Select(i =>
            $$$"""{"_id":"0000320193-24-00000{{{i}}}:doc{{{i}}}.htm","_source":{"form":"10-K"}}"""));
        return $$$"""{"hits":{"total":{"value":{{{total}}},"relation":"{{{relation}}}"},"hits":[{{{hits}}}]}}""";
    }

    private void Respond(string url, string body) =>
        _client.Setup(c => c.GetAsync(url, It.IsAny<CancellationToken>())).ReturnsAsync(body);

    [Fact]
    public async Task SearchAsync_QueryOnly_RequestsExactUrl()
    {
        Respond(Base + "apple", Json(0, 0));
        var r = await _service.SearchAsync(new FullTextSearchQuery { Query = " apple " });
        Assert.Empty(r.Hits);
        Assert.Null(r.NextFrom);
    }

    [Fact]
    public async Task SearchAsync_AllFilters_RequestsExactUrl()
    {
        Respond(Base + "apple&forms=10-K,8-K&dateRange=custom&startdt=2020-01-02&enddt=2021-03-04&ciks=0000320193,0000000042&from=100",
            Json(500, 1));
        var r = await _service.SearchAsync(new FullTextSearchQuery
        {
            Query = "apple",
            Forms = [" 10-K ", "8-K"],
            StartDate = new DateOnly(2020, 1, 2),
            EndDate = new DateOnly(2021, 3, 4),
            Ciks = [320193, 42],
            From = 100
        });
        Assert.Equal(100, r.From);
    }

    [Fact]
    public async Task SearchAsync_StartOnly_EndDefaultsToToday()
    {
        Respond(Base + "x&dateRange=custom&startdt=2020-01-02&enddt=2026-03-05", Json(0, 0));
        await _service.SearchAsync(new FullTextSearchQuery { Query = "x", StartDate = new DateOnly(2020, 1, 2) });
    }

    [Fact]
    public async Task SearchAsync_EndOnly_StartDefaultsTo2001()
    {
        Respond(Base + "x&dateRange=custom&startdt=2001-01-01&enddt=2020-01-02", Json(0, 0));
        await _service.SearchAsync(new FullTextSearchQuery { Query = "x", EndDate = new DateOnly(2020, 1, 2) });
    }

    [Fact]
    public async Task SearchAsync_SpacesAndQuotes_AreEscaped()
    {
        Respond(Base + "%22going%20concern%22%20risk", Json(0, 0));
        await _service.SearchAsync(new FullTextSearchQuery { Query = "\"going concern\" risk" });
    }

    [Fact]
    public async Task SearchAsync_FullHit_MapsEveryField()
    {
        const string body = """
            {"hits":{"total":{"value":1,"relation":"eq"},"hits":[{"_id":"0000320193-24-000123:aapl-10k.htm",
            "_source":{"form":"10-K","root_forms":["10-K"],"file_date":"2024-11-01","period_ending":"2024-09-28",
            "ciks":["0000320193","0000000042"],"display_names":["Apple Inc.  (AAPL)  (CIK 0000320193)"],
            "file_type":"10-K","file_description":"Annual report"}}]}}
            """;
        Respond(Base + "apple", body);
        var r = await _service.SearchAsync(new FullTextSearchQuery { Query = "apple" });
        Assert.Equal(1, r.TotalHits);
        Assert.Equal("eq", r.TotalRelation);
        var h = Assert.Single(r.Hits);
        Assert.Equal("0000320193-24-000123", h.AccessionNumber);
        Assert.Equal("aapl-10k.htm", h.FileName);
        Assert.Equal("10-K", h.FormType);
        Assert.Equal("10-K", h.RootForm);
        Assert.Equal(new DateOnly(2024, 11, 1), h.FilingDate);
        Assert.Equal(new DateOnly(2024, 9, 28), h.PeriodEnding);
        Assert.Equal(new long[] { 320193, 42 }, h.Ciks);
        Assert.Equal("Apple Inc.  (AAPL)  (CIK 0000320193)", Assert.Single(h.DisplayNames));
        Assert.Equal("10-K", h.FileType);
        Assert.Equal("Annual report", h.FileDescription);
        Assert.Equal("https://www.sec.gov/Archives/edgar/data/320193/000032019324000123/aapl-10k.htm", h.Url);
    }

    [Theory]
    [InlineData(0, 250, 100, 100)]
    [InlineData(200, 250, 50, null)]
    [InlineData(0, 0, 0, null)]
    [InlineData(9900, 20000, 100, null)]
    [InlineData(9800, 20000, 100, 9900)]
    public async Task SearchAsync_Paging_ComputesNextFrom(int from, long total, int count, int? expected)
    {
        string url = from > 0 ? $"{Base}x&from={from}" : Base + "x";
        Respond(url, Json(total, count, "gte"));
        var r = await _service.SearchAsync(new FullTextSearchQuery { Query = "x", From = from });
        Assert.Equal(expected, r.NextFrom);
        Assert.Equal("gte", r.TotalRelation);
    }

    [Fact]
    public async Task SearchAsync_IdWithoutColon_IsSkipped()
    {
        Respond(Base + "x", """{"hits":{"total":{"value":2,"relation":"eq"},"hits":[{"_id":"nocolon"},{"_id":"0000000001-24-000001:a.htm","_source":{"ciks":["1"]}}]}}""");
        var r = await _service.SearchAsync(new FullTextSearchQuery { Query = "x" });
        Assert.Equal("a.htm", Assert.Single(r.Hits).FileName);
    }

    [Fact]
    public async Task SearchAsync_MalformedJson_ThrowsFormatException()
    {
        Respond(Base + "x", "{not json");
        var ex = await Assert.ThrowsAsync<FormatException>(() => _service.SearchAsync(new FullTextSearchQuery { Query = "x" }));
        Assert.NotNull(ex.InnerException);
    }

    [Fact]
    public async Task SearchAsync_MissingHits_ThrowsFormatException()
    {
        Respond(Base + "x", "{}");
        await Assert.ThrowsAsync<FormatException>(() => _service.SearchAsync(new FullTextSearchQuery { Query = "x" }));
    }

    [Fact]
    public async Task SearchAsync_AccessDenied_Propagates()
    {
        _client.Setup(c => c.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SecEdgarAccessDeniedException("denied", null, false, null));
        await Assert.ThrowsAsync<SecEdgarAccessDeniedException>(() => _service.SearchAsync(new FullTextSearchQuery { Query = "x" }));
    }

    [Fact]
    public async Task SearchAsync_NullQuery_Throws() =>
        await Assert.ThrowsAsync<ArgumentNullException>(() => _service.SearchAsync(null!));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task SearchAsync_BlankQuery_Throws(string? q) =>
        await Assert.ThrowsAsync<ArgumentException>(() => _service.SearchAsync(new FullTextSearchQuery { Query = q! }));

    [Fact]
    public async Task SearchAsync_BlankFormEntries_AreIgnored()
    {
        Respond(Base + "x&forms=10-K", Json(0, 0));
        await _service.SearchAsync(new FullTextSearchQuery { Query = "x", Forms = ["10-K", " ", null!] });
    }

    [Fact]
    public async Task SearchAsync_OnlyBlankForms_OmitsFormsParameter()
    {
        Respond(Base + "x", Json(0, 0));
        await _service.SearchAsync(new FullTextSearchQuery { Query = "x", Forms = [" "] });
    }

    [Fact]
    public async Task SearchAsync_SkippedHit_NextFromUsesRawCount()
    {
        Respond(Base + "x", """{"hits":{"total":{"value":10,"relation":"eq"},"hits":[{"_id":"bad"},{"_id":"0000000001-24-000001:a.htm"},{"_id":"0000000001-24-000002:b.htm"}]}}""");
        var r = await _service.SearchAsync(new FullTextSearchQuery { Query = "x" });
        Assert.Equal(2, r.Hits.Count);
        Assert.Equal(3, r.NextFrom);
    }

    [Fact]
    public async Task SearchAsync_NegativeFrom_Throws() =>
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _service.SearchAsync(new FullTextSearchQuery { Query = "x", From = -1 }));

    [Fact]
    public async Task SearchAsync_StartAfterEnd_Throws() =>
        await Assert.ThrowsAsync<ArgumentException>(() => _service.SearchAsync(new FullTextSearchQuery
        {
            Query = "x",
            StartDate = new DateOnly(2021, 1, 1),
            EndDate = new DateOnly(2020, 1, 1)
        }));

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task SearchAsync_NonPositiveCik_Throws(long cik) =>
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _service.SearchAsync(new FullTextSearchQuery { Query = "x", Ciks = [cik] }));

    [Fact]
    public void Constructor_NullClient_Throws() =>
        Assert.Throws<ArgumentNullException>(() => new FullTextSearchService(null!));
}
