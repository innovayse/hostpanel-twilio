using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Twilio.Infrastructure.Dtos;

/// <summary>The error document Twilio answers a failed request with; only the numeric code is read.</summary>
internal sealed class TwilioErrorWire
{
    /// <summary>Gets or sets Twilio's numeric error code, for example <c>21211</c>.</summary>
    [JsonPropertyName("code")]
    public int? Code { get; set; }
}
