namespace Innovayse.Hostpanel.Plugins.Twilio.Domain;

/// <summary>
/// The short back off between attempts to send one message inside one delivery after Twilio answered that it is too busy
/// (429 or 503): one second, then doubled each time, never longer than <see cref="MaxDelay"/>. When Twilio names a wait
/// in <c>Retry-After</c>, the wait is at least that long; a wait above the cap ends the attempts at once, and the plugin
/// answers the host with a retry carrying that wait instead of holding the call. The host owns the retries across
/// deliveries.
/// </summary>
public static class RetryDelays
{
    /// <summary>The most attempts to send one message within one delivery, the first one included.</summary>
    public const int MaxSendAttempts = 3;

    /// <summary>The wait before the first retry.</summary>
    public static readonly TimeSpan InitialDelay = TimeSpan.FromSeconds(1);

    /// <summary>The longest wait inside one delivery; a longer one is left to the host.</summary>
    public static readonly TimeSpan MaxDelay = TimeSpan.FromSeconds(5);

    /// <summary>Gives the wait before a retry.</summary>
    /// <param name="retry">The number of the retry, 1 for the first.</param>
    /// <param name="retryAfter">The wait Twilio asked for, or <see langword="null"/>.</param>
    /// <returns>The wait, or <see langword="null"/> when Twilio asked for longer than <see cref="MaxDelay"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="retry"/> is below 1.</exception>
    public static TimeSpan? Before(int retry, TimeSpan? retryAfter)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(retry, 1);
        if (retryAfter > MaxDelay)
        {
            return null;
        }

        var exponent = Math.Min(retry - 1, 16);
        var computed = TimeSpan.FromTicks(Math.Min(InitialDelay.Ticks << exponent, MaxDelay.Ticks));
        return retryAfter is { } asked && asked > computed ? asked : computed;
    }
}
