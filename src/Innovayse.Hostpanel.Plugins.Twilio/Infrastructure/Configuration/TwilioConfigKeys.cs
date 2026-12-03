namespace Innovayse.Hostpanel.Plugins.Twilio.Infrastructure.Configuration;

/// <summary>The keys of the settings declared in <c>plugin.json</c>, read as <c>integration:twilio:{key}</c>.</summary>
public static class TwilioConfigKeys
{
    /// <summary>The account SID, <c>AC</c> and 32 hex digits.</summary>
    public const string AccountSid = "account_sid";

    /// <summary>The auth token, a secret setting.</summary>
    public const string AuthToken = "auth_token";

    /// <summary>The sender number in E.164, used when no messaging service is set.</summary>
    public const string FromNumber = "from_number";

    /// <summary>The messaging service SID, <c>MG</c> and 32 hex digits; preferred over the sender number.</summary>
    public const string MessagingServiceSid = "messaging_service_sid";

    /// <summary>The operator's numbers, separated by commas; every staff message goes to each.</summary>
    public const string OperatorNumbers = "operator_numbers";

    /// <summary>Whether a client message is sent as well.</summary>
    public const string NotifyClients = "notify_clients";

    /// <summary>The public URL of the status callback route; blank sends no status callbacks.</summary>
    public const string StatusCallbackUrl = "status_callback_url";

    /// <summary>The template of a staff message.</summary>
    public const string OperatorTemplate = "operator_template";

    /// <summary>The template of a client message.</summary>
    public const string ClientTemplate = "client_template";

    /// <summary>Gets every key the code reads.</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        AccountSid, AuthToken, FromNumber, MessagingServiceSid, OperatorNumbers, NotifyClients, StatusCallbackUrl,
        OperatorTemplate, ClientTemplate,
    ];
}
