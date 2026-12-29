using Moedim.Edgar.Client;
using Moedim.Edgar.Models.Institutional;
using Moedim.Edgar.Models.Ownership;

namespace Moedim.Edgar.Mcp.UnitTests.Tools;

public class OwnershipToolsTests
{
    private static readonly Dictionary<string, object?> Args = new() { ["cik"] = 1, ["accessionNumber"] = "0001-24-000001" };

    private static ThirteenFReport Report(int holdings) => new()
    {
        FormType = "13F-HR", PeriodOfReport = new DateOnly(2023, 12, 31), FilingManagerName = "Mgr", FilerCik = 99,
        TableEntryTotal = holdings, TableValueTotal = 123m, AccessionNumber = "0001-24-000001",
        Holdings = Enumerable.Range(0, holdings).Select(i => new ThirteenFHolding
        {
            NameOfIssuer = $"Issuer{i}", Cusip = $"C{i:D8}", Value = 10m + i, SharesOrPrincipalAmount = 5, SharesOrPrincipalType = "SH"
        }).ToList()
    };

    private static Task<ModelContextProtocol.Protocol.CallToolResult> Holdings(AllToolsHost h, int? max = null)
    {
        var args = new Dictionary<string, object?>(Args);
        if (max is not null) args["maxHoldings"] = max;
        return h.Client.CallToolAsync("get_13f_holdings", args).AsTask();
    }

