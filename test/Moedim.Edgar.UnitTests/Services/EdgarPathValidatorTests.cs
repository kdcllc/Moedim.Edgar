using Moedim.Edgar.Client;
using Moedim.Edgar.Models.Data;
using Moedim.Edgar.Options;
using Moedim.Edgar.Services.Impl;

namespace Moedim.Edgar.UnitTests.Services;

public class EdgarPathValidatorTests
{
    [Theory]
    [InlineData("us-gaap", "Revenues")]
    [InlineData("ifrs-full", "Assets_2")]
    [InlineData("dei", "EntityCommonStockSharesOutstanding")]
    public void ValidateConcept_ValidValues_DoNotThrow(string taxonomy, string tag)
    {
        var act = () => EdgarPathValidator.ValidateConcept(taxonomy, tag);

        act.Should().NotThrow();
    }

    [Theory]
    [InlineData("../x", "Revenues", "taxonomy", "Invalid taxonomy value.")]
    [InlineData("US-GAAP", "Revenues", "taxonomy", "Invalid taxonomy value.")]
    [InlineData("us-gaap\n", "Revenues", "taxonomy", "Invalid taxonomy value.")]
    [InlineData("us-gaap", "a/b", "tag", "Invalid tag value.")]
    [InlineData("us-gaap", "1abc", "tag", "Invalid tag value.")]
    [InlineData("us-gaap", "Revenues\n", "tag", "Invalid tag value.")]
    [InlineData("", "Revenues", "taxonomy", "Taxonomy cannot be empty")]
    [InlineData("us-gaap", "   ", "tag", "Tag cannot be empty")]
    public void ValidateConcept_InvalidValues_ThrowArgumentExceptionWithMessage(
        string taxonomy, string tag, string paramName, string message)
    {
        var act = () => EdgarPathValidator.ValidateConcept(taxonomy, tag);

        var ex = act.Should().Throw<ArgumentException>().Which;
        ex.ParamName.Should().Be(paramName);
        ex.Message.Should().StartWith(message);
    }

    [Fact]
    public void ValidateConcept_NullValue_ThrowsArgumentNullException()
    {
        var act = () => EdgarPathValidator.ValidateConcept(null!, "Revenues");

        act.Should().Throw<ArgumentNullException>().WithParameterName("taxonomy");
    }

    [Fact]
    public async Task FramesService_PathTraversalTaxonomy_StillRejectedWithoutRequest()
    {
        var client = new Mock<ISecEdgarClient>(MockBehavior.Strict);
        var service = new FramesService(client.Object, Microsoft.Extensions.Options.Options.Create(new SecEdgarOptions
        {
            BaseApiUrl = "https://data.sec.gov/api/xbrl",
            UserAgent = "TestApp/1.0.0 (test@example.com)"
        }));

        var ex = await Assert.ThrowsAsync<ArgumentException>(
            () => service.GetFrameAsync("../etc", "Revenues", "USD", FramePeriod.Annual(2023)));

        ex.Message.Should().StartWith("Invalid taxonomy value.");
        client.VerifyNoOtherCalls();
    }
}
