# Implementation Plan: Email a user about a new message when they are not connected

**Spec**: [spec.md](spec.md)

## Summary
The API adds two optional fields to the `Notification` broker message (`RecipientEmail`, `SenderName`) for message notifications, only when the new message is the recipient's first unread one in its chat (a cheap one-chat count in every persistence provider decides). The Notifications service, which knows who is connected, handles the notification as before and, when the recipient has no connection, builds the email from the message and the two fields and puts it on the email queue of spec 010 (`AddEmail`, registered in this service too). Connection tracking, now only done for SignalR, is extended to the GraphQL socket, so both modes decide the same way.

## Constitution Check
| Principle | Status |
|---|---|
| 1 Security first | Pass, with a note (NFR-001): the address and name travel on the private broker, never to clients; logs carry neither (FR-009); the mail password is read by one more service. |
| 2 Generated code | Not affected: no REST, GraphQL or protos change, so no client is regenerated. |
| 3 Separate services, provider-neutral persistence | Pass. The email library is used by the service that decides to send (spec 010: the job runs inside its caller). The new unread count is a provider-neutral operation implemented in all three providers (FR-011). |
| 4 Test-first | Pass (task order). |
| 5 Front-end | Not affected. |
| 6 Backward compatibility | Pass, with one operational change: Notifications needs `Email__*` outside Development (FR-007). The broker message only gains optional fields. |
| 7 Spec-driven | Pass. |
| 8 Two modes equal | Pass: the same tracking and the same decision in both modes (US3). No contract of either mode changes. |

## Design Decisions

### D1. Who knows what
- The API knows the data (accounts, names, addresses, read state); Notifications knows presence. Notifications has no database, so the API sends what the email needs together with the notification (FR-006). The API does not know presence, so it cannot decide.
- `Notification` (in `Models.Kafka`) gains `RecipientEmail` and `SenderName`, both `string?`. The text and the picture come from `Notification.Message`, which already carries them.
- `CreateMessageCommandHandler` already builds one `Notification` per chat member. For a member other than the sender it asks a collaborator, `IOfflineEmailDataBuilder.BuildAsync(recipientId, senderId, chatId, ct)` (`API.Core/Abstractions`, implemented by `OfflineEmailDataBuilder` in `API.Core/Services`, scoped, registered in `CoreServiceCollectionExtensions`), which returns `null` or an `OfflineEmailData` (`RecipientEmail`, `SenderName`), and copies the two values. The builder:
  1. reads the recipient's profile with `IProfileAgnosticService.GetByIdAsync` (one cheap read; a recipient without an address ends here);
  2. counts the unread messages of that chat with `IChatAgnosticService.GetUnreadCountAsync(chatId, recipientId)` (D2), after the message is saved, and returns `null` unless the count is 1 (the new message itself);
  3. reads the sender's profile once per scoped instance (a dictionary keyed by sender id) and composes `FirstName LastName`, each trimmed and joined by one space.
  It never throws: a failed read gives `null` and a warning with the exception type only (FR-008), because the message is saved and a failed request would make the client send it again. Cancellation passes through. The handler asks for the recipients one after the other, because the reads share the request's database context. The sender's own copy gets neither field (AS1.6).
- Clients never get the two fields (FR-006): the consumer pushes only the payloads inside the notification (`Message`, `LinkPreview`, ...), never the `Notification` itself, and that stays so. `MessageDto` is unchanged.
- Alternatives rejected: a shared presence record in Redis, so that the API decides (the owner chose that Notifications sends the email itself); `GetChatsAsync` for the unread count (computes every chat of the account, several queries in some modes; FR-011); a digest of all unread chats (needed that call, and the owner preferred one email per chat).

