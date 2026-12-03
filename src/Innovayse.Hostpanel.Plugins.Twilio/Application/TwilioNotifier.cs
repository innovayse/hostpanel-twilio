using Hostpanel.Sdk.Plugins.Notifications;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.Twilio.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Twilio.Domain;
using Innovayse.Hostpanel.Plugins.Twilio.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Twilio.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Twilio.Application;

/// <summary>
/// Sends one message of the host, once. Each recipient of a message is settled at most once, keyed by the message's event
/// id and the recipient in the plugin store: a delivery claims the recipient, sends, and marks it done, so a message the
/// host delivers again sends only what an earlier delivery did not. A send Twilio answers as too busy (429 or 503) is
/// retried with a short back off inside the delivery, and when that does not help, or Twilio asks for a long wait, the
/// answer is a retry for the host to schedule. A send whose outcome is unknown (a timeout, a dropped connection, any other
/// 5xx) is never sent again, because Twilio may already have accepted it. The host counts the deliveries; nothing here
/// throws for a failed message, only a cancellation is raised. No log line holds a recipient's number or the message text.
/// </summary>
public sealed class TwilioNotifier
{
    /// <summary>The text of the test message.</summary>
    public const string TestMessage = "Hostpanel test message: Twilio SMS notifications are set up.";

    /// <summary>The name of the send operation in a failure.</summary>
    private const string SendOperation = "send message";

    /// <summary>The start of the marker value of a recipient that was sent the message, followed by the message SID.</summary>
    private const string SentMarker = "sent:";

    /// <summary>The start of the marker value of a recipient that failed for good, followed by the reason code.</summary>
    private const string FailedMarker = "failed:";

    /// <summary>How long a delivery may hold a recipient before another delivery may try it.</summary>
    private static readonly TimeSpan LockLifetime = TimeSpan.FromMinutes(5);

    /// <summary>How long a settled recipient is remembered; longer than any retry schedule of the host.</summary>
    private static readonly TimeSpan MarkerLifetime = TimeSpan.FromDays(7);

    /// <summary>The Twilio API.</summary>
    private readonly ITwilioApi _api;

    /// <summary>What the operator chose.</summary>
    private readonly NotificationOptions _options;

    /// <summary>The credentials that must never appear in a message.</summary>
    private readonly IReadOnlyList<string?> _secrets;

    /// <summary>The clock the back off waits on.</summary>
    private readonly TimeProvider _time;

    /// <summary>Structured logger; it never sees a number or a text.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="TwilioNotifier"/> class.</summary>
    /// <param name="api">The Twilio API.</param>
    /// <param name="options">What the operator chose.</param>
    /// <param name="secrets">The credentials that must never appear in a message.</param>
    /// <param name="time">The clock the back off waits on.</param>
    /// <param name="logger">Structured logger.</param>
    public TwilioNotifier(
        ITwilioApi api, NotificationOptions options, IReadOnlyList<string?> secrets, TimeProvider time, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(api);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(secrets);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(logger);

        _api = api;
        _options = options;
        _secrets = secrets;
        _time = time;
        _logger = logger;
    }

    /// <summary>Sends a message of the host to its recipients: every operator number for staff, the client's own number for a client.</summary>
    /// <param name="message">The message.</param>
    /// <param name="store">The plugin store the idempotency markers live in.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The answer for the host; never an exception for a failed message.</returns>
    /// <exception cref="OperationCanceledException"><paramref name="ct"/> was cancelled.</exception>
    public async Task<NotificationDeliveryResult> DeliverAsync(
        NotificationMessage message, IPluginStore store, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(store);

        var plan = DeliveryPlan.Of(message, _options);
        if (plan.SkipReason is { } skipReason)
        {
            return NotificationDeliveryResult.Skipped(skipReason);
        }

        var staff = message.Audience == NotificationAudience.Staff;
        var body = MessageSafety.Clean(
            MessageTemplate.Render(
                staff ? _options.OperatorTemplate : _options.ClientTemplate,
                staff ? MessageTemplate.DefaultOperator : MessageTemplate.DefaultClient,
                message.Text,
                message.Reference,
                message.AdminUrl?.AbsoluteUri),
            _secrets);

        var reports = new List<DeliveryReport>(plan.Numbers.Count);
        foreach (var recipient in plan.Numbers)
        {
            reports.Add(await DeliverSafelyAsync(message.EventId, recipient, body, store, ct));
        }

        return DeliveryResults.Combine(reports);
    }

