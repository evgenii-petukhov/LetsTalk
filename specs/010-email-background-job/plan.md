# Implementation Plan: Send sign-in emails from a background job in the API

**Spec**: [spec.md](spec.md)

## Summary
A new library `Infrastructure/LetsTalk.Server.Email` holds the queue contract `IEmailQueue`, a bounded in-memory queue, the sender that talks to the mail server (moved from the Email service), and `EmailBackgroundService`, a hosted service that reads the queue and sends with retries. `GenerateLoginCodeCommandHandler` puts a message on `IEmailQueue` instead of publishing to the broker. Only the API registers the library (`AddEmail`), the same way it registers the keep-alive (spec 004). The Email service and everything that served only it are deleted.

## Technical Context
Same stack as specs 001 to 009. MailKit sends the mail (already used by the Email service). The queue is `System.Threading.Channels`. The settings class and its validator stay in `Configuration.Models` and `Configuration/Validation` (spec 005: dependency-free, registered through `AddValidatedSettings`), but are renamed with the section (D5). No persistence provider is touched, no REST or GraphQL contract changes (constitution 8).

## Constitution Check
| Principle | Status |
|---|---|
| 1 Security first | Pass, with a note. The mail server password is now read by the API (NFR-001); it was read by the Email service before. Logs never carry an address, a code or a credential (FR-008). |
| 2 Generated code | Not affected: the API's contract does not change, so no client is regenerated. |
| 3 Separate services | **Violation, justified.** The principle lists the services that stay separate and ends with "..."; the Email service was one of them by practice. It does one stateless job with no other caller, so a process of its own buys nothing (spec, Problem). The constitution is amended first, in a commit of its own (task T501): the rule becomes "services stay separate where they have their own state, scaling or security boundary; a stateless job with one caller runs as a background job of that caller". Cross-service calls and provider-neutral persistence are unchanged. |
| 4 Test-first | Pass (task order). |
| 5 Front-end conventions | Not affected. |
| 6 Backward compatibility | Pass, with one stated breaking change: the configuration section `EmailService` is renamed `Email` (no fallback); migration is to set the same six values under the new name (FR-009). The REST and GraphQL answers do not change. Everything is deployed at once and there is one user (owner's statement, 2026-12-15), so no deployment order is needed. |
| 7 Spec-driven | Pass. |
| 8 Two modes equal | Not affected: `generate-login-code` stays REST in both modes (exception table), and its behavior does not change. |

## Design Decisions

### D1. Where the code lives
- New project `Infrastructure/LetsTalk.Server.Email` (net10.0, like `LetsTalk.Server.KeepAlive`) and test project `LetsTalk.Server.Email.Tests`, both added to `LetsTalk.Server.sln` by hand (as in spec 004 T413). Package references: MailKit, `Microsoft.Extensions.Hosting.Abstractions`, `Microsoft.Extensions.Options`; project references: `Configuration.Models` (the settings).
- `API.Core` references the project for `IEmailQueue` and `EmailMessage` only; the handler never sees MailKit types (NFR-003). If that reference proves heavy, the two contract types move to a small `Email.Abstractions` project; decided in T520.
- Namespaces: `LetsTalk.Server.Email`. Registration class `EmailServiceCollectionExtensions` with `AddEmail` (constitution 3 naming rule). The class name does not clash with the old `LetsTalk.Server.EmailService.EmailServiceCollectionExtensions`, which is deleted in the same spec.

### D2. Contracts
- `EmailMessage` (record): `Address`, `Subject`, `PlainText`, `Html`. It replaces `SendEmailRequest`.
- `IEmailQueue.EnqueueAsync(EmailMessage, CancellationToken)`: completes when the message is on the queue; throws `EmailQueueFullException` when the queue is full (FR-005). It does not wait for the send (FR-001).
- `IEmailSender.SendAsync(EmailMessage, CancellationToken)`: one attempt, over the mail server. `DefaultEmailService` becomes `MailKitEmailSender` (the logic is copied unchanged: STARTTLS, authenticate, send, disconnect), so the retry logic is tested with a fake sender.

### D3. Queue (FR-001, FR-005)
`Channel.CreateBounded<EmailMessage>(new BoundedChannelOptions(capacity) { FullMode = Wait, SingleReader = true })`, wrapped by a singleton `ChannelEmailQueue` that implements `IEmailQueue` and exposes the reader to the job. `EnqueueAsync` uses `TryWrite`; when it returns false it throws `EmailQueueFullException`. The handler catches it and throws the existing `ServiceUnavailableException` (API.Middleware) with the queue exception as its inner exception, so the existing exception middleware answers 503 with a message and no stack trace (a plain exception would be a 500 with a stack trace). Decided in T520. The code is stored before the enqueue and a second request does not create a new one, so a retry sends no email until the code expires; the message says so instead of promising a retry (T550, after the review comment on pull request 30).

### D4. The job (FR-004 to FR-008)
`EmailBackgroundService : BackgroundService`, one reader, one email at a time:
1. `await foreach` over `reader.ReadAllAsync(stoppingToken)`.
2. For each message, up to `MaxAttempts`: `SendAsync`; on success log `Information` (no address) and stop; on failure log `Warning` with the attempt number and the exception type (not the message, which may carry the address) and wait `RetryDelay * 2^(attempt-1)` through the injected `TimeProvider` before the next attempt. After the last attempt log `Error` and go on with the next message (AS2.2, FR-006).
3. A per-attempt timeout of 30 seconds (a `CancellationTokenSource` built from the `TimeProvider`), because a mail server can hang.
4. `OperationCanceledException` from the stopping token (a stop, also during an attempt or a retry wait) ends the job quietly; waiting emails are abandoned, nothing is drained (FR-007, owner's decision).
The job resolves `IEmailSender` as a singleton (MailKit's `SmtpClient` is created per attempt, as today, so the sender holds no state).

### D5. Settings (FR-004, FR-005, FR-007, FR-009)
**Rename (FR-009).** `EmailServiceSettings` becomes `EmailSettings`, `EmailServiceSettingsValidator` becomes `EmailSettingsValidator`, and the section `EmailService` becomes `Email` (messages read `Email:Port must be ...`). The old section is not read as a fallback: a fallback would keep a name that no longer means anything, and there is one operator. The API's committed `appsettings.json` lists none of these keys, so only the owner's environment variables and the deployed file change; `README.md` (secrets table) and `deployment.md` say so.

`EmailSettings` gets three properties with defaults in code: `MaxAttempts` = 3, `RetryDelay` = 5 seconds, `QueueCapacity` = 1000. The six existing keys stay required and unchanged. `EmailSettingsValidator` gains ranges (attempts 1 to 10, delay 0 to 5 minutes, capacity 1 to 100000), with messages that name only the key. The environment variables become `LetsTalk__Email__*`.

**Development without mail settings (FR-012, AS4.3).** `AddEmail(configuration, isDevelopment)` takes the same `bool isDevelopment` that `AddApiServices` already receives from `Program.cs` (T518). It validates the settings itself once at registration, with the same validator:
- valid: the normal registration (settings through `AddValidatedSettings`, `ChannelEmailQueue`, `MailKitEmailSender`, the hosted service);
- invalid and `isDevelopment`: register `DisabledEmailQueue` (an `IEmailQueue` that discards and logs at debug without any value), register no sender and no hosted service, and log one start-up warning with the failure messages of the validator (they name keys only);
- invalid and not Development: register through `AddValidatedSettings` as today, so the API stops at start with the key's name.

### D6. API wiring and removal (FR-003, FR-009, FR-010)
- `GenerateLoginCodeCommandHandler` takes `IEmailQueue` in place of `IProducer<SendEmailRequest>`; text building is untouched.
- `AddEmail(configuration, isDevelopment)` is called in `ApiServiceCollectionExtensions.cs` next to `AddKeepAlive`. It registers the validated settings, the queue (singleton, also as the reader the job needs), the sender and the hosted service, or the disabled queue in Development (D5).
- Removed: `Applications/LetsTalk.Server.EmailService` (project, entries in `LetsTalk.Server.sln` and `LetsTalk.Server.Apps.slnf`, the `EmailService` line in `RunAll.ps1`); `SendEmailRequest` (and `SendEmailRequestConsumer`); the `SendEmailRequest` producer lines in `CoreServiceCollectionExtensions` (SQS entity name, Kafka producer); `TopicSettings.SendEmailRequest`, `QueueSettings.SendEmailRequest`, their lookups in `ConfigurationHelper` and the `Topics`/`Queues` entries in the API's `appsettings.json`; the test configuration keys `Topics:SendEmailRequest` in the four API test files (and the API tests gain the `EmailService:*` keys, because the API now validates them).
- Documents: `CLAUDE.md` (services list), `README.md` (diagram node and the microservices table), the constitution (T501), and the notes of specs 001, 002 and 005 stay as history (they describe what was built then).

### D7. Time
`TimeProvider` is injected into the job so that tests drive the retry waits without waiting (the pattern of spec 004 T411: tests call `ExecuteAsync` through a small subclass).

## Risks
- **Lost email on a stop or crash** (spec, Known trade-off): accepted by the owner. Mitigation: retries only.
- **API fails to start where the mail secrets are not set** (outside Development): intended (AS4.2). `deployment.md` says the `Email__*` values must be on the API.
- **Renamed section**: a deployment or a shell that still has `EmailService__*` values fails at start outside Development (the new keys are empty) and silently disables emails in Development. The start-up message names the `Email:*` keys, and `deployment.md` and `README.md` give the new names.
- **Development without mail settings delivers no code**: emails are disabled by design (FR-012); locally the owner reads the code from the Redis cache. Real mail needs the `LetsTalk__Email__*` variables.
- **A slow mail server holds the single reader**: one email at a time means one slow send delays the rest, up to the 30 second attempt timeout times the attempts. Acceptable for one email per login; if it ever matters, the job gets several readers (out of scope).
- **Constitution amendment touches a ratified rule**: kept to its own small commit with the reason (T501).
