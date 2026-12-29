using Moedim.Edgar.Client;
using Moedim.Edgar.Models.Fillings;
using Moedim.Edgar.Services;
using Moedim.Edgar.Services.Impl;

namespace Moedim.Edgar.UnitTests.Services;

public class ThirteenFServiceTests
{
    private const string Folder = "https://www.sec.gov/Archives/edgar/data/1067983/000095012324011111";

    private const string Primary = """
        <?xml version="1.0" encoding="UTF-8"?>
        <edgarSubmission xmlns="http://www.sec.gov/edgar/thirteenffiler" xmlns:com="http://www.sec.gov/edgar/common">
          <headerData>
            <submissionType>13F-HR</submissionType>
            <filerInfo><filer><credentials><cik>0001067983</cik><ccc>XXXXXXXX</ccc></credentials></filer></filerInfo>
          </headerData>
          <formData>
            <coverPage>
              <reportCalendarOrQuarter>09-30-2024</reportCalendarOrQuarter>
              <filingManager><name>Berkshire Hathaway Inc</name></filingManager>
            </coverPage>
            <summaryPage><tableEntryTotal>3</tableEntryTotal><tableValueTotal>1234567890</tableValueTotal></summaryPage>
          </formData>
        </edgarSubmission>
        """;

    private const string PrimaryAmend = """
        <edgarSubmission xmlns="http://www.sec.gov/edgar/thirteenffiler">
          <headerData><submissionType>13F-HR/A</submissionType></headerData>
          <formData><coverPage><reportCalendarOrQuarter>12-31-2023</reportCalendarOrQuarter>
            <amendmentInfo><amendmentType>RESTATEMENT</amendmentType></amendmentInfo>
            <filingManager><name>X Mgmt</name></filingManager></coverPage></formData>
        </edgarSubmission>
        """;

    private const string Table = """
        <informationTable xmlns="http://www.sec.gov/edgar/document/thirteenf/informationtable">
          <infoTable>
            <nameOfIssuer>APPLE INC</nameOfIssuer><titleOfClass>COM</titleOfClass><cusip>037833100</cusip>
            <value>69900000</value>
            <shrsOrPrnAmt><sshPrnamt>300000000</sshPrnamt><sshPrnamtType>SH</sshPrnamtType></shrsOrPrnAmt>
            <investmentDiscretion>DFND</investmentDiscretion>
            <votingAuthority><Sole>300000000</Sole><Shared>0</Shared><None>0</None></votingAuthority>
          </infoTable>
          <infoTable>
            <nameOfIssuer>BOND CO</nameOfIssuer><titleOfClass>NOTE</titleOfClass><cusip>111111AA1</cusip>
            <value>1,000</value>
            <shrsOrPrnAmt><sshPrnamt>5000</sshPrnamt><sshPrnamtType>PRN</sshPrnamtType></shrsOrPrnAmt>
            <putCall>Put</putCall><investmentDiscretion>SOLE</investmentDiscretion>
            <votingAuthority><Sole>1</Sole><Shared>2</Shared><None>3</None></votingAuthority>
          </infoTable>
          <infoTable>
            <nameOfIssuer>FIGI CO</nameOfIssuer><titleOfClass>COM</titleOfClass><cusip>222222BB2</cusip>
            <figi>BBG000B9XRY4</figi><value>42</value>
            <shrsOrPrnAmt><sshPrnamt>7</sshPrnamt><sshPrnamtType>SH</sshPrnamtType></shrsOrPrnAmt>
            <investmentDiscretion>OTR</investmentDiscretion><otherManager>4</otherManager>
            <votingAuthority><Sole>0</Sole><Shared>0</Shared><None>7</None></votingAuthority>
          </infoTable>
        </informationTable>
        """;

    private const string TableUnprefixed = """
        <informationTable><infoTable><nameOfIssuer>A</nameOfIssuer><cusip>C</cusip><value>5</value>
        <shrsOrPrnAmt><sshPrnamt>2</sshPrnamt><sshPrnamtType>SH</sshPrnamtType></shrsOrPrnAmt></infoTable></informationTable>
        """;

    private readonly Mock<ISecEdgarClient> _client = new(MockBehavior.Strict);
    private readonly Mock<IFilingIndexService> _index = new(MockBehavior.Strict);
    private readonly ThirteenFService _service;

