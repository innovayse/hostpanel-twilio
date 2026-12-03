using Hostpanel.Sdk.Plugins.Notifications;
using Innovayse.Hostpanel.Plugins.Twilio.Domain;
using Innovayse.Hostpanel.Plugins.Twilio.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Twilio.Tests.Domain;

/// <summary>Who a message goes to.</summary>
public sealed class DeliveryPlanTests
{
    /// <summary>Builds the options of an operator with two numbers.</summary>
    /// <param name="notifyClients">Whether client messages are on.</param>
    /// <returns>The options.</returns>
    private static NotificationOptions Options(bool notifyClients)
    {
        return new NotificationOptions([TwilioSamples.Operator, TwilioSamples.SecondOperator], notifyClients, null, null);
    }

    /// <summary>Builds a message.</summary>
    /// <param name="audience">The audience.</param>
    /// <param name="recipient">The client's address, or <see langword="null"/>.</param>
    /// <returns>The message.</returns>
    private static NotificationMessage Message(NotificationAudience audience, NotificationRecipient? recipient = null)
    {
        return NotificationMessage.Create(
            "evt-1", NotificationEventKinds.InvoicePaid, audience, "en", "Invoice paid.", "INV-1", null, null, recipient, DateTimeOffset.UnixEpoch);
    }

    /// <summary>A staff message goes to every operator number.</summary>
    [Fact]
    public void Of_StaffMessage_GoesToEveryOperator()
    {
        var plan = DeliveryPlan.Of(Message(NotificationAudience.Staff), Options(notifyClients: false));

        Assert.Equal(new[] { TwilioSamples.Operator, TwilioSamples.SecondOperator }, plan.Numbers);
        Assert.Null(plan.SkipReason);
    }

    /// <summary>A staff message with no operator number is skipped.</summary>
    [Fact]
    public void Of_StaffMessageWithoutNumbers_IsSkipped()
    {
        var plan = DeliveryPlan.Of(Message(NotificationAudience.Staff), new NotificationOptions([], false, null, null));

        Assert.Equal(DeliveryPlan.NoRecipient, plan.SkipReason);
        Assert.Empty(plan.Numbers);
    }

    /// <summary>A client message goes only to the number the host gave, when client messages are on.</summary>
    [Fact]
    public void Of_ClientMessageWithPhone_GoesToThatNumberOnly()
    {
        var recipient = NotificationRecipient.Create(NotificationRecipientKind.Phone, TwilioSamples.Client);

        var plan = DeliveryPlan.Of(Message(NotificationAudience.Client, recipient), Options(notifyClients: true));

        Assert.Equal(new[] { TwilioSamples.Client }, plan.Numbers);
    }

    /// <summary>A client message without an address is skipped as having no recipient.</summary>
    [Fact]
    public void Of_ClientMessageWithoutRecipient_IsSkipped()
    {
        var plan = DeliveryPlan.Of(Message(NotificationAudience.Client), Options(notifyClients: true));

        Assert.Equal(DeliveryPlan.NoRecipient, plan.SkipReason);
    }

    /// <summary>With client messages off, or for an e-mail address, the channel does not serve the audience.</summary>
    [Fact]
    public void Of_ClientMessageNotServed_IsSkippedAsUnsupported()
    {
        var phone = NotificationRecipient.Create(NotificationRecipientKind.Phone, TwilioSamples.Client);
        var email = NotificationRecipient.Create(NotificationRecipientKind.Email, "client@example.com");

        Assert.Equal(DeliveryPlan.AudienceNotSupported, DeliveryPlan.Of(Message(NotificationAudience.Client, phone), Options(notifyClients: false)).SkipReason);
        Assert.Equal(DeliveryPlan.AudienceNotSupported, DeliveryPlan.Of(Message(NotificationAudience.Client, email), Options(notifyClients: true)).SkipReason);
    }
}
