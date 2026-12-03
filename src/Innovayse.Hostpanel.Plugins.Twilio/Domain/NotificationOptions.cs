namespace Innovayse.Hostpanel.Plugins.Twilio.Domain;

/// <summary>
/// What the operator chose, read from the plugin settings. It holds no credential. Which events reach the channel is
/// decided in the host's admin panel, not here.
/// </summary>
/// <param name="OperatorNumbers">The operator's numbers in E.164; every staff message goes to each.</param>
/// <param name="NotifyClients">Whether a client message is sent when the host gives the client's number.</param>
/// <param name="OperatorTemplate">The template of a staff message; blank uses the default.</param>
/// <param name="ClientTemplate">The template of a client message; blank uses the default.</param>
public sealed record NotificationOptions(
    IReadOnlyList<string> OperatorNumbers,
    bool NotifyClients,
    string? OperatorTemplate,
    string? ClientTemplate);