    [Fact]
    public async Task GetInsiderTransactions_Success_ReturnsOwnersAndTablesInStructuredContent()
    {
        await using var host = await AllToolsHost.StartAsync();
        host.Ownership.Setup(s => s.GetOwnershipDocumentAsync(1, "0001-24-000001", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new OwnershipDocument
            {
                DocumentType = "4",
                Issuer = new OwnershipIssuer { Name = "Acme", TradingSymbol = "ACME" },
                ReportingOwners = [new ReportingOwner { Cik = 7, Name = "Jane Doe", IsOfficer = true, OfficerTitle = "CFO" }],
                Remarks = "rem",
                NonDerivativeTransactions = [new NonDerivativeTransaction
                {
                    SecurityTitle = "Common Stock", TransactionDate = new DateOnly(2024, 1, 5), TransactionCode = "S",
                    Shares = 100m, PricePerShare = 12.5m, AcquiredDisposedCode = "D", FootnoteIds = ["F1"]
                }],
                DerivativeTransactions = [new DerivativeTransaction
                {
                    SecurityTitle = "Stock Option", ConversionOrExercisePrice = 30.25m, UnderlyingSecurityTitle = "Common Stock"
                }]
            });

        var result = await host.Client.CallToolAsync("get_insider_transactions", Args);

        result.IsError.Should().NotBe(true);
        var s = result.StructuredContent!.Value;
        s.GetProperty("documentType").GetString().Should().Be("4");
        s.GetProperty("issuer").GetProperty("name").GetString().Should().Be("Acme");
        s.GetProperty("reportingOwners")[0].GetProperty("name").GetString().Should().Be("Jane Doe");
        s.GetProperty("reportingOwners")[0].GetProperty("officerTitle").GetString().Should().Be("CFO");
        var nd = s.GetProperty("nonDerivativeTransactions");
        nd.GetArrayLength().Should().Be(1);
        nd[0].GetProperty("securityTitle").GetString().Should().Be("Common Stock");
        nd[0].GetProperty("transactionDate").GetString().Should().Be("2024-01-05");
        nd[0].GetProperty("transactionCode").GetString().Should().Be("S");
        nd[0].GetProperty("shares").GetDecimal().Should().Be(100m);
        nd[0].GetProperty("pricePerShare").GetDecimal().Should().Be(12.5m);
        nd[0].GetProperty("acquiredDisposedCode").GetString().Should().Be("D");
        nd[0].GetProperty("footnoteIds")[0].GetString().Should().Be("F1");
        var d = s.GetProperty("derivativeTransactions");
        d.GetArrayLength().Should().Be(1);
        d[0].GetProperty("conversionOrExercisePrice").GetDecimal().Should().Be(30.25m);
        d[0].GetProperty("underlyingSecurityTitle").GetString().Should().Be("Common Stock");
        s.GetProperty("derivativeHoldings").GetArrayLength().Should().Be(0);
        AllToolsHost.Text(result).Should().Contain("\"Name\": \"Jane Doe\"");
    }

    [Fact]
    public async Task GetInsiderTransactions_NoOwnershipXml_ReturnsIsErrorWithErrorText()
    {
        await using var host = await AllToolsHost.StartAsync();
        host.Ownership.Setup(s => s.GetOwnershipDocumentAsync(It.IsAny<long>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Filing has no ownership XML"));

        var result = await host.Client.CallToolAsync("get_insider_transactions", Args);

        result.IsError.Should().BeTrue();
        AllToolsHost.Text(result).Should().Contain("Error:").And.Contain("no ownership XML");
        result.StructuredContent.Should().BeNull();
    }

    [Fact]
    public async Task GetInsiderTransactions_AccessDenied_ReturnsGuidance()
    {
        await using var host = await AllToolsHost.StartAsync();
        host.Ownership.Setup(s => s.GetOwnershipDocumentAsync(It.IsAny<long>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SecEdgarAccessDeniedException("403", null, false, null));

        var result = await host.Client.CallToolAsync("get_insider_transactions", Args);

        result.IsError.Should().BeTrue();
        AllToolsHost.Text(result).Should().Contain("rate-limited").And.Contain("Retry later");
    }

    [Fact]
    public async Task GetInsiderTransactions_UnexpectedFailure_ReturnsWrappedError()
    {
        await using var host = await AllToolsHost.StartAsync();
        host.Ownership.Setup(s => s.GetOwnershipDocumentAsync(It.IsAny<long>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("boom"));

        var result = await host.Client.CallToolAsync("get_insider_transactions", Args);

        result.IsError.Should().BeTrue();
        AllToolsHost.Text(result).Should().Contain("Error: Failed to retrieve insider transactions for CIK 1");
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-1, 1)]
    [InlineData(10000, 5000)]
    public async Task Get13FHoldings_MaxHoldingsOutOfRange_ClampsAndTruncates(int requested, int expectedReturned)
    {
        await using var host = await AllToolsHost.StartAsync();
        host.ThirteenF.Setup(s => s.GetReportAsync(1, "0001-24-000001", It.IsAny<CancellationToken>())).ReturnsAsync(Report(6000));

        var result = await Holdings(host, requested);

        var s = result.StructuredContent!.Value;
        s.GetProperty("holdings").GetArrayLength().Should().Be(expectedReturned);
        s.GetProperty("totalHoldings").GetInt32().Should().Be(6000);
        s.GetProperty("truncated").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task Get13FHoldings_TruncatesAtMaxHoldings_KeepsOrderAndCoverFields()
    {
        await using var host = await AllToolsHost.StartAsync();
        host.ThirteenF.Setup(s => s.GetReportAsync(It.IsAny<long>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(Report(5));

        var result = await Holdings(host, 2);

        var s = result.StructuredContent!.Value;
        s.GetProperty("holdings").GetArrayLength().Should().Be(2);
        s.GetProperty("holdings")[1].GetProperty("nameOfIssuer").GetString().Should().Be("Issuer1");
        s.GetProperty("totalHoldings").GetInt32().Should().Be(5);
        s.GetProperty("truncated").GetBoolean().Should().BeTrue();
        s.GetProperty("periodOfReport").GetString().Should().Be("2023-12-31");
        s.GetProperty("filingManagerName").GetString().Should().Be("Mgr");
        s.GetProperty("valueUnitNote").GetString().Should().Contain("2023-01-03").And.Contain("whole dollars");
        AllToolsHost.Text(result).Should().Contain("ValueUnitNote");
    }

    [Fact]
    public async Task Get13FHoldings_WithinLimit_NotTruncated()
    {
        await using var host = await AllToolsHost.StartAsync();
        host.ThirteenF.Setup(s => s.GetReportAsync(It.IsAny<long>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(Report(3));

        var result = await Holdings(host);

        var s = result.StructuredContent!.Value;
        s.GetProperty("holdings").GetArrayLength().Should().Be(3);
        s.GetProperty("truncated").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task Get13FHoldings_InvalidOperation_ReturnsIsErrorWithErrorText()
    {
        await using var host = await AllToolsHost.StartAsync();
        host.ThirteenF.Setup(s => s.GetReportAsync(It.IsAny<long>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("No information table"));

        var result = await Holdings(host);

        result.IsError.Should().BeTrue();
        AllToolsHost.Text(result).Should().Contain("Error:").And.Contain("No information table");
    }

    [Fact]
    public async Task Get13FHoldings_AccessDenied_ReturnsGuidance()
    {
        await using var host = await AllToolsHost.StartAsync();
        host.ThirteenF.Setup(s => s.GetReportAsync(It.IsAny<long>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SecEdgarAccessDeniedException("403", null, true, null));

        var result = await Holdings(host);

        result.IsError.Should().BeTrue();
        AllToolsHost.Text(result).Should().Contain("undeclared automated tool");
    }
}
