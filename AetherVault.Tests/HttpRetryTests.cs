using System.Net;
using System.Net.Http.Headers;
using AetherVault.Core;

namespace AetherVault.Tests;

public class HttpRetryTests
{
    [Fact]
    public void IsTooManyRequests_OnlyTrueFor429()
    {
        Assert.True(HttpRetry.IsTooManyRequests(HttpStatusCode.TooManyRequests));
        Assert.False(HttpRetry.IsTooManyRequests(HttpStatusCode.OK));
        Assert.False(HttpRetry.IsTooManyRequests(HttpStatusCode.ServiceUnavailable));
    }

    [Fact]
    public void GetDelay_UsesRetryAfterDelta()
    {
        using var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(7));

        var delay = HttpRetry.GetDelay(response, attempt: 0);

        Assert.Equal(TimeSpan.FromSeconds(7), delay);
    }

    [Fact]
    public void GetDelay_CapsLongRetryAfter()
    {
        using var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromMinutes(5));

        var delay = HttpRetry.GetDelay(response, attempt: 0);

        Assert.Equal(TimeSpan.FromSeconds(30), delay);
    }

    [Fact]
    public void GetDelay_FallsBackToBackoffWhenHeaderMissing()
    {
        using var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);

        var delay = HttpRetry.GetDelay(response, attempt: 1);

        Assert.Equal(TimeSpan.FromMilliseconds(1000), delay);
    }
}
