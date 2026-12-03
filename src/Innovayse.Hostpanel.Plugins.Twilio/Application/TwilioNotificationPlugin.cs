using System.Net;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Hostpanel.Sdk.Plugins.Notifications;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.Twilio.Domain;
using Innovayse.Hostpanel.Plugins.Twilio.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Twilio.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Twilio.Infrastructure;
using Innovayse.Hostpanel.Plugins.Twilio.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Twilio.Application;

/// <summary>
/// Twilio SMS notification channel. The host decides which business events reach it (staff choose them per channel in the
/// admin panel) and hands each one over as a <see cref="NotificationMessage"/> through
/// <see cref="INotificationChannelPlugin.DeliverAsync"/>. A staff message goes by text message to every operator number;
/// a client message goes to the number the host gives, only when client messages are turned on. The message is the
/// host's own text, or the operator's template with the record number and the admin link, sent once per event id and
/// recipient (see <see cref="TwilioNotifier"/>). It answers two routes: the admin's <c>POST /test</c>, which sends a real
/// test message, and Twilio's delivery status callback <c>POST /status</c>, verified with <c>X-Twilio-Signature</c>. The
/// admin's Test Connection button reads the account without sending anything (<see cref="IPluginStatus"/>). Configured
/// from the admin Integrations page through the <c>integration:twilio:*</c> settings; the auth token is a secret
/// setting, stored encrypted by the host.
/// </summary>
public sealed class TwilioNotificationPlugin : IPluginEndpoints, IPluginStatus, INotificationChannelPlugin
{
    /// <summary>The plugin id as declared in plugin.json.</summary>
    public const string PluginId = "twilio";

    /// <summary>The admin route that sends a test message.</summary>
    public const string TestRoute = "/test";

    /// <summary>The callback route Twilio posts delivery statuses to.</summary>
    public const string StatusRoute = "/status";

    /// <summary>The account status Twilio gives an account that can send.</summary>
    private const string ActiveAccount = "active";

    /// <summary>Reads the settings.</summary>
    private readonly TwilioSettingsReader _settings;

    /// <summary>The plugin store the idempotency markers live in.</summary>
    private readonly IPluginStore _store;

    /// <summary>Structured logger.</summary>
    private readonly ILogger<TwilioNotificationPlugin> _logger;

    /// <summary>HTTP client used for every call to Twilio.</summary>
    private readonly HttpClient _http;

    /// <summary>The clock the back off and the request deadlines run on.</summary>
    private readonly TimeProvider _time;

    /// <summary>Initializes the plugin; called by the plugin activator through its public constructor.</summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClientFactory">Factory for the outbound HTTP client.</param>
    /// <param name="store">
    /// The plugin-wide store; the host's activator passes it because this public constructor asks for it.
    /// </param>
    public TwilioNotificationPlugin(
        IConfiguration configuration,
        ILogger<TwilioNotificationPlugin> logger,
        IHttpClientFactory httpClientFactory,
        IPluginStore store)
        : this(configuration, logger, httpClientFactory.CreateClient(PluginId), TimeProvider.System, store)
    {
    }

    /// <summary>
    /// Test seam: initializes the plugin with an explicit HTTP client and clock. Internal, so the activator only ever
    /// sees the factory constructor.
    /// </summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClient">HTTP client used for Twilio calls.</param>
    /// <param name="time">The clock the back off and the request deadlines run on.</param>
    /// <param name="store">The plugin store the idempotency markers live in.</param>
    internal TwilioNotificationPlugin(
        IConfiguration configuration,
        ILogger<TwilioNotificationPlugin> logger,
        HttpClient httpClient,
        TimeProvider time,
        IPluginStore store)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(store);

