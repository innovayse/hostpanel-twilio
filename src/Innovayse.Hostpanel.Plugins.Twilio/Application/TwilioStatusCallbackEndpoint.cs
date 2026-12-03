using System.Globalization;
using System.Net;
using Hostpanel.Sdk.Plugins.Endpoints;
using Innovayse.Hostpanel.Plugins.Twilio.Domain;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Twilio.Application;

/// <summary>
/// Receives Twilio's delivery status callbacks. A callback is accepted only when its <c>X-Twilio-Signature</c> verifies
/// against the configured callback URL and the auth token, and it names the configured account. It only records the
/// status in the log, so a replayed callback changes nothing. A message Twilio reports as failed or undelivered is
/// logged as a warning with Twilio's numeric error code; the recipient's number is never logged.
/// </summary>
public sealed class TwilioStatusCallbackEndpoint
{
    /// <summary>The media type of the empty answer.</summary>
    private const string TextContentType = "text/plain; charset=utf-8";

    /// <summary>The configured URL of this callback, the one Twilio signs.</summary>
    private readonly string? _callbackUrl;

    /// <summary>The auth token the signature is keyed with.</summary>
    private readonly string? _authToken;

    /// <summary>The account SID a callback must name.</summary>
    private readonly string? _accountSid;

    /// <summary>Structured logger.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="TwilioStatusCallbackEndpoint"/> class.</summary>
    /// <param name="callbackUrl">The configured URL of this callback; blank refuses every callback.</param>
    /// <param name="authToken">The auth token; blank refuses every callback.</param>
    /// <param name="accountSid">The account SID a callback must name.</param>
    /// <param name="logger">Structured logger.</param>
    public TwilioStatusCallbackEndpoint(string? callbackUrl, string? authToken, string? accountSid, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        _callbackUrl = callbackUrl;
        _authToken = authToken;
        _accountSid = accountSid;
        _logger = logger;
    }

    /// <summary>Handles one callback.</summary>
    /// <param name="call">The callback call; its body is the form Twilio posted.</param>
    /// <returns>An empty 403 when the callback is not verified, otherwise an empty 200.</returns>
    public PluginReply Handle(PluginCall call)
    {
        ArgumentNullException.ThrowIfNull(call);

        var parameters = FormBody.Parse(call.Body.Span);
        if (!TwilioSignature.IsValid(SignatureOf(call), _callbackUrl, parameters, _authToken)
            || string.IsNullOrEmpty(_accountSid)
            || !string.Equals(FormBody.First(parameters, "AccountSid"), _accountSid, StringComparison.Ordinal))
        {
            _logger.LogWarning("Twilio: a status callback was refused because its signature or account did not verify");
            return Reply(HttpStatusCode.Forbidden);
        }

        var messageSid = FormBody.First(parameters, "MessageSid");
        var status = FormBody.First(parameters, "MessageStatus");
        if (!TwilioSids.IsMessageSid(messageSid) || !TwilioMessageStatuses.IsKnown(status))
        {
            // Signed by Twilio but not a message status: acknowledged so Twilio does not retry it.
            return Reply(HttpStatusCode.OK);
        }

        if (status is "failed" or "undelivered")
        {
            int? errorCode = int.TryParse(
                FormBody.First(parameters, "ErrorCode"), NumberStyles.None, CultureInfo.InvariantCulture, out var code)
                ? code
                : null;
            _logger.LogWarning(
                "Twilio reported message {MessageSid} as {Status} (Twilio error {ErrorCode})",
                messageSid,
                status,
                errorCode);
        }
        else
        {
            _logger.LogInformation("Twilio reported message {MessageSid} as {Status}", messageSid, status);
        }

        return Reply(HttpStatusCode.OK);
    }

    /// <summary>Finds the signature header of a call.</summary>
    /// <param name="call">The call.</param>
    /// <returns>The header value, or <see langword="null"/> when the call carries none.</returns>
    private static string? SignatureOf(PluginCall call)
    {
        foreach (var (name, values) in call.Headers)
        {
            if (string.Equals(name, TwilioSignature.HeaderName, StringComparison.OrdinalIgnoreCase))
            {
                return values.FirstOrDefault();
            }
        }

        return null;
    }

    /// <summary>Builds an empty reply.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <returns>The reply.</returns>
    private static PluginReply Reply(HttpStatusCode status)
    {
        return PluginReply.Raw((int)status, ReadOnlyMemory<byte>.Empty, TextContentType);
    }
}
