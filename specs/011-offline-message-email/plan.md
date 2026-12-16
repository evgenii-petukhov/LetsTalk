# Implementation Plan: Email a user about a new message when they are not connected

**Spec**: [spec.md](spec.md)

## Summary
The API fills two new optional fields of the `Notification` broker message (`RecipientEmail`, `UnreadChats`) for message notifications. The Notifications service, which knows who is connected, handles a message notification as before and, when the recipient has no connection, builds the email and puts it on the email queue of spec 010 (`AddEmail`, registered in this service too). The API only adds the data (the address and a digest of the unread chats) when the new message is the recipient's first unread message in that chat (the stored read state decides, so Notifications keeps no memory). Connection tracking, now only done for SignalR, is extended to the GraphQL socket, so both modes decide the same way.

## Constitution Check
| Principle | Status |
|---|---|
| 1 Security first | Pass, with a note (NFR-001): the address and name travel on the private broker, never to clients; logs carry neither (FR-009); the mail password is read by one more service. |
| 2 Generated code | Not affected: no REST, GraphQL or protos change, so no client is regenerated. |
| 3 Separate services | Pass. The email library is used by the service that decides to send (as spec 010 prescribes: the job runs inside its caller). Notifications keeps its own state (connections). |
| 4 Test-first | Pass (task order). |
| 5 Front-end | Not affected. |
| 6 Backward compatibility | Pass, with one operational change: Notifications needs `Email__*` outside Development (FR-007). The broker message only gains optional fields. |
| 7 Spec-driven | Pass. |
| 8 Two modes equal | Pass: the same tracking and the same decision in both modes (US3). No contract of either mode changes. |

## Design Decisions

### D1. Who knows what
- The API knows the data (accounts, names, addresses); Notifications knows presence. Notifications has no database, and giving it one is out of proportion, so the API sends what the email needs together with the notification (FR-006). The API does not know presence, so it cannot decide.
- `Notification` (in `Models.Kafka`) gains `RecipientEmail` (`string?`) and `UnreadChats` (`List<UnreadChatSummary>?`). `UnreadChatSummary` (record, `Models.Kafka`): `ChatName`, `UnreadCount`, `SenderName`, `Text`, `HasImage`, `LastMessageDate`. `CreateMessageCommandHandler` already builds one `Notification` per chat member; for a member other than the sender it asks a new collaborator, `IUnreadDigestBuilder.BuildAsync(recipientId, chatId, ct)` (`API.Core/Abstractions`, implemented by `UnreadDigestBuilder` in `API.Core/Services`, scoped, registered in `CoreServiceCollectionExtensions`), which returns `null` or an `UnreadDigest` (`RecipientEmail`, `Chats`) and never throws (a failed read gives `null` and a warning with the exception type only, FR-008, because the message is saved and the client would retry into a duplicate), and the handler copies the two values into the notification. The builder keeps the handler thin and holds the rules below. The handler asks for the recipients one after the other, because the reads share the request's database context. It first reads the recipient's profile with `IProfileAgnosticService.GetByIdAsync` (one cheap read; a recipient without an address ends here and costs no chat query), then the chat list with `IChatAgnosticService.GetChatsAsync(accountId)` after the message is saved, and takes `UnreadCount` of the message's chat (spec FR-006); only when it is 1 (the new message itself) does it build `UnreadChats` from the chats with `UnreadCount` > 0, newest `LastMessageDate` first, at most 10: for each, the latest message through `IMessageAgnosticService.GetPagedAsync(chatId, 0, 1)` and the display name of its sender through `GetByIdAsync` (one read per distinct sender; the text and the picture flag come from the message). `GetChatsAsync` is the existing call, so no persistence provider changes (a one-chat count method would touch all three; NFR-002). The sender's own copy gets neither field (AS1.6). A display name is `FirstName LastName` trimmed.
- The consumer clears both fields before it hands the notification to the connections (FR-006: clients never get them). `MessageDto` is unchanged.
- Alternative rejected: the API decides from a shared presence record in Redis. The owner chose that Notifications sends the email itself (2026-12-16).

### D2. Presence in both modes (FR-001, US3)
`IConnectionManager` stays the one source of truth. SignalR already calls it. For GraphQL, `AuthenticatedSocketInterceptor.OnConnectAsync` adds the socket after validation (key: a new id per socket, kept in `HttpContext.Items`), and `OnCloseAsync` removes it. The interceptor currently stores only the account id in `HttpContext.Items`; it also stores the socket id. `ConnectionManager` is registered in both modes (it already is; only the hub used it). `GetConnectionIds` is reused for the "connected" test, but is changed to return an empty set instead of null for an unknown account (the caller already null-checks).

