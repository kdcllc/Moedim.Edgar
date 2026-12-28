using System.Net;
using System.Threading.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moedim.Edgar.Client;
using Moedim.Edgar.Client.Impl;
using Moedim.Edgar.Options;
using Moedim.Edgar.UnitTests.Helpers;

namespace Moedim.Edgar.UnitTests.Client;

public sealed class SecEdgarRateLimitingHandlerTests : IDisposable
{
    private const string Url = "https://test.com/api";

    private readonly MockHttpMessageHandler _mock = new();
    private readonly SecEdgarAccessGate _gate = new(TimeProvider.System);

    public void Dispose() => _mock.Dispose();

    [Fact]
    public async Task SendAsync_ThirdConcurrentRequestWithTwoPermits_WaitsForReplenishment()
    {
        // Manual replenishment: no timers, so the outcome never depends on the wall clock
        var bucket = new TokenBucketRateLimiter(new TokenBucketRateLimiterOptions
        {
            TokenLimit = 2,
            TokensPerPeriod = 2,
            ReplenishmentPeriod = TimeSpan.FromTicks(1), // elapsed by the time TryReplenish runs; nothing waits on it
            AutoReplenishment = false,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            QueueLimit = 1000
        });
        using var limiter = new SecEdgarRateLimiter(bucket);
        using var invoker = CreateInvoker(limiter);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10)); // fail rather than hang
        using var first = new HttpRequestMessage(HttpMethod.Get, Url);
        using var second = new HttpRequestMessage(HttpMethod.Get, Url);
        using var third = new HttpRequestMessage(HttpMethod.Get, Url);

        var firstSend = invoker.SendAsync(first, timeout.Token);
        var secondSend = invoker.SendAsync(second, timeout.Token);
        var thirdSend = invoker.SendAsync(third, timeout.Token);

        await Task.WhenAll(firstSend, secondSend);
        thirdSend.IsCompleted.Should().BeFalse();
        limiter.GetStatistics()!.CurrentQueuedCount.Should().Be(1);
        _mock.RequestCount.Should().Be(2);

        bucket.TryReplenish().Should().BeTrue();

        (await thirdSend.WaitAsync(TimeSpan.FromSeconds(10))).StatusCode.Should().Be(HttpStatusCode.OK);
        _mock.RequestCount.Should().Be(3);
        limiter.GetStatistics()!.TotalSuccessfulLeases.Should().Be(3);
    }

    [Fact]
    public async Task SendAsync_QueueFull_ThrowsSecEdgarExceptionWithUrl()
    {
        using var limiter = CreateLimiter(1);
        using var invoker = CreateInvoker(limiter);
        using var fill = new CancellationTokenSource();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var request = new HttpRequestMessage(HttpMethod.Get, Url);

        // One lease takes the only token, the next 1000 fill the queue
        var pending = Enumerable.Range(0, 1001).Select(_ => limiter.AcquireAsync(fill.Token).AsTask()).ToList();
        limiter.GetStatistics()!.CurrentQueuedCount.Should().Be(1000);

        var exception = await Assert.ThrowsAsync<SecEdgarException>(() => invoker.SendAsync(request, timeout.Token));
        fill.Cancel();

        exception.Message.Should().Be("SEC request rate-limit queue is full.");
        exception.RequestUrl.Should().Be(Url);
        exception.StatusCode.Should().BeNull();
        _mock.RequestCount.Should().Be(0);
    }

    [Fact]
    public async Task SendAsync_CancelledWhileQueued_CancelsWithoutSending()
    {
        using var limiter = CreateLimiter(1);
        using var invoker = CreateInvoker(limiter);
        using var cts = new CancellationTokenSource();
        using var request = new HttpRequestMessage(HttpMethod.Get, Url);
        using var onlyToken = await limiter.AcquireAsync();

        var queued = invoker.SendAsync(request, cts.Token);
        limiter.GetStatistics()!.CurrentQueuedCount.Should().Be(1);
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => queued.WaitAsync(TimeSpan.FromSeconds(10)));
        limiter.GetStatistics()!.CurrentQueuedCount.Should().Be(0);
        _mock.RequestCount.Should().Be(0);
    }

    [Fact]
    public async Task SendAsync_AccessBlocked_ThrowsWithoutSpendingToken()
    {
        using var limiter = CreateLimiter(1);
        using var invoker = CreateInvoker(limiter);
        using var request = new HttpRequestMessage(HttpMethod.Get, Url);
        var until = _gate.Block(TimeSpan.FromMinutes(10));

        var exception = await Assert.ThrowsAsync<SecEdgarAccessDeniedException>(
            () => invoker.SendAsync(request, CancellationToken.None));

        exception.BlockedUntil.Should().Be(until);
        limiter.GetStatistics()!.TotalSuccessfulLeases.Should().Be(0);
        _mock.RequestCount.Should().Be(0);
    }

    [Fact]
    public async Task SendAsync_RetryAfter503ThroughPipeline_EntersHandlerTwice()
    {
        _mock.SetResponses(
            new HttpResponseMessage(HttpStatusCode.ServiceUnavailable),
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("done") });

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddLogging();
        services.AddSecEdgar(o =>
        {
            o.AppName = "TestApp";
            o.AppVersion = "1.0.0";
            o.Email = "test@example.com";
            o.RetryDelay = TimeSpan.FromMilliseconds(1);
        });
        services.AddHttpClient<ISecEdgarClient, SecEdgarClient>().ConfigurePrimaryHttpMessageHandler(() => _mock);
        using var provider = services.BuildServiceProvider();

        var content = await provider.GetRequiredService<ISecEdgarClient>().GetAsync(Url);

        content.Should().Be("done");
        _mock.RequestCount.Should().Be(2);
        // Only the rate-limiting handler takes leases, so one lease per attempt proves it was entered twice
        provider.GetRequiredService<SecEdgarRateLimiter>().GetStatistics()!.TotalSuccessfulLeases.Should().Be(2);
    }

    private static SecEdgarRateLimiter CreateLimiter(int requestsPerSecond) =>
        new(Microsoft.Extensions.Options.Options.Create(
            new SecEdgarOptions { MaxRequestsPerSecond = requestsPerSecond }));

    private HttpMessageInvoker CreateInvoker(SecEdgarRateLimiter limiter) =>
        new(new SecEdgarRateLimitingHandler(_gate, limiter) { InnerHandler = _mock }, disposeHandler: false);
}
