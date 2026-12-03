using Innovayse.Hostpanel.Plugins.Twilio.Domain;
using Innovayse.Hostpanel.Plugins.Twilio.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Twilio.Application.Interfaces;

/// <summary>The calls the plugin makes to Twilio's REST API, authenticated with the account SID and auth token.</summary>
public interface ITwilioApi
{
    /// <summary>Sends one SMS from the configured sender or messaging service.</summary>
    /// <param name="to">The recipient in E.164.</param>
    /// <param name="body">The message text, already cleaned (see <see cref="MessageSafety"/>).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The message Twilio accepted.</returns>
    /// <exception cref="TwilioApiException">Twilio refused the message, was too busy, or could not be reached.</exception>
    Task<SentMessage> SendMessageAsync(string to, string body, CancellationToken ct);

    /// <summary>Reads the account the credentials belong to, without sending anything.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The status of the account as Twilio writes it, for example <c>active</c>.</returns>
    /// <exception cref="TwilioApiException">Twilio refused the credentials or could not be reached.</exception>
    Task<string> GetAccountStatusAsync(CancellationToken ct);
}
