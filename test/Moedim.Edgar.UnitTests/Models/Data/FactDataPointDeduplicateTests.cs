using Moedim.Edgar.Models.Data;

namespace Moedim.Edgar.UnitTests.Models.Data;

public class FactDataPointDeduplicateTests
{
    private static readonly DateTime Jan = new(2019, 1, 1);
    private static readonly DateTime Mar = new(2019, 3, 31);
    private static readonly DateTime Jun = new(2019, 6, 30);

    [Fact]
    public void Deduplicate_DuplicateWithOneFrame_KeepsFrameBearingPointOverLaterFiled()
    {
        var framed = Point("USD", Jan, Mar, 2019, "CY2019Q1", 1);
        var later = Point("USD", Jan, Mar, 2021, null, 2);

        new[] { later, framed }.Deduplicate().Should().ContainSingle().Which.Should().BeSameAs(framed);
        new[] { framed, later }.Deduplicate().Should().ContainSingle().Which.Should().BeSameAs(framed);
    }

    [Fact]
    public void Deduplicate_NoFrame_KeepsLatestFiled()
    {
        var older = Point("USD", Jan, Mar, 2019, null, 1);
        var latest = Point("USD", Jan, Mar, 2021, null, 2);
        var middle = Point("USD", Jan, Mar, 2020, null, 3);

        var result = new[] { older, latest, middle }.Deduplicate();

        result.Should().ContainSingle().Which.Should().BeSameAs(latest);
    }

    [Fact]
    public void Deduplicate_SeveralFrames_KeepsLatestFiledAmongFramed()
    {
        var olderFramed = Point("USD", Jan, Mar, 2019, "CY2019Q1", 1);
        var newerFramed = Point("USD", Jan, Mar, 2020, "CY2019Q1", 2);
        var newestUnframed = Point("USD", Jan, Mar, 2022, null, 3);

        var result = new[] { olderFramed, newestUnframed, newerFramed }.Deduplicate();

        result.Should().ContainSingle().Which.Should().BeSameAs(newerFramed);
    }

    [Fact]
    public void Deduplicate_FramedPointsTiedOnFiled_KeepsFirstEncountered()
    {
        var first = Point("USD", Jan, Mar, 2020, "CY2019Q1", 1);
        var second = Point("USD", Jan, Mar, 2020, "CY2019Q1", 2);

        new[] { first, second }.Deduplicate().Should().ContainSingle().Which.Should().BeSameAs(first);
        new[] { second, first }.Deduplicate().Should().ContainSingle().Which.Should().BeSameAs(second);
    }

    [Fact]
    public void Deduplicate_MixedUnitsSamePeriod_KeepsBoth()
    {
        var usd = Point("USD", Jan, Mar, 2020, "CY2019Q1", 1);
        var cad = Point("CAD", Jan, Mar, 2019, null, 2);

        var result = new[] { usd, cad }.Deduplicate();

        result.Should().Equal(cad, usd);
    }

    [Fact]
    public void Deduplicate_UnitsDifferingOnlyByCase_AreNotMerged()
    {
        var mixedCase = Point("Usd", Jan, Mar, 2020, null, 1);
        var upperCase = Point("USD", Jan, Mar, 2019, null, 2);

        var result = new[] { mixedCase, upperCase }.Deduplicate();

        result.Should().Equal(upperCase, mixedCase);
    }

    [Fact]
    public void Deduplicate_DifferentStartSameEnd_KeepsBoth()
    {
        var quarter = Point("USD", new DateTime(2019, 4, 1), Jun, 2019, null, 1);
        var yearToDate = Point("USD", Jan, Jun, 2019, null, 2);

        var result = new[] { quarter, yearToDate }.Deduplicate();

        result.Should().Equal(yearToDate, quarter);
    }

    [Fact]
    public void Deduplicate_UnorderedInput_OrdersByUnitThenEndThenStartWithNullStartFirst()
    {
        var sharesMar = Point("shares", Jan, Mar, 2019, null, 1);
        var usdJunLateStart = Point("USD", new DateTime(2019, 4, 1), Jun, 2019, null, 2);
        var usdJunEarlyStart = Point("USD", Jan, Jun, 2019, null, 3);
        var usdJunInstant = Point("USD", null, Jun, 2019, null, 4);
        var usdMar = Point("USD", Jan, Mar, 2019, null, 5);
        var cadJun = Point("CAD", Jan, Jun, 2019, null, 6);

        var result = new[] { sharesMar, usdJunLateStart, usdJunEarlyStart, usdJunInstant, usdMar, cadJun }.Deduplicate();

        result.Should().Equal(cadJun, usdMar, usdJunInstant, usdJunEarlyStart, usdJunLateStart, sharesMar);
    }

    [Fact]
    public void Deduplicate_SinglePoint_PassesThroughUnchanged()
    {
        var point = Point("USD", null, Mar, 2019, null, 42);

        var result = new[] { point }.Deduplicate();

        result.Should().ContainSingle().Which.Should().BeSameAs(point);
        point.Value.Should().Be(42);
        point.Unit.Should().Be("USD");
        point.Start.Should().BeNull();
    }

    [Fact]
    public void Deduplicate_EmptyInput_ReturnsEmpty()
    {
        Array.Empty<FactDataPoint>().Deduplicate().Should().BeEmpty();
    }

    [Fact]
    public void Deduplicate_NullInput_ThrowsArgumentNullException()
    {
        IEnumerable<FactDataPoint> points = null!;

        var exception = Assert.Throws<ArgumentNullException>(() => points.Deduplicate());

        exception.ParamName.Should().Be("points");
    }

    private static FactDataPoint Point(string unit, DateTime? start, DateTime end, int filedYear, string? frame, decimal value) =>
        new()
        {
            Unit = unit,
            Start = start,
            End = end,
            Filed = new DateTime(filedYear, 5, 1),
            Frame = frame,
            Value = value
        };
}
