using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Moedim.Edgar.Client;
using Moedim.Edgar.Client.Impl;
using Moedim.Edgar.Options;
using Moedim.Edgar.UnitTests.Helpers;

namespace Moedim.Edgar.UnitTests.Services;

/// <summary>
/// Unit tests for SecEdgarClient
/// </summary>
public class SecEdgarClientTests : IDisposable
{
    private readonly Mock<ILogger<SecEdgarClient>> _loggerMock;
    private readonly IOptions<SecEdgarOptions> _options;
    private readonly HttpClient _httpClient;
    private readonly MockHttpMessageHandler _mockHandler;
    private readonly SecEdgarAccessGate _accessGate = new(TimeProvider.System);

    public SecEdgarClientTests()
    {
        _loggerMock = new Mock<ILogger<SecEdgarClient>>();
        _mockHandler = new MockHttpMessageHandler();

        var options = new SecEdgarOptions
        {
            UserAgent = "TestApp/1.0.0 test@example.com",
            TimeoutDelay = TimeSpan.FromMilliseconds(10),
            MaxRetryCount = 3
        };

        _options = Microsoft.Extensions.Options.Options.Create(options);
        _httpClient = new HttpClient(_mockHandler);
    }

    public void Dispose()
    {
        _httpClient?.Dispose();
        _mockHandler?.Dispose();
    }

    [Fact(DisplayName = "Constructor with null HttpClient throws ArgumentNullException")]
    public void Constructor_NullHttpClient_ThrowsArgumentNullException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentNullException>(() =>
            new SecEdgarClient(null!, _options, _loggerMock.Object, _accessGate));

