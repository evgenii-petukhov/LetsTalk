# Research: GraphQL as a second communication mode

Checked 2026-12-04.

## 1. Where do subscriptions live?

| | A: in `LetsTalk.Server.Notifications` | B: a new subscription service |
|---|---|---|
| Event source | The existing consumer hands each event to SignalR and GraphQL | A second consumer: its own Kafka group, or a second SQS queue subscribed to the topic (AWS setup changes) |
| Authentication, origin check, CORS, broker setup | Already there | Copied |
| Deployment | No new host, port, certificate, `RunAll.ps1` entry | All of these |
| Failure isolation | Shared: a fault in one channel can affect the other | Separate |
| Scaling | One instance (in-memory connections, as today) | One instance each |

**Chosen: A.** The service's job is "deliver this account's events to its open connections"; GraphQL is a second wire format for that job. B pays for a whole service to gain isolation that this project does not need yet.

Queries and mutations go into `LetsTalk.Server.API`, next to the controllers, reusing the MediatR commands and queries. So there are two GraphQL endpoints, as there are two hosts today.
Rejected: everything in the API (the API would also have to consume the broker); everything in Notifications (it would take on the whole domain and database); a Fusion gateway (a third service to join two small schemas).

Decided later the same day: the back end serves one mode at a time (`Features:ApiMode`, spec A3). Serving both was dropped, since everything is deployed at once.

## 2. Is everything covered by GraphQL?

| Today | GraphQL | Verdict |
|---|---|---|
| Reads (accounts, chats, messages, profile, call settings) | Queries | Yes |
| Writes (send, create chat, mark read, profile, 4 call operations) | Mutations | Yes |
| Server push to one account | Subscription with a per-account topic | Yes |
| `typeName` + payload | Union type, told apart by `__typename` | Yes |
| WebRTC signalling (offer, answer) | Mutation out, subscription in | Yes; media stays peer to peer |
| Cookie authentication on the socket | Handshake carries the cookie; checked when the connection is initialised | Yes, written by us |
| `AuthorizeAsync(token)` | Token in the connection-init message | Yes |
| Automatic reconnect | Client library (`graphql-ws`) retry settings | Yes, must be configured |
| Several connections per account | Each subscribes to the same topic | Yes |
| HTTP status codes (401 drives renewal) | A resolver error arrives with HTTP 200 and an error code | **Different**: the Angular GraphQL client must renew on the code |
| 64-bit numbers (`created`, `lastMessageDate`) | `Int` is 32-bit; a `Long` scalar is needed and mapped to `number` | **Different** |
| Session cookies (`auth-refresh` has `Path=/api/Authentication`) | Not sent to `/graphql` | **Does not fit** without widening the path: session operations stay REST |
| Binary upload | No native binary type | Not needed: gRPC stays |
| Preview callbacks (service to API) | Possible, no benefit | Stay REST |
| Delivery to a slow client | Subscriptions buffer per subscriber; the limit and what is dropped must be checked | **Verify** (task T720) |
| Missed events while offline | Neither SignalR here nor GraphQL replays | Same |
| Transport fallback | Not used today (WebSockets only) | Same |

Conclusion: the approach holds. Everything user facing can move, with the session operations as the one deliberate exception.

## 3. Client generation (the NSwagStudio question)

- **.NET: Strawberry Shake** (ChilliCream, same family as the server; 16.8.0, 2026-12-03, targets net10.0). It generates a typed C# client at build time from the schema **and the operations you write** in `.graphql` files. Unlike NSwag, it does not generate a method for the whole API by itself.
- **TypeScript: GraphQL Code Generator** (The Guild). Same model: schema plus operation documents give typed documents.
- **For this feature:** `ApiClient.cs` is used only by the image and link consumers and the two Lambdas, for the preview callbacks, which stay REST. So `ApiClient.cs` and `csharp.nswag` stay as they are and no C# GraphQL client is needed. The client that needs generating is Angular's: GraphQL Code Generator.

## 4. Server library

| | Hot Chocolate | GraphQL.NET |
|---|---|---|
| Subscriptions | Built in, in-memory provider | Supported, more wiring |
| Schema from C# | Attributes or fluent types | Explicit graph types |
| Tooling | Schema export command, IDE page, Strawberry Shake | Fewer first-party tools |

