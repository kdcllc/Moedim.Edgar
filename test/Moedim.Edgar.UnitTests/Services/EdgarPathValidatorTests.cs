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

    [Theory]
    [InlineData("0000320193-24-000123", "0000320193-24-000123")]
    [InlineData("000032019324000123", "0000320193-24-000123")]
    [InlineData("  0000320193-24-000123\t", "0000320193-24-000123")]
    [InlineData(" 000032019324000123 ", "0000320193-24-000123")]
    public void NormalizeAccessionNumber_ValidValues_ReturnDashedForm(string input, string expected)
    {
        EdgarPathValidator.NormalizeAccessionNumber(input, "accessionNumber").Should().Be(expected);
    }

    [Theory]
    [InlineData("00003201932400012")]
    [InlineData("0000320193-24-00012a")]
    [InlineData("00003201932-4-000123")]
    [InlineData("0000320193-2-4000123")]
    [InlineData("abcdefghijklmnopqr")]
    [InlineData("٠٠٠٠٣٢٠١٩٣٢٤٠٠٠١٢٣")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void NormalizeAccessionNumber_InvalidValues_ThrowArgumentException(string? input)
    {
        var act = () => EdgarPathValidator.NormalizeAccessionNumber(input!, "accessionNumber");

        act.Should().Throw<ArgumentException>().Which.ParamName.Should().Be("accessionNumber");
    }

    [Theory]
    [InlineData(1L)]
    [InlineData(320193L)]
    [InlineData(9_999_999_999L)]
    public void ValidateCik_InRange_DoesNotThrow(long cik)
    {
        var act = () => EdgarPathValidator.ValidateCik(cik, "cik");

        act.Should().NotThrow();
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-5L)]
    [InlineData(10_000_000_000L)]
    public void ValidateCik_OutOfRange_ThrowsArgumentOutOfRange(long cik)
    {
        var act = () => EdgarPathValidator.ValidateCik(cik, "cik");

        act.Should().Throw<ArgumentOutOfRangeException>().Which.ParamName.Should().Be("cik");
    }
}