        _settings = new TwilioSettingsReader(configuration);
        _logger = logger;
        _http = httpClient;
        _time = time;
        _store = store;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Never throws for a failed message or a missing setting: an unconfigured plugin answers a retry (the operator may
    /// still fix the settings), and every other outcome is an answer built by <see cref="TwilioNotifier"/>.
    /// </remarks>
    public async Task<NotificationDeliveryResult> DeliverAsync(NotificationMessage message, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(message);

        TwilioNotifier notifier;
        try
        {
            notifier = CreateNotifier(out _);
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning("Twilio sent nothing for event {EventId}: {Reason}", message.EventId, ex.Message);
            return NotificationDeliveryResult.RetryLater(reason: FailureReasons.NotConfigured);
        }

        return await notifier.DeliverAsync(message, _store, ct);
    }

    /// <inheritdoc/>
    public async Task<PluginReply> HandleAsync(PluginCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);

        if (call.Area == PluginArea.Callback && call.Method == PluginRouteMethod.Post && call.Route == StatusRoute)
        {
            return new TwilioStatusCallbackEndpoint(
                _settings.ReadCallbackUrlText(), _settings.ReadAuthToken(), _settings.ReadAccountSid(), _logger).Handle(call);
        }

        if (call.Area == PluginArea.Admin && call.Method == PluginRouteMethod.Post && call.Route == TestRoute)
        {
            TwilioNotifier notifier;
            NotificationOptions options;
            try
            {
                notifier = CreateNotifier(out options);
            }
            catch (InvalidOperationException ex)
            {
                return PluginReply.Problem((int)HttpStatusCode.Conflict, "not_configured", ex.Message);
            }

            return await new TwilioTestMessageEndpoint(notifier, options.OperatorNumbers.FirstOrDefault()).HandleAsync(call, ct);
        }

        return PluginReply.Problem((int)HttpStatusCode.NotFound, "route_not_found");
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Reads the account with the configured credentials, so a wrong SID or auth token shows as unavailable, and a
    /// suspended or closed account as degraded. It sends no message; the admin's <c>POST /test</c> does. The detail
    /// never carries a credential or a Twilio body.
    /// </remarks>
    public async Task<PluginStatusReport> GetStatusAsync(CancellationToken ct)
    {
        TwilioApiClient client;
        try
        {
            client = CreateClient();
        }
        catch (InvalidOperationException ex)
        {
            return new PluginStatusReport(PluginHealth.Unavailable, ex.Message);
        }

        try
        {
            var status = await client.GetAccountStatusAsync(ct);
            return status == ActiveAccount
                ? new PluginStatusReport(PluginHealth.Healthy, "Twilio accepted the account SID and auth token.")
                : new PluginStatusReport(PluginHealth.Degraded, "The Twilio account is not active.");
        }
        catch (TwilioApiException ex) when (ex.Kind == TwilioFailureKind.Refused)
        {
            return new PluginStatusReport(PluginHealth.Unavailable, "Twilio refused the account SID or auth token.");
        }
        catch (TwilioApiException ex)
        {
            return new PluginStatusReport(PluginHealth.Unavailable, ex.Message);
        }
    }

    /// <summary>Builds the Twilio client from the settings.</summary>
    /// <returns>The client.</returns>
    /// <exception cref="InvalidOperationException">A credential or the sender is missing or malformed.</exception>
    private TwilioApiClient CreateClient()
    {
        return new TwilioApiClient(_http, new PluginHttp(_time), _settings.ReadClient(), _time);
    }

    /// <summary>Builds the notifier from the settings.</summary>
    /// <param name="options">What the operator chose.</param>
    /// <returns>The notifier.</returns>
    /// <exception cref="InvalidOperationException">A setting is missing or malformed.</exception>
    private TwilioNotifier CreateNotifier(out NotificationOptions options)
    {
        var clientOptions = _settings.ReadClient();
        options = _settings.ReadNotifications();
        var client = new TwilioApiClient(_http, new PluginHttp(_time), clientOptions, _time);
        return new TwilioNotifier(client, options, [clientOptions.AuthToken], _time, _logger);
    }
}
