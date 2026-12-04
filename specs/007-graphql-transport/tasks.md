# Tasks: GraphQL as a second communication mode

**Inputs**: [spec.md](spec.md), [plan.md](plan.md), [research.md](research.md), [contracts/schema.md](contracts/schema.md).\
**Conventions**: tests before code, `Method_WhenCondition_ShouldOutcome`, repeated literals as class-level `private const`; NUnit + Moq + FluentAssertions; vitest. `BE` = `backend/`, `FE` = `frontend/`.\
**Commit message prefix: `GraphQL: `**. One commit per phase, only when the owner approves, files staged by path. Run `backend/CheckWarnings.ps1` before reporting a back-end phase.

## Phase 0 - Setup
- [ ] **T700** Branch `007-graphql-transport` from `master`; commit the spec files alone.

## Phase 1 - API: queries
- [ ] **T710** Tests in `API.Tests`, running operations through the request executor with a mocked `IMediator`: each of the five queries sends the same query object as its controller; `messages` uses `MessagesPerPage`.
- [ ] **T711** Tests: no account id -> `UNAUTHENTICATED` and no command sent; each exception of D5 maps to its code; no stack trace outside Development; GET is refused; introspection refused outside Development; depth limit. (FR-007 to FR-010)
- [ ] **T712** Create `API.GraphQL.Types`; add Hot Chocolate; the query type, interceptor, error filter, registration; map `/graphql` after `UseJwtMiddleware`; update `sln` and Dockerfile. Check and set `Long`, limits and introspection (research, last paragraph).
- [ ] **T713** Test that a cookie POST from a foreign origin to `/graphql` gets 403 (AS3.2).
- [ ] **T714** Build, tests, warnings. **Checkpoint 1.**

## Phase 2 - Subscriptions
- [ ] **T720** Find the in-memory topic buffer size and full mode; write a test that a subscriber that does not read cannot block publishing; record the result in research.md and, if events can be dropped, tell the owner before going on.
- [ ] **T721** Tests in `Notifications.Tests`: each of the five payloads reaches both channels; a GraphQL subscriber of account A gets A's events only, in publishing order; two subscribers of one account both get them.
- [ ] **T722** Tests for the socket interceptor: cookie with allowed origin; cookie with foreign origin; invalid token; token in connection init; nothing; Authentication service unavailable. (FR-006)
- [ ] **T723** Implement the channel composite, subscription, interceptor, registration, `UseWebSockets`, `/graphql`; Dockerfile. `NotificationHub` and `NotificationConsumer` behaviour unchanged.
- [ ] **T724** Build, tests, warnings. **Checkpoint 2.**

## Phase 3 - API: mutations
- [ ] **T730** Tests: each of the eight mutations sends the same command as its controller, with the account id from the context; the three validated ones reject what the REST validators reject.
- [ ] **T731** Implement the mutation type and inputs.
- [ ] **T732** Build, tests, warnings. **Checkpoint 3.**

## Phase 4 - Contract files and code generation
- [ ] **T740** Snapshot tests: each host's schema equals its file in `schemas/`.
- [ ] **T741** Add the schema export command to both hosts; export; confirm `RunAll.ps1` start is unaffected.
- [ ] **T742** `FE`: install GraphQL Code Generator, write the operation documents, `codegen.ts`, `npm run codegen`; exclude generated files from lint; `Long` is `number`.
- [ ] **T743** Tests, `npm run build`. **Checkpoint 4.**

## Phase 5 - Angular: requests
- [ ] **T750** Specs for the GraphQL HTTP client: sends credentials; renews and repeats once on `UNAUTHENTICATED` and on 401; refused renewal; error code to `status`. (D12)
- [ ] **T751** Specs for `GraphqlApiService`: 13 methods call GraphQL, session methods call REST, `null` becomes `undefined`, no method of `ApiService` is forgotten.
- [ ] **T752** Implement; `apiMode` in the environments; the provider.
- [ ] **T753** `npm run test:run`, lint, build. **Checkpoint 5.**

## Phase 6 - Angular: notifications
- [ ] **T760** Specs for `GraphqlNotificationsService`: each `__typename` reaches its handler; reconnect and renewal as D13; stops on session loss; `init` twice connects once.
- [ ] **T761** Add `graphql-ws`; `NotificationsTransport`; implement; `SignalrService` implements the abstraction; provider.
- [ ] **T762** `npm run test:run`, lint, build. **Checkpoint 6.**

## Phase 7 - Documents and verification
- [ ] **T770** `CLAUDE.md`: GraphQL endpoints, mode switch, `npm run codegen`, schema export. `README.md`: remove the "not implemented yet" note and "(planned)", update the diagram, its paragraph and the services table. Constitution principle 8: remove the "until spec 007 is implemented" line (own commit), and the matching words in `CLAUDE.md`.
- [ ] **T771** `deployment.md`: WebSockets on the notifications host for `/graphql`, release order (back end first), rollback (build the app in REST mode).
- [ ] **T772** Run `quickstart.md` in both modes and record the results. **Checkpoint 7.**
