namespace Innovayse.Hostpanel.Plugins.Twilio.Infrastructure.Configuration;

/// <summary>
/// How the plugin reaches Twilio: the credentials and the sender. A class and not a record, so no generated
/// <c>ToString</c> can ever print the auth token.
/// </summary>
public sealed class TwilioClientOptions
{
    /// <summary>Initializes a new instance of the <see cref="TwilioClientOptions"/> class.</summary>
    /// <param name="accountSid">The account SID.</param>
    /// <param name="authToken">The auth token.</param>
    /// <param name="fromNumber">The sender number in E.164, or <see langword="null"/>.</param>
    /// <param name="messagingServiceSid">The messaging service SID, or <see langword="null"/>.</param>
    /// <param name="statusCallbackUrl">The public URL of the status callback, or <see langword="null"/> for none.</param>
    public TwilioClientOptions(
        string accountSid, string authToken, string? fromNumber, string? messagingServiceSid, Uri? statusCallbackUrl)
    {
        AccountSid = accountSid;
        AuthToken = authToken;
        FromNumber = fromNumber;
        MessagingServiceSid = messagingServiceSid;
        StatusCallbackUrl = statusCallbackUrl;
    }

    /// <summary>Gets the account SID.</summary>
    public string AccountSid { get; }

    /// <summary>Gets the auth token. Never logged, never returned.</summary>
    public string AuthToken { get; }

    /// <summary>Gets the sender number, or <see langword="null"/> when a messaging service sends.</summary>
    public string? FromNumber { get; }

    /// <summary>Gets the messaging service SID, or <see langword="null"/> when the sender number sends.</summary>
    public string? MessagingServiceSid { get; }

    /// <summary>Gets the public URL of the status callback, or <see langword="null"/> for none.</summary>
    public Uri? StatusCallbackUrl { get; }
}
