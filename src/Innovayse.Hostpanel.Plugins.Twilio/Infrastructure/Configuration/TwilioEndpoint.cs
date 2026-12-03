namespace Innovayse.Hostpanel.Plugins.Twilio.Infrastructure.Configuration;

/// <summary>Where Twilio's REST API lives and the limits of a call to it.</summary>
public static class TwilioEndpoint
{
    /// <summary>The only host the plugin calls.</summary>
    public static readonly Uri BaseAddress = new("https://api.twilio.com/");

    /// <summary>How long one call may take.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>The largest answer read, in bytes.</summary>
    public const int MaxAnswerBytes = 64 * 1024;

    /// <summary>Gives the address of the Messages resource of an account.</summary>
    /// <param name="accountSid">The account SID, already checked by <see cref="Domain.TwilioSids.IsAccountSid"/>.</param>
    /// <returns>The absolute address.</returns>
    public static Uri Messages(string accountSid)
    {
        return new Uri(BaseAddress, $"2010-04-01/Accounts/{accountSid}/Messages.json");
    }

    /// <summary>Gives the address of an account.</summary>
    /// <param name="accountSid">The account SID, already checked by <see cref="Domain.TwilioSids.IsAccountSid"/>.</param>
    /// <returns>The absolute address.</returns>
    public static Uri Account(string accountSid)
    {
        return new Uri(BaseAddress, $"2010-04-01/Accounts/{accountSid}.json");
    }
}
