# Plan: Chat access checks and non-guessable identifiers

**Spec**: [spec.md](spec.md) | **Research**: [research.md](research.md)

## Design decisions

### Access checks
- **D1 - Checks live in the MediatR handlers and their validators**, so REST and GraphQL cannot drift apart
  (spec 007). They use `IChatService.IsAccountChatMemberAsync` or `IChatAgnosticService`, which are not cached.
  - `CreateMessageCommandValidator`: the "chat exists" rule becomes "the sender is a member"; the message stays
    `Chat must exist` (FR-003).
  - `ReadMessageCommandHandler`: member, and the message is in the chat; otherwise `NotFoundException`.
  - `StartOutgoingCall` and `HandleIncomingCall`: member, checked **before** the member ids are loaded (MongoDB and
    Cosmos DB return no list for an unknown chat, which the handlers cannot take); otherwise `NotFoundException`.
  - `LogConnectionEstablished` and `LogRtcError`: the same check before telemetry.
  - `IsAccountChatMemberAsync` answers `false`, and never throws, for a missing or malformed id: MongoDB and Cosmos DB
    check this in their chat repositories, as `IsChatIdValidAsync` does (MySQL with D7). The same holds for the
    MongoDB and Cosmos DB side of D2.
- **D2 - One new persistence method**, in all three providers:
  `IMessageAgnosticService.GetSenderIdAsync(messageId, chatId)` returns the sender's account id, or `null` when there
  is no such message in that chat (also for an id that cannot be parsed). It serves FR-002 (`not null`) and FR-005.
- **D3 - A background token is marked** (FR-004). `JwtStorageService.Generate` adds the claim
  `use = background` for `TokenKind.BACKGROUND` (`IJwtCacheService.GenerateAsync` takes the kind). The claim name and
  value are constants in `LetsTalk.Server.Authentication.Contracts`. `JwtMiddleware`, after the Authentication service has
  validated a token, reads the claim from it (`CanReadToken` first) and stores the fact in `HttpContext.Items`. The
  signature was checked, so the claim cannot be forged, and the gRPC contract does not change.
- **D4 - `[BackgroundCredentialOnly]`** on `SetLinkPreview` and `SetImagePreview` answers 403 without the claim. The
  controller puts the user id from the token into the two commands; the handlers compare it with `GetSenderIdAsync` and
  throw `NotFoundException` on a mismatch. The check in the link handler is **before** the `try`, so its `catch` cannot
  swallow it. The user id is set by the server, never taken from the request body.

### Identifiers (MySQL only)
- **D5 - `IEntityIdCodec`** in `Persistence.EntityFramework.Services`, a singleton:
  `string Encode(EntityKind kind, int id)`, `bool TryDecode(EntityKind kind, string? value, out int id)` and
  `int Decode(EntityKind kind, string value)` (throws). Kinds: account, chat, message, link preview.
  - Block: byte 0 version (`1`), byte 1 kind, bytes 2 to 5 the id (big-endian), bytes 6 to 15 zero.
  - `Aes.EncryptEcb` / `DecryptEcb`, `PaddingMode.None`, key = SHA-256 of the configured secret; one `Aes` instance
    per call (instances are not thread-safe).
  - GUID in big-endian byte order, format `D`, lower case. `TryDecode` rejects any other spelling (FR-008), a wrong
    version, kind or zero byte, and an id below 1.
  - A test pins known input and output, so a later change of the layout cannot silently change every address.
- **D6 - Settings.** `EntityIdSettings { string? Key }`, section `EntityIds`, in `Configuration.Models`; validator
  `EntityIdSettingsValidator` (required, at least 32 characters; the message names `EntityIds:Key`), registered with
  `AddValidatedSettings` inside `AddEntityFrameworkServices` only (FR-009). No default and no line in the committed
  `appsettings.json`; locally `LetsTalk__EntityIds__Key`.
- **D7 - Every EF service and mapping profile uses the codec** (FR-006). No `int.Parse` or `ToString` of an id is left.
  - Methods that answer a question (`IsChatIdValid`, `IsAccountIdValid`, `IsAccountChatMember`,
    `GetChatMemberAccountIds`, `GetSenderId`) return `false`, an empty list or `null` for an undecodable id.
  - Methods that run after validation use `Decode`.
  - The profiles map id members through AutoMapper value converters that take the codec from DI. Implicit
    `int` to `string` conversion is the way a number could slip out, so a test maps every EF profile and asserts that
    each id member is a GUID.
  - The unused map `Domain.Message -> MessageDto` in `API.Core` is removed (it would bypass the codec), after
    confirming that nothing calls it.
- **D8 - Old sessions** (FR-010). `IAccountIdFormat.IsValid(string)` in `AgnosticServices.Abstractions`, registered by
  each provider (EF: the codec; MongoDB: `ObjectId.TryParse`; Cosmos DB: `Guid.TryParse`), no database call.
  `JwtMiddleware` treats a token whose user id has the wrong form like an invalid token: the cookie is deleted and the
  request is not signed in; a header token gets 401.
- **D9 - Nothing else changes.** The Authentication, Notifications and FileStorage services, the broker messages, the
  Lambdas and both front ends pass identifiers through as strings. Cache keys change with the identifiers and the old
  entries expire within two minutes. No schema, client or migration is regenerated.

## Constitution check
- 1 Security first: the new secret is not committed or logged.
- 2 Generated code: untouched (no contract change).
- 3 Provider-neutral persistence: D2 and D8 are implemented for all three providers. The codec is inside the MySQL
  provider, because only that provider has counting numbers.
- 4 Test-first: every task group lists its tests before the code.
- 5 Front ends untouched. 6 Breaking changes, stated: one forced sign-in, old numbered addresses stop working, the
  preview routes refuse a signed-in user's own token. Migration path in `deployment.md`.
- 7 This folder is committed before the code.
- 8 Both modes are covered by D1; the preview callbacks are not mirrored (table in principle 8).

## Files
New: `EntityIdCodec.cs`, `EntityKind.cs`, the value converters (EF services); `EntityIdSettings.cs` and its validator;
`IAccountIdFormat.cs` and three implementations; `BackgroundCredentialOnlyAttribute.cs`; their tests.
Changed: the handlers and validators of D1 and D4; `MessageController`; `IMessageAgnosticService` and the three
message services and repositories; the EF services, mapping profiles and registration; `JwtStorageService`,
`IJwtCacheService` and both cache services; `JwtTokenGrpcService`; `JwtMiddleware`; API registration tests (they need
the key); `CLAUDE.md`.
