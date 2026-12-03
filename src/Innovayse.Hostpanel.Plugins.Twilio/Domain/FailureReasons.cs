using System.Globalization;
using Innovayse.Hostpanel.Plugins.Twilio.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Twilio.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Twilio.Domain;

/// <summary>
/// The short machine codes the plugin gives for a message that was not delivered. A code is lower case ASCII, at most 64
/// characters, and never holds Twilio's text, a credential or a number: a refusal names only Twilio's numeric error code.
/// </summary>
public static class FailureReasons
{
    /// <summary>Twilio answered 429.</summary>
    public const string RateLimited = "rate_limited";

    /// <summary>Twilio answered 503.</summary>
    public const string ServiceUnavailable = "service_unavailable";

    /// <summary>Twilio may have accepted the message but the answer is lost or unreadable.</summary>
    public const string OutcomeUnknown = "outcome_unknown";

    /// <summary>Twilio answered success with a body that is not a message.</summary>
    public const string UnreadableAnswer = "unreadable_answer";

    /// <summary>Twilio refused the message and gave no error code.</summary>
    public const string Refused = "refused";

    /// <summary>Another delivery of the same message is sending to the recipient now.</summary>
    public const string DeliveryInProgress = "delivery_in_progress";

    /// <summary>A setting is missing or malformed.</summary>
    public const string NotConfigured = "not_configured";

    /// <summary>The plugin store could not be read or written before anything was sent.</summary>
    public const string StoreUnavailable = "store_unavailable";

    /// <summary>The prefix of a refusal that names Twilio's numeric error code.</summary>
    private const string RefusalPrefix = "twilio_";

    /// <summary>Gives the code of a failed call to Twilio.</summary>
    /// <param name="failure">The failure.</param>
    /// <returns>The code, for example <c>rate_limited</c> or <c>twilio_21211</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The failure kind is not a defined one.</exception>
    public static string Of(TwilioApiException failure)
    {
        ArgumentNullException.ThrowIfNull(failure);

        return failure.Kind switch
        {
            TwilioFailureKind.RateLimited => RateLimited,
            TwilioFailureKind.Unavailable => ServiceUnavailable,
            TwilioFailureKind.Uncertain => OutcomeUnknown,
            TwilioFailureKind.UnreadableAnswer => UnreadableAnswer,
            TwilioFailureKind.Refused => failure.ErrorCode is { } code
                ? RefusalPrefix + code.ToString(CultureInfo.InvariantCulture)
                : Refused,
            _ => throw new ArgumentOutOfRangeException(nameof(failure), failure.Kind, "Unknown failure kind."),
        };
    }
}
