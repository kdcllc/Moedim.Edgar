using Microsoft.Extensions.Logging;
using Moedim.Edgar.Client;
using Moedim.Edgar.Services;
using Moedim.Edgar.Services.Impl;

namespace Moedim.Edgar.UnitTests.Services;

public class FilingDetailsAccessDeniedRethrowTests
{
    private const string Accession = "0000320193-23-000077";

    private readonly Mock<ISecEdgarClient> _client = new();
    private readonly Mock<ICacheService> _cache = new();
    private readonly FilingDetailsService _service;

    public FilingDetailsAccessDeniedRethrowTests()
    {
        _service = new FilingDetailsService(_client.Object, _cache.Object, new Mock<ILogger<FilingDetailsService>>().Object);
    }

    private static SecEdgarAccessDeniedException Denied() => new("denied-by-sec", "https://www.sec.gov/x", true, null);

    // Viewer lookup fails with a generic error (falls back to a constructed URL); the document download is denied.
    private void DenyDocumentDownload(SecEdgarAccessDeniedException denied)
    {
        _client.Setup(c => c.GetAsync(It.Is<string>(u => u.Contains("cgi-bin/viewer")), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("viewer unavailable"));
        _client.Setup(c => c.GetAsync(It.Is<string>(u => u.Contains("/Archives/edgar/data/")), It.IsAny<CancellationToken>()))
            .ThrowsAsync(denied);
    }

    [Fact(DisplayName = "GetFilingDocumentAsync rethrows access denied raised while downloading the document")]
    public async Task GetFilingDocumentAsync_DenyDuringDownload_RethrowsSameException()
    {
        var denied = Denied();
        DenyDocumentDownload(denied);

        var ex = await Assert.ThrowsAsync<SecEdgarAccessDeniedException>(() => _service.GetFilingDocumentAsync(Accession));

        ex.Should().BeSameAs(denied);
        ex.Message.Should().Be("denied-by-sec");
        ex.InnerException.Should().BeNull();
        _cache.Verify(c => c.SetAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<TimeSpan>()), Times.Never);
    }

    [Fact(DisplayName = "GetFilingSectionsAsync rethrows access denied raised while fetching the document")]
    public async Task GetFilingSectionsAsync_DenyDuringDownload_RethrowsSameException()
    {
        var denied = Denied();
        DenyDocumentDownload(denied);

        var ex = await Assert.ThrowsAsync<SecEdgarAccessDeniedException>(
            () => _service.GetFilingSectionsAsync(Accession, new Moedim.Edgar.Models.Fillings.FilingSectionsRequest()));

        ex.Should().BeSameAs(denied);
        ex.InnerException.Should().BeNull();
    }

    [Fact(DisplayName = "GetFilingSectionsAsync rethrows access denied raised by the viewer lookup")]
    public async Task GetFilingSectionsAsync_DenyDuringViewerLookup_RethrowsSameException()
    {
        var denied = Denied();
        _client.Setup(c => c.GetAsync(It.Is<string>(u => u.Contains("cgi-bin/viewer")), It.IsAny<CancellationToken>()))
            .ThrowsAsync(denied);

        var ex = await Assert.ThrowsAsync<SecEdgarAccessDeniedException>(
            () => _service.GetFilingSectionsAsync(Accession, new Moedim.Edgar.Models.Fillings.FilingSectionsRequest()));

        ex.Should().BeSameAs(denied);
        ex.Message.Should().Be("denied-by-sec");
        // The constructed-URL fallback must not have been attempted
        _client.Verify(c => c.GetAsync(It.Is<string>(u => u.Contains("/Archives/")), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact(DisplayName = "A generic failure while downloading is still swallowed to null")]
    public async Task GetFilingDocumentAsync_GenericFailure_ReturnsNull()
    {
        _client.Setup(c => c.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("boom"));

        (await _service.GetFilingDocumentAsync(Accession)).Should().BeNull();
    }
}
