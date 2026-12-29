using System.Net;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Moedim.Edgar.Client;
using Moedim.Edgar.Client.Impl;
using Moedim.Edgar.Options;
using Moedim.Edgar.Services.Impl;

namespace Moedim.Edgar.UnitTests.Client;

public class SecEdgarClientMissingObjectTests
{
    private const string S3Body =
        "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<Error><Code>AccessDenied</Code><Message>Access Denied</Message><RequestId>81KGABWNK0XTBW44</RequestId><HostId>abc</HostId></Error>";
    private const string ArchivesUrl = "https://www.sec.gov/Archives/edgar/daily-index/2026/QTR4/master.20261226.idx";

    private sealed class ThrowingContent(Exception ex) : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => throw ex;

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }

    private sealed class UnbufferedHttpClient(HttpResponseMessage response) : HttpClient
    {
        public override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(response);
    }

    private sealed class Stub(HttpResponseMessage response) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(response);
    }

    private static HttpResponseMessage Forbidden(string body) =>
        new(HttpStatusCode.Forbidden) { Content = new StringContent(body, Encoding.UTF8) };

    private static (SecEdgarClient Client, SecEdgarAccessGate Gate) Create(HttpClient http)
    {
        var gate = new SecEdgarAccessGate(new FakeTimeProvider(new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero)));
        var options = new SecEdgarOptions { UserAgent = "TestApp/1.0.0 test@example.com" };
        return (new SecEdgarClient(http, Microsoft.Extensions.Options.Options.Create(options),
            new Mock<ILogger<SecEdgarClient>>().Object, gate), gate);
    }

    private static (SecEdgarClient Client, SecEdgarAccessGate Gate) Create(HttpResponseMessage response) =>
        Create(new HttpClient(new Stub(response)));

    private static bool IsBlocked(SecEdgarAccessGate gate) =>
        Record.Exception(() => gate.ThrowIfBlocked("https://x")) is SecEdgarAccessDeniedException;

    [Fact(DisplayName = "Archives 403 with S3 AccessDenied body is not found and does not block")]
    public async Task GetAsync_ArchivesS3Body_ThrowsNotFoundWithoutBlocking()
    {
        var (client, gate) = Create(Forbidden(S3Body));

        var ex = await Assert.ThrowsAsync<SecEdgarException>(() => client.GetAsync(ArchivesUrl));

        ex.Should().NotBeOfType<SecEdgarAccessDeniedException>();
        ex.StatusCode.Should().Be(HttpStatusCode.NotFound);
        IsBlocked(gate).Should().BeFalse();
    }

    [Fact(DisplayName = "S3 body on a non-Archives URL still blocks")]
    public async Task GetAsync_S3BodyOnDataHost_ThrowsAccessDeniedAndBlocks()
    {
        var (client, gate) = Create(Forbidden(S3Body));

        await Assert.ThrowsAsync<SecEdgarAccessDeniedException>(
            () => client.GetAsync("https://data.sec.gov/submissions/CIK0000320193.json"));

        IsBlocked(gate).Should().BeTrue();
    }

    [Fact(DisplayName = "Archives 403 with the undeclared-tool page blocks and flags it")]
    public async Task GetAsync_ArchivesUndeclaredHtml_ThrowsAccessDeniedUndeclared()
    {
        var (client, gate) = Create(Forbidden("<html>Your Request Originates from an Undeclared Automated Tool</html>"));

        var ex = await Assert.ThrowsAsync<SecEdgarAccessDeniedException>(() => client.GetAsync(ArchivesUrl));

        ex.IsUndeclaredAutomatedTool.Should().BeTrue();
        IsBlocked(gate).Should().BeTrue();
    }

    [Fact(DisplayName = "Archives 403 with an empty body blocks")]
    public async Task GetAsync_ArchivesEmptyBody_ThrowsAccessDeniedAndBlocks()
    {
        var (client, gate) = Create(Forbidden(string.Empty));

        await Assert.ThrowsAsync<SecEdgarAccessDeniedException>(() => client.GetAsync(ArchivesUrl));

        IsBlocked(gate).Should().BeTrue();
    }

    [Fact(DisplayName = "Cancelled body read on an Archives 403 blocks then propagates")]
    public async Task GetAsync_ArchivesBodyReadCancelled_BlocksAndThrowsCancelled()
    {
        using var http = new UnbufferedHttpClient(new HttpResponseMessage(HttpStatusCode.Forbidden)
        {
            Content = new ThrowingContent(new OperationCanceledException())
        });
        var (client, gate) = Create(http);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.GetAsync(ArchivesUrl));

        IsBlocked(gate).Should().BeTrue();
    }

    [Fact(DisplayName = "GetDailyIndexAsync over the real client returns empty for the S3 403 and does not block")]
    public async Task GetDailyIndexAsync_ArchivesS3Body_ReturnsEmptyWithoutBlocking()
    {
        var (client, gate) = Create(Forbidden(S3Body));
        var service = new FilingIndexService(client);

        var entries = await service.GetDailyIndexAsync(new DateOnly(2026, 12, 26));

        entries.Should().BeEmpty();
        IsBlocked(gate).Should().BeFalse();
    }

    [Fact(DisplayName = "S3 body without RequestId on Archives blocks")]
    public async Task GetAsync_ArchivesS3BodyWithoutRequestId_Blocks()
    {
        var (client, gate) = Create(Forbidden("<Error><Code>AccessDenied</Code><Message>Access Denied</Message></Error>"));

        await Assert.ThrowsAsync<SecEdgarAccessDeniedException>(() => client.GetAsync(ArchivesUrl));

        IsBlocked(gate).Should().BeTrue();
    }

    [Fact(DisplayName = "S3 body on a non-Archives www.sec.gov path blocks")]
    public async Task GetAsync_S3BodyOnCgiBin_Blocks()
    {
        var (client, gate) = Create(Forbidden(S3Body));

        await Assert.ThrowsAsync<SecEdgarAccessDeniedException>(
            () => client.GetAsync("https://www.sec.gov/cgi-bin/browse-edgar"));

        IsBlocked(gate).Should().BeTrue();
    }
}