    /// <summary>Sends the test message to one number, with the same back off as a delivery, and without idempotency.</summary>
    /// <param name="to">The recipient in E.164.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The message Twilio accepted.</returns>
    /// <exception cref="ArgumentException"><paramref name="to"/> is not an E.164 number.</exception>
    /// <exception cref="TwilioApiException">Twilio refused the message, stayed too busy, or could not be reached.</exception>
    public Task<SentMessage> SendTestAsync(string to, CancellationToken ct)
    {
        if (!PhoneNumbers.IsE164(to))
        {
            throw new ArgumentException("The test number is not an E.164 number.", nameof(to));
        }

        return SendWithBackoffAsync(to, MessageSafety.Clean(TestMessage, _secrets), ct);
    }

    /// <summary>Delivers to one recipient and turns a fault of the plugin store, before anything was sent, into a retry.</summary>
    /// <param name="eventId">The event id.</param>
    /// <param name="recipient">The recipient in E.164.</param>
    /// <param name="body">The cleaned message text.</param>
    /// <param name="store">The plugin store.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The report.</returns>
    private async Task<DeliveryReport> DeliverSafelyAsync(
        string eventId, string recipient, string body, IPluginStore store, CancellationToken ct)
    {
        try
        {
            return await DeliverAsync(eventId, recipient, body, store, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The exception text of a store may name a key; only the type is logged. Everything that can throw here runs
            // before the send or settles a send already recorded, so a retry cannot send a second message.
            _logger.LogWarning(
                "Twilio: event {EventId} could not be delivered to a recipient ({Failure}); the host delivers it again",
                eventId,
                ex.GetType().Name);
            return new DeliveryReport(DeliveryOutcome.RetryLater, null, FailureReasons.StoreUnavailable);
        }
    }

    /// <summary>Delivers to one recipient once: reports a settled one, claims it, sends, and settles it.</summary>
    /// <param name="eventId">The event id.</param>
    /// <param name="recipient">The recipient in E.164.</param>
    /// <param name="body">The cleaned message text.</param>
    /// <param name="store">The plugin store.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The report.</returns>
    private async Task<DeliveryReport> DeliverAsync(
        string eventId, string recipient, string body, IPluginStore store, CancellationToken ct)
    {
        var doneKey = DeliveryKeys.Done(eventId, recipient);
        if (await store.GetAsync(doneKey, ct) is { } settled)
        {
            return ReportOf(settled);
        }

        var lockKey = DeliveryKeys.Lock(eventId, recipient);
        if (!await ClaimAsync(store, lockKey, ct))
        {
            return new DeliveryReport(DeliveryOutcome.RetryLater, null, FailureReasons.DeliveryInProgress);
        }

        try
        {
            // Another delivery may have settled the recipient between the first read and the claim.
            if (await store.GetAsync(doneKey, ct) is { } settledMeanwhile)
            {
                return ReportOf(settledMeanwhile);
            }

            return await SendAndSettleAsync(eventId, recipient, body, store, doneKey, ct);
        }
        finally
        {
            // Released even when the caller cancelled, so the next delivery is not held for the lock lifetime.
            await store.RemoveAsync(lockKey, CancellationToken.None);
        }
    }

    /// <summary>Sends to one recipient and records what became of it.</summary>
    /// <param name="eventId">The event id.</param>
    /// <param name="recipient">The recipient in E.164.</param>
    /// <param name="body">The cleaned message text.</param>
    /// <param name="store">The plugin store.</param>
    /// <param name="doneKey">The key that marks the recipient as settled.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The report.</returns>
    private async Task<DeliveryReport> SendAndSettleAsync(
        string eventId, string recipient, string body, IPluginStore store, string doneKey, CancellationToken ct)
    {
        try
        {
            var sent = await SendWithBackoffAsync(recipient, body, ct);
            await RememberQuietlyAsync(store, doneKey, SentMarker + sent.Sid);
            _logger.LogInformation("Twilio accepted message {MessageSid} of event {EventId}", sent.Sid, eventId);
            return new DeliveryReport(DeliveryOutcome.Sent, MessageSid: sent.Sid);
        }
        catch (TwilioApiException ex) when (ex.IsRetryable)
        {
            _logger.LogWarning(
                "Twilio is busy ({Failure}); event {EventId} is left to the host's next delivery", ex.Kind, eventId);
            return new DeliveryReport(DeliveryOutcome.RetryLater, ex.RetryAfter, FailureReasons.Of(ex));
        }
        catch (TwilioApiException ex)
        {
            // Refused for good, or the outcome is unknown: sending again could only fail again or deliver twice.
            var reason = FailureReasons.Of(ex);
            await RememberQuietlyAsync(store, doneKey, FailedMarker + reason);
            _logger.LogError("Twilio: event {EventId} failed and is not retried: {Failure}", eventId, ex.Message);
            return new DeliveryReport(DeliveryOutcome.Failed, null, reason);
        }
    }

    /// <summary>Reads what an earlier delivery recorded for a recipient.</summary>
    /// <param name="marker">The stored marker value.</param>
    /// <returns>A failure when the earlier delivery recorded one, otherwise the recipient is already done.</returns>
    private static DeliveryReport ReportOf(string marker)
    {
        if (marker.StartsWith(FailedMarker, StringComparison.Ordinal))
        {
            var reason = marker[FailedMarker.Length..];
            return new DeliveryReport(
                DeliveryOutcome.Failed, null, NotificationDeliveryResult.IsValidReason(reason) ? reason : "failed");
        }

        return new DeliveryReport(DeliveryOutcome.AlreadyDone);
    }

    /// <summary>Sends one message, waiting briefly and trying again while Twilio answers that it is too busy.</summary>
    /// <param name="to">The recipient in E.164.</param>
    /// <param name="body">The cleaned message text.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The message Twilio accepted.</returns>
    /// <exception cref="TwilioApiException">The last attempt failed, or Twilio asked for a wait above the short cap.</exception>
    private async Task<SentMessage> SendWithBackoffAsync(string to, string body, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await SendOnceAsync(to, body, ct);
            }
            catch (TwilioApiException ex) when (ex.IsRetryable && attempt < RetryDelays.MaxSendAttempts)
            {
                if (RetryDelays.Before(attempt, ex.RetryAfter) is not { } delay)
                {
                    throw;
                }

                _logger.LogInformation("Twilio is busy ({Failure}); attempt {Attempt} waits {Delay}", ex.Kind, attempt + 1, delay);
                await Task.Delay(delay, _time, ct);
            }
        }
    }

    /// <summary>Sends one message once; a cancellation while the request is out leaves the outcome unknown.</summary>
    /// <param name="to">The recipient in E.164.</param>
    /// <param name="body">The cleaned message text.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The message Twilio accepted.</returns>
    /// <exception cref="TwilioApiException">Twilio refused the message, was busy, or the outcome is unknown.</exception>
    private async Task<SentMessage> SendOnceAsync(string to, string body, CancellationToken ct)
    {
        try
        {
            return await _api.SendMessageAsync(to, body, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // The host stopped waiting while the request may have reached Twilio: record it as unknown, never resend it.
            throw new TwilioApiException(SendOperation, TwilioFailureKind.Uncertain);
        }
    }

    /// <summary>Claims a key, atomically when the store supports it.</summary>
    /// <param name="store">The plugin store.</param>
    /// <param name="key">The key to claim.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when this delivery holds the key now.</returns>
    private static async Task<bool> ClaimAsync(IPluginStore store, string key, CancellationToken ct)
    {
        if (store is IPluginStoreAdvanced advanced)
        {
            return await advanced.SetIfAbsentAsync(key, "1", LockLifetime, ct);
        }

        // An older host has no conditional write: the claim narrows the window between two deliveries but cannot close it.
        if (await store.GetAsync(key, ct) is not null)
        {
            return false;
        }

        await store.SetAsync(key, "1", ct);
        return true;
    }

    /// <summary>
    /// Writes a marker after the outcome of a send is known, and never lets a store fault undo that outcome: the answer
    /// is still the truth, and the host must not be told to retry a message that was sent. The marker expires when the
    /// store supports it, so markers never fill the store's quota.
    /// </summary>
    /// <param name="store">The plugin store.</param>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    /// <returns>A task that completes when the marker is written or the write failed.</returns>
    private async Task RememberQuietlyAsync(IPluginStore store, string key, string value)
    {
        try
        {
            // Not cancellable: the host may have stopped waiting, and the marker is what stops a duplicate.
            if (store is IPluginStoreAdvanced advanced)
            {
                await advanced.SetAsync(key, value, MarkerLifetime, CancellationToken.None);
            }
            else
            {
                await store.SetAsync(key, value, CancellationToken.None);
            }
        }
        catch (Exception ex)
        {
            // Only the type is logged: the text of a store fault may name a key.
            _logger.LogError("Twilio could not record a sent message ({Failure}); a redelivery may send it again", ex.GetType().Name);
        }
    }
}
