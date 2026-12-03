using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Endpoints;
using Innovayse.Hostpanel.Plugins.Twilio.Domain;
using Innovayse.Hostpanel.Plugins.Twilio.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Twilio.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Twilio.Application;

/// <summary>
/// The admin's connection test: sends one real test message, to the number in the request body
/// (<c>{"to":"+15005550006"}</c>) or, when the body names none, to the first operator number. The answer shows the
/// number masked and never a credential or a Twilio response body.
/// </summary>
public sealed class TwilioTestMessageEndpoint
{
    /// <summary>The JSON member that names the recipient.</summary>
    private const string ToMember = "to";

    /// <summary>Sends the message.</summary>
    private readonly TwilioNotifier _notifier;

    /// <summary>The number used when the request names none, or <see langword="null"/> when there is none.</summary>
    private readonly string? _defaultRecipient;

    /// <summary>Initializes a new instance of the <see cref="TwilioTestMessageEndpoint"/> class.</summary>
    /// <param name="notifier">Sends the message.</param>
    /// <param name="defaultRecipient">The number used when the request names none.</param>
    public TwilioTestMessageEndpoint(TwilioNotifier notifier, string? defaultRecipient)
    {
        ArgumentNullException.ThrowIfNull(notifier);
        _notifier = notifier;
        _defaultRecipient = defaultRecipient;
    }

    /// <summary>Handles one test request.</summary>
    /// <param name="call">The admin call; its body is empty or a JSON object.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// A JSON reply with the message SID when Twilio accepted the message; otherwise a problem: <c>invalid_body</c> or
    /// <c>invalid_number</c> (400), <c>twilio_busy</c> (503) or <c>twilio_refused</c> (502).
    /// </returns>
    public async Task<PluginReply> HandleAsync(PluginCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);

        string? to;
        try
        {
            to = RecipientOf(call.Body) ?? _defaultRecipient;
        }
        catch (JsonException)
        {
            return PluginReply.Problem((int)HttpStatusCode.BadRequest, "invalid_body", "The body is not a JSON object.");
        }

        if (to is null || !PhoneNumbers.IsE164(to))
        {
            return PluginReply.Problem(
                (int)HttpStatusCode.BadRequest, "invalid_number", "Give an E.164 number, for example +15005550006.");
        }

        try
        {
            var sent = await _notifier.SendTestAsync(to, ct);
            return PluginReply.Json(new { sent = true, messageSid = sent.Sid, status = sent.Status, to = PhoneNumbers.Mask(to) });
        }
        catch (TwilioApiException ex) when (ex.Kind is TwilioFailureKind.RateLimited or TwilioFailureKind.Unavailable)
        {
            return PluginReply.Problem((int)HttpStatusCode.ServiceUnavailable, "twilio_busy", ex.Message);
        }
        catch (TwilioApiException ex)
        {
            return PluginReply.Problem((int)HttpStatusCode.BadGateway, "twilio_refused", ex.Message);
        }
    }

    /// <summary>Reads the recipient a request body names.</summary>
    /// <param name="body">The body; empty names none.</param>
    /// <returns>The recipient text, or <see langword="null"/> when the body names none.</returns>
    /// <exception cref="JsonException">The body is not a JSON object, or its <c>to</c> is not a string.</exception>
    private static string? RecipientOf(ReadOnlyMemory<byte> body)
    {
        if (body.IsEmpty)
        {
            return null;
        }

        using var document = JsonDocument.Parse(body);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("The body is not an object.");
        }

        if (!document.RootElement.TryGetProperty(ToMember, out var to) || to.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        return to.ValueKind == JsonValueKind.String ? to.GetString() : throw new JsonException("The number is not text.");
    }
}
