using Moedim.Edgar.Client;
using Moedim.Edgar.Models.Fillings;
using Moedim.Edgar.Services;
using Moedim.Edgar.Services.Impl;

namespace Moedim.Edgar.UnitTests.Services;

public class OwnershipServiceTests
{
    private const string Folder = "https://www.sec.gov/Archives/edgar/data/320193/000032019324000123";
    private const string Accession = "0000320193-24-000123";

    private const string Form4 = """
        <?xml version="1.0"?>
        <ownershipDocument>
          <schemaVersion>X0508</schemaVersion>
          <documentType>4</documentType>
          <periodOfReport>2024-11-01</periodOfReport>
          <notSubjectToSection16>0</notSubjectToSection16>
          <issuer>
            <issuerCik>0000320193</issuerCik>
            <issuerName>Apple Inc.</issuerName>
            <issuerTradingSymbol>AAPL</issuerTradingSymbol>
          </issuer>
          <reportingOwner>
            <reportingOwnerId><rptOwnerCik>0001214156</rptOwnerCik><rptOwnerName>COOK TIMOTHY D</rptOwnerName></reportingOwnerId>
            <reportingOwnerAddress>
              <rptOwnerStreet1>ONE APPLE PARK WAY</rptOwnerStreet1><rptOwnerStreet2>Suite 2</rptOwnerStreet2>
              <rptOwnerCity>CUPERTINO</rptOwnerCity><rptOwnerState>CA</rptOwnerState><rptOwnerZipCode>95014</rptOwnerZipCode>
            </reportingOwnerAddress>
            <reportingOwnerRelationship>
              <isDirector>true</isDirector><isOfficer>0</isOfficer><isTenPercentOwner>false</isTenPercentOwner><isOther>maybe</isOther>
            </reportingOwnerRelationship>
          </reportingOwner>
          <reportingOwner>
            <reportingOwnerId><rptOwnerCik>1631982</rptOwnerCik><rptOwnerName>PAREKH KEVAN</rptOwnerName></reportingOwnerId>
            <reportingOwnerRelationship>
              <isDirector>0</isDirector><isOfficer>TRUE</isOfficer><officerTitle>SVP, CFO</officerTitle><isOther>1</isOther><otherText>Trustee</otherText>
            </reportingOwnerRelationship>
          </reportingOwner>
          <nonDerivativeTable>
            <nonDerivativeTransaction>
              <securityTitle><value>Common Stock</value></securityTitle>
              <transactionDate><value>2024-11-01</value></transactionDate>
              <transactionCoding><transactionFormType>4</transactionFormType><transactionCode>S</transactionCode><equitySwapInvolved>0</equitySwapInvolved></transactionCoding>
              <transactionAmounts>
                <transactionShares><value>1,000</value></transactionShares>
                <transactionPricePerShare><value>225.50</value><footnoteId id="F1"/></transactionPricePerShare>
                <transactionAcquiredDisposedCode><value>D</value></transactionAcquiredDisposedCode>
              </transactionAmounts>
              <postTransactionAmounts><sharesOwnedFollowingTransaction><value>5000.5</value></sharesOwnedFollowingTransaction></postTransactionAmounts>
              <ownershipNature><directOrIndirectOwnership><value>D</value></directOrIndirectOwnership></ownershipNature>
            </nonDerivativeTransaction>
            <nonDerivativeTransaction>
              <securityTitle><value>Common Stock</value></securityTitle>
              <transactionDate><value>2024-11-02-05:00</value></transactionDate>
              <transactionCoding><transactionFormType>4</transactionFormType><transactionCode>A</transactionCode><equitySwapInvolved>true</equitySwapInvolved></transactionCoding>
              <transactionAmounts>
                <transactionShares><value>200</value><footnoteId id="F2"/></transactionShares>
                <transactionPricePerShare><value>0</value></transactionPricePerShare>
                <transactionAcquiredDisposedCode><value>A</value></transactionAcquiredDisposedCode>
              </transactionAmounts>
              <postTransactionAmounts><sharesOwnedFollowingTransaction><value>5200.5</value></sharesOwnedFollowingTransaction></postTransactionAmounts>
              <ownershipNature>
                <directOrIndirectOwnership><value>I</value><footnoteId id="F2"/></directOrIndirectOwnership>
                <natureOfOwnership><value>By Trust</value></natureOfOwnership>
              </ownershipNature>
            </nonDerivativeTransaction>
            <nonDerivativeHolding>
              <securityTitle><value>Class B</value></securityTitle>
              <postTransactionAmounts><sharesOwnedFollowingTransaction><value>42</value></sharesOwnedFollowingTransaction></postTransactionAmounts>
              <ownershipNature><directOrIndirectOwnership><value>I</value></directOrIndirectOwnership><natureOfOwnership><value>By Spouse</value></natureOfOwnership></ownershipNature>
            </nonDerivativeHolding>
          </nonDerivativeTable>
          <derivativeTable>
            <derivativeTransaction>
              <securityTitle><value>Stock Option</value></securityTitle>
              <conversionOrExercisePrice><value>150.25</value></conversionOrExercisePrice>
              <transactionDate><value>2024-11-01</value></transactionDate>
              <transactionCoding><transactionFormType>4</transactionFormType><transactionCode>M</transactionCode><equitySwapInvolved>0</equitySwapInvolved></transactionCoding>
              <transactionAmounts>
                <transactionShares><value>300</value></transactionShares>
                <transactionPricePerShare><value>1.5</value></transactionPricePerShare>
                <transactionAcquiredDisposedCode><value>D</value></transactionAcquiredDisposedCode>
              </transactionAmounts>
              <exerciseDate><value>2023-01-01</value></exerciseDate>
              <expirationDate><value>2030-01-01</value></expirationDate>
              <underlyingSecurity><underlyingSecurityTitle><value>Common Stock</value></underlyingSecurityTitle><underlyingSecurityShares><value>300</value></underlyingSecurityShares></underlyingSecurity>
              <postTransactionAmounts><sharesOwnedFollowingTransaction><value>700</value></sharesOwnedFollowingTransaction></postTransactionAmounts>
              <ownershipNature><directOrIndirectOwnership><value>D</value></directOrIndirectOwnership></ownershipNature>
            </derivativeTransaction>
            <derivativeHolding>
              <securityTitle><value>RSU</value></securityTitle>
              <conversionOrExercisePrice><value>0</value></conversionOrExercisePrice>
              <exerciseDate><value>bad date</value></exerciseDate>
              <expirationDate><value>2031-06-30</value></expirationDate>
              <underlyingSecurity><underlyingSecurityTitle><value>Common Stock</value></underlyingSecurityTitle></underlyingSecurity>
              <postTransactionAmounts><sharesOwnedFollowingTransaction><value>900</value></sharesOwnedFollowingTransaction></postTransactionAmounts>
              <ownershipNature><directOrIndirectOwnership><value>D</value></directOrIndirectOwnership><footnoteId id="F1"/></ownershipNature>
            </derivativeHolding>
          </derivativeTable>
          <footnotes>
            <footnote id="F1">Sold under a 10b5-1 plan.</footnote>
            <footnote id="F2">Held by family trust.</footnote>
          </footnotes>
          <remarks>Some remarks</remarks>
        </ownershipDocument>
        """;

