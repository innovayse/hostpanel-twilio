using Innovayse.Hostpanel.Plugins.Twilio.Domain;
using Microsoft.Extensions.Configuration;

namespace Innovayse.Hostpanel.Plugins.Twilio.Infrastructure.Configuration;

/// <summary>
/// Reads and checks the plugin settings. A setting that is missing or malformed is an
/// <see cref="InvalidOperationException"/> whose message names the setting and never its value.
/// </summary>
public sealed class TwilioSettingsReader
{
    /// <summary>The plugin id, the middle segment of every key.</summary>
    private const string PluginId = "twilio";

    /// <summary>The configuration the host gave the plugin.</summary>
    private readonly IConfiguration _configuration;

    /// <summary>Initializes a new instance of the <see cref="TwilioSettingsReader"/> class.</summary>
    /// <param name="configuration">The configuration the host gave the plugin.</param>
    public TwilioSettingsReader(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        _configuration = configuration;
    }

    /// <summary>Reads how the plugin reaches Twilio.</summary>
    /// <returns>The client options.</returns>
    /// <exception cref="InvalidOperationException">A credential or the sender is missing or malformed.</exception>
    public TwilioClientOptions ReadClient()
    {
        var accountSid = Read(TwilioConfigKeys.AccountSid);
        if (accountSid is null || !TwilioSids.IsAccountSid(accountSid))
        {
            throw Invalid("The account SID is missing or is not AC followed by 32 hex digits.");
        }

        var authToken = Read(TwilioConfigKeys.AuthToken);
        if (string.IsNullOrWhiteSpace(authToken))
        {
            throw Invalid("The auth token is missing.");
        }

        var service = Read(TwilioConfigKeys.MessagingServiceSid);
        var from = Read(TwilioConfigKeys.FromNumber);
        if (service is not null && !TwilioSids.IsMessagingServiceSid(service))
        {
            throw Invalid("The messaging service SID is not MG followed by 32 hex digits.");
        }

        if (from is not null && !PhoneNumbers.IsE164(from))
        {
            throw Invalid("The sender number is not an E.164 number.");
        }

        if (service is null && from is null)
        {
            throw Invalid("Set a sender number or a messaging service SID.");
        }

        return new TwilioClientOptions(accountSid, authToken, service is null ? from : null, service, ReadCallbackUrl());
    }

    /// <summary>Reads the auth token alone, for the status callback; blank when it is not set.</summary>
    /// <returns>The auth token, or <see langword="null"/>.</returns>
    public string? ReadAuthToken()
    {
        return Read(TwilioConfigKeys.AuthToken);
    }

    /// <summary>Reads the account SID alone, for the status callback; blank when it is not set.</summary>
    /// <returns>The account SID, or <see langword="null"/>.</returns>
    public string? ReadAccountSid()
    {
        return Read(TwilioConfigKeys.AccountSid);
    }

    /// <summary>Reads the configured status callback URL as text, exactly as Twilio is told to call it.</summary>
    /// <returns>The URL, or <see langword="null"/> when none is set or it is not accepted.</returns>
    public string? ReadCallbackUrlText()
    {
        try
        {
            return ReadCallbackUrl()?.AbsoluteUri;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>Reads what the operator chose: the numbers, the client switch and the templates.</summary>
    /// <returns>The notification options.</returns>
    /// <exception cref="InvalidOperationException">An operator number or a switch is malformed.</exception>
    public NotificationOptions ReadNotifications()
    {
        if (!PhoneNumbers.TryParseList(Read(TwilioConfigKeys.OperatorNumbers), out var numbers))
        {
            throw Invalid("An operator number is not an E.164 number.");
        }

        return new NotificationOptions(
            numbers,
            ReadSwitch(TwilioConfigKeys.NotifyClients, defaultValue: false),
            Read(TwilioConfigKeys.OperatorTemplate),
            Read(TwilioConfigKeys.ClientTemplate));
    }

    /// <summary>Builds the failure of a setting.</summary>
    /// <param name="message">What is wrong, without the value.</param>
    /// <returns>The exception.</returns>
    private static InvalidOperationException Invalid(string message)
    {
        return new InvalidOperationException("Twilio: " + message);
    }

    /// <summary>Reads and checks the status callback URL.</summary>
    /// <returns>The URL, or <see langword="null"/> when none is set.</returns>
    /// <exception cref="InvalidOperationException">The URL is set but is not an https address without user info.</exception>
    private Uri? ReadCallbackUrl()
    {
        var text = Read(TwilioConfigKeys.StatusCallbackUrl);
        if (text is null)
        {
            return null;
        }

        if (!Uri.TryCreate(text, UriKind.Absolute, out var url)
            || url.Scheme != Uri.UriSchemeHttps
            || url.UserInfo.Length > 0
            || url.Fragment.Length > 0
            || url.Host.Contains('_', StringComparison.Ordinal))
        {
            // Twilio does not accept an underscore in the host name of a status callback URL.
            throw Invalid("The status callback URL is not an https address without user info or an underscore in its host.");
        }

        return url;
    }

    /// <summary>Reads an on/off setting stored as <c>true</c> or <c>false</c>.</summary>
    /// <param name="key">The key.</param>
    /// <param name="defaultValue">The value when the setting is not set.</param>
    /// <returns>The value.</returns>
    /// <exception cref="InvalidOperationException">The setting holds something else.</exception>
    private bool ReadSwitch(string key, bool defaultValue)
    {
        var text = Read(key);
        if (text is null)
        {
            return defaultValue;
        }

        return bool.TryParse(text, out var value) ? value : throw Invalid($"The setting {key} is not true or false.");
    }

    /// <summary>Reads a setting, trimmed.</summary>
    /// <param name="key">The key.</param>
    /// <returns>The value, or <see langword="null"/> when it is not set or blank.</returns>
    private string? Read(string key)
    {
        var value = _configuration[$"integration:{PluginId}:{key}"];
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
