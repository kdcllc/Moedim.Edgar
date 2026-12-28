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

public class SecEdgarClientAccessDeniedBodyTests
{
    private sealed class ThrowingContent : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            throw new IOException("connection reset while reading body");

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }

    // Bypasses HttpClient's response buffering so the body read happens in SecEdgarClient
    private sealed class UnbufferedHttpClient(HttpResponseMessage response) : HttpClient
    {
        public override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(response);
    }

    [Fact(DisplayName = "403 whose body cannot be read still raises access denied and opens the cooldown")]
    public async Task GetAsync_403WithUnreadableBody_ThrowsAccessDeniedAndBlocks()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var gate = new SecEdgarAccessGate(time);
        using var http = new UnbufferedHttpClient(new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = new ThrowingContent() });
        var options = new SecEdgarOptions { UserAgent = "TestApp/1.0.0 test@example.com" };
        var client = new SecEdgarClient(http, Microsoft.Extensions.Options.Options.Create(options),
            new Mock<ILogger<SecEdgarClient>>().Object, gate);

        var first = await Assert.ThrowsAsync<SecEdgarAccessDeniedException>(() => client.GetAsync("https://test.com/api"));

        first.IsUndeclaredAutomatedTool.Should().BeFalse();
        first.BlockedUntil.Should().Be(time.GetUtcNow() + options.AccessDeniedCooldown);
        first.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var second = await Assert.ThrowsAsync<SecEdgarAccessDeniedException>(() => client.GetAsync("https://test.com/api"));
        second.BlockedUntil.Should().Be(first.BlockedUntil);
    }

    [Fact(DisplayName = "The DI-registered TimeProvider drives the retry delay in the resilience pipeline")]
    public async Task GetAsync_RetryDelayElapsesOnlyWhenDiFakeClockAdvances()
    {
        var time = new FakeTimeProvider();
        using var handler = new MockHttpMessageHandler();
        handler.SetResponses(
            new HttpResponseMessage(HttpStatusCode.ServiceUnavailable),
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("done") });

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddLogging();
        services.AddSingleton<TimeProvider>(time);
        services.AddSecEdgar(o =>
        {
            o.AppName = "TestApp";
            o.AppVersion = "1.0.0";
            o.Email = "test@example.com";
            o.RetryDelay = TimeSpan.FromMinutes(5);
            o.MaxRetryCount = 3;
        });
        services.AddHttpClient<ISecEdgarClient, SecEdgarClient>().ConfigurePrimaryHttpMessageHandler(() => handler);
        using var provider = services.BuildServiceProvider();
        var client = provider.GetRequiredService<ISecEdgarClient>();

        var pending = client.GetAsync("https://test.com/api");

        // Wait (bounded) for the first attempt, then give the retry timer a moment to arm
        for (var i = 0; i < 200 && handler.RequestCount < 1; i++) await Task.Delay(10);
        handler.RequestCount.Should().Be(1);
        await Task.Delay(50);
        pending.IsCompleted.Should().BeFalse("the 5 minute retry delay is on the fake clock, which has not advanced");

        time.Advance(TimeSpan.FromMinutes(5));

        (await pending.WaitAsync(TimeSpan.FromSeconds(10))).Should().Be("done");
        handler.RequestCount.Should().Be(2);
    }
}
