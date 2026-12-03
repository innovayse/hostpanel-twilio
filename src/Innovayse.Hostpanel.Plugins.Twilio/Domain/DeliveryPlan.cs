using Hostpanel.Sdk.Plugins.Notifications;

namespace Innovayse.Hostpanel.Plugins.Twilio.Domain;

/// <summary>
/// Who one message goes to: every operator number for a staff message, the client's own number for a client message, or
/// nothing, with the reason the channel sends nothing.
/// </summary>
/// <param name="Numbers">The E.164 numbers to send to; empty when <paramref name="SkipReason"/> is set.</param>
/// <param name="SkipReason">The reason nothing is sent, or <see langword="null"/> when there are numbers.</param>
public sealed record DeliveryPlan(IReadOnlyList<string> Numbers, string? SkipReason)
{
    /// <summary>The reason of a message for an audience or an address kind the channel does not serve.</summary>
    public const string AudienceNotSupported = "audience_not_supported";

    /// <summary>The reason of a message that has nobody to go to.</summary>
    public const string NoRecipient = "no_recipient";

    /// <summary>Decides who a message goes to.</summary>
    /// <param name="message">The message the host asked the channel to send.</param>
    /// <param name="options">What the operator configured.</param>
    /// <returns>The plan.</returns>
    public static DeliveryPlan Of(NotificationMessage message, NotificationOptions options)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(options);

        return message.Audience switch
        {
            NotificationAudience.Staff => options.OperatorNumbers.Count == 0
                ? Skip(NoRecipient)
                : new DeliveryPlan(options.OperatorNumbers, null),
            NotificationAudience.Client => ForClient(message, options),
            _ => Skip(AudienceNotSupported),
        };
    }

    /// <summary>Decides who a client message goes to: only the number the host gave, and only when client messages are on.</summary>
    /// <param name="message">A client message.</param>
    /// <param name="options">What the operator configured.</param>
    /// <returns>The plan.</returns>
    private static DeliveryPlan ForClient(NotificationMessage message, NotificationOptions options)
    {
        if (!options.NotifyClients)
        {
            return Skip(AudienceNotSupported);
        }

        if (message.Recipient is not { } recipient)
        {
            return Skip(NoRecipient);
        }

        if (recipient.Kind != NotificationRecipientKind.Phone)
        {
            return Skip(AudienceNotSupported);
        }

        return PhoneNumbers.IsE164(recipient.Address) ? new DeliveryPlan([recipient.Address], null) : Skip(NoRecipient);
    }

    /// <summary>Builds a plan that sends nothing.</summary>
    /// <param name="reason">Why nothing is sent.</param>
    /// <returns>The plan.</returns>
    private static DeliveryPlan Skip(string reason)
    {
        return new DeliveryPlan([], reason);
    }
}
