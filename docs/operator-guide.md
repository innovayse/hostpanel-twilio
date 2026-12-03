# Twilio SMS notifications: operator guide

This page explains how to create the Twilio credentials the plugin needs, how to configure it, and how to choose which
events it sends.

## 1. Create the credentials in Twilio

1. Sign in to the [Twilio Console](https://console.twilio.com/).
2. On the Console home page, copy the **Account SID** (it starts with `AC` and has 34 characters) and the **Auth
   Token**. The auth token is a password: never paste it anywhere else. The plugin signs in to Twilio's REST API with
   the Account SID and the Auth Token (HTTP basic authentication). Twilio recommends API keys in production, but this plugin
   uses the Auth Token: a Standard API key cannot read the account, which Test Connection does.
3. Choose who sends the messages:
   - **A phone number** that has the SMS capability, in E.164 form, for example `+15005550006`.
   - **Or a messaging service.** Create a Messaging Service in the Console, add your sender numbers to it and copy its
     **Messaging Service SID** (it starts with `MG`). A service spreads the traffic over its numbers.
4. On a trial account, Twilio only sends to numbers you verified as recipients in the Console.
5. If you send to other countries, check that your Twilio account may send there.

## 2. Configure the plugin

Open **Integrations**, then **Twilio SMS**, in the admin panel.

| Setting | Required | What to enter |
|---|---|---|
| Account SID | yes | The Account SID from step 2. |
| Auth token | yes | The Auth Token from step 2. It is stored encrypted, never shown again and never written to a log. |
| Sender number | one of the two | The Twilio number from step 3, in E.164 form. |
| Messaging service SID | one of the two | The Messaging Service SID from step 3. When set, it sends every message and the sender number is not used. |
| Staff numbers | yes | Your staff numbers in E.164 form, separated by commas. Every staff message goes to each. |
| Staff message | no | The template of a staff message. Default: `{text} {link}`. |
| Message clients too | no | Also message the client, when the host gives the mobile number the client agreed to be notified at. Off by default. |
| Client message | no | The template of a client message. Default: `{text}`. A client message has no admin link. |
| Status callback address | no | The public address of `/api/plugins/twilio/callback/status` on this panel. See step 4. |

A template knows three tokens: `{text}` (the message the panel wrote for the event, in the language of the recipient),
`{number}` (the order, invoice or ticket number) and `{link}` (the admin panel link of a staff message). Nothing else
from the order, invoice or ticket can reach a message, and the plugin removes the auth token or anything that looks like
a card number from a message before it is sent. A message is cut to 1,600 characters, the most Twilio accepts for one
message; Twilio splits a longer text into several billed segments.

## Choose the events

The plugin does not decide which events it sends. In the host admin panel, open the notification channels page, pick
**Twilio SMS** and choose the events it gets, for staff and, when you want, for clients: a new order, a paid invoice, an
overdue invoice, a new ticket or a ticket reply, a suspended service, a failed provisioning, a failed domain
registration, a contact form message, and the channel test. A client only gets a message when client messages are on
here and the client agreed to be notified by text message.

## 3. Test it

- **Test Connection** on the Integrations page reads your Twilio account with the credentials. It sends no message. A
  wrong SID or token shows as unavailable; a suspended account as degraded.
- **Send a test message** with an admin call to the plugin's `POST /test` route. With an empty body it texts the first
  staff number; with `{"to":"+15005550006"}` it texts that number. A trial account can only text verified numbers.

## 4. Delivery status (optional)

When the status callback address is set, every message asks Twilio to report its delivery to that address. The plugin
accepts a report only when its `X-Twilio-Signature` header verifies against that exact address and your auth token, and
it names your account; anything else is refused with 403. A message Twilio reports as `failed` or `undelivered` is
logged as a warning with Twilio's error code. The address must be the one Twilio really calls, exactly as entered
(scheme, host, port and path), or every report is refused.

## Delivery rules

- **Once per event.** Each recipient of a message gets it at most once: when the host delivers the same message again
  (it does, until it is settled), only what was not sent before is sent.
- **Rate limits.** When Twilio answers 429 (too many requests) or 503, the plugin waits a few seconds at most (1, then
  2 seconds, or as long as Twilio asks in `Retry-After` when that is 5 seconds or less) and tries again, up to three
  times. If Twilio is still busy, or asks for a longer wait, the plugin tells the host to retry later; the host
  schedules the next delivery and counts the attempts. The plugin never holds the call for a long wait.
- **Refused.** When Twilio refuses a message for good (for example error 21211, an invalid number, or 21610, a number
  that opted out), the message is marked failed in the host with the reason `twilio_<error code>` and is not retried.
- **Unknown outcome.** When Twilio answers with a server error or the connection drops, Twilio may already have sent
  the message, so it is marked failed with the reason `outcome_unknown` and not sent again.
- **Never blocking.** A slow or failed message never stops the order, payment, ticket or provisioning that raised the
  event: the host delivers from its own queue.
- **Privacy.** Phone numbers, message texts and the auth token never appear in a log, an error, a reason or a response.
