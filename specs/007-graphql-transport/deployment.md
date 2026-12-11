# Deployment notes: GraphQL as a second communication mode

Applies to the release of `specs/007-graphql-transport`, on top of the notes of [spec 001](../001-httponly-cookie-auth/deployment.md) and [spec 002](../002-short-lived-token-refresh/deployment.md). Placeholders as there: `{{domain}}`, `{{suffix}}`; new: `{{apiMode}}`. No secret, database or broker change.

## What changes
- **In both modes:** the notifications connection moves from `/messagehub` to `/notifications` on the notifications host. The old path is no longer served.
- **REST mode (the default):** nothing else. REST, the generated REST clients and the SignalR messages are as before.
- **GraphQL mode (opt-in):** the web app sends its requests to `POST https://chatapi{{suffix}}.{{domain}}/graphql` and receives notifications through a GraphQL subscription at `/notifications`. Sign-in, renewal and sign-out stay on REST, the preview callbacks stay REST, pictures stay on gRPC. The 13 REST routes that GraphQL replaces answer 404 and are not in Swagger, so `frontend-next` and any other REST client of those routes stop working.

## Release the back end and the web app together
The path rename breaks a mix in both directions: an old web app connects to `/messagehub`, which the new back end does not serve, and a new web app connects to `/notifications`, which the old one does not serve. Users see no live updates until both are released.

## The three settings that must agree
| Where | Setting | Values |
|---|---|---|
| API, deployed `appsettings.json` | `Features:ApiMode` | `rest` or `graphql` |
| Notifications, deployed `appsettings.json` | `Features:ApiMode` | the same |
| Web app, `environment.prod.ts` | `{{apiMode}}` | the same, replaced by the deployment script |

- A missing `Features:ApiMode` means `rest`; any other value stops the service at start. It can also come from the environment variable `LetsTalk__Features__ApiMode`.
- **The deployment script must replace `{{apiMode}}`**, like `{{domain}}`. An unreplaced or unknown value stops the web app at start: a blank page, with `Unknown apiMode` in the browser console. This is deliberate, so the app never guesses a mode.
- The product does not check that the three agree (spec, A5). A back end in GraphQL mode with a REST web app answers 404 to the app's requests; the other way round, the app's GraphQL requests answer 404.

## Hosts and reverse proxy
The deployment script and the proxy rules are not in this repository; check these in yours:
- **The notifications host must pass WebSockets at `/notifications`**, in both modes, with the `Upgrade`, `Connection`, `Sec-WebSocket-*` and `Origin` headers unchanged. Replace any rule for `/messagehub`.
- In GraphQL mode the browser asks for the subprotocol `graphql-transport-ws`; a proxy that drops `Sec-WebSocket-Protocol` makes every connection fail.
- **The API host must pass `POST /graphql`** with the cookies, `Origin` and `Referer`, like the other API routes. The origin check of spec 002 applies to it as well.

## Before generating the REST clients
NSwag reads Swagger, and in GraphQL mode Swagger lacks the 13 mirrored routes. Generate `nswag/*.nswag` clients only from an API running in REST mode.

## Limits in GraphQL mode
- A connection that falls behind keeps the newest 1024 notifications waiting and loses older ones (FR-004). SignalR here instead slows the broker consumer down.
- Outside Development the schema cannot be queried from the server and no IDE page is served. The contract is in `schemas/*.graphql`.

## Rollback
Set `Features:ApiMode` to `rest` on the API and Notifications, build and deploy the web app with `{{apiMode}}` replaced by `rest`, and restart all three together. The `/notifications` path stays: rolling back to before this release also means releasing the old web app with it.

## Quick checks after the rollout
```
# API: 400 with "UNAUTHENTICATED" in GraphQL mode, 404 in REST mode
curl -si -X POST https://chatapi{{suffix}}.{{domain}}/graphql -H "Content-Type: application/json" -d '{"query":"{ profile { id } }"}' | head -1

# Notifications: 200 in REST mode (SignalR), 404 in GraphQL mode
curl -si -X POST "https://chatnotifications{{suffix}}.{{domain}}/notifications/negotiate?negotiateVersion=1" | head -1

# the old path is gone in both modes: 404
curl -si -X POST "https://chatnotifications{{suffix}}.{{domain}}/messagehub/negotiate?negotiateVersion=1" | head -1
```
The manual checks Q1-Q10 are in [quickstart.md](quickstart.md).
