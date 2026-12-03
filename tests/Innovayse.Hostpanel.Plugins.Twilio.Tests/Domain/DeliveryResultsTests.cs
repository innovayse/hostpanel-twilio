using Hostpanel.Sdk.Plugins.Notifications;
using Innovayse.Hostpanel.Plugins.Twilio.Domain;
using Innovayse.Hostpanel.Plugins.Twilio.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Twilio.Tests.Domain;

/// <summary>Combining the reports of the recipients into the host's answer.</summary>
public sealed class DeliveryResultsTests
{
    /// <summary>Every recipient sent or already done is a delivered message.</summary>
    [Fact]
    public void Combine_AllSettled_IsDelivered()
    {
        var result = DeliveryResults.Combine([new DeliveryReport(DeliveryOutcome.Sent), new DeliveryReport(DeliveryOutcome.AlreadyDone)]);

        Assert.Equal(NotificationDeliveryOutcome.Delivered, result.Outcome);
        Assert.True(result.IsWellFormed());
    }

    /// <summary>A recipient to retry makes a retry, with the longest wait asked for, even when another failed for good.</summary>
    [Fact]
    public void Combine_RetryAndFailure_IsARetryWithTheLongestWait()
    {
        var result = DeliveryResults.Combine(
        [
            new DeliveryReport(DeliveryOutcome.RetryLater, TimeSpan.FromSeconds(30), FailureReasons.RateLimited),
            new DeliveryReport(DeliveryOutcome.RetryLater, TimeSpan.FromMinutes(2), FailureReasons.RateLimited),
            new DeliveryReport(DeliveryOutcome.Failed, null, "twilio_21211"),
        ]);

        Assert.Equal(NotificationDeliveryOutcome.RetryLater, result.Outcome);
        Assert.Equal(TimeSpan.FromMinutes(2), result.RetryAfter);
        Assert.Equal(FailureReasons.RateLimited, result.Reason);
        Assert.True(result.IsWellFormed());
    }

    /// <summary>A retry without a wait leaves the delay to the host.</summary>
    [Fact]
    public void Combine_RetryWithoutAWait_HasNoRetryAfter()
    {
        var result = DeliveryResults.Combine([new DeliveryReport(DeliveryOutcome.RetryLater, null, FailureReasons.DeliveryInProgress)]);

        Assert.Null(result.RetryAfter);
    }

    /// <summary>A recipient that failed for good fails the message with its reason once nothing is left to retry.</summary>
    [Fact]
    public void Combine_FailureOnly_IsFailedWithTheReason()
    {
        var result = DeliveryResults.Combine([new DeliveryReport(DeliveryOutcome.Sent), new DeliveryReport(DeliveryOutcome.Failed, null, FailureReasons.OutcomeUnknown)]);

        Assert.Equal(NotificationDeliveryOutcome.Failed, result.Outcome);
        Assert.Equal(FailureReasons.OutcomeUnknown, result.Reason);
    }

    /// <summary>No recipient at all is a skip.</summary>
    [Fact]
    public void Combine_NoReports_IsSkipped()
    {
        Assert.Equal(NotificationDeliveryOutcome.Skipped, DeliveryResults.Combine([]).Outcome);
    }
}
