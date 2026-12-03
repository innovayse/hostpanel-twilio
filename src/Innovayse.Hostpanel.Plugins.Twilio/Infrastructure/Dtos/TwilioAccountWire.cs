using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Twilio.Infrastructure.Dtos;

/// <summary>The part of Twilio's Account resource the plugin reads.</summary>
internal sealed class TwilioAccountWire
{
    /// <summary>Gets or sets the account status: <c>active</c>, <c>suspended</c> or <c>closed</c>.</summary>
    [JsonPropertyName("status")]
    public string? Status { get; set; }
}
