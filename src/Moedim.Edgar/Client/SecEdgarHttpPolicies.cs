using System.Net;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Logging;
using Moedim.Edgar.Options;
using Polly;

namespace Moedim.Edgar.Client;

/// <summary>
/// Configures SEC EDGAR HTTP resilience strategies.
/// </summary>
internal static class SecEdgarHttpPolicies
{
    /// <summary>
    /// Adds the SEC EDGAR retry strategy to the pipeline, unless retries are disabled.
    /// </summary>
    internal static void ConfigureRetry(
        ResiliencePipelineBuilder<HttpResponseMessage> builder,
        SecEdgarOptions options,
        ILogger logger,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(timeProvider);

        var effectiveRetryLimit = options.RetryCountOverride ?? options.MaxRetryCount;
        var retryCount = Math.Max(0, effectiveRetryLimit - 1);
        if (retryCount == 0)
        {
            return;
        }

        builder.AddRetry(new HttpRetryStrategyOptions
        {
            MaxRetryAttempts = retryCount,
            ShouldHandle = args => ValueTask.FromResult(IsRetryable(args.Outcome)),
            DelayGenerator = args => ValueTask.FromResult<TimeSpan?>(
                ResolveDelay(args.AttemptNumber + 1, args.Outcome.Result, options, timeProvider)),
            OnRetry = args =>
            {
                logger.LogWarning(
                    args.Outcome.Exception,
                    "Retrying SEC request after status code {StatusCode}. Attempt {Attempt} of {MaxAttempts} waiting {Delay}.",
                    args.Outcome.Result?.StatusCode,
                    args.AttemptNumber + 2,
                    effectiveRetryLimit,
                    args.RetryDelay);
                return default;
            }
        });
    }

    /// <summary>
    /// Whether an outcome is transient. 403 and other 4xx responses are never retried.
    /// </summary>
    internal static bool IsRetryable(Outcome<HttpResponseMessage> outcome)
    {
        if (outcome.Exception is HttpRequestException)
        {
            return true;
        }

        return outcome.Result is { StatusCode: var status }
            && (status is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests
                || (int)status is >= 500 and <= 599);
    }

    /// <summary>
    /// Determines the delay between retry attempts.
    /// </summary>
    internal static TimeSpan ResolveDelay(
        int attempt,
        HttpResponseMessage? response,
        SecEdgarOptions options,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(timeProvider);
        if (attempt < 1)
        {
            attempt = 1;
        }

        if (response is { Headers.RetryAfter: { } retryAfter })
        {
            if (retryAfter.Delta is { } delta && delta > TimeSpan.Zero)
            {
                return delta;
            }

            if (retryAfter.Date is { } date)
            {
                var delay = date - timeProvider.GetUtcNow();
                if (delay > TimeSpan.Zero)
                {
                    return delay;
                }
            }
        }

        var baseDelay = options.RetryDelay ?? options.TimeoutDelay;
        if (baseDelay <= TimeSpan.Zero)
        {
            baseDelay = TimeSpan.FromMilliseconds(1);
        }

        if (!options.UseExponentialBackoff || attempt == 1)
        {
            return baseDelay;
        }

        var multiplier = Math.Pow(options.RetryBackoffMultiplier, attempt - 1);
        if (double.IsNaN(multiplier) || double.IsInfinity(multiplier) || multiplier <= 0)
        {
            return baseDelay;
        }

        var computedDelayMs = baseDelay.TotalMilliseconds * multiplier;
        if (computedDelayMs <= 0 || double.IsInfinity(computedDelayMs) || double.IsNaN(computedDelayMs))
        {
            return baseDelay;
        }

        return TimeSpan.FromMilliseconds(computedDelayMs);
    }
}
