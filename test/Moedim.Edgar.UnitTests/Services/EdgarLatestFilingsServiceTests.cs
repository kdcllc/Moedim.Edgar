using Microsoft.Extensions.Logging;
using Moedim.Edgar.Client;
using Moedim.Edgar.Models.Fillings;
using Moedim.Edgar.Services.Impl;

namespace Moedim.Edgar.UnitTests.Services;

public class EdgarLatestFilingsServiceTests
{
    private const string Feed = """
        <?xml version="1.0" encoding="ISO-8859-1" ?>
        <feed xmlns="http://www.w3.org/2005/Atom">
          <title>Latest Filings</title>
          <entry>
            <title>8-K - Apple Inc. (0000320193) (Filer)</title>
            <link rel="alternate" type="text/html" href="https://www.sec.gov/Archives/edgar/data/320193/000032019324000001/0000320193-24-000001-index.htm"/>
            <summary type="html"> &lt;b&gt;Filed:&lt;/b&gt; 2024-01-02 &lt;b&gt;AccNo:&lt;/b&gt; 0000320193-24-000001 &lt;b&gt;Size:&lt;/b&gt; 1 MB</summary>
            <category scheme="https://www.sec.gov/" label="form type" term="8-K"/>
          </entry>
          <entry>
            <title>4 - Doe John (0001234567) (Reporting)</title>
            <link rel="alternate" type="text/html" href="https://www.sec.gov/Archives/edgar/data/1234567/000123456724000002/0001234567-24-000002-index.htm"/>
            <summary type="html"> &lt;b&gt;Filed:&lt;/b&gt; 2024-01-03 &lt;b&gt;AccNo:&lt;/b&gt; 0001234567-24-000002 &lt;b&gt;Size:&lt;/b&gt; 9 KB</summary>
            <category scheme="https://www.sec.gov/" label="form type" term="4"/>
          </entry>
          <entry>
            <title>10-Q - Microsoft Corp (0000789019) (Filer)</title>
            <link rel="alternate" type="text/html" href="https://www.sec.gov/Archives/edgar/data/789019/000078901924000003/0000789019-24-000003-index.htm"/>
            <summary type="html"> &lt;b&gt;Filed:&lt;/b&gt; 2024-01-04 &lt;b&gt;AccNo:&lt;/b&gt; 0000789019-24-000003 &lt;b&gt;Size:&lt;/b&gt; 2 MB</summary>
            <category scheme="https://www.sec.gov/" label="form type" term="10-Q"/>
          </entry>
        </feed>
        """;

    private readonly Mock<ISecEdgarClient> _clientMock = new();
    private readonly EdgarLatestFilingsService _service;

    public EdgarLatestFilingsServiceTests()
    {
        _service = new EdgarLatestFilingsService(_clientMock.Object, new Mock<ILogger<EdgarLatestFilingsService>>().Object);
    }

