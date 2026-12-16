# Deployment notes: the sign-in email is sent by the API

Applies to the release of `specs/010-email-background-job`. There is no database change and no change in what the browser sees. Everything is deployed at once; no order is needed (owner's statement, 2026-12-15: one user).

## What changes
- The **Email service no longer exists**. The Chat API sends the sign-in email itself, from a background job. Stop and remove the Email service where it runs.
- The broker topic `letstalk-send-email-request-topic` (Kafka) and the queue `letstalk-send-email-request-queue` (AWS SQS) are no longer used. Nothing publishes to them and nothing reads from them, so you can delete them. The `Topics:SendEmailRequest` entry is gone from the API's `appsettings.json`.
- The mail settings belong to the **API** now, and their section is renamed from `EmailService` to `Email`.

## Settings (breaking rename)
The six values stay the same; only the name of the section changes, and the **old names are not read**. Set them again, on the API:

| Old | New | Required |
|---|---|---|
| `EmailService:SenderEmail` | `Email:SenderEmail` | yes |
| `EmailService:SenderName` | `Email:SenderName` | yes |
| `EmailService:Server` | `Email:Server` | yes |
| `EmailService:Port` | `Email:Port` (1 to 65535) | yes |
| `EmailService:UserName` | `Email:UserName` | yes |
| `EmailService:Password` | `Email:Password` | yes |

As environment variables the names are `LetsTalk__Email__SenderEmail`, `LetsTalk__Email__Password` and so on (the `LetsTalk__` prefix is the one every service already reads), or without the prefix in the deployed `appsettings.json` of the API. Remove the old `LetsTalk__EmailService__*` variables and the old section from the Email service's file; nothing reads them any more.

Three more settings are optional, with defaults in the code:

| Setting | Default | Meaning |
|---|---|---|
| `Email:MaxAttempts` | `3` | how many times one email is tried before it is dropped (1 to 10) |
| `Email:RetryDelay` | `00:00:05` | the wait before the second attempt; each further wait is twice as long (0 to 5 minutes, format `hh:mm:ss`) |
| `Email:QueueCapacity` | `1000` | how many emails may wait; one more is refused with a 503 (1 to 100000) |

With the defaults an email is tried at once, again after 5 seconds and a last time after 10 more seconds. One attempt is cancelled after 30 seconds if the mail server does not answer.

## What happens when the settings are missing or wrong
- **Outside Development** (Production, Staging, ...): the API does **not start**. The message lists every broken key, for example `Email:Password must be set.`, and never a value.
- **In Development**: the API starts with **emails disabled**. One warning at the start says so and names the missing keys. A request for a sign-in code still succeeds, but nothing is sent; read the code from the Redis cache. This is also what you see if you start the API with only the old `LetsTalk__EmailService__*` variables: rename them.

## What is lost when the API stops
The waiting emails live in the memory of the API. If the API stops or crashes while an email is waiting, or while it is being sent, that email is lost and nothing is sent on shutdown. The user then has no email and can ask for a new code only after the old one has expired. This is accepted (spec, "Known trade-off").

## What you will see in the log
No log line contains an address, a subject, a code or a mail server error text.
- **Sent**: `An email was sent on attempt 1` at information level, one line per email.
- **A failed attempt**: a warning `Sending an email failed on attempt 1 of 3 (<error type>), it will be tried again`.
- **Given up**: an error `Sending an email failed on all 3 attempts (<error type>), it is dropped`. The API keeps running and sends the next email. The error type (for example `AuthenticationException` for a wrong password, `SocketException` for an unreachable server) is the place to start.
- **Queue full**: the request for the code answers `503 Service Unavailable` with the message `The email was not sent. The code stays valid; ask again after it expires.` The code is stored before the email is queued, so asking again before it expires sends no email.
- **Disabled (Development)**: the start-up warning `Emails are disabled in Development, so sign-in codes are not sent.` followed by the missing keys.
