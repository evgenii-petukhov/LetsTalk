# Tasks: Email a user about a new message when they are not connected

**Inputs**: [spec.md](spec.md), [plan.md](plan.md).\
**Precondition**: specs 001 to 010 are merged (they are). The first commit holds the specification files only; no code before the owner approves it.\
**Conventions**: as in spec 010 (tests before code, `Method_WhenCondition_ShouldOutcome`, repeated literals as class-level `private const`; NUnit + Moq + FluentAssertions). `BE` = `backend/`.\
**Commit message prefix: `Offline email: `** (one line, no body, no attribution line).\
**One commit per phase**, made only when the owner approves, with the ticked `tasks.md` included. Stage files by explicit path, and check `git show --stat` straight after each commit.

## Phase 0 - Setup and specification
- [x] **T600** (committed with the owner's approval, 2026-12-16) Branch `011-offline-message-email` from `master` (done). Commit `spec.md`, `plan.md`, `tasks.md`, `quickstart.md` and `deployment.md` and wait for the owner's approval before T610. Message: `Offline email: add the specification`.

## Phase 1 - The API supplies the data
Tests first:
- [x] **T610** (15 tests in the new `UnreadDigestBuilderTests`, written first and red; two expectations of mine were corrected: names are trimmed one by one and joined by one space, and the chat that triggers the email is the newest) Add `UnreadDigestBuilderTests` (new, plan D1): `BuildAsync` returns an `UnreadDigest` with `RecipientEmail` and `Chats` (every chat with unread messages, newest first, at most 10, each with the latest message, its sender's name, the picture flag and the unread count) when the unread count of the chat is 1; returns `null` when the count is more than 1 or 0, when the chat is not in the list, or when the profile has no address; reads the profile and the messages only when the count is 1; reads each distinct sender's profile once; returns `null` and logs the exception type only (no address, name or text) when a read fails, but lets cancellation through. (FR-006, plan D1) [P]
- [x] **T610a** (2 new handler tests: the digest goes to the recipient only, a `null` result leaves both fields empty) Extend `CreateMessageCommandHandlerTests`: for a member other than the sender the notification carries `RecipientEmail` and `UnreadChats` from `IUnreadDigestBuilder`; a `null` result leaves both empty; the sender's copy gets neither and the builder is not called for the sender. (FR-006, plan D1) [P]
Implementation:
- [x] **T611** (`UnreadChatSummary` in `Models.Kafka`, two fields in `Notification`) Add `RecipientEmail` and `UnreadChats` to `Models.Kafka/Notification.cs`, and the `UnreadChatSummary` record. (plan D1)
- [x] **T612** (`UnreadDigestBuilder` never throws and logs the exception type only, FR-008; the handler asks for the recipients one after the other because the reads share the request's database context; `UnreadDigest` lives in `API.Core/Models`) `IUnreadDigestBuilder` and `UnreadDigestBuilder` (registered in `CoreServiceCollectionExtensions`) read the unread counts through `IChatAgnosticService.GetChatsAsync`, the latest messages through `IMessageAgnosticService.GetPagedAsync` and the profiles through `IProfileAgnosticService`, and fill the digest. `CreateMessageCommandHandler` calls the builder for each member other than the sender and fills the two fields. (T610, T610a)
- [x] **T613** (2026-12-16: `API.Core.Tests` 343 pass; the whole solution builds with 0 errors and every test project passes; `CheckWarnings.ps1` 0 warnings in 9 changed files) **Checkpoint 1.** `dotnet build` and `dotnet test` of `API.Core.Tests` and `API.Tests`; `backend/CheckWarnings.ps1` for the changed files. Propose the commit message and file list; wait for approval.

## Phase 2 - Who is connected
Tests first:
- [ ] **T621** Extend `ConnectionManagerTests`: an unknown account gives an empty set. [P]
- [ ] **T622** GraphQL socket tests: an accepted socket is registered, a closed one removed, a rejected one never registered. [P]
Implementation:
- [ ] **T623** `ConnectionManager` returns an empty set for an unknown account.
- [ ] **T624** `AuthenticatedSocketInterceptor` registers the socket after validation and removes it in `OnCloseAsync`.
- [ ] **T625** **Checkpoint 2.** Build and test `Notifications.Tests`; `CheckWarnings.ps1`. Propose the commit; wait for approval.

## Phase 3 - The email
Tests first:
- [ ] **T630** `NewMessageEmailBuilderTests` (plan Test plan). [P]
- [ ] **T631** `OfflineMessageEmailerTests`. [P]
- [ ] **T632** `NotificationConsumerTests`: fields cleared before delivery; only message notifications reach the emailer. [P]
- [ ] **T633** Registration tests of Notifications gain the `Email:*` keys; add `AddNotificationsServices_ShouldRegisterTheEmailJob` and the Development case. [P]
Implementation:
- [ ] **T634** `Localization.resx` and `Localization.Designer.cs` in the Notifications project (plan D4), and `NewMessageEmailBuilder`.
- [ ] **T635** `OfflineMessageEmailer`.
- [ ] **T636** `NotificationConsumer` calls it after delivery; `AddNotificationsServices` calls `AddEmail`, registers the emailer; project reference to `LetsTalk.Server.Email`.
- [ ] **T637** **Checkpoint 3.** `dotnet build` and `dotnet test` of `BE/LetsTalk.Server.sln`; `CheckWarnings.ps1`. Propose the commit; wait for approval.

## Phase 4 - Documentation and final check
- [ ] **T640** Update `README.md` (secrets table, Notifications row), `CLAUDE.md` (Notifications bullet, `Email` sentence).
- [ ] **T641** The owner runs the rows of `quickstart.md` and reports; record the results here.
- [ ] **T642** **Checkpoint 4.** Full solution build and test; search the repository for leftovers; propose the commit; wait for approval.
