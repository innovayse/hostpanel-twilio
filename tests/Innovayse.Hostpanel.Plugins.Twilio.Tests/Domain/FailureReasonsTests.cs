using Hostpanel.Sdk.Plugins.Notifications;
using Innovayse.Hostpanel.Plugins.Twilio.Domain;
using Innovayse.Hostpanel.Plugins.Twilio.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Twilio.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Twilio.Tests.Domain;

/// <summary>The reason codes the host shows to staff.</summary>
public sealed class FailureReasonsTests
{
    /// <summary>Every failure kind has a code the SDK accepts, and a refusal names only Twilio's numeric error code.</summary>
    [Fact]
    public void Of_EveryKind_IsAValidReason()
    {
        foreach (var kind in Enum.GetValues<TwilioFailureKind>())
        {
            var reason = FailureReasons.Of(new TwilioApiException("send message", kind, 400, 21211));

            Assert.True(NotificationDeliveryResult.IsValidReason(reason), reason);
        }

        Assert.Equal("twilio_21211", FailureReasons.Of(new TwilioApiException("send message", TwilioFailureKind.Refused, 400, 21211)));
        Assert.Equal(FailureReasons.Refused, FailureReasons.Of(new TwilioApiException("send message", TwilioFailureKind.Refused, 400)));
    }

    /// <summary>Every fixed code is valid.</summary>
    [Fact]
    public void FixedCodes_AreValidReasons()
    {
        string[] codes =
        [
            FailureReasons.RateLimited,
            FailureReasons.ServiceUnavailable,
            FailureReasons.OutcomeUnknown,
            FailureReasons.UnreadableAnswer,
            FailureReasons.Refused,
            FailureReasons.DeliveryInProgress,
            FailureReasons.NotConfigured,
            FailureReasons.StoreUnavailable,
            DeliveryPlan.NoRecipient,
            DeliveryPlan.AudienceNotSupported,
        ];

        Assert.All(codes, code => Assert.True(NotificationDeliveryResult.IsValidReason(code), code));
    }
}
