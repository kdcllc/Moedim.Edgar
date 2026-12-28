using System.Net;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Moedim.Edgar.Client;
using Moedim.Edgar.Options;
using Polly;

namespace Moedim.Edgar.UnitTests.Client;

public class SecEdgarHttpPoliciesTests
{
    private readonly SecEdgarOptions _options;
    private readonly Mock<ILogger> _loggerMock;

    public SecEdgarHttpPoliciesTests()
    {
        _options = new SecEdgarOptions
        {
            TimeoutDelay = TimeSpan.FromMilliseconds(1),
            MaxRetryCount = 3,
            UserAgent = "TestApp/1.0.0 test@example.com"
        };

        _loggerMock = new Mock<ILogger>();
    }

    private ResiliencePipeline<HttpResponseMessage> BuildPipeline(SecEdgarOptions options)
    {
        var builder = new ResiliencePipelineBuilder<HttpResponseMessage>();
        SecEdgarHttpPolicies.ConfigureRetry(builder, options, _loggerMock.Object, TimeProvider.System);
        return builder.Build();
    }

    [Fact(DisplayName = "Retry strategy does not retry Forbidden responses")]
    public async Task ConfigureRetry_Forbidden_DoesNotRetry()
    {
        var pipeline = BuildPipeline(_options);
        var attempt = 0;

        using var response = await pipeline.ExecuteAsync(_ =>
        {
            attempt++;
            return ValueTask.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden));
        });

        attempt.Should().Be(1);
    }

    [Fact(DisplayName = "Retry strategy retries throttled responses and logs each retry")]
    public async Task ConfigureRetry_TooManyRequestsThenSuccess_RetriesAndLogs()
    {
        var pipeline = BuildPipeline(_options);
        var attempt = 0;

        using var response = await pipeline.ExecuteAsync(_ =>
        {
            attempt++;
            var statusCode = attempt < 3 ? HttpStatusCode.TooManyRequests : HttpStatusCode.OK;
            return ValueTask.FromResult(new HttpResponseMessage(statusCode));
        });

        attempt.Should().Be(3);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        _loggerMock.Verify(
            l => l.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, _) => v.ToString()!.Contains("TooManyRequests")),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Exactly(2));
    }

    [Fact(DisplayName = "ResolveDelay honors Retry-After delta value")]
    public void ResolveDelay_WithRetryAfterDelta_UsesHeader()
    {
        using var retryAfterResponse = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        retryAfterResponse.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(5));

        var delay = SecEdgarHttpPolicies.ResolveDelay(1, retryAfterResponse, _options, TimeProvider.System);

        delay.Should().Be(TimeSpan.FromSeconds(5));
    }

    [Fact(DisplayName = "ResolveDelay defaults to timeout when no header present")]
    public void ResolveDelay_WithoutRetryAfter_UsesTimeoutDelay()
    {
        using var response = new HttpResponseMessage(HttpStatusCode.InternalServerError);

        var delay = SecEdgarHttpPolicies.ResolveDelay(1, response, _options, TimeProvider.System);

        delay.Should().Be(_options.TimeoutDelay);
    }

    [Fact(DisplayName = "ResolveDelay prefers RetryDelay over TimeoutDelay")]
    public void ResolveDelay_WithRetryDelay_UsesRetryDelay()
    {
        var options = new SecEdgarOptions
        {
            RetryDelay = TimeSpan.FromMilliseconds(500),
            TimeoutDelay = TimeSpan.FromMilliseconds(1)
        };

        using var response = new HttpResponseMessage(HttpStatusCode.InternalServerError);

        var delay = SecEdgarHttpPolicies.ResolveDelay(1, response, options, TimeProvider.System);

        delay.Should().Be(TimeSpan.FromMilliseconds(500));
    }

    [Theory(DisplayName = "Retry predicate handles only transient statuses")]
    [InlineData(HttpStatusCode.RequestTimeout, true)]
    [InlineData(HttpStatusCode.TooManyRequests, true)]
    [InlineData(HttpStatusCode.InternalServerError, true)]
    [InlineData(HttpStatusCode.ServiceUnavailable, true)]
    [InlineData(HttpStatusCode.OK, false)]
    [InlineData(HttpStatusCode.BadRequest, false)]
    [InlineData(HttpStatusCode.Forbidden, false)]
    [InlineData(HttpStatusCode.NotFound, false)]
    public void IsRetryable_StatusCode_ReturnsExpected(HttpStatusCode statusCode, bool expected)
    {
        using var response = new HttpResponseMessage(statusCode);

        SecEdgarHttpPolicies.IsRetryable(Outcome.FromResult(response)).Should().Be(expected);
    }

    [Fact(DisplayName = "Retry predicate handles HttpRequestException only")]
    public void IsRetryable_Exception_RetriesOnlyHttpRequestException()
    {
        SecEdgarHttpPolicies.IsRetryable(Outcome.FromException<HttpResponseMessage>(new HttpRequestException()))
            .Should().BeTrue();
        SecEdgarHttpPolicies.IsRetryable(Outcome.FromException<HttpResponseMessage>(new InvalidOperationException()))
            .Should().BeFalse();
    }

    [Theory(DisplayName = "Retry count settings limit total attempts")]
    [InlineData(0, null, 1)]
    [InlineData(1, null, 1)]
    [InlineData(3, null, 3)]
    [InlineData(5, 2, 2)]
    [InlineData(5, 0, 1)]
    public async Task ConfigureRetry_RetryLimits_BoundsAttempts(int maxRetryCount, int? retryCountOverride, int expectedAttempts)
    {
        var options = new SecEdgarOptions
        {
            MaxRetryCount = maxRetryCount,
            RetryCountOverride = retryCountOverride,
            TimeoutDelay = TimeSpan.FromMilliseconds(1)
        };
        var pipeline = BuildPipeline(options);
        var attempt = 0;

        using var response = await pipeline.ExecuteAsync(_ =>
        {
            attempt++;
            return ValueTask.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        });

        attempt.Should().Be(expectedAttempts);
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }

    [Fact(DisplayName = "ResolveDelay applies exponential backoff when enabled")]
    public void ResolveDelay_WithExponentialBackoff_ScalesDelay()
    {
        var options = new SecEdgarOptions
        {
            TimeoutDelay = TimeSpan.FromMilliseconds(100),
            RetryDelay = TimeSpan.FromMilliseconds(200),
            UseExponentialBackoff = true,
            RetryBackoffMultiplier = 3,
            MaxRetryCount = 4,
            UserAgent = _options.UserAgent
        };

        using var response = new HttpResponseMessage(HttpStatusCode.InternalServerError);

        var delay = SecEdgarHttpPolicies.ResolveDelay(3, response, options, TimeProvider.System);

        delay.Should().Be(TimeSpan.FromMilliseconds(1800));
    }

    [Fact(DisplayName = "ConfigureRetry with null options throws ArgumentNullException")]
    public void ConfigureRetry_NullOptions_ThrowsArgumentNullException()
    {
        var exception = Assert.Throws<ArgumentNullException>(() =>
            SecEdgarHttpPolicies.ConfigureRetry(new ResiliencePipelineBuilder<HttpResponseMessage>(), null!, _loggerMock.Object, TimeProvider.System));

        exception.ParamName.Should().Be("options");
    }

    [Fact(DisplayName = "ResolveDelay with null options throws ArgumentNullException")]
    public void ResolveDelay_NullOptions_ThrowsArgumentNullException()
    {
        using var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);

        SecEdgarOptions? nullOptions = null;
        var exception = Assert.Throws<ArgumentNullException>(() =>
            SecEdgarHttpPolicies.ResolveDelay(1, response, nullOptions!, TimeProvider.System));

        exception.ParamName.Should().Be("options");
    }

    [Fact(DisplayName = "ResolveDelay with attempt zero uses attempt one")]
    public void ResolveDelay_AttemptZero_UsesAttemptOne()
    {
        var options = new SecEdgarOptions
        {
            TimeoutDelay = TimeSpan.FromMilliseconds(100),
            RetryDelay = TimeSpan.FromMilliseconds(200),
            UseExponentialBackoff = true,
            RetryBackoffMultiplier = 2,
            MaxRetryCount = 3,
            UserAgent = _options.UserAgent
        };

        using var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);

        var delay = SecEdgarHttpPolicies.ResolveDelay(0, response, options, TimeProvider.System);

        delay.Should().Be(TimeSpan.FromMilliseconds(200)); // Should use attempt 1
    }

    [Fact(DisplayName = "ResolveDelay with negative attempt uses attempt one")]
    public void ResolveDelay_NegativeAttempt_UsesAttemptOne()
    {
        using var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);

        var delay = SecEdgarHttpPolicies.ResolveDelay(-5, response, _options, TimeProvider.System);

        delay.Should().Be(_options.TimeoutDelay);
    }

    [Fact(DisplayName = "ResolveDelay with Retry-After date format")]
    public void ResolveDelay_RetryAfterDate_CalculatesCorrectDelay()
    {
        var futureDate = DateTimeOffset.UtcNow.AddSeconds(5);
        using var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(futureDate);

        var delay = SecEdgarHttpPolicies.ResolveDelay(1, response, _options, TimeProvider.System);

        delay.Should().BeGreaterThan(TimeSpan.FromSeconds(4));
        delay.Should().BeLessThan(TimeSpan.FromSeconds(6));
    }

    [Fact(DisplayName = "ResolveDelay measures a Retry-After date against the TimeProvider")]
    public void ResolveDelay_RetryAfterDate_UsesTimeProvider()
    {
        var timeProvider = new FakeTimeProvider(new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero));
        using var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(
            timeProvider.GetUtcNow().AddSeconds(7));

        var delay = SecEdgarHttpPolicies.ResolveDelay(1, response, _options, timeProvider);

        delay.Should().Be(TimeSpan.FromSeconds(7));
    }

    [Fact(DisplayName = "ResolveDelay with past Retry-After date uses fallback")]
    public void ResolveDelay_RetryAfterPastDate_UsesFallback()
    {
        var pastDate = DateTimeOffset.UtcNow.AddSeconds(-5);
        using var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(pastDate);

        var delay = SecEdgarHttpPolicies.ResolveDelay(1, response, _options, TimeProvider.System);

        delay.Should().Be(_options.TimeoutDelay);
    }

    [Fact(DisplayName = "ResolveDelay with infinity multiplier returns base delay")]
    public void ResolveDelay_InfinityMultiplier_ReturnsBaseDelay()
    {
        var options = new SecEdgarOptions
        {
            TimeoutDelay = TimeSpan.FromMilliseconds(100),
            RetryDelay = TimeSpan.FromMilliseconds(200),
            UseExponentialBackoff = true,
            RetryBackoffMultiplier = double.PositiveInfinity,
            MaxRetryCount = 10,
            UserAgent = _options.UserAgent
        };

        using var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);

        var delay = SecEdgarHttpPolicies.ResolveDelay(5, response, options, TimeProvider.System);

        // When multiplier is infinity, the code detects it and returns baseDelay
        delay.Should().Be(TimeSpan.FromMilliseconds(200));
    }

    [Fact(DisplayName = "ResolveDelay without exponential backoff uses constant delay")]
    public void ResolveDelay_NoExponentialBackoff_UsesConstantDelay()
    {
        var options = new SecEdgarOptions
        {
            TimeoutDelay = TimeSpan.FromMilliseconds(100),
            RetryDelay = TimeSpan.FromMilliseconds(200),
            UseExponentialBackoff = false,
            MaxRetryCount = 3,
            UserAgent = _options.UserAgent
        };

        using var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);

        var delay1 = SecEdgarHttpPolicies.ResolveDelay(1, response, options, TimeProvider.System);
        var delay2 = SecEdgarHttpPolicies.ResolveDelay(2, response, options, TimeProvider.System);
        var delay3 = SecEdgarHttpPolicies.ResolveDelay(3, response, options, TimeProvider.System);

        delay1.Should().Be(TimeSpan.FromMilliseconds(200));
        delay2.Should().Be(TimeSpan.FromMilliseconds(200));
        delay3.Should().Be(TimeSpan.FromMilliseconds(200));
    }

    [Fact(DisplayName = "ResolveDelay with all zero delays uses minimal 1ms delay")]
    public void ResolveDelay_AllZeroDelays_UsesMinimal1ms()
    {
        var options = new SecEdgarOptions
        {
            TimeoutDelay = TimeSpan.Zero,
            RetryDelay = TimeSpan.Zero,
            MaxRetryCount = 3,
            UserAgent = _options.UserAgent
        };

        using var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);

        var delay = SecEdgarHttpPolicies.ResolveDelay(1, response, options, TimeProvider.System);

        // When all delays are zero or negative, code defaults to 1ms
        delay.Should().Be(TimeSpan.FromMilliseconds(1));
    }

    [Fact(DisplayName = "ResolveDelay with zero multiplier uses base delay")]
    public void ResolveDelay_ZeroMultiplier_UsesBaseDelay()
    {
        var options = new SecEdgarOptions
        {
            TimeoutDelay = TimeSpan.FromMilliseconds(100),
            RetryDelay = TimeSpan.FromMilliseconds(200),
            UseExponentialBackoff = true,
            RetryBackoffMultiplier = 0,
            MaxRetryCount = 3,
            UserAgent = _options.UserAgent
        };

        using var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);

        var delay = SecEdgarHttpPolicies.ResolveDelay(2, response, options, TimeProvider.System);

        delay.Should().Be(TimeSpan.FromMilliseconds(200));
    }

    [Fact(DisplayName = "ResolveDelay with multiplier of one uses linear scaling")]
    public void ResolveDelay_MultiplierOne_UsesLinearScaling()
    {
        var options = new SecEdgarOptions
        {
            TimeoutDelay = TimeSpan.FromMilliseconds(100),
            RetryDelay = TimeSpan.FromMilliseconds(200),
            UseExponentialBackoff = true,
            RetryBackoffMultiplier = 1,
            MaxRetryCount = 5,
            UserAgent = _options.UserAgent
        };

        using var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);

        var delay1 = SecEdgarHttpPolicies.ResolveDelay(1, response, options, TimeProvider.System);
        var delay2 = SecEdgarHttpPolicies.ResolveDelay(2, response, options, TimeProvider.System);
        var delay3 = SecEdgarHttpPolicies.ResolveDelay(3, response, options, TimeProvider.System);

        delay1.Should().Be(TimeSpan.FromMilliseconds(200)); // 200 * 1
        delay2.Should().Be(TimeSpan.FromMilliseconds(200)); // 200 * 1
        delay3.Should().Be(TimeSpan.FromMilliseconds(200)); // 200 * 1
    }

    [Fact(DisplayName = "ResolveDelay with first attempt has minimal backoff")]
    public void ResolveDelay_FirstAttempt_MinimalBackoff()
    {
        var options = new SecEdgarOptions
        {
            TimeoutDelay = TimeSpan.FromMilliseconds(100),
            RetryDelay = TimeSpan.FromMilliseconds(200),
            UseExponentialBackoff = true,
            RetryBackoffMultiplier = 2,
            MaxRetryCount = 5,
            UserAgent = _options.UserAgent
        };

        using var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);

        var delay = SecEdgarHttpPolicies.ResolveDelay(1, response, options, TimeProvider.System);

        delay.Should().Be(TimeSpan.FromMilliseconds(200)); // First attempt, no backoff multiplication
    }
}
