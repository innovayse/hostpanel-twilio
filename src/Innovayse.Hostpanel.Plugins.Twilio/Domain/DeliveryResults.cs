using Hostpanel.Sdk.Plugins.Notifications;
using Innovayse.Hostpanel.Plugins.Twilio.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Twilio.Domain;

/// <summary>Turns the reports of every recipient of one message into the single answer the host expects.</summary>
public static class DeliveryResults
{
    /// <summary>The reason of a failure whose report carries none.</summary>
    private const string UnspecifiedFailure = "failed";

    /// <summary>
    /// Combines the reports of the recipients. When any recipient may still be sent later the answer is a retry (the
    /// recipients already settled are skipped by the next delivery); otherwise one that failed for good fails the message;
    /// otherwise every recipient has the message and it is delivered.
    /// </summary>
    /// <param name="reports">The report of each recipient.</param>
    /// <returns>The answer; a skip when there is no recipient at all.</returns>
    public static NotificationDeliveryResult Combine(IReadOnlyList<DeliveryReport> reports)
    {
        ArgumentNullException.ThrowIfNull(reports);

        if (reports.Count == 0)
        {
            return NotificationDeliveryResult.Skipped(DeliveryPlan.NoRecipient);
        }

        var retries = reports.Where(r => r.Outcome == DeliveryOutcome.RetryLater).ToList();
        if (retries.Count > 0)
        {
            // The longest wait any recipient was asked to make; null when none was asked for one.
            return NotificationDeliveryResult.RetryLater(retries.Select(r => r.RetryAfter).Max(), retries[0].Reason);
        }

        var failure = reports.FirstOrDefault(r => r.Outcome == DeliveryOutcome.Failed);
        return failure is null
            ? NotificationDeliveryResult.Delivered()
            : NotificationDeliveryResult.Failed(failure.Reason ?? UnspecifiedFailure);
    }
}
