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
- [ ] **T610** Extend `CreateMessageCommandHandlerTests`: the recipient's `Notification` has `RecipientEmail` and `UnreadChats` (every chat with unread messages, newest first, at most 10, each with the latest message) when the unread count of the chat is 1, and neither when it is more or 0; the sender's copy has neither; a member with an empty address has neither field set; the profile and the messages are read only when the count is 1. (FR-006, plan D1) [P]
Implementation:
- [ ] **T611** Add `RecipientEmail` and `UnreadChats` to `Models.Kafka/Notification.cs`, and the `UnreadChatSummary` record. (plan D1)
- [ ] **T612** `CreateMessageCommandHandler` reads the unread counts through `IChatAgnosticService.GetChatsAsync`, the latest messages through `IMessageAgnosticService.GetPagedAsync` and the profiles through `IProfileAgnosticService`, and fills the fields. (T610)
- [ ] **T613** **Checkpoint 1.** `dotnet build` and `dotnet test` of `API.Core.Tests` and `API.Tests`; `backend/CheckWarnings.ps1` for the changed files. Propose the commit message and file list; wait for approval.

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
