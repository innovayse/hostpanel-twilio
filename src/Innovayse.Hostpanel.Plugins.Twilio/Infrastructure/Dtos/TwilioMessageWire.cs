using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Twilio.Infrastructure.Dtos;

/// <summary>The part of Twilio's Message resource the plugin reads.</summary>
internal sealed class TwilioMessageWire
{
    /// <summary>Gets or sets the message SID.</summary>
    [JsonPropertyName("sid")]
    public string? Sid { get; set; }

    /// <summary>Gets or sets the message status, for example <c>queued</c>.</summary>
    [JsonPropertyName("status")]
    public string? Status { get; set; }
}
