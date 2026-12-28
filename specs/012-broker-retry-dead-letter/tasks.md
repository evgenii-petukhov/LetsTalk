# Tasks: Retry, dead letter topics and safe repeats

**Inputs**: [spec.md](spec.md), [plan.md](plan.md).\
**Precondition**: specs 001 to 011 are merged. The first commit holds the specification files only; no code before the owner approves it.\
**Conventions**: tests before code, `Method_WhenCondition_ShouldOutcome`, repeated literals as class-level `private const`; NUnit + Moq + FluentAssertions; persistence service tests as in `.github/instructions/persistence-service-tests.instructions.md`. `BE` = `backend/`.\
**Commit message prefix: `Broker retry: `** (one line, no body, no attribution line).\
**One commit per phase**, made only when the owner approves, with the ticked `tasks.md` included.

The safe-repeat phases come before retry, because retry makes repeats more frequent.

## Phase 0 - Setup and specification
- [x] **T700** (approved by the owner 2026-12-28) Branch `012-broker-retry-dead-letter` from `master`. Commit `spec.md`, `plan.md`, `tasks.md`, `quickstart.md`, `deployment.md`. Message: `Broker retry: add the specification`.

## Phase 1 - Repeated messages are harmless
- [x] **T701** Service tests for `GetImagePreviewAsync` in the three providers. (FR-010) [P]
- [x] **T702** `SetImagePreviewCommandHandler` tests: first report, repeat with another file, repeat with the same file. (FR-010 to FR-012) [P]
- [x] **T703** `GetImagePreviewAsync` in the contract, repositories and services; change the handler (plan D4).
- [x] **T704** Tests for a repeated `SetLinkPreview` and for deleting a missing file. (FR-013) [P] (local storage only, through the consumer run twice; see plan D5)
- [x] **T705** `signalr-handler.service.spec.ts`, then the change of plan D6. (FR-014)
- [x] **T706** **Checkpoint 1.** `dotnet build` and `dotnet test` of `BE/LetsTalk.Server.sln`; `backend/CheckWarnings.ps1`; `npm run test:run` and `npm run lint` in `frontend/`. Propose the commit; wait for approval. (2026-12-28: all back-end and 863 front-end tests pass, `CheckWarnings.ps1` clean; lint reports 17 errors, all in files this phase does not touch.)

## Phase 2 - Commit per message and retry
- [x] **T710** Tests: `ConsumerRetrySettingsValidator`, retry count on a consumer, registration tests of the four services. (FR-001 to FR-003, FR-009)
- [x] **T711** Spike: confirm what the Kafka error context gives (plan D2); update the plan if it differs. (2026-12-28, from the MassTransit source, no broker: the key is not available; plan D2 updated.)
- [x] **T712** Project `LetsTalk.Server.Messaging`, settings, validator, `UseConsumerRetry`, `UseCommitPerMessage`, retry log; add to the solution.
- [x] **T713** Use them in the four services (Kafka and SQS); `appsettings.json` of Notifications gets `[1, 1, 1]`.
- [x] **T714** **Checkpoint 2.** Build, test, `CheckWarnings.ps1`. Propose the commit; wait for approval. (2026-12-28: build and all 26 test projects pass, `CheckWarnings.ps1` clean; no run against a broker.)

## Phase 3 - Dead letter topics
- [x] **T720** `DeadLetterFilter` tests. (FR-004 to FR-007)
- [x] **T721** `DeadLetterFilter` and `UseDeadLetterTopic`.
- [x] **T722** Use it for image resize, link preview and picture removal (Kafka only).
- [x] **T723** **Checkpoint 3.** Build, test, `CheckWarnings.ps1`. Propose the commit; wait for approval. (2026-12-28: build and all 26 test projects pass, `CheckWarnings.ps1` clean.)

## Phase 4 - Documentation and final check
- [x] **T730** `README.md` and `CLAUDE.md`: retry, dead letter topics, safe-repeat rule for new consumers.
- [ ] **T731** The owner runs `quickstart.md`; record the results.
- [x] **T732** **Checkpoint 4.** Full build and test; propose the commit; wait for approval. (2026-12-28: build with 0 errors, 1755 back-end tests in 26 projects pass in three runs, 863 front-end tests pass. T731 is still open. The first run found a race in the dead letter filter on stop, fixed with a test.)
