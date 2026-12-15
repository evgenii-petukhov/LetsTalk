# Tasks: Send sign-in emails from a background job in the API

**Inputs**: [spec.md](spec.md), [plan.md](plan.md).\
**Precondition**: specs 001 to 009 are merged (they are). The first commit holds the three specification files only; no code before the owner approves it.\
**Conventions**: as in specs 001 to 009 (tests before code, `Method_WhenCondition_ShouldOutcome`, repeated literals as class-level `private const`; NUnit + Moq + FluentAssertions). `BE` = `backend/`.\
**Commit message prefix: `Email job: `** (one line, no body, no attribution line; for example `Email job: add the queue and the background sender`). The constitution commit uses the prefix `Constitution: `.\
**One commit per phase**, made only when the owner approves, with the ticked `tasks.md` included. Stage files by explicit path. Check `git diff` of every `appsettings.json` before staging it.

## Phase 0 - Setup and specification
- [ ] **T500** Branch `010-email-background-job` from `master` (done: the working tree was clean). Commit `spec.md`, `plan.md` and `tasks.md` and wait for the owner's approval before T501. Message: `Email job: add the specification`.

## Phase 1 - Constitution
- [ ] **T501** Amend `.specify/memory/constitution.md` principle 3 as in the plan's Constitution Check (services stay separate where they have their own state, scaling or security boundary; a stateless job with one caller is a background job of the caller), and bump the version to 1.3.0 with the date and the reason. Own commit, message `Constitution: allow a stateless single-caller job to run inside its caller (spec 010)`. **Checkpoint 0.**

## Phase 2 - Email library
Tests first, in the new `BE/Infrastructure/LetsTalk.Server.Email.Tests`, with `FakeTimeProvider` (`Microsoft.Extensions.TimeProvider.Testing`) and a fake `IEmailSender`:
- [ ] **T510** `ChannelEmailQueueTests`: `EnqueueAsync_WhenRoom_ShouldCompleteWithoutSending`; `EnqueueAsync_WhenFull_ShouldThrowEmailQueueFullException`; `EnqueueAsync_ShouldKeepTheOrder`. (FR-001, FR-005) [P]
- [ ] **T511** `EmailBackgroundServiceTests`: `ExecuteAsync_WhenMessageQueued_ShouldSendItOnce`; `..._WhenFirstAttemptFails_ShouldRetryAfterTheDelay`; `..._WhenDelayGrows_ShouldDoubleBetweenAttempts`; `..._WhenAllAttemptsFail_ShouldLogErrorAndSendTheNext`; `..._WhenOneAttemptHangs_ShouldCancelItAfterTheTimeout`; `..._WhenFails_ShouldNotLogTheAddressOrTheBody`; `..._WhenSucceeds_ShouldLogOneInformationLineWithoutTheAddress`; `..._WhenStoppedWhileIdle_ShouldEndQuickly`; `..._WhenStoppedDuringARetryWait_ShouldEndWithoutSending`. Use the `ExecuteAsync` test subclass of spec 004 T411 and run the class three times to check for flakiness. (FR-004, FR-006, FR-007, FR-008, AS2.1 to AS2.3, AS3.1) [P]
- [ ] **T512** `EmailSettingsValidatorTests` (renamed from the `EmailService_*` cases of `RequiredSecretsValidatorTests`; messages now read `Email:<key> must be set.`) (in `Configuration.Tests`, next to `RequiredSecretsValidatorTests`): defaults of the three new properties; each range, naming only the key; the six old keys unchanged. (FR-004, FR-005, FR-009) [P]
- [ ] **T513** `EmailRegistrationTests`: `AddEmail_ShouldRegisterTheQueueTheSenderAndTheHostedService`; `AddEmail_WhenASettingIsMissingOutsideDevelopment_ShouldFailValidationWithoutShowingValues`; `AddEmail_WhenASettingIsMissingInDevelopment_ShouldRegisterTheDisabledQueueAndNoJob`; `AddEmail_WhenDisabled_ShouldWarnOnceWithKeyNamesOnly`; and `DisabledEmailQueueTests`: `EnqueueAsync_ShouldSucceedAndSendNothing`. (FR-009, FR-012, AS4.2, AS4.3) [P]
- [ ] **T514** `MailKitEmailSenderTests`: only what needs no mail server (building the message: sender, recipient, subject, both bodies). The connection itself is covered by quickstart rows, because the test run has no mail server. (FR-002) [P]

