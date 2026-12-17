# Tasks: Email a user about a new message when they are not connected

**Inputs**: [spec.md](spec.md), [plan.md](plan.md).\
**Precondition**: specs 001 to 010 are merged (they are). The first commit holds the specification files only; no code before the owner approves it.\
**Conventions**: as in spec 010 (tests before code, `Method_WhenCondition_ShouldOutcome`, repeated literals as class-level `private const`; NUnit + Moq + FluentAssertions; persistence service tests as in `.github/instructions/persistence-service-tests.instructions.md`). `BE` = `backend/`.\
**Commit message prefix: `Offline email: `** (one line, no body, no attribution line).\
**One commit per phase**, made only when the owner approves, with the ticked `tasks.md` included. Stage files by explicit path, and check `git show --stat` straight after each commit.

## Phase 0 - Setup and specification
- [x] **T600** (committed as `9c8317a7`, approved by the owner 2026-12-16) Branch `011-offline-message-email` from `master`. Commit `spec.md`, `plan.md`, `tasks.md`, `quickstart.md` and `deployment.md`. Message: `Offline email: add the specification`.

## Phase 1 - A digest of unread chats (done, then replaced)
Committed as `abc43c22` with the owner's approval. The owner then decided (2026-12-16) on one email per chat showing the first unread message only, because `GetChatsAsync`, which this phase used, is heavy in every persistence provider. Phase 1b replaces the digest; what stays is the `Notification` field `RecipientEmail`, the handler's loop over the recipients and the "never throws" rule.
- [x] **T610** `UnreadDigestBuilderTests` (15 tests). Replaced by T615.
- [x] **T610a** Handler tests for the digest. Reworked by T615.
- [x] **T611** `UnreadChatSummary` and two fields in `Notification`. Reworked by T616.
- [x] **T612** `UnreadDigestBuilder`, `IUnreadDigestBuilder`, `UnreadDigest`, and the handler loop (sequential: the reads share the request's database context). Replaced by T616.
- [x] **T613** Checkpoint 1 (343 tests in `API.Core.Tests`, solution builds, `CheckWarnings.ps1` clean).

## Phase 1b - One email per chat: the data from the API
Tests first (persistence services mock the repositories):
- [x] **T614** (service tests in the three providers, plus integration tests of the real query: EF in-memory, 5 tests; MongoDB with Mongo2Go, 5 tests; Cosmos DB 5 tests of the rule in the service) `GetUnreadCountAsync` service tests in `Persistence.EntityFramework.Services.Tests`, `Persistence.MongoDB.Services.Tests` and `Persistence.CosmosDB.Services.Tests`: the service decodes or passes the ids, calls its repository once and returns the count. (FR-011) [P]
- [x] **T615** (`OfflineEmailDataBuilderTests` 17 cases, handler tests reworked; all written first and red) Replace `UnreadDigestBuilderTests` by `OfflineEmailDataBuilderTests` (plan Test plan) and rework the handler tests: the notification carries `RecipientEmail` and `SenderName` from `IOfflineEmailDataBuilder`, a `null` result leaves both empty, the sender's copy gets nothing and the builder is not asked for the sender. (FR-005, FR-006, FR-008) [P]
Implementation:
- [x] **T616** (`GetUnreadCountAsync` in the contract; EF and MongoDB repository queries, Cosmos DB rule in the service; the MongoDB query needed a projection, because `ChatMessageStatus` has no `_id` property) `IChatAgnosticService.GetUnreadCountAsync`; in each provider the repository method (plan D2) and the service method. Remove `GetChatsAsync` from the builder's path.
- [x] **T617** (`OfflineEmailDataBuilder` and `OfflineEmailData` replace the digest types, which are deleted; `Notification` has `RecipientEmail` and `SenderName`) `IOfflineEmailDataBuilder`, `OfflineEmailDataBuilder` and `OfflineEmailData` replace the digest types; `Notification` loses `UnreadChats` and gets `SenderName`; remove `UnreadChatSummary`, `UnreadDigest`, `IUnreadDigestBuilder`, `UnreadDigestBuilder`; the handler passes the sender's id and fills the two fields.
- [x] **T618** (2026-12-16: the solution builds with 0 errors, all 25 test projects pass, `CheckWarnings.ps1` 0 warnings in 21 changed files; Q13 and Q14 are left to the owner) **Checkpoint 1b.** `dotnet build` and `dotnet test` of `BE/LetsTalk.Server.sln`; `backend/CheckWarnings.ps1`. The new queries cannot be tested without a database: the owner runs the quickstart rows Q13 and Q14 for the providers in use. Propose the commit; wait for approval.

## Phase 2 - Who is connected
Tests first:
- [x] **T621** (2 tests: an unknown account and an account whose last connection was removed give an empty set) Extend `ConnectionManagerTests`: an unknown account gives an empty set. [P]
- [x] **T622** (new `SocketPresenceTests`, 6 cases through real sockets on the in-memory server: accepted socket registered, two sockets of one account, closing one keeps the other, closing the last leaves none, two kinds of rejection register nothing; run 3 times without a failure; `GraphQLSocket` gained `CloseAsync`) GraphQL socket tests: an accepted socket is registered, a closed one removed, a rejected one never registered. [P]
Implementation:
- [x] **T623** (`NotificationService` lost its null handling, which the empty set made dead) `ConnectionManager` returns an empty set for an unknown account.
- [x] **T624** (a new id per socket is kept in `HttpContext.Items`; `OnCloseAsync` removes it) `AuthenticatedSocketInterceptor` registers the socket after validation and removes it in `OnCloseAsync`.
- [x] **T625** (2026-12-16: `Notifications.Tests` 58 pass, the whole solution builds with 0 errors and every test project passes, `CheckWarnings.ps1` result below) **Checkpoint 2.** Build and test `Notifications.Tests`; `CheckWarnings.ps1`. Propose the commit; wait for approval.

## Phase 3 - The email
Tests first:
- [x] **T630** (`NewMessageEmailBuilderTests`: including four emojis at the limit; one of my expectations was loose, `NotContain("b")` also matched the word "best" of the footer, and became `NotContain("bbb")`) `NewMessageEmailBuilderTests` (plan Test plan). [P]
- [x] **T631** (`OfflineMessageEmailerTests`: with a real `ConnectionManager`) `OfflineMessageEmailerTests`. [P]
- [x] **T632** (the consumer pushes only the payloads, never the `Notification`, so the two fields cannot reach clients and nothing needs clearing) `NotificationConsumerTests`: the message payload is delivered as before and then offered to the emailer; only message notifications reach the emailer. [P]
- [x] **T633** (the two that resolve every hosted service dispose the provider asynchronously, because MassTransit's hosted service is `IAsyncDisposable` only) Registration tests of Notifications gain the `Email:*` keys; add `AddNotificationsServices_ShouldRegisterTheEmailJob` and the Development case. [P]
Implementation:
- [x] **T634** (nine strings in `Localization.resx`; the designer class is written by hand; the builder escapes the five HTML characters itself, because `WebUtility.HtmlEncode` turns emojis into numeric entities) `Localization.resx` and `Localization.Designer.cs` in the Notifications project (plan D4), and `NewMessageEmailBuilder`.
- [x] **T635** (`IOfflineMessageEmailer` and `OfflineMessageEmailer`: skip without an address, without a message or with an open connection; never fails because of the email, except for cancellation) `OfflineMessageEmailer`.
- [x] **T636** (`AddEmail` and the emailer are registered in `AddNotificationsServices`; the Notifications project references the Email project; the delivery test of `SubscriptionTests` passes a do-nothing emailer) `NotificationConsumer` calls it after delivery; `AddNotificationsServices` calls `AddEmail`, registers the emailer; project reference to `LetsTalk.Server.Email`.
- [x] **T637** (2026-12-16: `Notifications.Tests` 97 pass, 39 of them new, the whole solution builds with 0 errors and every test project passes, `CheckWarnings.ps1` 0 warnings in 11 changed files) **Checkpoint 3.** `dotnet build` and `dotnet test` of `BE/LetsTalk.Server.sln`; `CheckWarnings.ps1`. Propose the commit; wait for approval.

## Phase 4 - Documentation and final check
- [x] **T640** (README: the Notifications row and the mail row of the secrets table; CLAUDE.md: the Notifications bullet, the `Email` sentence and a new section "Email about a missed message") Update `README.md` (secrets table, Notifications row), `CLAUDE.md` (Notifications bullet, `Email` sentence).
- [x] **T643** (12 new test cases: the link in both parts, escaping in the attribute, seven values that give no link, the emailer with and without the address, the setting read by the registration) Tests first (the owner asked for the link, 2026-12-16): `NewMessageEmailBuilderTests` and `OfflineMessageEmailerTests` for the link to the app (plan D4). [P]
- [x] **T644** (2026-12-16: the link had been written into the plain-text template by mistake, so both frames now take the line as a third argument; `Notifications.Tests` 109 pass, solution builds, `CheckWarnings.ps1` 0 warnings in 8 files; one full run failed once and could not be reproduced in 5 more full runs and 24 runs of the timing-sensitive projects) `Frontend` in `ApplicationUrlSettings`; `Configure<ApplicationUrlSettings>` and `ApplicationUrls:Frontend` in the Notifications `appsettings.json`; the four wording resources and the new argument of both frames; the builder and the emailer. Move the key out of the API's `appsettings.json`, which does not read it. (T643)
- [x] **T641** (2026-12-17: the owner ran Q1 to Q15 and all passed) The owner runs the rows of `quickstart.md` and reports; record the results here.
- [x] **T642** (2026-12-17: the last full build and test run is the one of T644, 0 errors and every test project passing; the search for leftovers of the digest design found only the history in the specs) **Checkpoint 4.** Full solution build and test; search the repository for leftovers; propose the commit; wait for approval.
