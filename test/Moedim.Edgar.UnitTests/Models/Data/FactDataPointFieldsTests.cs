using Moedim.Edgar.Models.Data;
using Newtonsoft.Json.Linq;

namespace Moedim.Edgar.UnitTests.Models.Data;

public class FactDataPointFieldsTests
{
    [Fact]
    public void Parse_AccnAndFramePresent_MapsBoth()
    {
        var json = JObject.Parse("""
            {"end":"2019-03-30","val":30443000000,"accn":"0000320193-19-000066","fy":2019,"fp":"Q2",
             "form":"10-Q","filed":"2019-05-01","frame":"CY2019Q1I"}
            """);

        var point = FactDataPoint.Parse(json);

        point.AccessionNumber.Should().Be("0000320193-19-000066");
        point.Frame.Should().Be("CY2019Q1I");
    }

    [Theory]
    [InlineData("""{"end":"2019-03-30","val":1}""")]
    [InlineData("""{"end":"2019-03-30","val":1,"accn":null,"frame":null}""")]
    public void Parse_AccnAndFrameMissingOrNull_LeavesBothNull(string json)
    {
        var point = FactDataPoint.Parse(JObject.Parse(json));

        point.AccessionNumber.Should().BeNull();
        point.Frame.Should().BeNull();
        point.Unit.Should().BeNull();
    }

    [Fact]
    public void Parse_FactWithSeveralUnits_SetsUnitFromEachUnitsKey()
    {
        var json = JObject.Parse("""
            {"tag":"SampleConcept","label":"Sample","units":{
              "USD":[{"end":"2019-03-30","val":100,"accn":"a-1","frame":"CY2019Q1I"},{"end":"2019-06-29","val":200}],
              "shares":[{"end":"2019-03-30","val":300}]}}
            """);

        var fact = Fact.Parse(json);

        fact.DataPoints!.Select(p => (p.Unit, p.Value)).Should().Equal(("USD", 100m), ("USD", 200m), ("shares", 300m));
        fact.DataPoints![0].AccessionNumber.Should().Be("a-1");
        fact.DataPoints![0].Frame.Should().Be("CY2019Q1I");
    }
}
