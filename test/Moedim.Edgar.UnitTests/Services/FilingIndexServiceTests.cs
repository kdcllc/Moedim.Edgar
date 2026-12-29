using System.Net;
using Moedim.Edgar.Client;
using Moedim.Edgar.Services.Impl;

namespace Moedim.Edgar.UnitTests.Services;

public class FilingIndexServiceTests
{
    private const string IndexUrl = "https://www.sec.gov/Archives/edgar/data/320193/000032019324000123/index.json";
    private const string FolderUrl = "https://www.sec.gov/Archives/edgar/data/320193/000032019324000123";

    private const string IndexJson = """
        {"directory":{"item":[
          {"last-modified":"2024-11-01 16:30:05","name":"aapl-20240928.htm","type":"text.gif","size":"1234"},
          {"last-modified":"not a date","name":"data.xml","type":"text.gif","size":""},
          {"last-modified":"2024-11-01 16:30:06","name":"sub","type":"folder.gif","size":99}
        ],"name":"/Archives/edgar/data/320193/000032019324000123","parent-dir":"/Archives/edgar/data/320193"}}
        """;

    private const string DailyIdx = """
        Description:           Master Index of EDGAR Dissemination Feed
        Last Data Received:    November 15, 2024
        Comments:              webmaster@sec.gov
        Company Name|Form Type
        CIK|Company Name|Form Type|Date Filed|File Name
        --------------------------------------------------------------------------------
        320193|Apple Inc.|4|20241115|edgar/data/320193/0000320193-24-000123.txt
        1318605|Tesla, Inc.|10-K|20241115|edgar/data/1318605/0001318605-24-000001.txt
        789019|MICROSOFT CORP|8-K|2024-11-15|edgar/data/789019/somefile.htm
        garbage line
        abc|Bad Cik|4|20241115|edgar/data/1/x.txt
        """;

    private readonly Mock<ISecEdgarClient> _client = new(MockBehavior.Strict);
    private readonly FilingIndexService _service;

    public FilingIndexServiceTests() => _service = new FilingIndexService(_client.Object);

    private void Respond(string url, string content) =>
        _client.Setup(x => x.GetAsync(url, It.IsAny<CancellationToken>())).ReturnsAsync(content);

    private void Fail(string url, SecEdgarException ex) =>
        _client.Setup(x => x.GetAsync(url, It.IsAny<CancellationToken>())).ThrowsAsync(ex);

    [Fact]
    public void Constructor_NullClient_Throws() =>
        Assert.Throws<ArgumentNullException>(() => new FilingIndexService(null!));

    [Theory]
    [InlineData("0000320193-24-000123")]
    [InlineData("000032019324000123")]
    public async Task GetFilingIndexAsync_DashedOrPlainAccession_RequestsExactUrl(string accession)
    {
        Respond(IndexUrl, IndexJson);

        var index = await _service.GetFilingIndexAsync(320193, accession);

        _client.Verify(x => x.GetAsync(IndexUrl, It.IsAny<CancellationToken>()), Times.Once);
        index.DirectoryName.Should().Be("/Archives/edgar/data/320193/000032019324000123");
        index.ParentDirectory.Should().Be("/Archives/edgar/data/320193");
    }

    [Fact]
    public async Task GetFilingIndexAsync_Items_AreMapped()
    {
        Respond(IndexUrl, IndexJson);

        var index = await _service.GetFilingIndexAsync(320193, "0000320193-24-000123");

        index.Items.Should().HaveCount(3);
        index.Items[0].Name.Should().Be("aapl-20240928.htm");
        index.Items[0].Type.Should().Be("text.gif");
        index.Items[0].Size.Should().Be(1234);
        index.Items[0].LastModified.Should().Be(new DateTime(2024, 11, 1, 16, 30, 5));
        index.Items[0].Url.Should().Be($"{FolderUrl}/aapl-20240928.htm");
        index.Items[1].Size.Should().BeNull();
        index.Items[1].LastModified.Should().BeNull();
        index.Items[2].Size.Should().Be(99);
    }

