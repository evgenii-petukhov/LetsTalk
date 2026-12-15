# Research: chat access checks and non-guessable identifiers

All findings come from reading the code at `master` `f804863d` (2026-12-14). Nothing was exploited against a running app.

## 1. Is a number in the address a vulnerability?
Not by itself. The vulnerability (OWASP "insecure direct object reference", broken access control) is a missing check
of who may act on the item. A guessable number makes such a gap trivial to use, and it also tells outsiders how many
accounts, chats and messages there are. A random identifier hides targets but does not protect them: it leaks through
browser history, logs, screenshots and people who were once allowed to see it.

## 2. What is checked today

| Operation | Check today | Where |
|---|---|---|
| Get messages of a chat | chat exists, caller is a member | `GetMessagesQueryValidator` |
| Send a message | chat exists only | `CreateMessageCommandValidator` |
| Mark as read | none | `ReadMessageCommandHandler` |
| Start / answer a call | none; the recipient is "any member who is not the caller" | the two VideoCall handlers |
| Log connection / RTC error | none (telemetry only) | the two Log handlers |
| Set link / image preview | signed in only | `MessageController`, the two Set handlers |
| Chat list, profile | the caller's own account | session |

`SetLinkPreviewRequest` and `SetImagePreviewRequest` have a `Signature` property, but the consumers and Lambdas never
set it and nothing validates it.

The link preview is stored once per URL (`linkpreviews`, unique on `Url`) and `CreateMessage` reuses it by URL, so
even the user who posted a message can set a false preview for a URL that is not stored yet, and others then see it.
So checking that the caller posted the message is not enough: the report must also come from the app itself (FR-004).

Both communication modes call the same operations and handlers, so a check in a handler covers REST and GraphQL. The
preview callbacks are REST in both modes.

### How the preview processes are started
`Features:LinkPreviewMode` and `Features:ImageProcessingMode` each choose one of two ways:

- `local`: the API publishes an event to the broker (Kafka, or AWS SNS/SQS, by `Features:EventBrokerMode`), and the
  `LinkPreview` or `ImageProcessing.Service` consumer handles it.
- `aws`: the API invokes the Lambda directly and asynchronously (`InvocationType.Event`). No broker is involved.

Either way the request carries the background token, and the result comes back over the same two API routes.

## 3. Identifier formats today
- Cosmos DB uses version 7 GUIDs, written as 32 hex digits without dashes (`Guid.CreateVersion7().ToString("N")`):
  a time and 74 random bits, so a neighbour cannot be guessed.
- MongoDB uses 24-hex-digit ObjectIds: a time, a random value of the creating process and a counter, so whoever has
  seen one can try its neighbours. They are hard to guess, but not secrets. The access checks protect both providers.
- MySQL uses `int` keys, turned into strings in the EntityFramework services and mapping profiles only. Everything
  above that layer (API, GraphQL, notifications, broker messages, the Authentication service, caches, Angular) treats
  identifiers as opaque strings. `frontend-next` does too. The Angular "not yet created chat" identifiers are negative
  numbers made in the browser; a GUID is never taken for one (`IdGeneratorService.isFake`).

So one layer has to change, and only the API loads it.

## 4. Options for GUIDs without a migration

| Option | Verdict |
|---|---|
| A. Encrypt the number into a GUID (one AES block with a secret) | **Chosen.** Reversible, no storage, one layer, forged values are rejected. Costs a secret. |
| B. A GUID column or a mapping table | Rejected: a migration (or a second store), which the owner excluded. |
| C. A mapping kept in Redis | Rejected: Redis is a cache here; losing it would change every address. |
| D. Hashids / Sqids | Rejected: not GUIDs, and documented as not secure. |
| E. HMAC of the number | Rejected: not reversible without a mapping. |
| F. Encrypt in the API layer (route binders, JSON converters) | Rejected: many places (REST, GraphQL, notifications, broker, JWT), and one missed place leaks a number. |

### Why option A is sound
AES is a keyed permutation of 16-byte blocks, and a GUID is 16 bytes. The block holds a format version, the kind of
item, the number and zeros. Encrypting one block with no mode of operation is the intended use of the primitive:
equal inputs give equal outputs, which is what a stable identifier needs, and unequal inputs give unrelated outputs.
A value that was not made with the secret decrypts to random bytes, which pass the check of the fixed bytes with a
chance of about 2^-96. The result is not an RFC 4122 "version 4" GUID; nothing in the app reads the version.

Limits, accepted: whoever holds the secret can translate identifiers; the same item always has the same identifier, so
it cannot be changed for one item; changing the secret changes all identifiers and signs everybody out.

## 5. Existing sessions
The account identifier is inside the access token (15 minutes), the background token (1 hour) and the refresh records
of the Authentication service (up to 90 days). After the switch these hold `44`. Flushing Redis removes the records,
but an access token stays valid by its signature until it expires, so the API must also treat an account identifier in
the wrong form as not signed in (FR-010). No database is involved.
