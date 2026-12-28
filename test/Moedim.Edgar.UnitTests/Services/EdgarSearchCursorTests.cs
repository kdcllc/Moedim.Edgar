using System.Buffers.Text;
using System.Text;
using Moedim.Edgar.Models.Fillings;
using Moedim.Edgar.Models.Submissions;
using Moedim.Edgar.Services;
using Moedim.Edgar.Services.Impl;

namespace Moedim.Edgar.UnitTests.Services;

public class EdgarSearchCursorTests
{
    private const long Cik = 320193;

    private readonly Mock<ISubmissionsService> _submissions = new();
    private readonly Mock<ICompanyLookupService> _lookup = new();
    private readonly EdgarSearchService _service;

    public EdgarSearchCursorTests()
    {
        _lookup.Setup(x => x.GetCikFromSymbolAsync("AAPL", It.IsAny<CancellationToken>()))
            .ReturnsAsync("0000320193");
        var recent = new SubmissionFilingColumns
        {
            AccessionNumber = ["k-1", "q-1", "k-2", "k-3"],
            Form = ["8-K", "10-Q", "8-K", "8-K"],
            FilingDate = ["2024-04-01", "2024-03-01", "2024-02-01", "2024-01-01"]
        };
        _submissions.Setup(x => x.GetAllFilingsAsync(Cik, It.IsAny<CancellationToken>()))
            .Returns(() => ToAsync(recent.ToFilings(Cik)));
        _service = new EdgarSearchService(_submissions.Object, _lookup.Object);
    }

    private static async IAsyncEnumerable<SubmissionFiling> ToAsync(IEnumerable<SubmissionFiling> filings)
    {
        foreach (var filing in filings)
        {
            await Task.Yield();
            yield return filing;
        }
    }

    [Fact]
    public async Task NextPageAsync_CursorFromFirstPage_ContinuesWithSameFilters()
    {
        var first = await SearchFirstPageAsync();

        first.Results.Select(r => r.AccessionNumber).Should().Equal("k-1", "k-2");
        first.NextCursor.Should().NotBeNullOrEmpty();

        var second = await _service.NextPageAsync(first.NextCursor!);

        second.Results.Select(r => r.AccessionNumber).Should().Equal("k-3");
        second.NextCursor.Should().BeNull();
        _lookup.Verify(x => x.GetCikFromSymbolAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SearchAsync_WithNextPage_CursorPayloadContainsNoUrl()
    {
        var first = await SearchFirstPageAsync();

        var payload = Encoding.UTF8.GetString(Base64Url.DecodeFromChars(first.NextCursor));

        payload.Should().Contain("\"cik\":320193").And.Contain("\"skip\":2");
        payload.Should().NotContain("http").And.NotContain("sec.gov").And.NotContain("/");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("!!!not-base64!!!")]
    [InlineData("bm90IGpzb24")] // base64url of "not json"
    public async Task NextPageAsync_UnreadableCursor_ThrowsArgumentException(string? cursor)
    {
        await AssertRejectedAsync(cursor!);
    }

    [Fact]
    public async Task NextPageAsync_TruncatedCursor_ThrowsArgumentException()
    {
        var first = await SearchFirstPageAsync();

        await AssertRejectedAsync(first.NextCursor![..^8]);
    }

    [Theory]
    [InlineData("\"v\":1", "\"v\":2")]
    [InlineData("\"cik\":320193", "\"cik\":0")]
    [InlineData("\"pageSize\":2", "\"pageSize\":0")]
    [InlineData("\"pageSize\":2", "\"pageSize\":1001")]
    [InlineData("\"skip\":2", "\"skip\":-1")]
    [InlineData("\"ownership\":", "\"ownership\":9")]
    public async Task NextPageAsync_TamperedField_ThrowsArgumentException(string original, string replacement)
    {
        var first = await SearchFirstPageAsync();
        var payload = Encoding.UTF8.GetString(Base64Url.DecodeFromChars(first.NextCursor));
        payload.Should().Contain(original);
        var tampered = payload.Replace(original, replacement);
        _submissions.Invocations.Clear();

        await AssertRejectedAsync(Base64Url.EncodeToString(Encoding.UTF8.GetBytes(tampered)));
    }

    private Task<EdgarSearchResponse> SearchFirstPageAsync() =>
        _service.SearchAsync(new EdgarSearchQuery { Symbol = "AAPL", FilingType = "8-K", PageSize = 2 });

    private async Task AssertRejectedAsync(string cursor)
    {
        _submissions.Invocations.Clear();

        var exception = await Assert.ThrowsAsync<ArgumentException>(() => _service.NextPageAsync(cursor));

        exception.ParamName.Should().Be("cursor");
        _submissions.Invocations.Should().BeEmpty();
    }
}