    [Theory]
    [InlineData("{not json")]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("{\"directory\":5}")]
    public async Task GetFilingIndexAsync_MalformedOrMissingDirectory_ThrowsFormatException(string json)
    {
        Respond(IndexUrl, json);

        await Assert.ThrowsAsync<FormatException>(() => _service.GetFilingIndexAsync(320193, "0000320193-24-000123"));
    }

    [Fact]
    public async Task GetFilingIndexAsync_MalformedJson_KeepsInnerException()
    {
        Respond(IndexUrl, "{not json");

        var ex = await Assert.ThrowsAsync<FormatException>(() => _service.GetFilingIndexAsync(320193, "0000320193-24-000123"));

        ex.InnerException.Should().NotBeNull();
    }

    [Theory]
    [InlineData(0, "0000320193-24-000123")]
    [InlineData(-1, "0000320193-24-000123")]
    public async Task GetFilingIndexAsync_InvalidCik_ThrowsArgumentOutOfRange(long cik, string accession)
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _service.GetFilingIndexAsync(cik, accession));
        _client.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("123")]
    [InlineData("../../etc")]
    public async Task GetFilingIndexAsync_InvalidAccession_ThrowsArgumentException(string accession)
    {
        await Assert.ThrowsAsync<ArgumentException>(() => _service.GetFilingIndexAsync(320193, accession));
        _client.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(2024, 1, 5, "2024/QTR1", "20240105")]
    [InlineData(2024, 3, 29, "2024/QTR1", "20240329")]
    [InlineData(2024, 4, 1, "2024/QTR2", "20240401")]
    [InlineData(2024, 9, 30, "2024/QTR3", "20240930")]
    [InlineData(2024, 11, 15, "2024/QTR4", "20241115")]
    public async Task GetDailyIndexAsync_Date_RequestsQuarterUrl(int y, int m, int d, string path, string stamp)
    {
        string url = $"https://www.sec.gov/Archives/edgar/daily-index/{path}/master.{stamp}.idx";
        Respond(url, DailyIdx);

        await _service.GetDailyIndexAsync(new DateOnly(y, m, d));

        _client.Verify(x => x.GetAsync(url, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetDailyIndexAsync_NullForm_ParsesAllLinesSkippingHeaderAndMalformed()
    {
        Respond(DailyUrl, DailyIdx);

        var entries = await _service.GetDailyIndexAsync(new DateOnly(2024, 11, 15));

        entries.Should().HaveCount(3);
        entries[0].Cik.Should().Be(320193);
        entries[0].CompanyName.Should().Be("Apple Inc.");
        entries[0].FormType.Should().Be("4");
        entries[0].DateFiled.Should().Be(new DateOnly(2024, 11, 15));
        entries[0].FileName.Should().Be("edgar/data/320193/0000320193-24-000123.txt");
        entries[0].Url.Should().Be("https://www.sec.gov/Archives/edgar/data/320193/0000320193-24-000123.txt");
        entries[2].DateFiled.Should().Be(new DateOnly(2024, 11, 15));
    }

    private const string DailyUrl = "https://www.sec.gov/Archives/edgar/daily-index/2024/QTR4/master.20241115.idx";

    [Fact]
    public async Task GetDailyIndexAsync_AccessionDerivation_DerivedOnlyWhenFileNameMatches()
    {
        Respond(DailyUrl, DailyIdx);

        var entries = await _service.GetDailyIndexAsync(new DateOnly(2024, 11, 15));

        entries[0].AccessionNumber.Should().Be("0000320193-24-000123");
        entries[1].AccessionNumber.Should().Be("0001318605-24-000001");
        entries[2].AccessionNumber.Should().BeNull();
    }

    [Theory]
    [InlineData("10-k")]
    [InlineData(" 10-K ")]
    [InlineData("10-K")]
    public async Task GetDailyIndexAsync_FormFilter_CaseInsensitiveExact(string form)
    {
        Respond(DailyUrl, DailyIdx);

        var entries = await _service.GetDailyIndexAsync(new DateOnly(2024, 11, 15), form);

        entries.Should().ContainSingle().Which.CompanyName.Should().Be("Tesla, Inc.");
    }

    [Fact]
    public async Task GetDailyIndexAsync_FormFilter_IsExactNotPrefix()
    {
        Respond(DailyUrl, DailyIdx);

        var entries = await _service.GetDailyIndexAsync(new DateOnly(2024, 11, 15), "10");

        entries.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GetDailyIndexAsync_BlankForm_ReturnsAll(string form)
    {
        Respond(DailyUrl, DailyIdx);

        var entries = await _service.GetDailyIndexAsync(new DateOnly(2024, 11, 15), form);

        entries.Should().HaveCount(3);
    }

    [Fact]
    public async Task GetDailyIndexAsync_NotFound_ReturnsEmpty()
    {
        Fail(DailyUrl, new SecEdgarException("nf", HttpStatusCode.NotFound, DailyUrl));

        var entries = await _service.GetDailyIndexAsync(new DateOnly(2024, 11, 15));

        entries.Should().BeEmpty();
    }

    [Fact]
    public async Task GetDailyIndexAsync_ServerError_Propagates()
    {
        Fail(DailyUrl, new SecEdgarException("boom", HttpStatusCode.InternalServerError, DailyUrl));

        var ex = await Assert.ThrowsAsync<SecEdgarException>(() => _service.GetDailyIndexAsync(new DateOnly(2024, 11, 15)));

        ex.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
    }

    [Fact]
    public async Task GetDailyIndexAsync_AccessDenied_Propagates()
    {
        Fail(DailyUrl, new SecEdgarAccessDeniedException("blocked", DailyUrl, true, null));

        await Assert.ThrowsAsync<SecEdgarAccessDeniedException>(() => _service.GetDailyIndexAsync(new DateOnly(2024, 11, 15)));
    }
}
