namespace Innovayse.Hostpanel.Plugins.Twilio.Domain.Enums;

/// <summary>What became of the message for one recipient of one message. Values start at 1; 0 is not an outcome.</summary>
public enum DeliveryOutcome
{
    /// <summary>Twilio accepted the message now.</summary>
    Sent = 1,

    /// <summary>An earlier delivery of the same event id already sent this recipient's message, so nothing was sent again.</summary>
    AlreadyDone = 2,

    /// <summary>Nothing was sent and a later delivery may send it: Twilio was busy, or another delivery holds the recipient.</summary>
    RetryLater = 3,

    /// <summary>The message is never sent: Twilio refused it for good, or the outcome of a send is unknown and sending again could deliver it twice.</summary>
    Failed = 4,
}
