# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Overview

LetsTalk is an instant messenger (text, images, video calls). The repo holds a .NET 10 microservice back end and two front ends:

- `backend/` — .NET solution `LetsTalk.Server.sln`
- `frontend/` — Angular 21 + NgRx SPA (the original, production front end)
- `frontend-next/` — new Next.js (React 19, TanStack Query, Zustand) front end, work in progress (chat list, chat selection, messages with upward infinite scroll)
- `nswag/` — NSwag configs (`angular.nswag`, `nextjs.nswag`, `csharp.nswag`) that generate API clients from the API's OpenAPI spec (e.g. `nextjs.nswag` writes `frontend-next/src/lib/api/api-client.ts`). Regenerate clients rather than hand-editing generated files.

## Commands

### Back end (run from `backend/`)
```
dotnet build LetsTalk.Server.sln
dotnet test LetsTalk.Server.sln
dotnet test <path-to-Tests.csproj> --filter "FullyQualifiedName~SomeTestName"   # single test / class
```
`RunAll.ps1` (repo root, works from any folder) is a Windows dev launcher: starts Docker Desktop, the `redis` and `kafka` containers, cleans `backend/` bin/obj, runs `dotnet publish -r win-x64 --self-contained false -c Debug` (stops on failure), launches every service exe from its `publish` folder, and starts the Angular app (`npm install; npm run start`) in its own window. Tests use NUnit + Moq + FluentAssertions.

### Angular (`frontend/`)
```
npm start                 # ng serve
npm run build             # production build
npm run build:dev         # dev build, watch mode
npm run test:run          # vitest, single run (npm test = watch)
npx vitest --run path/to/file.spec.ts   # single spec
npm run lint              # ng lint --fix + stylelint --fix (modifies files)
npm run codegen           # GraphQL types from schemas/*.graphql into src/app/graphql/generated/
```

### Next.js (`frontend-next/`)
```
npm run dev | build | start | lint
```
`frontend-next/AGENTS.md` warns this is a Next.js version with breaking changes (config uses `cacheComponents` and `partialPrefetching`): read the relevant guide in `frontend-next/node_modules/next/dist/docs/` before writing Next.js code. There is no test script. The browser talks to the API through a proxy route at `src/app/api/proxy/[...path]/route.ts`.

## Back end architecture

Event-driven microservices; the event broker is switchable between Apache Kafka and AWS SNS/SQS (via MassTransit), selected by `Features:EventBrokerMode` in `appsettings.json`. Runnable services live in `backend/Applications/`:

- `LetsTalk.Server.API` — entry point (messages, accounts): REST, and in GraphQL mode GraphQL at `/graphql`; Swagger is exposed; also sends the sign-in email from a background job (see `Email` below)
- `Authentication` — gRPC; issues/validates JWTs
- `FileStorage.Service` — gRPC; saves/serves avatars and images (AWS S3)
- `ImageProcessing.Service`, `LinkPreview` — broker consumers (call AWS Lambda; SkiaSharp for images)
- `Notifications` — broker consumer that pushes events to clients at `/notifications`: a SignalR hub, or in GraphQL mode a GraphQL subscription; also emails a recipient who has no open connection about a new message (see "Email about a missed message" below)