### D3. No tracker
The first version of this spec remembered, in Notifications, the chats already emailed and cleared them when the recipient connected. That rule treated "connected" as "has seen the messages", which is wrong (owner's scenario, 2026-12-16), and the memory was lost on restart. The stored read state replaces it (D1).

### D4. Building the email (FR-004, AS4.2)
`NewMessageEmailBuilder.Build(address, unreadChats)` → `EmailMessage` (the record of spec 010). A pure static class, tested without any host. Rules: one block per chat (name, unread count, `<sender>: <text>`); sender fallback "Someone"; text taken from `Text` (the raw message; `TextHtml` is never used, because `HtmlGenerator` does not escape the user's text and adds `<p>`, `<span>` and `<a>`), trimmed and cut at 300 text elements (`StringInfo`/`TextElementEnumerator`, so surrogate pairs and emoji sequences stay whole) with `…`; URLs stay plain text (no `<a>`, no link preview; AS4.4); picture without text → "<name> sent a picture."; with text and picture → the text and the line "The message includes a picture."; more than 10 chats → the first 10 and "and <n> more"; HTML built with `WebUtility.HtmlEncode` for every inserted value (text, sender name, chat name), line breaks turned into `<br>` after encoding; the plain text part carries the same words. Subject per FR-004. Newlines in the text become `<br>` in the HTML after encoding. The subject strips control characters (header injection) from the name.
**Where the wording lives.** In a new `Localization.resx` of the Notifications project, built like the one of `API.Core` (`ResXFileCodeGenerator`, an internal `Localization` class, templates parsed once with `CompositeFormat.Parse`), because the `API.Core` resource is not visible to Notifications and the Email library must stay free of message text. Keys: `UnreadEmailSubjectOne` (`New message from {0}`), `UnreadEmailSubjectMany` (`Unread messages in {0} chats`), `UnreadEmailIntro`, `UnreadEmailChatPlainText` and `UnreadEmailChatHtml` (name, count, sender, text), `UnreadEmailPictureSent` (`{0} sent a picture.`), `UnreadEmailIncludesPicture`, `UnreadEmailMore` (`and {0} more`), `UnreadEmailHtml` and `UnreadEmailPlainText` (the frame around the chat blocks, with the footer `All the best, LetsTalk team.` of the sign-in email). The HTML templates hold markup only: the builder encodes every value before it goes into a placeholder. `Localization.Designer.cs` is written by hand in the shape of the existing one. The wording is in English like the sign-in email. The text of the email does not link to the app because the app address is not a setting of this service (out of scope; noted in deployment.md).

### D5. Consumer (FR-002, FR-003, FR-008)
`NotificationConsumer.Consume`: if `Message` is set, it first delivers as today (with the fields of D1 cleared), then calls `OfflineMessageEmailer.TryQueueAsync(notification)`:
1. Skip when the recipient has no `RecipientEmail` (the API leaves it empty for a recipient who has no address, is the sender, or already has unread messages in the chat).
2. Skip when `GetConnectionIds(RecipientId)` is not empty.
3. Build (D4) and `IEmailQueue.EnqueueAsync`. `EmailQueueFullException` and any other exception are caught and logged by type only (FR-008, FR-009); the consumer never throws because of an email.
The class is separate from the consumer so that it is tested with mocks, without MassTransit.

### D6. Registration and settings (FR-007)
`AddNotificationsServices` calls `services.AddEmail(configuration, isDevelopment)` (spec 010), registers the emailer. The email settings section, defaults and validation are unchanged. `NotificationsModeTests` and other registration tests gain the `Email:*` keys (or run in Development).

### D7. Configuration and docs
No new setting, no new state. The deployed Notifications `appsettings.json` gets the same `Email` section as the API. `README.md` (secrets table: the `LetsTalk__Email__*` row says the API and Notifications), `CLAUDE.md` (the `Email` sentence, Notifications bullet) and `deployment.md` say so.

## Test plan
- `NewMessageEmailBuilderTests`: emojis kept (including ❤️ and a flag) and not cut in half at the limit; `TextHtml`-like markup in the text is escaped, not interpreted; one chat; two chats newest first; more than 10 chats; subject for one and several chats; text, picture only, text and picture, long text cut, name fallback, markup escaped in HTML, control characters out of the subject. (FR-004, AS1.1 to AS1.3, AS4.2)
- `OfflineMessageEmailerTests`: no address; connected; sender's own copy; queue full; queue throws; logs carry no address, name or text. (AS1, AS2, AS4.1, FR-008)
- `ConnectionManagerTests` (extend): unknown account gives an empty set.
- `NotificationConsumerTests`: a message notification is delivered with the two fields cleared and then offered to the emailer; other kinds never reach the emailer. (FR-003, FR-006)
- GraphQL socket tests (next to `SubscriptionTests`): an accepted socket is registered and removed on close; a rejected socket is not registered. (US3)
- `CreateMessageCommandHandlerTests` (extend): the recipient's copy carries what the builder returns, the sender's copy gets nothing and the builder is not asked for the sender, and a `null` result leaves both fields empty. `UnreadDigestBuilderTests`: the chat list is not read for a recipient without an address; the recipient's copy carries the address and the digest when the chat's unread count is 1, and the digest lists every chat with unread messages with its latest message (AS2.2), newest first, capped at 10; nothing is added when the count is more than 1 (AS2.1, AS2.4) or 0; the sender's copy gets nothing; a member without an address gets nothing and no digest is built; the profile and the messages are read only when the count is 1. (FR-006)
- Registration tests of Notifications: `AddEmail` is registered; Development without settings starts. (FR-007)
- Quickstart rows for the real mail server and a browser (see `quickstart.md`).
