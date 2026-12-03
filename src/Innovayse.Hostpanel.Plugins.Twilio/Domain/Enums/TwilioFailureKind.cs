namespace Innovayse.Hostpanel.Plugins.Twilio.Domain.Enums;

/// <summary>Why a call to Twilio failed. Values start at 1; 0 is not a failure.</summary>
public enum TwilioFailureKind
{
    /// <summary>Twilio answered 429: too many requests. The request was not processed and may be sent again later.</summary>
    RateLimited = 1,

    /// <summary>Twilio refused the request (a 4xx other than 429), for example a wrong credential or an invalid number.</summary>
    Refused = 2,

    /// <summary>Twilio answered 503: it is overloaded and did not process the request.</summary>
    Unavailable = 3,

    /// <summary>
    /// The outcome is unknown: a 5xx other than 503, a timeout or a dropped connection. Twilio may have accepted the
    /// message, so sending again could deliver it twice.
    /// </summary>
    Uncertain = 4,

    /// <summary>Twilio answered success, but the body could not be read as the expected document.</summary>
    UnreadableAnswer = 5,
}