Layout of the rest of `backend/`:
- `API/` — layered API pieces: Core (MediatR CQRS handlers), Core.Commands, Middleware, Models, Validation, Operations (the operations that REST controllers and GraphQL resolvers share), RestClient (the NSwag C# client), each with sibling `*.Tests` projects.
- `GraphQL/` — the GraphQL schemas (`GraphQL.Types.API`, `.Types.Notifications`, `.Types.Common`) and `GraphQL.Codegen`, the tool that writes the schema files (see "Two communication modes" below).
- `Persistence/` — pluggable database layer. `Features:DatabaseMode` (`mysql`, `mongodb` or `cosmosdb`) picks the provider: EntityFramework (MySQL, with migrations and `MigrationTool`), MongoDB, CosmosDB. Each provider has `Models`, `Repository(.Abstractions)`, and `Services(.Tests)`. Provider-neutral contracts are `Persistence.AgnosticServices.Abstractions` (`I*AgnosticService`) with models in `AgnosticServices.Models`; application code depends only on those. `LetsTalk.Server.Domain` holds entities; `Persistence.Redis` handles Redis.
- `Infrastructure/` — cross-cutting: Configuration (the settings classes live in the dependency-free `Configuration.Models` project so that a Lambda can use them, and carry their shipped values as defaults; `Validation/` holds one `IValidateOptions` validator per class, registered with `AddValidatedSettings`, so a wrong value stops the service at start; see `specs/005-settings-defaults-validation`), Authentication, Email, FileStorage, ImageProcessing, KeepAlive, LinkPreview, Logging, Messaging (broker endpoint rules, see "Broker messages" below), SignPackage, Telemetry, and `DependencyInjection` (shared service registration). Classes that register a feature are named `<Feature>ServiceCollectionExtensions`. `KeepAlive` is a hosted service that the API runs once a day to send a small signal to each hosted store (Redis Cloud, MongoDB Atlas free tiers), so the provider neither deletes nor pauses it; each store supplies an `IKeepAliveTarget` (see `specs/004-keep-alive-pings`). `Email` holds the in-memory queue (`IEmailQueue`) and the hosted service with which the API sends the sign-in email, and Notifications the email about a missed message, through the mail server, repeating a failed attempt with a growing wait; a waiting email is lost when the service stops, and the settings (section `Email`) are required in both services except in Development, where emails are disabled without them (see `specs/010-email-background-job`). Calls between services are repeated when they fail for a short-lived reason: the HTTP rules are written once in `Resilience` (`HttpRetryPipeline`; the services attach it with `AddHttpRetry`, the Lambdas through `RetryingHttpHandler`), and gRPC uses the channel's own retry for the read-only Authentication calls only (`GrpcRetryServiceConfig`); numbers are in the `Resilience:Http` and `Resilience:Grpc` sections (see `specs/006-retry-resilience`).
- `Models/` — DTOs, Kafka/broker message models, exceptions. `Shared/` — helpers.

When adding a persistence feature, implement it across all providers and keep behavior consistent with the agnostic contract.

### Chat access and identifiers (spec 008)
- Only members act in a chat. A new operation that takes a chat id checks `IsAccountChatMemberAsync` in its MediatR handler or validator (so REST and GraphQL both get it) and answers a non-member as it answers an unknown chat; one that also takes a message id checks that the message is in that chat (`IMessageAgnosticService.GetSenderIdAsync`).
- `PATCH api/Message/SetLinkPreview` and `SetImagePreview` accept a background token only (`[BackgroundCredentialOnly]`), for a message that the token's user posted. A background token is marked with the claim `use = background`.
- With `mysql`, the ids outside the database layer are GUIDs: `EntityIdCodec` encrypts the number with the secret `EntityIds:Key` (at least 32 characters; locally `LetsTalk__EntityIds__Key`; the API does not start without it). Changing the secret changes every address and signs everybody out. In `Persistence/EntityFramework`, never turn an id into text or back without the codec, also not in an AutoMapper profile (use the converters in `IdValueConverters.cs`). The ids of MongoDB (ObjectId) and Cosmos DB (GUID) are unchanged.

### Email about a missed message (spec 011)
- The API adds `RecipientEmail` and `SenderName` to the message `Notification`, only for a recipient other than the sender who has an address and for whom the new message is the only unread one of its chat (`OfflineEmailDataBuilder`, which counts with `IChatAgnosticService.GetUnreadCountAsync`, a one-chat query in every provider; it never throws, because the message is saved already). The consumer pushes only the payloads inside a notification, never the notification itself, so clients never see these fields.
- Notifications emails when the recipient has no entry in `IConnectionManager` (`OfflineMessageEmailer`). Both modes feed that list: the SignalR hub and `AuthenticatedSocketInterceptor` (an accepted GraphQL socket). The service keeps no memory of sent emails: the stored read state decides, so one email per chat goes out until the recipient reads it.
- The email shows the raw `Text` (never `TextHtml`, which is not escaped), cut at 300 text elements; everything in the HTML part is escaped, and a URL stays plain text. Its wording is in `Notifications/Localization.resx`; the only link is the one to the web app, from `ApplicationUrls:Frontend` of the Notifications settings (left out when the value is not an http or https address). Logs carry no address, name or text.

### Broker messages (spec 012)
- A message is handled at least once. A new consumer, and whatever it calls, must give the same visible result when a message is handled twice (for example: a message keeps its first image preview, and the extra file is queued for removal).
- `Infrastructure/LetsTalk.Server.Messaging` holds the endpoint rules; a new consumer endpoint uses them before `ConfigureConsumer`. `UseConsumerRetry` (Kafka and SQS; section `Resilience:Consumer`, `AddConsumerRetrySettings`) and, with Kafka, `UseCommitPerMessage`.
- A job that must not get lost also uses `UseDeadLetterTopic` (with `AddDeadLetterProducer`) on a `TopicEndpoint<byte[], T>`: the failed message goes to `<topic>-dlt`. Live notifications have none, because an old one is useless and carries addresses and message text. AWS mode keeps the MassTransit `_error` queues.
- The retry and dead letter logs carry the place of the message and the error type, never the error message or the content.
- `Messaging.Tests` run the Kafka pipeline against the mock broker built into librdkafka, so they need no Docker. It cannot create topics on request (no `CreateIfMissing` there).

### Two communication modes (spec 007)
One mode at a time: REST + SignalR (the default) or GraphQL. The back end mode is `Features:ApiMode` (`rest` or `graphql`, case ignored, any other value stops the service) in the `appsettings.json` of the API and of Notifications; the Angular mode is `apiMode` in `frontend/src/environments/environment.ts` (`rest`), and the production build takes it from `LetsTalk__Features__ApiMode` (`rest` when not set), together with the service addresses (`scripts/generate-environment.mjs`, run by `npm run build`). All three must agree; the app fails at start on any other value. In GraphQL mode:
- The API serves queries and mutations at `POST /graphql` (no GET, batching or multipart; introspection and the IDE page only in Development). The 13 REST actions marked `[MirroredInGraphQL]` answer 404 and leave Swagger; the session actions and the preview callbacks stay REST. A new REST action must be marked or listed as an exception (`ApiModeActionTests`).
- Notifications serves one subscription, `notifications`, over `graphql-transport-ws` at `/notifications`, where REST mode serves the SignalR hub.
- Controllers and resolvers both call `API.Operations` (validation, mapping, the MediatR command), so the two modes cannot drift apart. Resolver classes get their services through the constructor and are registered as scoped in `AddApiSchema` (an unregistered one would keep the services of the first request); they stay public, with instance members.
- Schema files: `schemas/api.graphql` and `schemas/notifications.graphql`, checked by a snapshot test per service. After a schema change run, from the repository root, `dotnet run --project backend/GraphQL/LetsTalk.Server.GraphQL.Codegen -- schema export --schema-name api --output schemas/api.graphql` (and the same with `notifications`), then `npm run codegen` in `frontend/`.
- NSwag clients are generated from an API in REST mode: in GraphQL mode Swagger lacks the mirrored actions.

### Persistence service tests
Follow `.github/instructions/persistence-service-tests.instructions.md` (referenced from `backend/AGENTS.md`) when touching any `Persistence/**/*.Services.Tests`: mock repositories and `IMapper` (no real DB), use NUnit/Moq/FluentAssertions, name tests `Method_WhenCondition_ShouldOutcome`, hoist repeated literals to class-level `private const`, and use the EntityFramework and MongoDB test projects as references.

### Long comments (C#)
Model files: `GrpcRetryServiceConfig.cs` (class summary) and `LinkPreview.Lambda/FakeHttpClientService.cs`.
- A rule or a non-obvious class gets an XML `<summary>` on the type: first the rule in one sentence, then the exceptions as a `- ` list, one line each with the reason in parentheses. Public members get a one-line `<summary>`. Refer to a parameter or type with `<paramref>` / `<see cref>`, not by retyping its name.
- Say why, not what. Name the spec and requirement behind a rule, e.g. `(spec 006, FR-007)`, so the next reader can find the decision.
- Break lines at a clause or sentence boundary, about 120 characters, so a diff changes one line, not a paragraph.
- Inside a method use `//` on its own line above the code it explains, never at the end of a line; one short line is better than a block.
- Do not restate the code, do not leave commented-out code, and do not narrate history ("was changed from ..."): that belongs in the commit or the spec.

## Frontend notes

The Angular app is organized by `components/`, `state/` (NgRx), `services/`, `api-client/`, `protos/` (grpc-web), `graphql/` (operations and generated types); notifications come through `NotificationsTransport`, SignalR or `graphql-ws` by `apiMode`. Components use `ChangeDetectionStrategy.OnPush`.

Theme (spec 009): the app follows the device's light or dark setting by CSS only. Stylesheets take colours from the `--lt-*` tokens in `shared-styles/_theme.scss`, each with a light and a dark value, never from literals (`theme.spec.ts` checks this; the call screens and the image viewer are always dark). A stylesheet that emits global styles loads Bootstrap through `shared-styles/_bootstrap.scss`.

Auth session: an HttpOnly, `SameSite=Strict` cookie (`auth-token`, config section `AuthCookie`) set by `POST api/Authentication/email-login` and cleared and revoked by `POST api/Authentication/logout`; scripts never see the token. `JwtMiddleware` takes the cookie first and the `Authorization` header second (still used by `frontend-next` and the back-end `ApiClient` callers) and stores the bare token in `HttpContext.Items["Token"]` for background work. The Angular app asks the server whether it is signed in (`SessionService`) and sends credentials with every call (HTTP interceptor, grpc-web client, SignalR); the services use credentialed CORS with explicit `Cors:AllowedOrigins`. In development the front end and every service must be on `https://127.0.0.1` (a cookie is per site and scheme; `npm start` serves `https://127.0.0.1:4200`), and each service's `Program.cs` also reads `appsettings.{Environment}.json` from the executable folder, because `RunAll.ps1` starts the executables without a working directory. The JWT in `auth-token` lives 15 minutes; a rotating opaque refresh token in the second cookie `auth-refresh` (`Path=/api/Authentication`, only its hash is stored by the Authentication service) renews it through `POST api/Authentication/refresh`. The Angular interceptor renews on a 401 and retries once (`SessionService.renew()` shares one request), and reusing a replaced refresh token after the 30-second grace ends that sign-in's whole chain. State-changing requests that carry the browser session must come from `Cors:AllowedOrigins` (`OriginCheckMiddleware`, and the notifications hub for the WebSocket handshake). Image and link jobs get a separate 1-hour JWT (`TokenKind.BACKGROUND`), not the user's access token. See `specs/002-short-lived-token-refresh/token-refresh-flow.md`.

## Spec-Driven Development

Features are specified before they are built. Project rules are in `.specify/memory/constitution.md`; each feature lives in `specs/NNN-name/` (`spec.md` what/why, `plan.md` how, `tasks.md` ordered checkboxes, plus `research.md`, `contracts/`, `quickstart.md`). Implement with `/implement-spec NNN`.

- Do not start implementing a feature until its `spec.md`, `plan.md` and `tasks.md` are committed (`research.md`, `quickstart.md` and `deployment.md` when they exist at that point). Propose the commit of the specification files and wait for approval before the first line of code; later changes to the spec go in the commit of the phase they belong to.
- Work through `tasks.md` in order, tests before implementation, ticking each checkbox when its task is done, and stop and report at every "Checkpoint" line (run the tests it names).
- If code and spec disagree, fix the spec first and say so. Do not implement a later spec (e.g. 002) before the earlier one is merged.
- Do not edit generated files by hand (`api-client.ts`, `ApiClient.cs`, `*_pb.js`, protos). Regenerate NSwag clients with the matching `nswag/*.nswag`; never run `nextjs.nswag` unless the spec says so. The grpc-web client is regenerated by the user with `protoc` in WSL: ask them to run it.
- Do not touch `frontend-next/` unless the spec says so.
- Mirror every new or changed REST operation and SignalR notification in GraphQL. The exceptions (session operations, preview callbacks, picture upload and download) are in principle 8 of the constitution.
- Commit only when asked, and stage files by explicit path. One commit per phase of `tasks.md`; at the end of each phase propose the message and file list and wait for approval. Messages are one line with the prefix from the spec's `tasks.md`. Never add a `Co-Authored-By` (or any other attribution) line to a commit message. Likewise, no "Generated with Claude Code" or other attribution line in a pull request description.
