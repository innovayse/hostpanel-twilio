# Hostpanel Twilio SMS plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/) |
[Operator guide](docs/operator-guide.md) |
[Discord](https://discord.gg/NfqTkyTgD)

An SMS notification channel for [Hostpanel](https://github.com/innovayse/hostpanel), owned and published by Innovayse.
It implements the SDK's optional notification channel contract (`INotificationChannelPlugin`, capability
`notificationChannel`): the host decides which business events (a new order, a paid invoice, a ticket, a failed
provisioning, a contact form message, ...) go to the channel, writes each message to its own outbox and delivers it from a
background queue; the plugin texts the staff numbers, and optionally the client. It is an external plugin: a separate .NET
class library that references only the published `Hostpanel.Sdk` package and is never added to the host.

- Plugin id: `twilio`, type `App`, manifest version 2, capabilities `endpoints` and `notificationChannel`.
- SDK: `Hostpanel.Sdk` **3.19.0** from nuget.org, pinned in `Directory.Packages.props`, the first release with
  `INotificationChannelPlugin`. Minimum host 0.12.0.
- Target: `net8.0`.
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

## What it does

| Operation | Twilio API | Notes |
|---|---|---|
| Deliver a message (`DeliverAsync`) | `POST /2010-04-01/Accounts/{AccountSid}/Messages.json` | Form fields `To`, `Body`, `MessagingServiceSid` or `From`, and `StatusCallback` when configured. HTTP basic authentication with the account SID and auth token. A staff message goes to every operator number; a client message goes only to the number the host gives, when client messages are on. Once per event id and recipient. |
| Test message (`POST /test`, admin) | same | Sends a fixed test text to the number in the body or the first operator number. |
| Test Connection | `GET /2010-04-01/Accounts/{AccountSid}.json` | Reads the account status; sends nothing. |
| Delivery status (`POST /status`, callback) | Twilio calls the plugin | Verified with `X-Twilio-Signature` (HMAC-SHA1 of the configured URL and the sorted form parameters, keyed by the auth token). Recorded in the log only. |

The body is the operator's template, rendered with `{text}` (the host's message in the recipient's language), `{number}`
(the record number) and `{link}` (the admin panel link, staff messages only). The defaults are `{text} {link}` for
staff and `{text}` for a client. An event kind the plugin does not know is still sent, from `{text}`.

What the host is answered:

| Situation | Answer |
|---|---|
| Every recipient was sent, or was sent by an earlier delivery of the same event id | `Delivered` |
| Twilio answered 429 or 503 and the short in-call back off (1 s, 2 s; only when Twilio asks for 5 s or less) did not help, or another delivery holds the recipient, or the plugin is not configured | `RetryLater`, with the `Retry-After` wait when Twilio sent one, otherwise `null` (the host's back off) |
| Twilio refused the message (4xx other than 429, for example error 21211), or the outcome is unknown (timeout, dropped connection, 5xx other than 503) | `Failed`, reason `twilio_<code>`, `refused`, `outcome_unknown` or `unreadable_answer`; never sent again |
| Client message without a phone recipient, client messages off, or no operator number | `Skipped`, reason `no_recipient` or `audience_not_supported` |

Twilio's REST API documents no idempotency key for creating a message, so the plugin keeps a marker per event id and
recipient in the plugin store. A sent or failed recipient is never sent again; a redelivery answers `Delivered` for a
message already sent. Reasons are short codes, never Twilio's text, a credential or a number.

The settings and how to create the credentials are in the [operator guide](docs/operator-guide.md). Which events are sent
is chosen in the host admin panel under notification channels, not in the plugin.

## Layout

See [rules/plugin.md](rules/plugin.md). `src/` holds the plugin in `Domain/`, `Application/` and `Infrastructure/`;
`tests/` mirrors it, with `StubHttpServer` answering the reply bodies of Twilio's API reference.

## Marketplace listing

The cover and three screenshots are in `screenshots/` (1600 by 1000, WebP) and ship in the package; their editable SVG
sources are in `design/`. They are mock-ups of this plugin's own Hostpanel screens with generic example data.

## Brand assets

The plugin icon (`src/Innovayse.Hostpanel.Plugins.Twilio/assets/icon.png`), the cover and the screenshots show the
official Twilio logo, unaltered: the official Twilio mark as the vendor publishes it on its own site, `apple-touch-icon.png` (180 by 180 pixels, from <https://www.twilio.com>); Twilio's brand library (<https://library.twilio.com/guidelines/>, see <https://www.twilio.com/en-us/legal/logo-use>) needs a script-driven portal that automated requests cannot read, so the site icon was taken, <https://www.twilio.com/content/dam/twilio-com/core-assets/social/apple-touch-icon.png>.
The icon is that file byte for byte, and the design sources in `design/` embed the same bytes inside a tile that only
sets position and size. `BrandAssetsTests` pins the SHA-256 of the file and checks the embedded copies and the WebP
limits. Twilio name and logo belong to Twilio Inc.; they are used here only to identify the service this plugin connects to and are not licensed under
this repository's license.

## Building and releasing

Build and test in a container (see [rules/testing.md](rules/testing.md)). CI (`.github/workflows/ci.yml`) builds with
warnings as errors, runs the tests and stages the package. A version tag `vX.Y.Z` runs `release.yml`, which signs the
package in the protected `release` environment and uploads it to the marketplace (see
[rules/plugin.md](rules/plugin.md#signing-and-release)).