    public ThirteenFServiceTests() => _service = new ThirteenFService(_client.Object, _index.Object);

    private static FilingIndexItem Item(string name) => new() { Name = name, Url = $"{Folder}/{name}" };

    private void SetupIndex(params string[] names) =>
        _index.Setup(x => x.GetFilingIndexAsync(1067983, "0000950123-24-011111", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FilingIndex { Items = names.Select(Item).ToList() });

    private void Respond(string name, string content) =>
        _client.Setup(x => x.GetAsync($"{Folder}/{name}", It.IsAny<CancellationToken>())).ReturnsAsync(content);

    [Fact]
    public void Constructor_NullDependencies_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => new ThirteenFService(null!, _index.Object));
        Assert.Throws<ArgumentNullException>(() => new ThirteenFService(_client.Object, null!));
    }

    [Fact]
    public void ParseReport_NamespacedHr_MapsEveryField()
    {
        var r = _service.ParseReport(Primary, Table);

        Assert.Equal("13F-HR", r.FormType);
        Assert.False(r.IsAmendment);
        Assert.Null(r.AmendmentType);
        Assert.Equal(1067983L, r.FilerCik);
        Assert.Equal(new DateOnly(2024, 9, 30), r.PeriodOfReport);
        Assert.Equal("Berkshire Hathaway Inc", r.FilingManagerName);
        Assert.Equal(3, r.TableEntryTotal);
        Assert.Equal(1234567890m, r.TableValueTotal);
        Assert.Equal(3, r.Holdings.Count);

        var a = r.Holdings[0];
        Assert.Equal("APPLE INC", a.NameOfIssuer);
        Assert.Equal("COM", a.TitleOfClass);
        Assert.Equal("037833100", a.Cusip);
        Assert.Null(a.Figi);
        Assert.Equal(69900000m, a.Value);
        Assert.Equal(300000000m, a.SharesOrPrincipalAmount);
        Assert.Equal("SH", a.SharesOrPrincipalType);
        Assert.Null(a.PutCall);
        Assert.Equal("DFND", a.InvestmentDiscretion);
        Assert.Null(a.OtherManager);
        Assert.Equal(300000000L, a.VotingSole);
        Assert.Equal(0L, a.VotingShared);
        Assert.Equal(0L, a.VotingNone);

        var b = r.Holdings[1];
        Assert.Equal("PRN", b.SharesOrPrincipalType);
        Assert.Equal("Put", b.PutCall);
        Assert.Equal(1000m, b.Value);
        Assert.Equal(1L, b.VotingSole);
        Assert.Equal(2L, b.VotingShared);
        Assert.Equal(3L, b.VotingNone);

        var c = r.Holdings[2];
        Assert.Equal("BBG000B9XRY4", c.Figi);
        Assert.Equal("4", c.OtherManager);
        Assert.Equal("OTR", c.InvestmentDiscretion);
        Assert.Equal(7L, c.VotingNone);
    }

    [Fact]
    public void ParseReport_Amendment_SetsAmendmentFields()
    {
        var r = _service.ParseReport(PrimaryAmend, TableUnprefixed);

        Assert.Equal("13F-HR/A", r.FormType);
        Assert.True(r.IsAmendment);
        Assert.Equal("RESTATEMENT", r.AmendmentType);
        Assert.Null(r.FilerCik);
        Assert.Null(r.TableEntryTotal);
        Assert.Null(r.TableValueTotal);
        Assert.Equal(new DateOnly(2023, 12, 31), r.PeriodOfReport);
    }

    [Fact]
    public void ParseReport_UnprefixedTable_MapsRowAndDefaults()
    {
        var h = Assert.Single(_service.ParseReport(Primary, TableUnprefixed).Holdings);

        Assert.Equal("A", h.NameOfIssuer);
        Assert.Equal(string.Empty, h.TitleOfClass);
        Assert.Equal(5m, h.Value);
        Assert.Equal(2m, h.SharesOrPrincipalAmount);
        Assert.Equal(0L, h.VotingSole);
    }

    [Fact]
    public void ParseReport_MalformedXml_ThrowsFormatExceptionWithInner()
    {
        var ex = Assert.Throws<FormatException>(() => _service.ParseReport("<edgarSubmission><x>", Table));
        Assert.NotNull(ex.InnerException);
        Assert.Throws<FormatException>(() => _service.ParseReport(Primary, "<informationTable>"));
    }

    [Fact]
    public void ParseReport_WrongRoot_ThrowsFormatException()
    {
        Assert.Throws<FormatException>(() => _service.ParseReport(Table, Table));
        Assert.Throws<FormatException>(() => _service.ParseReport(Primary, Primary));
    }

    [Theory]
    [InlineData(null, "<a/>")]
    [InlineData("  ", "<a/>")]
    [InlineData("<a/>", null)]
    [InlineData("<a/>", "")]
    public void ParseReport_BlankArgument_ThrowsArgumentException(string? p, string? t) =>
        Assert.ThrowsAny<ArgumentException>(() => _service.ParseReport(p!, t!));

    [Theory]
    [InlineData(1067983L, "bad")]
    [InlineData(1067983L, null)]
    public async Task GetReportAsync_BadAccession_ThrowsArgumentException(long cik, string? acc) =>
        await Assert.ThrowsAnyAsync<ArgumentException>(() => _service.GetReportAsync(cik, acc!));

    [Fact]
    public async Task GetReportAsync_BadCik_ThrowsArgumentOutOfRange() =>
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _service.GetReportAsync(0, "0000950123-24-011111"));

    [Fact]
    public async Task GetReportAsync_TableBeforePrimary_FindsBothAndSetsMetadata()
    {
        SetupIndex("0000950123-24-011111.txt", "xslForm13F_X02/primary_doc.xml", "infotable.xml", "primary_doc.xml");
        Respond("infotable.xml", Table);
        Respond("primary_doc.xml", Primary);

        var r = await _service.GetReportAsync(1067983, "000095012324011111");

        Assert.Equal("0000950123-24-011111", r.AccessionNumber);
        Assert.Equal($"{Folder}/infotable.xml", r.InformationTableUrl);
        Assert.Equal(3, r.Holdings.Count);
        Assert.Equal("13F-HR", r.FormType);
    }

    [Fact]
    public async Task GetReportAsync_PrimaryFirst_StopsFetchingAfterBoth()
    {
        SetupIndex("primary_doc.xml", "infotable.xml", "extra.xml");
        Respond("primary_doc.xml", Primary);
        Respond("infotable.xml", Table);

        var r = await _service.GetReportAsync(1067983, "0000950123-24-011111");

        Assert.Equal(3, r.Holdings.Count);
        _client.Verify(x => x.GetAsync($"{Folder}/extra.xml", It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GetReportAsync_MissingInformationTable_ThrowsNamingAccession()
    {
        SetupIndex("primary_doc.xml", "notes.txt");
        Respond("primary_doc.xml", Primary);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.GetReportAsync(1067983, "0000950123-24-011111"));

        Assert.Contains("0000950123-24-011111", ex.Message);
        Assert.Contains("information table", ex.Message);
    }

    [Fact]
    public async Task GetReportAsync_MissingPrimary_ThrowsNamingAccession()
    {
        SetupIndex("infotable.xml");
        Respond("infotable.xml", Table);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.GetReportAsync(1067983, "0000950123-24-011111"));

        Assert.Contains("0000950123-24-011111", ex.Message);
        Assert.Contains("primary document", ex.Message);
    }

    [Fact]
    public async Task GetReportAsync_MalformedPrimary_ThrowsFormatExceptionWithInner()
    {
        SetupIndex("primary_doc.xml", "infotable.xml");
        Respond("primary_doc.xml", "<edgarSubmission><broken>");
        Respond("infotable.xml", Table);

        var ex = await Assert.ThrowsAsync<FormatException>(
            () => _service.GetReportAsync(1067983, "0000950123-24-011111"));

        Assert.NotNull(ex.InnerException);
        Assert.Contains("0000950123-24-011111", ex.Message);
        Assert.Contains($"{Folder}/primary_doc.xml", ex.Message);
        Assert.Contains("primary document", ex.Message);
    }

    [Fact]
    public async Task GetReportAsync_MalformedUnrelatedXml_SkipsAndFindsBoth()
    {
        SetupIndex("junk.xml", "primary_doc.xml", "infotable.xml");
        Respond("junk.xml", "<<not xml");
        Respond("primary_doc.xml", Primary);
        Respond("infotable.xml", Table);

        var r = await _service.GetReportAsync(1067983, "0000950123-24-011111");

        Assert.Equal(3, r.Holdings.Count);
    }
}
