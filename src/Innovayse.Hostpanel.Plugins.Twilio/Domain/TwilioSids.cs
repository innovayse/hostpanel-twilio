using System.Text.RegularExpressions;

namespace Innovayse.Hostpanel.Plugins.Twilio.Domain;

/// <summary>The shapes of the Twilio identifiers the plugin reads: two letters followed by 32 hexadecimal digits.</summary>
public static class TwilioSids
{
    /// <summary>An account SID.</summary>
    private static readonly Regex Account = new(
        "^AC[0-9a-fA-F]{32}$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));

    /// <summary>A messaging service SID.</summary>
    private static readonly Regex MessagingService = new(
        "^MG[0-9a-fA-F]{32}$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));

    /// <summary>A message SID: <c>SM</c> for a text message, <c>MM</c> for a media message.</summary>
    private static readonly Regex Message = new(
        "^(SM|MM)[0-9a-fA-F]{32}$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));

    /// <summary>Tells whether a text is an account SID.</summary>
    /// <param name="value">The text; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> for an account SID.</returns>
    public static bool IsAccountSid(string? value)
    {
        return value is not null && Account.IsMatch(value);
    }

    /// <summary>Tells whether a text is a messaging service SID.</summary>
    /// <param name="value">The text; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> for a messaging service SID.</returns>
    public static bool IsMessagingServiceSid(string? value)
    {
        return value is not null && MessagingService.IsMatch(value);
    }

    /// <summary>Tells whether a text is a message SID.</summary>
    /// <param name="value">The text; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> for a message SID.</returns>
    public static bool IsMessageSid(string? value)
    {
        return value is not null && Message.IsMatch(value);
    }
}