**Chosen: Hot Chocolate 16.8.0** (targets net10.0).

## 5. Angular client

**Chosen: `HttpClient` for queries and mutations, `graphql-ws` for the subscription, types from GraphQL Code Generator.**
The app already keeps its state in NgRx, so Apollo's cache would be a second store. `HttpClient` keeps the interceptors (credentials, logging).

## Noticed, not in scope
`StartOutgoingCallCommandHandler` does not check that the caller belongs to the chat; `ReadMessageCommandHandler` makes no check itself either (not traced into persistence). GraphQL would behave the same. Worth a spec of its own.

## Sources
- [What's new for Hot Chocolate 16](https://chillicream.com/blog/2026-05-11-hot-chocolate-16)
- [Hot Chocolate subscriptions](https://chillicream.com/docs/hotchocolate/v16/defining-a-schema/subscriptions)
- [Hot Chocolate interceptors](https://chillicream.com/docs/hotchocolate/server/interceptors)
- [HotChocolate.AspNetCore on NuGet](https://www.nuget.org/packages/HotChocolate.AspNetCore)
- [StrawberryShake.Server on NuGet](https://www.nuget.org/packages/StrawberryShake.Server)
- [GraphQL Codegen update, April 2026](https://the-guild.dev/graphql/hive/blog/graphql-codegen-client-v6-202604)

Not confirmed by the pages read, to be checked while implementing: the subscription buffer default, the `Long` JSON form, and version 16's default limits and introspection rules.

Checked in phase 1 (Hot Chocolate 16.8.0):
- `Long` is a JSON number.
- Default security adds cost analysis, so the schema carries `@cost` directives; the limits are left as they are and the app's queries pass.
- Introspection and depth are set explicitly instead of relying on the defaults.
- The package adds global `using`s that clash with `System.IO.Path`; the API turns them off (`HotChocolateImplicitUsings`).

## 6. Delivery to a slow client (T720, checked in phase 2)

Hot Chocolate 16.8.0, in-memory provider:
- A topic buffers 64 events (`SubscriptionOptions.TopicBufferCapacity`) and drops the oldest when full (`TopicBufferFullMode.DropOldest`).
- Publishing never blocks. There is no mode that waits: the choices are `DropOldest`, `DropNewest` and `DropWrite`.
- **Events can be dropped, silently.** A burst of 1000 published at once left 64, also for a subscriber that was reading. With a buffer of 1024 all 1000 arrived.
- SignalR here differs: the consumer awaits each send, so a slow client delays the consumer instead of losing events.
- Decided by the owner (2026-12-08): a buffer of 1024 events.

## 7. Schema code outside the services (checked 2026-12-09 on the branch `007-graphql-transport-refactoring`)

The owner found that the export command made both services carry `HotChocolate.AspNetCore.CommandLine` and `System.CommandLine` in their published output, with a command that works in any environment, against constitution principle 1. Moving the schema into libraries showed what Hot Chocolate 16.8.0 needs (plan D16):
- A resolver parameter is a service only if that service is registered; otherwise it becomes a GraphQL argument. A tool that registers only the schema needs constructor injection to produce the same file.
- `static` resolver methods are ignored (the schema then fails to build) and `internal` classes are not inferred (`TS_UNRESOLVED_TYPES`).
- A fluent resolver (`Field(...).Resolve(...)`) gets a `@cost(weight: "10")` directive; a property does not. `ResolvePure` does not exist in this version.
- In a library, `CA1822` flags resolvers that use no instance data; in the services (executables) it did not. Constructor injection removes the warnings without suppressing them.
- `Schema.ToString()` gives the same text as the export command, so the snapshot tests compare like with like.

Checked in T766: with two named schemas in one host, `schema export --schema-name api|notifications --output <file>` writes one of them, and the output path is relative to the folder the command runs in. Without a command the generic host would only wait for Ctrl+C, so the tool prints its usage and exits with 1 instead.
- Found in use (2026-12-10): Hot Chocolate creates an unregistered resolver class once and reuses it for every request. With request-scoped services in its constructor that instance outlives the first request's scope, and the next request fails with `ObjectDisposedException`. Registering the class as scoped makes Hot Chocolate take it from each request's scope. The tests had sent one request per host, so they did not see it; `GraphQLRequestScopeTests` now sends several.
