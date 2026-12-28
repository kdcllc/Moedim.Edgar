using System.Buffers.Text;
using System.Runtime.CompilerServices;
using System.Text;
using Moedim.Edgar.Models.Fillings;
using Moedim.Edgar.Models.Submissions;
using Moedim.Edgar.Services;
using Moedim.Edgar.Services.Impl;

namespace Moedim.Edgar.UnitTests.Services;

public class EdgarSearchServiceTests
{
    private const long Cik = 320193;
    private const string OverflowFile = "CIK0000320193-submissions-001.json";

    private readonly Mock<ISubmissionsService> _submissionsMock = new();
    private readonly Mock<ICompanyLookupService> _lookupMock = new();
    private readonly EdgarSearchService _service;

    public EdgarSearchServiceTests()
    {
        _lookupMock.Setup(x => x.GetCikFromSymbolAsync("AAPL", It.IsAny<CancellationToken>()))
            .ReturnsAsync("0000320193");
        _service = new EdgarSearchService(_submissionsMock.Object, _lookupMock.Object);
    }

    private static (string Accession, string Form, string Date) Row(int number, string form = "10-K", string date = "2023-06-15") =>
        ($"0000320193-23-{number:D6}", form, date);

    private static SubmissionFilingColumns Columns(params (string Accession, string Form, string Date)[] rows) => new()
    {
        AccessionNumber = rows.Select(r => r.Accession).ToArray(),
        Form = rows.Select(r => r.Form).ToArray(),
        FilingDate = rows.Select(r => r.Date).ToArray()
    };

    private void Arrange(SubmissionFilingColumns recent, SubmissionFilingColumns? overflow = null)
    {
        var document = new CompanySubmissions { Filings = new SubmissionFilingsIndex { Recent = recent } };
        if (overflow != null)
        {
            document.Filings.Files = [new SubmissionFilesEntry { Name = OverflowFile }];
            _submissionsMock.Setup(x => x.GetOverflowFilingsAsync(OverflowFile, It.IsAny<CancellationToken>()))
                .ReturnsAsync(overflow);
        }

        _submissionsMock.Setup(x => x.GetAllFilingsAsync(Cik, It.IsAny<CancellationToken>()))
            .Returns((long cik, CancellationToken ct) => AllFilings(cik, document, ct));
    }

    // Mirrors the ISubmissionsService contract: an overflow file is requested only when enumeration reaches it
    private async IAsyncEnumerable<SubmissionFiling> AllFilings(
        long cik,
        CompanySubmissions document,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        foreach (var filing in document.Filings.Recent.ToFilings(cik))
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return filing;
        }

