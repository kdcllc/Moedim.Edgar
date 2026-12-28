using Moedim.Edgar.Models.Submissions;

namespace Moedim.Edgar.UnitTests.Models.Submissions;

public class SubmissionFilingColumnsTests
{
    [Fact]
    public void ToFilings_EmptyColumns_ReturnsNothing()
    {
        new SubmissionFilingColumns().ToFilings(1).Should().BeEmpty();
    }

    [Fact]
    public void ToFilings_RaggedColumns_FillsDefaultsForMissingValues()
    {
        var columns = new SubmissionFilingColumns
        {
            AccessionNumber = ["a-1"],
            Form = ["8-K", "10-K"],
            PrimaryDocument = null!
        };

        var filings = columns.ToFilings(320193).ToList();

        filings.Should().HaveCount(2);
        filings[0].AccessionNumber.Should().Be("a-1");
        filings[1].Cik.Should().Be(320193);
        filings[1].Form.Should().Be("10-K");
        filings[1].AccessionNumber.Should().BeEmpty();
        filings[1].PrimaryDocument.Should().BeEmpty();
        filings[1].PrimaryDocDescription.Should().BeEmpty();
        filings[1].FilingDate.Should().Be(DateTime.MinValue);
        filings[1].ReportDate.Should().BeNull();
        filings[1].AcceptanceDateTime.Should().BeNull();
        filings[1].Items.Should().BeEmpty();
        filings[1].IsXbrl.Should().BeFalse();
        filings[1].IsInlineXbrl.Should().BeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-date")]
    [InlineData("2024-13-45")]
    [InlineData("11/01/2024")]
    public void ToFilings_UnparseableDates_UsesMinValueAndNulls(string value)
    {
        var columns = new SubmissionFilingColumns
        {
            FilingDate = [value],
            ReportDate = [value],
            AcceptanceDateTime = [value == "11/01/2024" ? "garbage" : value]
        };

        var filing = columns.ToFilings(1).Single();

        filing.FilingDate.Should().Be(DateTime.MinValue);
        filing.ReportDate.Should().BeNull();
        filing.AcceptanceDateTime.Should().BeNull();
    }

    [Fact]
    public void ToFilings_ValidDates_ParsesExactValues()
    {
        var columns = new SubmissionFilingColumns
        {
            FilingDate = ["2024-11-01"],
            ReportDate = ["2024-09-28"]
        };

        var filing = columns.ToFilings(1).Single();

        filing.FilingDate.Should().Be(new DateTime(2024, 11, 1));
        filing.ReportDate.Should().Be(new DateTime(2024, 9, 28));
    }

    [Theory]
    [InlineData("2024-11-01T18:01:36.000Z")]
    [InlineData("2024-11-01T18:01:36")] // no zone: read as UTC, not local time
    public void ToFilings_AcceptanceDateTime_IsReadAsUtc(string value)
    {
        var columns = new SubmissionFilingColumns { AcceptanceDateTime = [value] };

        var accepted = columns.ToFilings(1).Single().AcceptanceDateTime!.Value;

        accepted.Offset.Should().Be(TimeSpan.Zero);
        accepted.DateTime.Should().Be(new DateTime(2024, 11, 1, 18, 1, 36));
    }

    [Fact]
    public void ToFilings_ItemsCsv_SplitsTrimsAndDropsEmptyEntries()
    {
        var columns = new SubmissionFilingColumns { Items = ["2.02, 9.01,,", "", null!] };

        var filings = columns.ToFilings(1).ToList();

        filings[0].Items.Should().Equal("2.02", "9.01");
        filings[1].Items.Should().BeEmpty();
        filings[2].Items.Should().BeEmpty();
    }

    [Fact]
    public void ToFilings_XbrlFlags_MapOnlyOneToTrue()
    {
        var columns = new SubmissionFilingColumns { IsXbrl = [1, 0, 2], IsInlineXbrl = [0, 1, -1] };

        var filings = columns.ToFilings(1).ToList();

        filings.Select(f => f.IsXbrl).Should().Equal(true, false, false);
        filings.Select(f => f.IsInlineXbrl).Should().Equal(false, true, false);
    }
}