Implementation:
- [ ] **T515** Create `LetsTalk.Server.Email` and its test project, add both to `LetsTalk.Server.sln` by hand (`dotnet sln add` refused in spec 004 T413). `EmailMessage`, `IEmailQueue`, `EmailQueueFullException`, `IEmailSender`, `MailKitEmailSender` (logic moved from `DefaultEmailService`), `ChannelEmailQueue`, `DisabledEmailQueue`. (T510, T513, T514; plan D1 to D3, D5)
- [ ] **T516** `EmailBackgroundService` (plan D4; log messages through `[LoggerMessage]` as in `KeepAliveService`). (T511)
- [ ] **T517** Rename `EmailServiceSettings` to `EmailSettings` and `EmailServiceSettingsValidator` to `EmailSettingsValidator` (section `Email`); add the three new properties and their ranges. (T512; plan D5)
- [ ] **T518** `EmailServiceCollectionExtensions.AddEmail(configuration, environment)` with the Development fallback of plan D5 (check how `ApiServiceCollectionExtensions` already gets the environment). (T513; plan D5, D6)
- [ ] **T519** `dotnet build` and `dotnet test` of the new and the configuration projects; `backend/CheckWarnings.ps1` for the changed files. **Checkpoint 1.** Propose the commit message and file list; wait for approval.

## Phase 3 - Hand-off in the API
Tests first:
- [ ] **T520** Rework `GenerateLoginCodeCommandHandlerTests` for `IEmailQueue` (same cases as today, now against the queue mock, including: no enqueue when no code was created; a full queue lets `EmailQueueFullException` reach the caller). Check how the existing exception middleware answers an unexpected exception for FR-005, and decide whether `API.Core` may reference `LetsTalk.Server.Email` or the contract moves (plan D1). (FR-002, FR-003, FR-005) [P]
- [ ] **T521** In `API.Tests` (the four registration test files): replace the `Topics:SendEmailRequest` key with the `Email:*` keys (or run them in Development, where the keys are optional); add `AddApiServices_ShouldRegisterTheEmailJob` and `AddApiServices_WhenInDevelopmentWithoutMailSettings_ShouldStart` next to the keep-alive registration test. (FR-009, FR-012) [P]

Implementation:
- [ ] **T522** `GenerateLoginCodeCommandHandler` uses `IEmailQueue`. (T520)
- [ ] **T523** Call `AddEmail(configuration, environment)` in `ApiServiceCollectionExtensions.cs` and add the project reference to the API and `API.Core`. (T521; plan D6)
- [ ] **T524** `dotnet build` and `dotnet test` of `BE/LetsTalk.Server.sln`; `CheckWarnings.ps1`. **Checkpoint 2.** The broker producer for the email still exists at this point and is unused; Phase 4 removes it. Propose the commit message and file list; wait for approval.

## Phase 4 - Remove the Email service
- [ ] **T530** Delete `Applications/LetsTalk.Server.EmailService`; remove it from `LetsTalk.Server.sln`, `LetsTalk.Server.Apps.slnf` and `RunAll.ps1` (the `$services` list).
- [ ] **T531** Delete `SendEmailRequest`; remove the producer lines in `CoreServiceCollectionExtensions`; remove `SendEmailRequest` from `TopicSettings`, `QueueSettings`, `ConfigurationHelper` and the API's `appsettings.json`; update tests that name them (grep `SendEmailRequest` and `EmailService` over `backend/` must find nothing but the history in `specs/`; the settings are now `EmailSettings`).
- [ ] **T532** Documents: `CLAUDE.md` (the `EmailService` bullet becomes one sentence about the background job in the `Infrastructure/` line), `README.md` (diagram node and edge, the microservices table, the secrets paragraph: `Email__Password` and the other `Email__*` keys replace `EmailService__*`; add the row `LetsTalk__Email__*` to the secrets table).
- [ ] **T533** Full `dotnet build` and `dotnet test` of the solution; `CheckWarnings.ps1`. **Checkpoint 3.** Propose the commit message and file list; wait for approval.

## Phase 5 - Deployment notes and verification
- [ ] **T540** Write a short `deployment.md`: the section is renamed, so the six values are set again as `Email__*` (the old `EmailService__*` names are not read) and they belong to the API; the old Email service, its broker topic and queue can be deleted (no order, everything is deployed at once); the three new optional settings and their defaults; that outside Development the API fails to start without the six required keys and in Development it starts with emails disabled; what is lost on a stop or crash (the trade-off); how to read the result in the log.
- [ ] **T541** Write `quickstart.md` for SC-002 (Q1 the email arrives with no Email service running; Q2 a slow mail server does not slow the request; Q3 a mail server that fails once is retried; Q4 a mail server that always fails gives the error log and the next email goes; Q5 a missing setting outside Development stops the API with the key's name and no value; Q6 in Development without settings the API starts and logs the warning), run it with the owner and record the results.
- [ ] **T542** Final `dotnet test BE/LetsTalk.Server.sln`. **Checkpoint 4.** Propose the commit message and file list; wait for approval.

## Dependencies
T510 to T514 can run in parallel; T515 needs T510 and T514; T516 needs T511; T517 needs T512; T518 needs T513 and T515 to T517. Phase 3 needs Phase 2; T520 and T521 can run in parallel; T522 and T523 need them. Phase 4 needs Phase 3. Phase 5 needs Phase 4. T501 may be committed any time after T500 and must be before the first code commit.
