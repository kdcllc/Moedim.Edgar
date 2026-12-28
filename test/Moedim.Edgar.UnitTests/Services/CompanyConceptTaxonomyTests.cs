using Moedim.Edgar.Client;
using Moedim.Edgar.Options;
using Moedim.Edgar.Services.Impl;

namespace Moedim.Edgar.UnitTests.Services;

public class CompanyConceptTaxonomyTests
{
    private const int Cik = 320193;
    private const string BaseUrl = "https://data.sec.gov/api/xbrl/companyconcept/CIK0000320193/";

    private const string ConceptJson = """
        {"cik":320193,"taxonomy":"ifrs-full","tag":"Revenue","label":"Revenue","description":"Revenue.",
         "entityName":"Apple Inc.","units":{"USD":[{"end":"2019-03-30","val":100,"accn":"a-1","fy":2019,"fp":"Q2",
         "form":"10-Q","filed":"2019-05-01"}]}}
        """;

    private readonly Mock<ISecEdgarClient> _client = new(MockBehavior.Strict);
    private readonly CompanyConceptService _service;

    public CompanyConceptTaxonomyTests()
    {
        var options = Microsoft.Extensions.Options.Options.Create(new SecEdgarOptions
        {
            BaseApiUrl = "https://data.sec.gov/api/xbrl",
            UserAgent = "TestApp/1.0.0 (test@example.com)"
        });
        _service = new CompanyConceptService(_client.Object, options);
    }

    [Fact]
    public async Task QueryAsync_WithTaxonomy_RequestsTaxonomyUrl()
    {
        const string url = BaseUrl + "ifrs-full/Revenue.json";
        Respond(url);

        var result = await _service.QueryAsync(Cik, "ifrs-full", "Revenue");

        _client.Verify(x => x.GetAsync(url, It.IsAny<CancellationToken>()), Times.Once);
        result.Result!.DataPoints.Should().ContainSingle().Which.Unit.Should().Be("USD");
    }

    [Fact]
    public async Task QueryAsync_WithoutTaxonomy_RequestsUsGaapUrl()
    {
        const string url = BaseUrl + "us-gaap/Revenue.json";
        Respond(url);

        await _service.QueryAsync(Cik, "Revenue");

        _client.Verify(x => x.GetAsync(url, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("../x", "Revenue", "taxonomy")]
    [InlineData("US GAAP", "Revenue", "taxonomy")]
    [InlineData("us-gaap\n", "Revenue", "taxonomy")]
    [InlineData("", "Revenue", "taxonomy")]
    [InlineData("us-gaap", "a/b", "tag")]
    [InlineData("us-gaap", "1abc", "tag")]
    [InlineData("us-gaap", "Revenue\n", "tag")]
    [InlineData("us-gaap", "Revenues\n", "tag")]
    public async Task QueryAsync_InvalidTaxonomyOrTag_ThrowsArgumentExceptionWithoutRequest(
        string taxonomy, string tag, string paramName)
    {
        var exception = await Assert.ThrowsAsync<ArgumentException>(() => _service.QueryAsync(Cik, taxonomy, tag));

        exception.ParamName.Should().Be(paramName);
        _client.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task QueryAsync_TrailingNewlineTagWithoutTaxonomy_ThrowsArgumentExceptionWithoutRequest()
    {
        var exception = await Assert.ThrowsAsync<ArgumentException>(() => _service.QueryAsync(Cik, "Revenues\n"));

        exception.ParamName.Should().Be("tag");
        _client.VerifyNoOtherCalls();
    }

    private void Respond(string url) =>
        _client.Setup(x => x.GetAsync(url, It.IsAny<CancellationToken>())).ReturnsAsync(ConceptJson);
}
