using System.Net;

namespace AetherVault.Core;

/// <summary>Helpers for HTTP retry delays, including Scryfall HTTP 429 Retry-After.</summary>
public static class HttpRetry
{
    public static bool IsTooManyRequests(HttpStatusCode statusCode) =>
        statusCode == HttpStatusCode.TooManyRequests;

    /// <summary>
    /// Delay before the next attempt. Honors <c>Retry-After</c> when present; otherwise uses a short backoff.
    /// Caps waits so a bad header cannot stall the image pipeline indefinitely.
    /// </summary>
    public static TimeSpan GetDelay(HttpResponseMessage response, int attempt)
    {
        var retryAfter = response.Headers.RetryAfter;
        if (retryAfter?.Delta is TimeSpan delta && delta > TimeSpan.Zero)
            return Cap(delta);

        if (retryAfter?.Date is DateTimeOffset date)
        {
            var wait = date - DateTimeOffset.UtcNow;
            if (wait > TimeSpan.Zero)
                return Cap(wait);
        }

        var backoffMs = Math.Min(8_000, 500 * (attempt + 1));
        return TimeSpan.FromMilliseconds(backoffMs);
    }

    private static TimeSpan Cap(TimeSpan delay) =>
        delay > TimeSpan.FromSeconds(30) ? TimeSpan.FromSeconds(30) : delay;
}