### D2. The unread count of one chat (FR-005, FR-011)
New `IChatAgnosticService.GetUnreadCountAsync(string chatId, string accountId, CancellationToken)` returning `int`: the messages of that chat that the account did not send and that are newer than the last message the account marked as read in that chat (all of them when it never read one). It is the rule that `GetChatsAsync` already uses for `UnreadCount` in each provider, limited to one chat:
- **MySQL (EntityFramework):** `ChatRepository` counts `Messages` of the chat with `SenderId != accountId` and `Id >` the largest `MessageId` in `ChatMessageStatuses` for that account and chat (0 when none); the service decodes the ids with the codec (spec 008) like its neighbours.
- **MongoDB:** `ChatRepository` finds the account's most recently read message of the chat, takes its creation date (0 when none) and counts the chat's messages of others that are newer.
- **Cosmos DB:** no new query. The service reads the messages and the read statuses of that one chat through the two existing repository methods (the chat is a partition of its own) and applies the rule of its chat list: unread are the messages of others created after the latest read date (0 when nothing was read, so a chat never read counts every message of the others).
The three rules are the ones each provider already uses for `UnreadCount` (EF by message id, MongoDB by the creation date of the last read message, Cosmos DB by the read date).
The EF and MongoDB services map ids and call their repository, so their service tests mock it; the queries are tested against EF's in-memory provider and Mongo2Go, as the chat-list queries already are. Cosmos DB has no emulator in the tests, so its rule is tested in the service with mocked repositories. The quickstart has a row per provider the owner uses for a check against a real database.

### D3. Presence in both modes (FR-001, US3)
`IConnectionManager` stays the one source of truth. SignalR already calls it. For GraphQL, `AuthenticatedSocketInterceptor.OnConnectAsync` adds the socket after validation (key: a new id per socket, kept in `HttpContext.Items`), and `OnCloseAsync` removes it. The interceptor currently stores only the account id in `HttpContext.Items`; it also stores the socket id. `ConnectionManager` is registered in both modes (it already is; only the hub used it). `GetConnectionIds` is changed to return an empty set instead of null for an unknown account (the caller already null-checks).

