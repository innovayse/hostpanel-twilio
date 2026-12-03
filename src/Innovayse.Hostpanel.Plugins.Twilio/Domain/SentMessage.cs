namespace Innovayse.Hostpanel.Plugins.Twilio.Domain;

/// <summary>A message Twilio accepted.</summary>
/// <param name="Sid">The message SID Twilio gave it.</param>
/// <param name="Status">The status Twilio answered, for example <c>queued</c>.</param>
public sealed record SentMessage(string Sid, string Status);
