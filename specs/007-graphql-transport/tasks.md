# Tasks: GraphQL as a second communication mode

**Inputs**: [spec.md](spec.md), [plan.md](plan.md), [research.md](research.md), [contracts/schema.md](contracts/schema.md).\
**Conventions**: tests before code, `Method_WhenCondition_ShouldOutcome`, repeated literals as class-level `private const`; NUnit + Moq + FluentAssertions; vitest. `BE` = `backend/`, `FE` = `frontend/`.\
**Commit message prefix: `GraphQL: `**. One commit per phase, only when the owner approves, files staged by path. Run `backend/CheckWarnings.ps1` before reporting a back-end phase.

## Phase 0 - Setup
- [x] **T700** Branch `007-graphql-transport` from `master`; commit the spec files alone.

## Phase 1 - API: queries
- [x] **T709** Tests, then `Features:ApiMode` in `FeaturesSettings`, its validation and the API's `appsettings.json`: absent means `rest`; case ignored; an unknown value stops the service. (FR-013, D15)
- [x] **T710** Tests in `API.Tests`, running operations through the request executor with a mocked `IMediator`: each of the five queries sends the same query object as its controller; `messages` uses `MessagesPerPage`.
- [x] **T711** Tests: no account id -> `UNAUTHENTICATED` and no command sent; each exception of D5 maps to its code; no stack trace outside Development; GET is refused; introspection refused outside Development; depth limit. (FR-007 to FR-010)
- [x] **T715** Tests, then implement: `/graphql` is served only in GraphQL mode. (FR-014)
- [x] **T712** Create `API.GraphQL.Types`; add Hot Chocolate; the query type, interceptor, error filter, registration; map `/graphql` after `UseJwtMiddleware`; update `sln` (the Dockerfiles copy the whole folder, so a new project needs no line there). Check and set `Long`, limits and introspection (research, last paragraph).
- [x] **T713** Test that a cookie POST from a foreign origin to `/graphql` gets 403 (AS3.2).
- [x] **T714** Build, tests, warnings. **Checkpoint 1.**

## Phase 2 - Subscriptions
- [x] **T720** Find the in-memory topic buffer size and full mode; write a test that a subscriber that does not read cannot block publishing; record the result in research.md and, if events can be dropped, tell the owner before going on.
- [x] **T721** Tests in `Notifications.Tests`: the mode picks the channel and the mapped endpoint (FR-014); each of the five payloads reaches it; a GraphQL subscriber of account A gets A's events only, in publishing order; two subscribers of one account both get them.
- [x] **T722** Tests for the socket interceptor: cookie with allowed origin; cookie with foreign origin; invalid token; token in connection init; nothing; Authentication service unavailable. (FR-006)
- [x] **T723** Add `Features:ApiMode` to `appsettings.json`; implement the GraphQL channel, subscription, interceptor, registration, `UseWebSockets`, the endpoint at `/notifications`. `NotificationHub` and `NotificationConsumer` behaviour unchanged in REST mode.
- [x] **T725** Rename the hub path `/messagehub` to `/notifications`: `Notifications/Program.cs`, `services.notifications.url` in both environment files, the exclusion in `frontend/src/web.config` (checked: not needed, the hub is on another host, so the line is removed). Back end and app in one commit, so development keeps working. Run the `SignalrService` specs. (FR-015)
- [x] **T724** Build, tests, warnings. **Checkpoint 2.**

## Phase 3 - API: mutations
- [x] **T730** Tests: each of the eight mutations sends the same command as its controller, with the account id from the context; the three validated ones reject what the REST validators reject.
- [x] **T731** Implement the mutation type and inputs.
- [x] **T733** Tests, then implement: in GraphQL mode the 13 mirrored REST actions are removed and the 6 exceptions stay; every action is one or the other. Last, so REST is not switched off before GraphQL is complete. (FR-014, D15)
- [x] **T732** Build, tests, warnings. **Checkpoint 3.**

## Phase 4 - Contract files and code generation
- [x] **T740** Snapshot tests: each host's schema equals its file in `schemas/`.
- [x] **T741** Add the schema export command to both hosts; export; confirm `RunAll.ps1` start is unaffected.
- [x] **T742** `FE`: install GraphQL Code Generator, write the operation documents, `codegen.ts`, `npm run codegen`; exclude generated files from lint; `Long` is `number`.
- [x] **T743** Tests, `npm run build`. **Checkpoint 4.**