### D4. Building the email (FR-004, AS4.2)
`NewMessageEmailBuilder.Build(address, senderName, text, hasImage)` → `EmailMessage` (the record of spec 010). A pure static class, tested without any host. Rules: sender fallback "Someone"; text taken from `Text` (the raw message; `TextHtml` is never used, because `HtmlGenerator` does not escape the user's text and adds `<p>`, `<span>` and `<a>`), trimmed and cut at 300 text elements (`StringInfo`/`TextElementEnumerator`, so surrogate pairs and emoji sequences stay whole) with `…`; URLs stay plain text (no `<a>`, no link preview; AS4.4); picture without text → "<name> sent you a picture." and no text; with text and picture → the text and the line "The message includes a picture."; HTML built by escaping the five characters `& < > " '` in every inserted value (text and sender name), so that emojis stay as they are (`WebUtility.HtmlEncode` would turn them into numeric entities), and line breaks turned into `<br>` after escaping; the plain text part carries the same words. The subject strips control characters (header injection) from the name.
**Where the wording lives.** In a new `Localization.resx` of the Notifications project, built like the one of `API.Core` (`ResXFileCodeGenerator`, an internal `Localization` class, templates parsed once with `CompositeFormat.Parse`), because the `API.Core` resource is not visible to Notifications and the Email library must stay free of message text. Keys: `MissedMessageSubject` (`New message from {0}`), `MissedPictureSubject` (`New picture from {0}`), `MissedMessageHeadline` (`{0} sent you a message:`), `MissedPictureHeadline` (`{0} sent you a picture.`), `MissedMessageIncludesPicture` (`The message includes a picture.`), `MissedMessageHtml` and `MissedMessagePlainText` (the frame: headline, the message, `Open LetsTalk to reply.`, footer `All the best, LetsTalk team.` of the sign-in email), `MissedMessageTextHtml` (the block that holds the text) and `MissedMessageNoteHtml` (the line about a picture). The HTML templates hold markup only: the builder encodes every value before it goes into a placeholder. `Localization.Designer.cs` is written by hand in the shape of the existing one. The wording is in English like the sign-in email. **The link to the app (AS1.8).** `ApplicationUrlSettings` (`Configuration.Models`, shared by the services) gains `Frontend`, the address of the web app, next to `Api` and `Authentication`; Notifications registers the section with `Configure<ApplicationUrlSettings>` and ships `https://127.0.0.1:4200` in its `appsettings.json`, as the other services ship their local addresses (spec 005: addresses have no defaults in code). `OfflineMessageEmailer` passes `Frontend` to `Build(address, senderName, text, hasImage, appUrl)`. The builder links only an absolute http or https address (`Uri.TryCreate`, then `AbsoluteUri`, so a `javascript:` or relative value never becomes a link), and escapes it as an attribute value. The line itself comes from four small resources, so that the frame has no broken link when the address is missing: `MissedMessageOpenHtml` (`<p>Open <a href="{0}">LetsTalk</a> to reply.</p>`), `MissedMessageOpenHtmlNoLink`, `MissedMessageOpenPlainText` (`Open LetsTalk to reply: {0}`) and `MissedMessageOpenPlainTextNoLink`; the two frames take the line as one more argument.

### D5. Consumer (FR-002, FR-003, FR-008)
`NotificationConsumer.Consume`: if `Message` is set, it first delivers as today, then calls `OfflineMessageEmailer.TryQueueAsync(notification)`:
1. Skip when the recipient has no `RecipientEmail` (the API leaves it empty for a recipient who has no address, is the sender, or already has unread messages in the chat).
2. Skip when `GetConnectionIds(RecipientId)` is not empty.
3. Build (D4) and `IEmailQueue.EnqueueAsync`. `EmailQueueFullException` and any other exception are caught and logged by type only (FR-008, FR-009); the consumer never throws because of an email.
The class is separate from the consumer so that it is tested with mocks, without MassTransit.

### D6. Registration and settings (FR-007)
`AddNotificationsServices` calls `services.AddEmail(configuration, isDevelopment)` (spec 010) and registers the emailer. The email settings section, defaults and validation are unchanged. `NotificationsModeTests` and other registration tests gain the `Email:*` keys (or run in Development).

### D7. Configuration and docs
No new setting, no new state. The deployed Notifications `appsettings.json` gets the same `Email` section as the API. `README.md` (secrets table: the `LetsTalk__Email__*` row says the API and Notifications), `CLAUDE.md` (the `Email` sentence, Notifications bullet) and `deployment.md` say so.

## Test plan
- `NewMessageEmailBuilderTests`: the link to the app in both parts, escaped in the HTML attribute; no link for a missing, relative, `javascript:` or otherwise not http(s) address; text; picture only; text and picture; long text cut; emojis kept (including ❤️ and a flag) and not cut in half at the limit; markup in the text and in the name is escaped, not interpreted; URL stays text; name fallback; control characters out of the subject; subject for a picture. (FR-004, AS1.1 to AS1.3, AS4.2 to AS4.4)
- `OfflineMessageEmailerTests`: the configured address of the app reaches the email, and a missing one gives an email without a link; no address; connected; queue full; queue throws; logs carry no address, name or text. (AS1, AS4.1, FR-008)
- `ConnectionManagerTests` (extend): unknown account gives an empty set.
- `NotificationConsumerTests`: a message notification is delivered as before, only its `Message` payload, and then offered to the emailer; the other kinds are delivered and never reach the emailer; (FR-003, FR-006)
- GraphQL socket tests (next to `SubscriptionTests`): an accepted socket is registered and removed on close; a rejected socket is not registered. (US3)
- `OfflineEmailDataBuilderTests`: returns the address and the composed sender name when the count is 1; `null` when the count is more than 1 or 0, or the profile has no address (the count is not read then); reads the sender's profile once for several recipients; returns `null` and logs only the exception type when a read fails; lets cancellation through. (FR-005, FR-006, FR-008, AS2)
- `CreateMessageCommandHandlerTests` (extend): the recipient's copy carries what the builder returns, the sender's copy gets nothing and the builder is not asked for the sender, a `null` result leaves both fields empty. (FR-006)
- Persistence service tests for `GetUnreadCountAsync` in the three providers, with mocked repositories (ids decoded, the count returned). (FR-011)
- Registration tests of Notifications: `AddEmail` is registered; Development without settings starts. (FR-007)
- Quickstart rows for the real mail server, a browser and each database in use (see `quickstart.md`).
