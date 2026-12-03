# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Changed

- The plugin implements the SDK notification channel contract (`INotificationChannelPlugin`, capability
  `notificationChannel`): the host chooses which events go to the channel and calls `DeliverAsync` from its outbox.
  The ad-hoc `NotifyAsync` entry and the plugin's own event, audience and result types are removed.
- The per event switches (`event_*`) and the `admin_url` setting are removed: the host decides the events and gives the
  admin link. The templates use `{text}` (the host's message in the recipient's language), `{number}` and `{link}`;
  `{event}` is gone and the defaults are `{text} {link}` for staff and `{text}` for a client.
- A client message goes only to the phone number the host gives, when client messages are on; otherwise it is skipped
  (`no_recipient`, `audience_not_supported`).
- The host counts the deliveries, so the plugin's own attempt counter is removed. A rate limit (429 or 503) is waited out
  only when it is 5 seconds or less (up to three sends); otherwise the answer is a retry with Twilio's `Retry-After`.
  A refusal fails the message with `twilio_<error code>`, an unknown outcome with `outcome_unknown`.
- The plugin takes the plugin store in its public constructor, for the marker per event id and recipient that keeps a
  redelivery from sending a duplicate. Logs no longer hold even masked numbers.
- The status callback URL is refused when its host has an underscore, which Twilio does not accept.
- `Hostpanel.Sdk` pin raised from 3.11.0 to 3.19.0, the release that contains the notification channel contract, and
  `minHostVersion` from 0.10.0 to 0.12.0, the first host release that supports the `notificationChannel` capability.

## [1.0.0] - 2026-12-02

### Added

- Twilio SMS notification channel (`twilio`, type `App`) built on `Hostpanel.Sdk` 3.11.0.
- Operator messages, and optional client messages, for a new order, a paid invoice, a new ticket and a failed
  provisioning, each switched on or off in the settings and rendered from a template with `{event}`, `{number}` and
  `{link}` (the admin panel link).
- Each event is sent once per recipient, keyed by the event id in the plugin store. A 429 or 503 from Twilio is retried
  with a back off that honours `Retry-After`; a recipient that keeps failing is recorded after five deliveries. A send
  whose outcome is unknown is never repeated, so a retry never sends a duplicate. A failed message never throws at the
  operation that raised the event.
- `POST /test` (admin) sends a real test message; Test Connection reads the account without sending anything.
- `POST /status` (callback) receives Twilio's delivery status, verified with `X-Twilio-Signature` against the
  configured callback URL and the auth token.
- Messages never carry the auth token or a card number, phone numbers are validated as E.164 and masked in logs, and
  the auth token is a secret setting.
