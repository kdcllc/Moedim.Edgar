using Moedim.Edgar.Models.Data;

namespace Moedim.Edgar.UnitTests.Models.Data;

public class FramePeriodTests
{
    [Fact]
    public void Annual_ValidYear_ProducesAnnualCode()
    {
        var period = FramePeriod.Annual(2024);

        period.ToString().Should().Be("CY2024");
        period.Year.Should().Be(2024);
        period.QuarterNumber.Should().BeNull();
        period.IsInstant.Should().BeFalse();
    }

    [Fact]
    public void Quarter_ValidArguments_ProducesQuarterCode()
    {
        var period = FramePeriod.Quarter(2024, 3);

        period.ToString().Should().Be("CY2024Q3");
        period.QuarterNumber.Should().Be(3);
        period.IsInstant.Should().BeFalse();
    }

    [Fact]
    public void Instant_ValidArguments_ProducesInstantCode()
    {
        var period = FramePeriod.Instant(2024, 3);

        period.ToString().Should().Be("CY2024Q3I");
        period.QuarterNumber.Should().Be(3);
        period.IsInstant.Should().BeTrue();
    }

    [Theory]
    [InlineData(2000)]
    [InlineData(2007)]
    [InlineData(2100)]
    public void Annual_YearInRange_IsAccepted(int year)
    {
        FramePeriod.Annual(year).Year.Should().Be(year);
        FramePeriod.Quarter(year, 1).Year.Should().Be(year);
        FramePeriod.Instant(year, 4).Year.Should().Be(year);
    }

    [Theory]
    [InlineData(1999)]
    [InlineData(2101)]
    public void Factories_YearOutOfRange_ThrowArgumentOutOfRangeException(int year)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => FramePeriod.Annual(year)).ParamName.Should().Be("year");
        Assert.Throws<ArgumentOutOfRangeException>(() => FramePeriod.Quarter(year, 1)).ParamName.Should().Be("year");
        Assert.Throws<ArgumentOutOfRangeException>(() => FramePeriod.Instant(year, 1)).ParamName.Should().Be("year");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public void Factories_QuarterOutOfRange_ThrowArgumentOutOfRangeException(int quarter)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => FramePeriod.Quarter(2024, quarter)).ParamName.Should().Be("quarter");
        Assert.Throws<ArgumentOutOfRangeException>(() => FramePeriod.Instant(2024, quarter)).ParamName.Should().Be("quarter");
    }

    [Theory]
    [InlineData("CY2000", 2000, null, false)]
    [InlineData("CY2007", 2007, null, false)]
    [InlineData("CY2024Q3", 2024, 3, false)]
    [InlineData("CY2019Q1I", 2019, 1, true)]
    public void TryParse_ValidCode_RoundTrips(string code, int year, int? quarter, bool instant)
    {
        var parsed = FramePeriod.TryParse(code, out var period);

        parsed.Should().BeTrue();
        period.Year.Should().Be(year);
        period.QuarterNumber.Should().Be(quarter);
        period.IsInstant.Should().Be(instant);
        period.ToString().Should().Be(code);
    }

    [Theory]
    [InlineData("cy2024")]
    [InlineData("CY2024Q5")]
    [InlineData("CY2024Q0")]
    [InlineData("CY24")]
    [InlineData("CY2024I")]
    [InlineData("CY1999")]
    [InlineData("CY2101")]
    [InlineData("CY2024\n")]
    [InlineData("")]
    [InlineData(null)]
    public void TryParse_InvalidCode_ReturnsFalseAndDefault(string? code)
    {
        var parsed = FramePeriod.TryParse(code, out var period);

        parsed.Should().BeFalse();
        period.Should().Be(default(FramePeriod));
    }

    [Fact]
    public void ToString_DefaultValue_ReturnsEmpty()
    {
        default(FramePeriod).ToString().Should().BeEmpty();
    }
}
