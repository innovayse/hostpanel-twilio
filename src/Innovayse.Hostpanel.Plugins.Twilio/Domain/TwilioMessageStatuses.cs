namespace Innovayse.Hostpanel.Plugins.Twilio.Domain;

/// <summary>The message statuses Twilio documents for an outbound message; anything else is not recorded.</summary>
public static class TwilioMessageStatuses
{
    /// <summary>Every documented status, lower case as Twilio writes it.</summary>
    private static readonly HashSet<string> Known = new(StringComparer.Ordinal)
    {
        "accepted", "scheduled", "canceled", "queued", "sending", "sent", "failed", "delivered", "undelivered",
        "receiving", "received", "read", "partially_delivered",
    };

    /// <summary>Tells whether a status is one Twilio documents.</summary>
    /// <param name="status">The status text; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> for a documented status.</returns>
    public static bool IsKnown(string? status)
    {
        return status is not null && Known.Contains(status);
    }
}
