# Plan: GraphQL as a second communication mode

**Spec**: [spec.md](spec.md) | **Research**: [research.md](research.md) | **Contract**: [contracts/schema.md](contracts/schema.md)

## Design decisions
- **D1 - Two endpoints, `/graphql` on each host.** Queries and mutations in `LetsTalk.Server.API`; the subscription in `LetsTalk.Server.Notifications`. Hot Chocolate 16.8.0. No new service.
- **D2 - Shared output types** in a new project `API/LetsTalk.Server.API.GraphQL.Types` (type configuration over `Models.Dtos` and the call messages of `Models.Kafka`), used by both hosts, so `Message` cannot mean two things.
- **D3 - Resolvers are as thin as the controllers.** They build the same `API.Models` request, run the same validator, map with the same AutoMapper profile, take the account id from `HttpContext.Items["AccountId"]` and send the same MediatR command. Page size comes from `MessagingSettings`. No handler changes.
- **D4 - Authentication in the API.** `/graphql` is mapped after `UseJwtMiddleware`, so the cookie-then-header rule and `OriginCheckMiddleware` apply unchanged. A request interceptor refuses any operation without an account id before execution, with code `UNAUTHENTICATED` (FR-007). Nothing has run, so the client may safely repeat. In Development the contract is read from the committed schema files or with a Bearer token.
- **D5 - Errors.** One error filter maps `BadRequestException` to `BAD_REQUEST` (with `validationErrors`), `NotFoundException` to `NOT_FOUND`, `ServiceUnavailableException` to `SERVICE_UNAVAILABLE`, `UnauthorizedAccessException` to `UNAUTHENTICATED`, anything else to `INTERNAL` without details outside Development. `JwtMiddleware` still answers 401/503 over HTTP for a bad header token or an unreachable Authentication service.
- **D6 - Hardening (FR-009, FR-010).** GET requests off; IDE page and introspection in Development only; maximum execution depth 6; one root field per mutation document in the web app.
- **D7 - Fan-out in Notifications.** `NotificationConsumer` is unchanged. `INotificationService` gets a composite over two channels: the SignalR one (today's `NotificationService`) and a GraphQL one that publishes with `ITopicEventSender` to the topic `account:{accountId}`. Both are started; a failure still fails the consume, as today.
- **D8 - One subscription field, `notifications`,** returning the union `NotificationEvent` (FR-004). It uses `[Subscribe(With = ...)]` and `ITopicEventReceiver`; the topic comes from the authenticated socket, never from an argument.
- **D9 - Socket authentication.** A `DefaultSocketSessionInterceptor` repeats the rules of `NotificationHub`: cookie present -> the `Origin` must be in `AllowedOrigins` and the token valid; otherwise a `token` in the connection-init payload; otherwise reject (stricter than the hub, which keeps an unregistered connection). Only `graphql-ws` over WebSockets: HTTP and SSE requests to this endpoint are off.
- **D10 - Schema files are committed:** `schemas/api.graphql` and `schemas/notifications.graphql`, exported with `HotChocolate.AspNetCore.CommandLine`. A snapshot test per host fails when code and file differ (AS5.2).
- **D11 - Angular mode switch.** `environment.apiMode: 'rest' | 'graphql'` (default `rest`). Providers choose:
  - `ApiService` (REST) or `GraphqlApiService extends ApiService`, which overrides the 13 non-session methods. A spec lists the methods, so a new one cannot silently stay REST.
  - an abstract `NotificationsTransport`: `SignalrService` or `GraphqlNotificationsService`; `SignalrHandlerService` injects the abstraction.
  Return types stay the `I...Dto` interfaces; the GraphQL service converts `null` to `undefined`, so state and components do not change (`saveProfile` returns `IProfileDto`).
- **D12 - Renewal in GraphQL mode.** One GraphQL HTTP client in the app: on `UNAUTHENTICATED` (or HTTP 401) it calls `SessionService.renew()` and repeats once, as `FileStorageService.withRenewal` does. Errors are surfaced with the matching `status` (400, 401, 404, 503, 500), so `SessionService` and the error handling work unchanged.
- **D13 - Reconnect.** `graphql-ws` retries without limit at `connectionInterval`, also after a refused connection, calling `ensureAccess()` on the first retry and `refresh()` later, like `ConstantRetryPolicy`; it is disposed when the session is lost.
- **D14 - Code generation.** GraphQL Code Generator with operations in `frontend/src/app/graphql/*.graphql`, one output per schema in `graphql/generated/`; `Long` maps to `number`. `npm run codegen`. Exact package versions are pinned when installed.

## Constitution check
- 1 Security: same cookies and origin rules; no token readable by scripts; developer tooling only in Development.
- 2 Generated code: schema files and generated TypeScript are regenerated, never edited. NSwag clients are not touched.
- 3 Services stay separate; no persistence change. Registration classes: `GraphQLServiceCollectionExtensions` / `AddGraphQLApi`, `AddGraphQLSubscriptions`.
- 4 Test-first. 5 `frontend-next/` untouched. 6 REST and SignalR unchanged (FR-012). 7 This folder is committed before the code.

## Files
New: `backend/API/LetsTalk.Server.API.GraphQL.Types/`; `Applications/LetsTalk.Server.API/GraphQL/` (query, mutation, interceptor, error filter, registration); `Applications/LetsTalk.Server.Notifications/GraphQL/` (subscription, socket interceptor, channel, registration); `schemas/`; `frontend/src/app/graphql/`, `services/graphql-*.service.ts`, `codegen.ts`.
Changed: both `Program.cs` and registration classes (Notifications also needs `UseWebSockets`), both csproj, `LetsTalk.Server.sln`, the two Dockerfiles (new project), Angular environments, providers, `signalr-handler.service.ts`, `api.service.ts`, `package.json`, `CLAUDE.md`.