    private void SetupResponse(string body) =>
        _clientMock.Setup(x => x.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(body);

    private void VerifyUrl(string expected) =>
        _clientMock.Verify(x => x.GetAsync(expected, It.IsAny<CancellationToken>()), Times.Once);

    [Fact(DisplayName = "Constructor with null client throws ArgumentNullException")]
    public void Constructor_NullClient_ThrowsArgumentNullException()
    {
        var ex = Assert.Throws<ArgumentNullException>(() => new EdgarLatestFilingsService(null!, null));
        ex.ParamName.Should().Be("client");
    }

    [Fact(DisplayName = "SearchAsync with null query throws")]
    public async Task SearchAsync_NullQuery_ThrowsArgumentNullException()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => _service.SearchAsync(null!));
    }

    [Theory(DisplayName = "SearchAsync builds the Atom URL for each owner filter")]
    [InlineData(EdgarSearchOwnershipFilter.Include, "include")]
    [InlineData(EdgarSearchOwnershipFilter.Exclude, "exclude")]
    [InlineData(EdgarSearchOwnershipFilter.Only, "only")]
    public async Task SearchAsync_OwnerFilter_BuildsExpectedUrl(EdgarSearchOwnershipFilter filter, string owner)
    {
        SetupResponse(Feed);
        await _service.SearchAsync(new EdgarLatestFilingsQuery { OwnershipFilter = filter });
        VerifyUrl($"https://www.sec.gov/cgi-bin/browse-edgar?action=getcurrent&type=&company=&dateb=&owner={owner}&start=0&count=40&output=atom");
    }

    [Theory(DisplayName = "SearchAsync builds the Atom URL for each count")]
    [InlineData(EdgarSearchResultsPerPage.Entries10, 10)]
    [InlineData(EdgarSearchResultsPerPage.Entries20, 20)]
    [InlineData(EdgarSearchResultsPerPage.Entries40, 40)]
    [InlineData(EdgarSearchResultsPerPage.Entries80, 80)]
    [InlineData(EdgarSearchResultsPerPage.Entries100, 100)]
    public async Task SearchAsync_ResultsPerPage_BuildsExpectedUrl(EdgarSearchResultsPerPage page, int count)
    {
        SetupResponse(Feed);
        await _service.SearchAsync(new EdgarLatestFilingsQuery { ResultsPerPage = page });
        VerifyUrl($"https://www.sec.gov/cgi-bin/browse-edgar?action=getcurrent&type=&company=&dateb=&owner=include&start=0&count={count}&output=atom");
    }

    [Fact(DisplayName = "SearchAsync URL-encodes the form type")]
    public async Task SearchAsync_FormTypeWithSlash_UrlEncodesType()
    {
        SetupResponse(Feed);
        await _service.SearchAsync(new EdgarLatestFilingsQuery { FormType = "10-K/A" });
        VerifyUrl("https://www.sec.gov/cgi-bin/browse-edgar?action=getcurrent&type=10-K%2FA&company=&dateb=&owner=include&start=0&count=40&output=atom");
    }

    [Fact(DisplayName = "SearchAsync leaves type empty for whitespace form type")]
    public async Task SearchAsync_WhitespaceFormType_LeavesTypeEmpty()
    {
        SetupResponse(Feed);
        await _service.SearchAsync(new EdgarLatestFilingsQuery { FormType = "   " });
        _clientMock.Verify(x => x.GetAsync(It.Is<string>(u => u.Contains("&type=&company=")), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact(DisplayName = "SearchAsync maps every field of each entry")]
    public async Task SearchAsync_ValidFeed_MapsAllFields()
    {
        SetupResponse(Feed);

        var result = await _service.SearchAsync(new EdgarLatestFilingsQuery());

        result.Should().HaveCount(3);
        result[0].Filing.Should().Be("8-K");
        result[0].EntityTitle.Should().Be("Apple Inc.");
        result[0].EntityCik.Should().Be(320193);
        result[0].DocumentsUrl.Should().Be("https://www.sec.gov/Archives/edgar/data/320193/000032019324000001/0000320193-24-000001-index.htm");
        result[0].FilingDate.Should().Be(new DateTime(2024, 1, 2));
        result[0].Description.Should().Be("Filed: 2024-01-02 AccNo: 0000320193-24-000001 Size: 1 MB");
        result[1].Filing.Should().Be("4");
        result[1].EntityTitle.Should().Be("Doe John");
        result[1].EntityCik.Should().Be(1234567);
        result[1].FilingDate.Should().Be(new DateTime(2024, 1, 3));
        result[2].Filing.Should().Be("10-Q");
        result[2].EntityCik.Should().Be(789019);
    }

    [Fact(DisplayName = "SearchAsync returns empty array for a feed without entries")]
    public async Task SearchAsync_EmptyFeed_ReturnsEmptyArray()
    {
        SetupResponse("""<?xml version="1.0"?><feed xmlns="http://www.w3.org/2005/Atom"><title>x</title></feed>""");

        var result = await _service.SearchAsync(new EdgarLatestFilingsQuery());

        result.Should().BeEmpty();
    }

    [Fact(DisplayName = "SearchAsync throws FormatException for malformed XML")]
    public async Task SearchAsync_MalformedXml_ThrowsFormatException()
    {
        SetupResponse("<html><body>no matching filings");

        var ex = await Assert.ThrowsAsync<FormatException>(() => _service.SearchAsync(new EdgarLatestFilingsQuery()));

        ex.InnerException.Should().BeOfType<System.Xml.XmlException>();
    }

    [Fact(DisplayName = "SearchAsync skips an entry whose title cannot be parsed")]
    public async Task SearchAsync_UnparsableTitle_SkipsEntry()
    {
        SetupResponse("""
            <feed xmlns="http://www.w3.org/2005/Atom">
              <entry><title>garbage title</title><link href="https://x/1"/><summary>Filed: 2024-01-02</summary><category term="8-K"/></entry>
              <entry><title>4 - Doe John (0001234567) (Reporting)</title><link href="https://x/2"/><summary>&lt;b&gt;Filed:&lt;/b&gt; 2024-01-03</summary><category term="4"/></entry>
            </feed>
            """);

        var result = await _service.SearchAsync(new EdgarLatestFilingsQuery());

        result.Should().ContainSingle().Which.Filing.Should().Be("4");
    }

    [Fact(DisplayName = "SearchAsync propagates access denied")]
    public async Task SearchAsync_AccessDenied_Propagates()
    {
        _clientMock.Setup(x => x.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SecEdgarAccessDeniedException("blocked", null, false, null));

        await Assert.ThrowsAsync<SecEdgarAccessDeniedException>(() => _service.SearchAsync(new EdgarLatestFilingsQuery()));
    }
}
