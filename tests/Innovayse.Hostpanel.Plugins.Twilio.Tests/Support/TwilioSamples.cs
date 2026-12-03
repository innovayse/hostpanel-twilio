namespace Innovayse.Hostpanel.Plugins.Twilio.Tests.Support;

/// <summary>
/// Synthetic credentials and the reply bodies of Twilio's API reference (Message resource, Account resource and the
/// error document), with the placeholder identifiers of the documentation. No value here belongs to a real account.
/// </summary>
internal static class TwilioSamples
{
    /// <summary>A synthetic account SID.</summary>
    public const string AccountSid = "ACaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";

    /// <summary>A synthetic auth token, long enough to be looked for in every message and log.</summary>
    public const string AuthToken = "tok3n5ecretVALUEforTESTSonly0001";

    /// <summary>A synthetic messaging service SID.</summary>
    public const string MessagingServiceSid = "MGaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";

    /// <summary>The sender number; Twilio's documented test number.</summary>
    public const string FromNumber = "+15005550006";

    /// <summary>The first staff number.</summary>
    public const string Operator = "+15005550001";

    /// <summary>The second staff number.</summary>
    public const string SecondOperator = "+15005550002";

    /// <summary>A client number.</summary>
    public const string Client = "+15005550009";

    /// <summary>The message SID of the documentation sample.</summary>
    public const string MessageSid = "SMaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";

    /// <summary>The admin panel address of the invoice the sample messages are about.</summary>
    public const string InvoiceAdminUrl = "https://panel.example.com/admin/invoices/1042";

    /// <summary>The status callback address.</summary>
    public const string CallbackUrl = "https://panel.example.com/api/plugins/twilio/callback/status";

    /// <summary>The path of the Messages resource of the sample account.</summary>
    public const string MessagesPath = "/2010-04-01/Accounts/" + AccountSid + "/Messages.json";

    /// <summary>The path of the sample account.</summary>
    public const string AccountPath = "/2010-04-01/Accounts/" + AccountSid + ".json";

    /// <summary>The 201 answer to <c>POST /Messages.json</c>, as in Twilio's Message resource reference.</summary>
    public const string MessageCreated = """
        {
          "account_sid": "ACaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
          "api_version": "2010-04-01",
          "body": "Hi there",
          "date_created": "Thu, 24 Aug 2023 05:01:45 +0000",
          "date_sent": "Thu, 24 Aug 2023 05:01:45 +0000",
          "date_updated": "Thu, 24 Aug 2023 05:01:45 +0000",
          "direction": "outbound-api",
          "error_code": null,
          "error_message": null,
          "from": "+15005550006",
          "messaging_service_sid": "MGaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
          "num_media": "0",
          "num_segments": "1",
          "price": null,
          "price_unit": null,
          "sid": "SMaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
          "status": "queued",
          "subresource_uris": {
            "media": "/2010-04-01/Accounts/ACaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa/Messages/SMaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa/Media.json"
          },
          "to": "+15005550001",
          "uri": "/2010-04-01/Accounts/ACaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa/Messages/SMaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.json"
        }
        """;

    /// <summary>
    /// The 429 answer, Twilio error 20429. The members are those of Twilio's documented error document (<c>status</c>,
    /// <c>message</c>, <c>code</c>, <c>more_info</c>); the message is the title of the error's documentation page.
    /// </summary>
    public const string TooManyRequests = """
        {
          "code": 20429,
          "message": "Too many requests",
          "more_info": "http:\/\/www.twilio.com\/docs\/errors\/20429",
          "status": 429
        }
        """;

    /// <summary>The 400 answer for an invalid recipient, Twilio error 21211 (the page documents no HTTP status; the error document of the REST API carries 400).</summary>
    public const string InvalidToNumber = """
        {
          "code": 21211,
          "message": "Invalid 'To' Phone Number",
          "more_info": "http:\/\/www.twilio.com\/docs\/errors\/21211",
          "status": 400
        }
        """;

    /// <summary>The 401 answer for wrong credentials, Twilio error 20003 (the page documents no HTTP status; the error document of the REST API carries 401).</summary>
    public const string Unauthenticated = """
        {
          "code": 20003,
          "message": "Permission Denied",
          "more_info": "http:\/\/www.twilio.com\/docs\/errors\/20003",
          "status": 401
        }
        """;

    /// <summary>The 500 answer of an internal error, Twilio error 20500 (the page documents no HTTP status; the error document of the REST API carries 500).</summary>
    public const string InternalError = """
        {
          "code": 20500,
          "message": "Internal Server Error",
          "more_info": "http:\/\/www.twilio.com\/docs\/errors\/20500",
          "status": 500
        }
        """;

    /// <summary>The 200 answer to <c>GET /Accounts/{Sid}.json</c>, as in Twilio's Account resource reference; it carries the auth token.</summary>
    public const string ActiveAccount = """
        {
          "auth_token": "tok3n5ecretVALUEforTESTSonly0001",
          "date_created": "Thu, 24 Aug 2023 05:01:45 +0000",
          "date_updated": "Thu, 24 Aug 2023 05:01:45 +0000",
          "friendly_name": "friendly_name",
          "owner_account_sid": "ACaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
          "sid": "ACaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
          "status": "active",
          "subresource_uris": {},
          "type": "Full",
          "uri": "/2010-04-01/Accounts/ACaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.json"
        }
        """;

    /// <summary>The same account, suspended.</summary>
    public const string SuspendedAccount = """
        {
          "sid": "ACaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
          "status": "suspended",
          "type": "Full"
        }
        """;
}
