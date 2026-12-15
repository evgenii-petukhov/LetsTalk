# Tasks: Chat access checks and non-guessable identifiers

**Inputs**: [spec.md](spec.md), [plan.md](plan.md), [research.md](research.md), [quickstart.md](quickstart.md),
[deployment.md](deployment.md).\
**Precondition**: `master` includes specs 001 to 007.\
**Conventions**: tests before code, `Method_WhenCondition_ShouldOutcome`, repeated literals as class-level
`private const`; NUnit + Moq + FluentAssertions. `BE` = `backend/`.\
**Commit message prefix: `Access: `** (one line).\
**One commit per phase**, only when the owner approves, with the ticked `tasks.md`. Stage files by explicit path.
Run `BE/CheckWarnings.ps1` before reporting a phase.

## Phase 0 - Setup
- [x] **T800** Branch `008-chat-access-opaque-ids` from `master`; confirm the spec files are committed in their own
  commit before any code.

## Phase 1 - Members only (US1)
Tests first:
- [x] **T801** [P] `MessageEntityFrameworkServiceTests`, `MessageMongoDBServiceTests`, `MessageCosmosDBServiceTests`:
  `GetSenderId_WhenMessageIsInChat_ShouldReturnSender`, `..._WhenMessageIsInAnotherChat_ShouldReturnNull`,
  `..._WhenIdIsMalformed_ShouldReturnNull`; for MongoDB the malformed cases, also of `IsAccountChatMember`, run
  against the real repository in the integration tests (Cosmos DB has no such tests). (D1, D2)
- [x] **T802** [P] `API.Core.Tests`: for `CreateMessage`, `ReadMessage`, `StartOutgoingCall`, `HandleIncomingCall`,
  `LogConnectionEstablished`, `LogRtcError`: a non-member is refused and nothing is stored, published or tracked; a
  member succeeds; for `ReadMessage` also a message of another chat. Update the existing tests that expect the old
  rule. (FR-001 to FR-003)

Implementation:
- [x] **T803** `GetSenderIdAsync` in the abstraction, the three services and their repositories. (T801; D2)
- [x] **T804** The checks of D1 in the handlers and validators. (T802)
- [x] **T805** `dotnet build`, `dotnet test BE/LetsTalk.Server.sln`, `CheckWarnings.ps1`. **Checkpoint 1.** Propose the
  commit; wait.

## Phase 2 - Preview reports (US2)
Tests first:
- [x] **T810** [P] `Authentication.Tests`: a background token carries the claim, an access token does not, a refreshed
  access token does not. (D3)
- [x] **T811** [P] `API.Middleware.Tests`: a request is marked as background only for a validated token with the claim;
  a token that is not a readable JWT does not throw. (D3)
- [x] **T812** [P] `API.Tests`: both preview routes answer 403 to a user's own token (cookie and header) and 200 to a
  background token. (FR-004)
- [x] **T813** [P] `API.Core.Tests`: both Set handlers refuse a user who did not post the message, and a message outside
  the chat; nothing is stored or published; the link handler's fallback does not swallow the refusal. (FR-005)

Implementation:
- [x] **T814** The claim: constants, `JwtStorageService`, `IJwtCacheService` and both cache services,
  `JwtTokenGrpcService`. (T810)
- [x] **T815** `JwtMiddleware`, `[BackgroundCredentialOnly]`, the user id in the two commands, the handler checks.
  (T811 to T813; D3, D4)
- [x] **T816** Build, all tests, `CheckWarnings.ps1`. **Checkpoint 2.** Run quickstart Q2 with the owner. Propose the
  commit; wait.

## Phase 3 - Identifiers (US3, US4)
Tests first:
- [x] **T820** [P] `EntityIdCodecTests`: round trip (1, `int.MaxValue`); known value pinned; kinds differ; another
  secret fails; number, random GUID, upper case, braces, empty and `null` fail; parallel use is correct. (FR-007,
  FR-008)
- [x] **T821** [P] `Configuration.Tests`: validator (missing, short, valid; message names `EntityIds:Key`). (FR-009)
- [x] **T822** [P] `EntityFramework.Services.Tests`: update all service tests to GUID ids through a real codec; add the
  "undecodable id" cases of D7 and the all-profiles test. (FR-006, AS3.3)
- [x] **T823** [P] `IAccountIdFormat` tests per provider; `JwtMiddleware` tests: old-form id in a cookie (deleted, not
  signed in) and in a header (401). (FR-010)
- [x] **T824** [P] `API.Tests` registration: MySQL mode without the key stops at start and names it; MongoDB and Cosmos
  DB modes need none (the setting is registered on the MySQL path only; not tested, their registration needs a live
  database); add the key to the existing MySQL registration tests. (AS4.2)

Implementation:
- [x] **T825** `EntityKind`, `EntityIdCodec`, `EntityIdSettings`, the validator, the registration. (T820, T821, T824)
- [x] **T826** The EF services, value converters and profiles; remove the unused `Domain.Message` map. (T822; D7)
- [x] **T827** `IAccountIdFormat` and its use in `JwtMiddleware`. (T823; D8)
- [x] **T828** Build, all tests, `CheckWarnings.ps1`; `git status` shows no migration, schema or generated client
  change. **Checkpoint 3.** Propose the commit; wait.

## Phase 4 - Finish
- [ ] **T830** `CLAUDE.md`: `EntityIds:Key` (needed with `mysql`, set by `LetsTalk__EntityIds__Key`), the member rule
  and the background-only preview routes.
- [ ] **T831** Run [quickstart.md](quickstart.md) Q1 to Q5 with the owner and record the results. **Checkpoint 4.**
  Propose the commit; wait.