## Phase 5 - Angular: requests
- [x] **T750** Specs for the GraphQL HTTP client: sends credentials; renews and repeats once on `UNAUTHENTICATED` and on 401; refused renewal; error code to `status`. (D12)
- [x] **T751** Specs for `GraphqlApiService`: 13 methods call GraphQL, session methods call REST, `null` becomes `undefined`, no method of `ApiService` is forgotten.
- [x] **T752** Specs, then implement: an unknown `apiMode` fails at start; `apiMode` in the environments (`{{apiMode}}` in `environment.prod.ts`); the provider. Check that the placeholder survives `npm run build`. (D11, FR-011)
- [x] **T753** `npm run test:run`, lint, build. **Checkpoint 5.**

## Phase 6 - Angular: notifications
- [x] **T760** Specs for `GraphqlNotificationsService`: each `__typename` reaches its handler; reconnect and renewal as D13; stops on session loss; `init` twice connects once.
- [x] **T761** Add `graphql-ws`; `NotificationsTransport`; implement; `SignalrService` implements the abstraction; provider.
- [x] **T762** `npm run test:run`, lint, build. **Checkpoint 6.**

## Phase 7 - Projects: operations, types, schema tool (FR-016, FR-017)
Refactoring: the API contract, both schema files and the generated TypeScript must not change. Branch `007-graphql-transport-code-duplicating`.
- [x] **T763** Branch `007-graphql-transport-code-duplicating` from `007-graphql-transport`; commit the spec changes alone.
- [ ] **T764** Tests in a new `API.Operations.Tests`, then `API.Operations.Abstractions` and `API.Operations` (D17): each of the 13 operations sends the same command as the controller does today, with the given account id; the three validated ones reject what the validators reject and send nothing; `MessagesPerPage` is used. Then the controllers and `Query`/`Mutation` call the operations; a test per controller that each mirrored action calls its operation. REST status codes and error bodies unchanged (FR-012).
- [ ] **T765** Split `API.GraphQL.Types` into `Types.Shared`, `Types.API`, `Types.Notifications` (D2); move `Query`, `Mutation`, the inputs and the state key into `Types.API`, and `Query`, `Subscription`, the event union and the topics into `Types.Notifications` (D16), with `AddApiSchema` and `AddNotificationsSchema`; services through constructors. The schema snapshot tests pass unchanged; `Types.API` has no MediatR among its packages, also transitively.
- [ ] **T766** Create `GraphQL.Codegen` (D10): generic host, both named schemas, `RunWithGraphQLCommandsAsync`; check how the export handles two named schemas and what the tool does without a command (record in research 7). Remove the export code and `HotChocolate.AspNetCore.CommandLine` from both services. Export both files: no difference; `npm run codegen`: no difference. Update the export command in the snapshot tests' failure message.
- [ ] **T767** Check FR-016: `dotnet list package --include-transitive` of the API and of Notifications shows no `HotChocolate.AspNetCore.CommandLine`, and their publish folders hold no `*CommandLine*.dll`; `RunAll.ps1`'s publish step succeeds and does not publish the tool. Start both services in both modes once.
- [ ] **T768** Build, tests, warnings, Angular tests. **Checkpoint 7.**

## Phase 8 - Documents and verification
- [ ] **T770** `CLAUDE.md`: GraphQL endpoints, mode switch (`Features:ApiMode` and `apiMode`, which must agree; NSwag needs `rest`), `npm run codegen`, the schema export with `GraphQL.Codegen` (the command, and that it comes before `npm run codegen`). `README.md`: remove the "not implemented yet" note and "(planned)", describe `Features:ApiMode`, update the diagram, its paragraph and the services table. Constitution principle 8: remove the "until spec 007 is implemented" line (own commit), and the matching words in `CLAUDE.md`.
- [ ] **T771** `deployment.md`: WebSockets on the notifications host (`/notifications` in both modes, renamed from `/messagehub`: check the deployment script and proxy rules), the `{{apiMode}}` placeholder, the three settings that must agree, releasing back end and app together, rollback (set `rest` and build the app in REST mode).
- [ ] **T772** Run `quickstart.md` in both modes and record the results. **Checkpoint 8.**