        foreach (var file in document.Filings.Files)
        {
            var columns = await _submissionsMock.Object.GetOverflowFilingsAsync(file.Name, cancellationToken);
            foreach (var filing in columns.ToFilings(cik))
            {
                cancellationToken.ThrowIfCancellationRequested();
                yield return filing;
            }
        }
    }

    private static EdgarSearchQuery Query(int pageSize = 40) => new() { Symbol = "AAPL", PageSize = pageSize };

    private static string?[] Forms(EdgarSearchResponse response) => response.Results.Select(r => r.Filing).ToArray();

    private async Task<List<EdgarSearchResult>> SearchAll(EdgarSearchQuery query)
    {
        var results = new List<EdgarSearchResult>();
        await foreach (var result in _service.SearchAllAsync(query))
        {
            results.Add(result);
        }

        return results;
    }

    [Fact(DisplayName = "Constructor with null submissions service throws")]
    public void Constructor_NullSubmissions_ThrowsArgumentNullException()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => new EdgarSearchService(null!, _lookupMock.Object));

        exception.ParamName.Should().Be("submissions");
    }

    [Fact(DisplayName = "Constructor with null lookup service throws")]
    public void Constructor_NullLookup_ThrowsArgumentNullException()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => new EdgarSearchService(_submissionsMock.Object, null!));

        exception.ParamName.Should().Be("lookup");
    }

    [Fact(DisplayName = "SearchAsync with null query throws")]
    public async Task SearchAsync_NullQuery_ThrowsArgumentNullException()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => _service.SearchAsync(null!));
    }

    [Theory(DisplayName = "SearchAsync without a symbol throws")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public async Task SearchAsync_MissingSymbol_ThrowsArgumentException(string? symbol)
    {
        var exception = await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.SearchAsync(new EdgarSearchQuery { Symbol = symbol! }));

        exception.Message.Should().Contain("Symbol is required");
    }

    [Theory(DisplayName = "SearchAsync rejects PageSize outside 1-1000")]
    [InlineData(0)]
    [InlineData(1001)]
    public async Task SearchAsync_PageSizeOutOfRange_Throws(int pageSize)
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _service.SearchAsync(Query(pageSize)));
    }

    [Theory(DisplayName = "SearchAsync accepts PageSize at the bounds")]
    [InlineData(1)]
    [InlineData(1000)]
    public async Task SearchAsync_PageSizeAtBounds_ReturnsResults(int pageSize)
    {
        Arrange(Columns(Row(1)));

        var response = await _service.SearchAsync(Query(pageSize));

        response.Results.Should().HaveCount(1);
    }

    [Fact(DisplayName = "SearchAsync form filter includes amendments only for that form")]
    public async Task SearchAsync_FilingType_MatchesFormAndAmendments()
    {
        Arrange(Columns(Row(1, "10-K"), Row(2, "10-K/A"), Row(3, "10-KT"), Row(4, "10-Q"), Row(5, "10-k")));
        var query = Query();
        query.FilingType = "10-K";

        var response = await _service.SearchAsync(query);

        Forms(response).Should().Equal("10-K", "10-K/A", "10-k");
    }

    [Fact(DisplayName = "SearchAsync date bounds are inclusive by calendar day")]
    public async Task SearchAsync_DateFilters_AreInclusive()
    {
        Arrange(Columns(
            Row(1, date: "2023-07-01"),
            Row(2, date: "2023-06-30"),
            Row(3, date: "2023-06-01"),
            Row(4, date: "2023-05-31")));
        var query = Query();
        query.PriorTo = new DateTime(2023, 6, 30, 0, 0, 0);
        query.FiledAfter = new DateTime(2023, 6, 1, 18, 0, 0);

        var response = await _service.SearchAsync(query);

        response.Results.Select(r => r.FilingDate).Should()
            .Equal(new DateTime(2023, 6, 30), new DateTime(2023, 6, 1));
    }

    [Theory(DisplayName = "SearchAsync drops unknown filing dates when a date bound is set")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SearchAsync_UnknownDateWithBound_IsExcluded(bool lowerBound)
    {
        Arrange(Columns(Row(1, date: "")));
        var query = Query();
        if (lowerBound) query.FiledAfter = DateTime.MinValue;
        else query.PriorTo = DateTime.MaxValue;

        var response = await _service.SearchAsync(query);

        response.Results.Should().BeEmpty();
    }

    [Theory(DisplayName = "SearchAsync applies the ownership filter")]
    [InlineData(EdgarSearchOwnershipFilter.Exclude, new[] { "10-K", "8-K" })]
    [InlineData(EdgarSearchOwnershipFilter.Only, new[] { "3", "4", "5", "3/A", "4/A", "5/A" })]
    [InlineData(EdgarSearchOwnershipFilter.Include, new[] { "10-K", "3", "4", "5", "3/A", "4/A", "5/A", "8-K" })]
    public async Task SearchAsync_OwnershipFilter_SelectsForms(EdgarSearchOwnershipFilter filter, string[] expected)
    {
        string[] forms = ["10-K", "3", "4", "5", "3/A", "4/A", "5/A", "8-K"];
        Arrange(Columns(forms.Select((f, i) => Row(i + 1, f)).ToArray()));
        var query = Query();
        query.OwnershipFilter = filter;

        var response = await _service.SearchAsync(query);

        Forms(response).Should().Equal(expected);
    }

    [Fact(DisplayName = "SearchAsync maps filings to results with SEC URLs")]
    public async Task SearchAsync_Filing_MapsFieldsAndUrls()
    {
        var columns = Columns(("0000320193-23-000077", "10-Q", "2023-08-04"));
        columns.PrimaryDocument = ["aapl-20230701.htm"];
        columns.PrimaryDocDescription = ["10-Q"];
        columns.ReportDate = ["2023-07-01"];
        columns.AcceptanceDateTime = ["2023-08-03T18:04:43.000Z"];
        columns.Items = ["2.02,9.01"];
        columns.IsXbrl = [1];
        columns.IsInlineXbrl = [1];
        Arrange(columns);

        var result = (await _service.SearchAsync(Query())).Results.Single();

        result.DocumentsUrl.Should().Be("https://www.sec.gov/Archives/edgar/data/320193/000032019323000077/0000320193-23-000077-index.htm");
        result.PrimaryDocumentUrl.Should().Be("https://www.sec.gov/Archives/edgar/data/320193/000032019323000077/aapl-20230701.htm");
        result.InteractiveDataUrl.Should().Be("https://www.sec.gov/cgi-bin/viewer?action=view&cik=320193&accession_number=0000320193-23-000077&xbrl_type=v");
        result.Filing.Should().Be("10-Q");
        result.Description.Should().Be("10-Q");
        result.FilingDate.Should().Be(new DateTime(2023, 8, 4));
        result.ReportDate.Should().Be(new DateTime(2023, 7, 1));
        result.AcceptanceDateTime.Should().Be(new DateTimeOffset(2023, 8, 3, 18, 4, 43, TimeSpan.Zero));
        result.AccessionNumber.Should().Be("0000320193-23-000077");
        result.PrimaryDocument.Should().Be("aapl-20230701.htm");
        result.Items.Should().Equal("2.02", "9.01");
        result.IsXbrl.Should().BeTrue();
        result.IsInlineXbrl.Should().BeTrue();
    }

    [Fact(DisplayName = "SearchAsync omits URLs that have no source data")]
    public async Task SearchAsync_NoDocumentOrXbrl_ReturnsNullUrls()
    {
        Arrange(Columns(Row(1)));

        var result = (await _service.SearchAsync(Query())).Results.Single();

        result.PrimaryDocumentUrl.Should().BeNull();
        result.InteractiveDataUrl.Should().BeNull();
    }

    [Fact(DisplayName = "NextPageAsync pages through all matches without gaps or duplicates")]
    public async Task NextPageAsync_ThreePages_AreGapless()
    {
        Arrange(Columns(Enumerable.Range(1, 25).Select(i => Row(i)).ToArray()));

        var page1 = await _service.SearchAsync(Query(10));
        var page2 = await _service.NextPageAsync(page1.NextCursor!);
        var page3 = await _service.NextPageAsync(page2.NextCursor!);

        page1.NextCursor.Should().NotBeNullOrEmpty().And.MatchRegex("^[A-Za-z0-9_-]+$");
        page2.NextCursor.Should().NotBeNullOrEmpty();
        page3.NextCursor.Should().BeNull();
        page1.Results.Concat(page2.Results).Concat(page3.Results).Select(r => r.AccessionNumber)
            .Should().Equal(Enumerable.Range(1, 25).Select(i => Row(i).Accession));
    }

    [Fact(DisplayName = "SearchAsync returns no cursor when the last page is exactly full")]
    public async Task SearchAsync_ExactlyOnePage_HasNullCursor()
    {
        Arrange(Columns(Row(1), Row(2)));

        var response = await _service.SearchAsync(Query(2));

        response.NextCursor.Should().BeNull();
    }

    [Fact(DisplayName = "NextPageAsync keeps the filters and needs no symbol lookup")]
    public async Task NextPageAsync_Cursor_CarriesFilters()
    {
        Arrange(Columns(
            Row(1, "4", "2023-06-20"),
            Row(2, "10-Q", "2023-06-20"),
            Row(3, "4", "2023-06-10"),
            Row(4, "4", "2023-05-01")));
        var query = Query(1);
        query.FilingType = "4";
        query.OwnershipFilter = EdgarSearchOwnershipFilter.Only;
        query.FiledAfter = new DateTime(2023, 6, 1);
        query.PriorTo = new DateTime(2023, 6, 30);
        var page1 = await _service.SearchAsync(query);
        _lookupMock.Invocations.Clear();

        var page2 = await _service.NextPageAsync(page1.NextCursor!);

        page2.Results.Select(r => r.AccessionNumber).Should().Equal(Row(3).Accession);
        page2.NextCursor.Should().BeNull();
        _lookupMock.Invocations.Should().BeEmpty();
    }

    [Theory(DisplayName = "NextPageAsync rejects an invalid cursor")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("!!not base64!!")]
    [InlineData("bm90IGpzb24")]
    [InlineData("bnVsbA")]
    public async Task NextPageAsync_InvalidCursor_Throws(string? cursor)
    {
        var exception = await Assert.ThrowsAsync<ArgumentException>(() => _service.NextPageAsync(cursor!));

        exception.ParamName.Should().Be("cursor");
        exception.Message.Should().StartWith("Invalid search cursor.");
    }

    [Theory(DisplayName = "NextPageAsync rejects a cursor with unusable values")]
    [InlineData("""{"v":2,"cik":320193,"ownership":1,"pageSize":10,"skip":0}""")]
    [InlineData("""{"v":1,"cik":0,"ownership":1,"pageSize":10,"skip":0}""")]
    [InlineData("""{"v":1,"cik":320193,"ownership":9,"pageSize":10,"skip":0}""")]
    [InlineData("""{"v":1,"cik":320193,"ownership":1,"pageSize":1001,"skip":0}""")]
    [InlineData("""{"v":1,"cik":320193,"ownership":1,"pageSize":10,"skip":-1}""")]
    public async Task NextPageAsync_UnusableValues_Throws(string json)
    {
        var cursor = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(json));

        var exception = await Assert.ThrowsAsync<ArgumentException>(() => _service.NextPageAsync(cursor));

        exception.ParamName.Should().Be("cursor");
    }

    [Fact(DisplayName = "SearchAsync does not read overflow files when recent filings fill the page")]
    public async Task SearchAsync_PageFilledByRecent_SkipsOverflow()
    {
        Arrange(Columns(Row(1), Row(2), Row(3)), Columns(Row(4)));

        await _service.SearchAsync(Query(2));

        _submissionsMock.Verify(
            x => x.GetOverflowFilingsAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "SearchAsync pulls at most one filing beyond the page")]
    public async Task SearchAsync_FirstPage_PullsAtMostPageSizePlusOne()
    {
        var pulled = 0;

        async IAsyncEnumerable<SubmissionFiling> CountingFilings()
        {
            for (var i = 1; i <= 100; i++)
            {
                pulled++;
                await Task.Yield();
                yield return new SubmissionFiling(
                    Cik, Row(i).Accession, new DateTime(2023, 6, 15), null, null, "10-K", "", "", [], false, false);
            }
        }

        _submissionsMock.Setup(x => x.GetAllFilingsAsync(Cik, It.IsAny<CancellationToken>()))
            .Returns(CountingFilings());

        var response = await _service.SearchAsync(Query(10));

        pulled.Should().BeLessThanOrEqualTo(11);
        response.Results.Should().HaveCount(10);
        response.NextCursor.Should().NotBeNull();
    }

    [Fact(DisplayName = "SearchAllAsync continues into overflow files")]
    public async Task SearchAllAsync_OverflowFile_IsIncluded()
    {
        Arrange(Columns(Row(1), Row(2)), Columns(Row(3), Row(4)));

        var results = await SearchAll(Query(1));

        results.Select(r => r.AccessionNumber).Should()
            .Equal(Enumerable.Range(1, 4).Select(i => Row(i).Accession));
        _submissionsMock.Verify(
            x => x.GetOverflowFilingsAsync(OverflowFile, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact(DisplayName = "SearchAllAsync stops when cancelled")]
    public async Task SearchAllAsync_Cancelled_Throws()
    {
        Arrange(Columns(Row(1), Row(2)));
        using var cts = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var _ in _service.SearchAllAsync(Query(), cts.Token))
            {
                cts.Cancel();
            }
        });
    }
}
