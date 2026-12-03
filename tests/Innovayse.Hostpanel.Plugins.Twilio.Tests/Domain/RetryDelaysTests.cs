using Innovayse.Hostpanel.Plugins.Twilio.Domain;

namespace Innovayse.Hostpanel.Plugins.Twilio.Tests.Domain;

/// <summary>The back off between attempts.</summary>
public sealed class RetryDelaysTests
{
    /// <summary>The wait doubles from one second.</summary>
    /// <param name="retry">The retry number.</param>
    /// <param name="seconds">The expected wait.</param>
    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 4)]
    [InlineData(4, 5)]
    [InlineData(10, 5)]
    public void Before_DoublesUpToTheCap(int retry, int seconds)
    {
        Assert.Equal(TimeSpan.FromSeconds(seconds), RetryDelays.Before(retry, null));
    }

    /// <summary>A longer Retry-After wins over the computed wait.</summary>
    [Fact]
    public void Before_HonoursRetryAfter()
    {
        Assert.Equal(TimeSpan.FromSeconds(7), RetryDelays.Before(1, TimeSpan.FromSeconds(7)));
    }

    /// <summary>A Retry-After above the cap ends the attempts, so a long rate limit is left to the host.</summary>
    [Fact]
    public void Before_RetryAfterAboveTheCap_GivesNoWait()
    {
        Assert.Null(RetryDelays.Before(1, TimeSpan.FromSeconds(6)));
        Assert.Null(RetryDelays.Before(1, TimeSpan.FromMinutes(5)));
    }

    /// <summary>The whole in-call wait stays small, so the host's time limit is never at risk.</summary>
    [Fact]
    public void Waits_SumToAFewSeconds()
    {
        var total = TimeSpan.Zero;
        for (var retry = 1; retry < RetryDelays.MaxSendAttempts; retry++)
        {
            total += RetryDelays.Before(retry, null)!.Value;
        }

        Assert.True(total <= TimeSpan.FromSeconds(10));
    }
}