    private const string Empty4A = """
        <ownershipDocument xmlns="http://example.com/ns">
          <schemaVersion>X0508</schemaVersion><documentType>4/A</documentType>
          <issuer><issuerCik>1</issuerCik><issuerName>X</issuerName></issuer>
          <nonDerivativeTable/>
        </ownershipDocument>
        """;

    private readonly Mock<ISecEdgarClient> _client = new(MockBehavior.Strict);
    private readonly Mock<IFilingIndexService> _index = new();
    private readonly OwnershipService _service;

    public OwnershipServiceTests() => _service = new OwnershipService(_client.Object, _index.Object);

    private void SetIndex(params string[] names) =>
        _index.Setup(x => x.GetFilingIndexAsync(320193, Accession, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FilingIndex
            {
                Items = names.Select(n => new FilingIndexItem { Name = n, Url = $"{Folder}/{n}" }).ToList()
            });

    private void Respond(string name, string xml) =>
        _client.Setup(x => x.GetAsync($"{Folder}/{name}", It.IsAny<CancellationToken>())).ReturnsAsync(xml);

    [Fact]
    public void Constructor_NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => new OwnershipService(null!, _index.Object));
        Assert.Throws<ArgumentNullException>(() => new OwnershipService(_client.Object, null!));
    }

    [Fact]
    public void ParseOwnershipDocument_Form4_MapsTopLevelIssuerAndFootnotes()
    {
        var doc = _service.ParseOwnershipDocument(Form4);

        doc.SchemaVersion.Should().Be("X0508");
        doc.DocumentType.Should().Be("4");
        doc.PeriodOfReport.Should().Be(new DateOnly(2024, 11, 1));
        doc.NotSubjectToSection16.Should().BeFalse();
        doc.Remarks.Should().Be("Some remarks");
        doc.Issuer.Cik.Should().Be(320193);
        doc.Issuer.Name.Should().Be("Apple Inc.");
        doc.Issuer.TradingSymbol.Should().Be("AAPL");
        doc.Footnotes.Should().HaveCount(2);
        doc.Footnotes[0].Id.Should().Be("F1");
        doc.Footnotes[0].Text.Should().Be("Sold under a 10b5-1 plan.");
        doc.Footnotes[1].Id.Should().Be("F2");
        doc.Footnotes[1].Text.Should().Be("Held by family trust.");
        doc.AccessionNumber.Should().BeNull();
        doc.SourceUrl.Should().BeNull();
    }

    [Fact]
    public void ParseOwnershipDocument_Form4_MapsReportingOwners()
    {
        var doc = _service.ParseOwnershipDocument(Form4);

        doc.ReportingOwners.Should().HaveCount(2);
        var a = doc.ReportingOwners[0];
        a.Cik.Should().Be(1214156);
        a.Name.Should().Be("COOK TIMOTHY D");
        a.Street1.Should().Be("ONE APPLE PARK WAY");
        a.Street2.Should().Be("Suite 2");
        a.City.Should().Be("CUPERTINO");
        a.State.Should().Be("CA");
        a.ZipCode.Should().Be("95014");
        a.IsDirector.Should().BeTrue();
        a.IsOfficer.Should().BeFalse();
        a.IsTenPercentOwner.Should().BeFalse();
        a.IsOther.Should().BeFalse();
        a.OfficerTitle.Should().BeNull();

        var b = doc.ReportingOwners[1];
        b.Name.Should().Be("PAREKH KEVAN");
        b.Street1.Should().BeNull();
        b.IsDirector.Should().BeFalse();
        b.IsOfficer.Should().BeTrue();
        b.OfficerTitle.Should().Be("SVP, CFO");
        b.IsOther.Should().BeTrue();
        b.OtherText.Should().Be("Trustee");
        b.Cik.Should().Be(1631982);
        b.IsTenPercentOwner.Should().BeFalse();
        a.OtherText.Should().BeNull();
    }

    [Fact]
    public void ParseOwnershipDocument_Form4_MapsNonDerivativeRows()
    {
        var doc = _service.ParseOwnershipDocument(Form4);

        doc.NonDerivativeTransactions.Should().HaveCount(2);
        var t1 = doc.NonDerivativeTransactions[0];
        t1.SecurityTitle.Should().Be("Common Stock");
        t1.TransactionDate.Should().Be(new DateOnly(2024, 11, 1));
        t1.FormType.Should().Be("4");
        t1.TransactionCode.Should().Be("S");
        t1.EquitySwapInvolved.Should().BeFalse();
        t1.Shares.Should().BeNull(); // "1,000" is not a plain decimal
        t1.PricePerShare.Should().Be(225.50m);
        t1.AcquiredDisposedCode.Should().Be("D");
        t1.SharesOwnedFollowingTransaction.Should().Be(5000.5m);
        t1.DirectOrIndirectOwnership.Should().Be("D");
        t1.NatureOfOwnership.Should().BeNull();
        t1.FootnoteIds.Should().Equal("F1");

        var t2 = doc.NonDerivativeTransactions[1];
        t2.TransactionDate.Should().Be(new DateOnly(2024, 11, 2));
        t2.TransactionCode.Should().Be("A");
        t2.EquitySwapInvolved.Should().BeTrue();
        t2.Shares.Should().Be(200m);
        t2.PricePerShare.Should().Be(0m);
        t2.DirectOrIndirectOwnership.Should().Be("I");
        t2.NatureOfOwnership.Should().Be("By Trust");
        t2.FootnoteIds.Should().Equal("F2");
        t2.SecurityTitle.Should().Be("Common Stock");
        t2.FormType.Should().Be("4");
        t2.AcquiredDisposedCode.Should().Be("A");
        t2.SharesOwnedFollowingTransaction.Should().Be(5200.5m);

        var h = doc.NonDerivativeHoldings.Should().ContainSingle().Subject;
        h.SecurityTitle.Should().Be("Class B");
        h.SharesOwned.Should().Be(42m);
        h.DirectOrIndirectOwnership.Should().Be("I");
        h.NatureOfOwnership.Should().Be("By Spouse");
        h.FootnoteIds.Should().BeEmpty();
    }

    [Fact]
    public void ParseOwnershipDocument_Form4_MapsDerivativeRows()
    {
        var doc = _service.ParseOwnershipDocument(Form4);

        var t = doc.DerivativeTransactions.Should().ContainSingle().Subject;
        t.SecurityTitle.Should().Be("Stock Option");
        t.ConversionOrExercisePrice.Should().Be(150.25m);
        t.TransactionDate.Should().Be(new DateOnly(2024, 11, 1));
        t.TransactionCode.Should().Be("M");
        t.FormType.Should().Be("4");
        t.EquitySwapInvolved.Should().BeFalse();
        t.Shares.Should().Be(300m);
        t.PricePerShare.Should().Be(1.5m);
        t.AcquiredDisposedCode.Should().Be("D");
        t.ExerciseDate.Should().Be(new DateOnly(2023, 1, 1));
        t.ExpirationDate.Should().Be(new DateOnly(2030, 1, 1));
        t.UnderlyingSecurityTitle.Should().Be("Common Stock");
        t.UnderlyingSecurityShares.Should().Be(300m);
        t.SharesOwnedFollowingTransaction.Should().Be(700m);
        t.DirectOrIndirectOwnership.Should().Be("D");
        t.NatureOfOwnership.Should().BeNull();
        t.FootnoteIds.Should().BeEmpty();

        var h = doc.DerivativeHoldings.Should().ContainSingle().Subject;
        h.SecurityTitle.Should().Be("RSU");
        h.ConversionOrExercisePrice.Should().Be(0m);
        h.ExerciseDate.Should().BeNull();
        h.ExpirationDate.Should().Be(new DateOnly(2031, 6, 30));
        h.SharesOwned.Should().Be(900m);
        h.UnderlyingSecurityTitle.Should().Be("Common Stock");
        h.UnderlyingSecurityShares.Should().Be(900m);
        h.FootnoteIds.Should().Equal("F1");
        h.DirectOrIndirectOwnership.Should().Be("D");
        h.NatureOfOwnership.Should().BeNull();
    }

    [Fact]
    public void ParseOwnershipDocument_DerivativeHoldingExplicitUnderlyingShares_TakesPrecedenceOverSharesOwned()
    {
        const string xml = """
            <ownershipDocument><documentType>4</documentType>
              <derivativeTable><derivativeHolding>
                <securityTitle><value>Option</value></securityTitle>
                <underlyingSecurity><underlyingSecurityTitle><value>Common</value></underlyingSecurityTitle><underlyingSecurityShares><value>111</value></underlyingSecurityShares></underlyingSecurity>
                <postTransactionAmounts><sharesOwnedFollowingTransaction><value>222</value></sharesOwnedFollowingTransaction></postTransactionAmounts>
              </derivativeHolding></derivativeTable>
            </ownershipDocument>
            """;

        var h = _service.ParseOwnershipDocument(xml).DerivativeHoldings.Should().ContainSingle().Subject;

        h.UnderlyingSecurityShares.Should().Be(111m);
        h.SharesOwned.Should().Be(222m);
    }

    [Fact]
    public void ParseOwnershipDocument_Amendment_NamespacedEmptyTables_ParsesNamespaceAgnostic()
    {
        var doc = _service.ParseOwnershipDocument(Empty4A);

        doc.DocumentType.Should().Be("4/A");
        doc.Issuer.Name.Should().Be("X");
        doc.PeriodOfReport.Should().BeNull();
        doc.NotSubjectToSection16.Should().BeNull();
        doc.ReportingOwners.Should().BeEmpty();
        doc.NonDerivativeTransactions.Should().BeEmpty();
        doc.NonDerivativeHoldings.Should().BeEmpty();
        doc.DerivativeTransactions.Should().BeEmpty();
        doc.DerivativeHoldings.Should().BeEmpty();
        doc.Footnotes.Should().BeEmpty();
        doc.Remarks.Should().BeNull();
    }

    [Fact]
    public void ParseOwnershipDocument_MalformedXml_ThrowsFormatException()
    {
        var ex = Assert.Throws<FormatException>(() => _service.ParseOwnershipDocument("<ownershipDocument><a></ownershipDocument>"));
        ex.InnerException.Should().BeOfType<System.Xml.XmlException>();
    }

    [Fact]
    public void ParseOwnershipDocument_WrongRoot_ThrowsFormatException() =>
        Assert.Throws<FormatException>(() => _service.ParseOwnershipDocument("<other/>"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void ParseOwnershipDocument_NullOrBlank_ThrowsArgumentException(string? xml) =>
        Assert.ThrowsAny<ArgumentException>(() => _service.ParseOwnershipDocument(xml!));

    [Fact]
    public async Task GetOwnershipDocumentAsync_PicksOwnershipXmlSkippingSubfolderAndOtherXml()
    {
        SetIndex("xslF345X05/wf-form4.xml", "primary_doc.XML", "wf-form4.xml", "later.xml");
        Respond("primary_doc.XML", "<edgarSubmission/>");
        Respond("wf-form4.xml", Form4);

        var doc = await _service.GetOwnershipDocumentAsync(320193, Accession);

        doc.AccessionNumber.Should().Be(Accession);
        doc.SourceUrl.Should().Be($"{Folder}/wf-form4.xml");
        doc.Issuer.TradingSymbol.Should().Be("AAPL");
        _client.Verify(x => x.GetAsync($"{Folder}/later.xml", It.IsAny<CancellationToken>()), Times.Never);
        _client.Verify(x => x.GetAsync($"{Folder}/xslF345X05/wf-form4.xml", It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GetOwnershipDocumentAsync_PlainAccession_PassesDashedToIndex()
    {
        SetIndex("a.xml");
        Respond("a.xml", Form4);

        var doc = await _service.GetOwnershipDocumentAsync(320193, "000032019324000123");

        doc.AccessionNumber.Should().Be(Accession);
    }

    [Fact]
    public async Task GetOwnershipDocumentAsync_NoOwnershipXml_ThrowsWithAccession()
    {
        SetIndex("report.htm", "other.xml", "sub/x.xml");
        Respond("other.xml", "<notIt/>");

        var act = () => _service.GetOwnershipDocumentAsync(320193, Accession);

        (await act.Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Contain(Accession);
    }

    [Fact]
    public async Task GetOwnershipDocumentAsync_MalformedOnlyCandidate_ThrowsFormatExceptionWithInner()
    {
        SetIndex("bad.xml");
        Respond("bad.xml", "<ownershipDocument><a></ownershipDocument>");

        var act = () => _service.GetOwnershipDocumentAsync(320193, Accession);

        var ex = (await act.Should().ThrowAsync<FormatException>()).Which;
        ex.Message.Should().Contain(Accession).And.Contain($"{Folder}/bad.xml");
        ex.InnerException.Should().BeOfType<System.Xml.XmlException>();
    }

    [Fact]
    public async Task GetOwnershipDocumentAsync_MalformedUnrelatedXml_SkipsAndFindsOwnership()
    {
        SetIndex("bad.xml", "good.xml");
        Respond("bad.xml", "<<<not xml");
        Respond("good.xml", Form4);

        var doc = await _service.GetOwnershipDocumentAsync(320193, Accession);

        doc.SourceUrl.Should().Be($"{Folder}/good.xml");
    }

    [Fact]
    public async Task GetOwnershipDocumentAsync_InvalidArguments_Throw()
    {
        await Assert.ThrowsAnyAsync<ArgumentException>(() => _service.GetOwnershipDocumentAsync(320193, "bad"));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => _service.GetOwnershipDocumentAsync(320193, " "));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => _service.GetOwnershipDocumentAsync(-1, Accession));
    }
}
