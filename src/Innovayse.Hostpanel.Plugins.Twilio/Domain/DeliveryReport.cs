using Innovayse.Hostpanel.Plugins.Twilio.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Twilio.Domain;

/// <summary>
/// What became of the message for one recipient. It never holds the recipient's number, so it can be logged and returned
/// as it is.
/// </summary>
/// <param name="Outcome">What became of the message.</param>
/// <param name="RetryAfter">The wait Twilio asked for before a retry, or <see langword="null"/> for none; only a <see cref="DeliveryOutcome.RetryLater"/> carries one.</param>
/// <param name="Reason">A short machine code of why nothing was delivered (see <see cref="FailureReasons"/>), or <see langword="null"/> when it was.</param>
/// <param name="MessageSid">The SID Twilio gave the message, or <see langword="null"/> when none was sent now.</param>
public sealed record DeliveryReport(
    DeliveryOutcome Outcome, TimeSpan? RetryAfter = null, string? Reason = null, string? MessageSid = null);