        exception.ParamName.Should().Be("httpClient");
    }

    [Fact(DisplayName = "Constructor with null options throws ArgumentNullException")]
    public void Constructor_NullOptions_ThrowsArgumentNullException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentNullException>(() =>
            new SecEdgarClient(_httpClient, null!, _loggerMock.Object, _accessGate));

        exception.ParamName.Should().Be("options");
    }

    [Fact(DisplayName = "Constructor with null logger throws ArgumentNullException")]
    public void Constructor_NullLogger_ThrowsArgumentNullException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentNullException>(() =>
            new SecEdgarClient(_httpClient, _options, null!, _accessGate));

        exception.ParamName.Should().Be("logger");
    }

    [Fact(DisplayName = "Constructor with valid parameters creates instance successfully")]
    public void Constructor_ValidParameters_CreatesInstance()
    {
        // Act
        var client = new SecEdgarClient(_httpClient, _options, _loggerMock.Object, _accessGate);

        // Assert
        client.Should().NotBeNull();
        client.Should().BeAssignableTo<ISecEdgarClient>();
    }

    [Fact(DisplayName = "GetAsync with successful response returns content as string")]
    public async Task GetAsync_SuccessfulResponse_ReturnsContentAsString()
    {
        // Arrange
        const string expectedContent = "{\"data\": \"test\"}";
        _mockHandler.SetResponse(HttpStatusCode.OK, expectedContent);
        var client = new SecEdgarClient(_httpClient, _options, _loggerMock.Object, _accessGate);

        // Act
        var result = await client.GetAsync("https://test.com/api");

        // Assert
        result.Should().Be(expectedContent);
        _mockHandler.RequestCount.Should().Be(1);
    }

    [Fact(DisplayName = "GetAsync with cancellation token cancels request")]
    public async Task GetAsync_WithCancellationToken_CancelsRequest()
    {
        // Arrange
        var cts = new CancellationTokenSource();
        _mockHandler.SetDelayedResponse(HttpStatusCode.OK, "{}", TimeSpan.FromSeconds(5));
        var client = new SecEdgarClient(_httpClient, _options, _loggerMock.Object, _accessGate);

        // Act
        cts.Cancel();

        // Assert
        await Assert.ThrowsAsync<TaskCanceledException>(
            () => client.GetAsync("https://test.com/api", cts.Token));
    }

    [Fact(DisplayName = "GetStreamAsync with successful response returns stream")]
    public async Task GetStreamAsync_SuccessfulResponse_ReturnsStream()
    {
        // Arrange
        const string expectedContent = "{\"data\": \"test\"}";
        _mockHandler.SetResponse(HttpStatusCode.OK, expectedContent);
        var client = new SecEdgarClient(_httpClient, _options, _loggerMock.Object, _accessGate);

        // Act
        var stream = await client.GetStreamAsync("https://test.com/api");

        // Assert
        stream.Should().NotBeNull();
        using var reader = new StreamReader(stream);
        var content = await reader.ReadToEndAsync();
        content.Should().Be(expectedContent);
        _mockHandler.RequestCount.Should().Be(1);
    }

    [Fact(DisplayName = "Constructor with null access gate throws ArgumentNullException")]
    public void Constructor_NullAccessGate_ThrowsArgumentNullException()
    {
        var exception = Assert.Throws<ArgumentNullException>(() =>
            new SecEdgarClient(_httpClient, _options, _loggerMock.Object, null!));

        exception.ParamName.Should().Be("accessGate");
    }

    [Theory(DisplayName = "GetAsync with non-403 failure status throws SecEdgarException")]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.NoContent)]
    public async Task GetAsync_NonSuccessStatus_ThrowsSecEdgarException(HttpStatusCode statusCode)
    {
        _mockHandler.SetResponse(statusCode);
        var client = new SecEdgarClient(_httpClient, _options, _loggerMock.Object, _accessGate);

        var exception = await Assert.ThrowsAsync<SecEdgarException>(
            () => client.GetAsync("https://test.com/api"));

        exception.StatusCode.Should().Be(statusCode);
        exception.RequestUrl.Should().Be("https://test.com/api");
        exception.Message.Should().NotContain("retry");
        _accessGate.Invoking(g => g.ThrowIfBlocked("https://test.com/api")).Should().NotThrow();
    }

    [Fact(DisplayName = "GetAsync with undeclared tool 403 is flagged and blocks")]
    public async Task GetAsync_UndeclaredTool403_FlagsAndBlocks()
    {
        _mockHandler.SetResponse(HttpStatusCode.Forbidden, "Your Request Originates from an Undeclared Automated Tool");
        var client = new SecEdgarClient(_httpClient, _options, _loggerMock.Object, _accessGate);

        var exception = await Assert.ThrowsAsync<SecEdgarAccessDeniedException>(
            () => client.GetAsync("https://test.com/api"));

        exception.IsUndeclaredAutomatedTool.Should().BeTrue();
        exception.BlockedUntil.Should().NotBeNull();
        exception.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        exception.Message.Should().Contain("AppName/Email").And.Contain("10/s");
        _accessGate.Invoking(g => g.ThrowIfBlocked("https://test.com/api"))
            .Should().Throw<SecEdgarAccessDeniedException>();
    }

    [Fact(DisplayName = "GetStreamAsync with generic 403 is not flagged and blocks")]
    public async Task GetStreamAsync_Generic403_BlocksWithoutFlag()
    {
        _mockHandler.SetResponse(HttpStatusCode.Forbidden, "Request Rate Threshold Exceeded");
        var client = new SecEdgarClient(_httpClient, _options, _loggerMock.Object, _accessGate);

        var exception = await Assert.ThrowsAsync<SecEdgarAccessDeniedException>(
            () => client.GetStreamAsync("https://test.com/api"));

        exception.IsUndeclaredAutomatedTool.Should().BeFalse();
        exception.BlockedUntil.Should().NotBeNull();
        exception.Message.Should().NotContain("AppName/Email");
        _accessGate.Invoking(g => g.ThrowIfBlocked("https://test.com/api"))
            .Should().Throw<SecEdgarAccessDeniedException>();
    }

    [Fact(DisplayName = "403 through the DI pipeline is sent exactly once")]
    public async Task GetAsync_ForbiddenThroughPipeline_SentOnce()
    {
        _mockHandler.SetResponse(HttpStatusCode.Forbidden);
        using var provider = BuildProvider(_mockHandler);
        var client = provider.GetRequiredService<ISecEdgarClient>();

        await Assert.ThrowsAsync<SecEdgarAccessDeniedException>(() => client.GetAsync("https://test.com/api"));

        _mockHandler.RequestCount.Should().Be(1);
    }

    [Fact(DisplayName = "503 through the DI pipeline is retried and takes a token per attempt")]
    public async Task GetAsync_ServiceUnavailableThroughPipeline_RetriesThroughLimiter()
    {
        _mockHandler.SetResponse(HttpStatusCode.ServiceUnavailable);
        using var provider = BuildProvider(_mockHandler);
        var client = provider.GetRequiredService<ISecEdgarClient>();

        await Assert.ThrowsAsync<SecEdgarException>(() => client.GetAsync("https://test.com/api"));

        _mockHandler.RequestCount.Should().Be(5);
        provider.GetRequiredService<SecEdgarRateLimiter>().GetStatistics()!.TotalSuccessfulLeases.Should().Be(5);
    }

    [Fact(DisplayName = "Calling AddSecEdgar twice does not stack handlers")]
    public async Task GetAsync_AddSecEdgarTwice_DoesNotStackHandlers()
    {
        _mockHandler.SetResponse(HttpStatusCode.ServiceUnavailable);
        using var provider = BuildProvider(_mockHandler, registrations: 2);
        var client = provider.GetRequiredService<ISecEdgarClient>();

        await Assert.ThrowsAsync<SecEdgarException>(() => client.GetAsync("https://test.com/api"));

        _mockHandler.RequestCount.Should().Be(5);
        provider.GetRequiredService<SecEdgarRateLimiter>().GetStatistics()!.TotalSuccessfulLeases.Should().Be(5);
    }

    [Fact(DisplayName = "No request reaches the network during the cooldown")]
    public async Task GetAsync_DuringCooldown_FailsFastUntilElapsed()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero));
        _mockHandler.SetResponses(
            new HttpResponseMessage(HttpStatusCode.Forbidden),
            new HttpResponseMessage(HttpStatusCode.Forbidden));
        using var provider = BuildProvider(_mockHandler, time);
        var client = provider.GetRequiredService<ISecEdgarClient>();
        var cooldown = provider.GetRequiredService<IOptions<SecEdgarOptions>>().Value.AccessDeniedCooldown;

        var first = await Assert.ThrowsAsync<SecEdgarAccessDeniedException>(() => client.GetAsync("https://test.com/api"));
        var second = await Assert.ThrowsAsync<SecEdgarAccessDeniedException>(() => client.GetAsync("https://test.com/api"));

        _mockHandler.RequestCount.Should().Be(1);
        // A blocked request must not spend a rate-limit token
        provider.GetRequiredService<SecEdgarRateLimiter>().GetStatistics()!.TotalSuccessfulLeases.Should().Be(1);
        second.BlockedUntil.Should().Be(first.BlockedUntil).And.Be(time.GetUtcNow() + cooldown);

        time.Advance(cooldown + TimeSpan.FromSeconds(1));
        await Assert.ThrowsAsync<SecEdgarAccessDeniedException>(() => client.GetAsync("https://test.com/api"));

        _mockHandler.RequestCount.Should().Be(2);
    }

    [Fact(DisplayName = "A shorter block never shortens an active cooldown")]
    public void Block_ShorterCooldown_KeepsLaterInstant()
    {
        var time = new FakeTimeProvider();
        var gate = new SecEdgarAccessGate(time);

        var longer = gate.Block(TimeSpan.FromMinutes(10));

        gate.Block(TimeSpan.FromMinutes(1)).Should().Be(longer);
        gate.Block(TimeSpan.MaxValue).Should().Be(DateTimeOffset.MaxValue);
    }

    [Fact(DisplayName = "A full rate-limit queue throws SecEdgarException")]
    public async Task SendAsync_QueueFull_ThrowsSecEdgarException()
    {
        var options = Microsoft.Extensions.Options.Options.Create(new SecEdgarOptions { MaxRequestsPerSecond = 1 });
        using var limiter = new SecEdgarRateLimiter(options);
        using var cts = new CancellationTokenSource();
        using var invoker = new HttpMessageInvoker(
            new SecEdgarRateLimitingHandler(_accessGate, limiter) { InnerHandler = _mockHandler },
            disposeHandler: false);
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://test.com/api");

        // One lease takes the only token, the next 1000 fill the queue
        var pending = Enumerable.Range(0, 1001).Select(_ => limiter.AcquireAsync(cts.Token).AsTask()).ToList();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10)); // fail rather than hang
        var exception = await Assert.ThrowsAsync<SecEdgarException>(() => invoker.SendAsync(request, timeout.Token));
        cts.Cancel();

        exception.Message.Should().Be("SEC request rate-limit queue is full.");
        _mockHandler.RequestCount.Should().Be(0);
        pending.Should().HaveCount(1001);
    }

    [Fact(DisplayName = "A request queued for a token is not sent once access is denied")]
    public async Task SendAsync_BlockedWhileQueued_IsNotSent()
    {
        var options = Microsoft.Extensions.Options.Options.Create(new SecEdgarOptions { MaxRequestsPerSecond = 1 });
        using var limiter = new SecEdgarRateLimiter(options);
        using var invoker = new HttpMessageInvoker(
            new SecEdgarRateLimitingHandler(_accessGate, limiter) { InnerHandler = _mockHandler },
            disposeHandler: false);
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://test.com/api");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var onlyToken = await limiter.AcquireAsync(timeout.Token);

        var queued = invoker.SendAsync(request, timeout.Token);
        queued.IsCompleted.Should().BeFalse();
        _accessGate.Block(TimeSpan.FromMinutes(10));

        await Assert.ThrowsAsync<SecEdgarAccessDeniedException>(() => queued);
        _mockHandler.RequestCount.Should().Be(0);
    }

    private static ServiceProvider BuildProvider(
        MockHttpMessageHandler mock,
        TimeProvider? timeProvider = null,
        int registrations = 1)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddLogging();
        if (timeProvider != null)
        {
            services.AddSingleton(timeProvider);
        }

        for (var i = 0; i < registrations; i++)
        {
            services.AddSecEdgar(o =>
            {
                o.AppName = "TestApp";
                o.AppVersion = "1.0.0";
                o.Email = "test@example.com";
                o.MaxRetryCount = 5;
                o.RetryDelay = TimeSpan.FromMilliseconds(1);
                o.MaxRequestsPerSecond = 10;
            });
        }

        services.AddHttpClient<ISecEdgarClient, SecEdgarClient>().ConfigurePrimaryHttpMessageHandler(() => mock);
        return services.BuildServiceProvider();
    }
}
