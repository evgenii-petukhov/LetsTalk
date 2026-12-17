# Feature Spec: Email a user about a new message when they are not connected

**Feature folder**: `specs/011-offline-message-email`\
**Status**: Draft 2026-12-16. Decisions of the owner: the Notifications service sends the email itself; one email per chat, sent when the chat gets its first unread message, showing only that message (decided 2026-12-16, replacing a digest of all unread chats, which needed the heavy chat-list query of every persistence provider).\
**Created**: 2026-12-16\
**Depends on**: specs 001 to 010 (merged). Reuses the email library of spec 010.

## Problem
A user learns about a new message from a notification on an open connection (SignalR in REST mode, a GraphQL subscription in GraphQL mode). When no tab is open, there is no connection and the notification goes nowhere, so the user does not know that somebody wrote to them.

## Goal
When a message arrives for a user who has no open connection, and the user's profile has an email address, the user gets an email that says who wrote and what, so they can come back to the app.

## User Stories

### US1 - I am told about a message I missed (P1)
As a user with no open tab, when somebody writes to me, I get an email.
- **AS1.1** Given the recipient has no open connection and has an email address, when a text message arrives, then one email is sent with the sender's name and the message text.
- **AS1.2** Given the message is a picture without text, then the email names the sender and says that a picture was sent, and shows no text.
- **AS1.3** Given the message is a picture with text, then the email shows the text and mentions the picture.
- **AS1.4** Given the recipient has an open connection, then no email is sent.
- **AS1.5** Given the recipient has no email address in the profile, then no email is sent and nothing fails.
- **AS1.6** Given the sender is the recipient (the notification of the sender's own copy), then no email is sent.
- **AS1.7** Given the recipient read the chat up to the last message and then closed the tab (or never had it open), when a new message arrives, then an email is sent.
- **AS1.8** Given the address of the web app is set, then the line "Open LetsTalk to reply" links to it: in the HTML part the word LetsTalk is the link, in the plain-text part the address follows the line. Given it is not set, or is not an absolute http or https address, then the line has no link and the email is otherwise the same.

### US2 - My inbox is not flooded (P1)
- **AS2.1** Given the recipient has unread messages in a chat (an email was sent for the first of them), when more messages arrive in that chat, then no further email is sent, whether or not the recipient connected and disconnected in between.
- **AS2.2** Given the first unread message arrives in each of two chats, then two emails are sent, one per chat, each showing the first unread message of its chat and nothing about the other chat.
- **AS2.3** Given the recipient read a chat (so it has no unread messages), then the next message in it, if the recipient is not connected, sends an email again.
- **AS2.4** Given the recipient is connected when the first unread message arrives (no email), and disconnects without reading, then later messages in that chat send no email (the chat already has unread messages; see the trade-off).

### US3 - The two modes behave the same (P1)
- **AS3.1** Given the app runs in REST mode or in GraphQL mode, then "connected" and the emails behave identically (constitution 8).

### US4 - Nothing private leaks (P1)
- **AS4.1** Given an email is sent, fails or is skipped, then logs and error messages contain no address, no name and no message text.
- **AS4.2** Given the message text or the sender's name contains markup, then the HTML of the email shows it as plain text (escaped).
- **AS4.3** Given the text contains emojis, then they appear unchanged in the email, also when the text is shortened (no broken character).
- **AS4.4** Given the text contains a URL, then the email shows it as plain text: no link is created, no link preview is added, and the URL counts toward the 300 characters like any other text.

## Functional Requirements
- **FR-001** The Notifications service MUST decide at the time it handles a message notification whether the recipient has an open, signed-in connection. "Connected" means: at least one SignalR connection registered for the account, or one open authenticated GraphQL subscription socket.
- **FR-002** When a new message notification reaches a recipient who is not connected, who is not the sender, who has an address, and for whom the new message is the only unread message of that chat, the service MUST put one email on the email queue of spec 010 (the same mail server, sender, retries and logging rules). The request that created the message MUST NOT wait for the email.
- **FR-003** Only the notification that carries a new message triggers an email. Link previews, image previews, calls and connection requests never do.
- **FR-004** The email MUST show the sender's display name (first and last name; "Someone" when both are empty) and the message: the text, taken from the raw `Text` of the message, never from the generated `TextHtml` (which is not escaped), shortened to 300 characters (text elements, so an emoji is never cut in half) with an ellipsis when longer; a picture without text is shown as "sent a picture" with no text (AS1.2, AS1.3). The subject is `New message from <name>`, or `New picture from <name>` for a picture without text. Plain text and HTML parts both exist; the HTML part escapes everything it shows (AS4.2). The only link that the email makes is the one to the app, built from the setting `ApplicationUrls:Frontend` of the Notifications service (AS1.8), never from the message. The chat is not named separately: every chat of the app is one-to-one, so the chat is the sender.
- **FR-005** Whether a message is the first unread one MUST come from the stored read state, not from a memory in the Notifications service. The service keeps no memory of sent emails, so a restart or a second instance causes no extra email.
- **FR-006** The API MUST add the recipient's address and the sender's display name to the message notification, and only for recipients other than the sender who have an address and for whom the new message is the only unread message of its chat (checked after the message is saved), so that Notifications needs no database. The text and the picture come from the message that the notification already carries. Nothing else changes in the notification, the REST and GraphQL contracts, or the data that clients receive (the address and the name are not part of what the Notifications service pushes to clients).
- **FR-007** The Notifications service MUST read the email settings of spec 010 (section `Email`) with the same validation: outside Development it does not start without them; in Development it starts with emails disabled and a warning, as the API does. The API MUST keep reading them for the sign-in email. The service also reads `ApplicationUrls:Frontend`, the address of the web app (AS1.8); it is optional, because an email without a link is still useful.
- **FR-008** A failure to read the data for the email in the API (the message is already saved) MUST NOT fail the request or stop the notification: the notification goes out without the email data, and the failure is logged by its type only. A failing email MUST NOT disturb the delivery of the notification on the open connections, and MUST NOT make the broker consumer fail or repeat the message.
- **FR-009** Logs MUST NOT contain the address, the name or the text (AS4.1). A skipped or sent email may be logged at the debug or information level by count only.
- **FR-010** No REST, GraphQL or SignalR contract changes. The broker message `Notification` gains two optional fields (FR-006), which older consumers ignore.
- **FR-011** The unread check of FR-005 MUST NOT use the chat list of the account, which every persistence provider computes for all chats (several queries in some modes). A new operation of the provider-neutral contract, `IChatAgnosticService.GetUnreadCountAsync(chatId, accountId)`, MUST count only the messages of that one chat that the account did not send and has not read, with identical behavior in MySQL, MongoDB and Cosmos DB (constitution 3).

## Non-Functional Requirements
- **NFR-001** The broker now carries the recipient's address and the sender's name for message notifications. The text of the message already travels on it, so this adds no new class of data, but the topic and queue stay private to the services (constitution 1).
- **NFR-002** Extra cost per message in the API, also when the recipient is online (only Notifications knows that): one profile read per recipient other than the sender, for a recipient with an address one count of that chat (FR-011), and, once per message when any recipient qualifies, one profile read of the sender.
- **NFR-003** The Notifications service keeps no new state.

## Known trade-offs (accepted by the owner, 2026-12-16 unless noted)
- A waiting email is lost when the Notifications service stops (as in spec 010; accepted again 2026-12-16).
- A chat whose first unread message arrived while the recipient was connected, and that the recipient left unread, sends no email later (AS2.4): the rule is "first unread message", and the recipient was there when it came.
- The email shows only the first unread message of its chat, so when more arrive before the user returns, the email is out of date by that much. Two chats give two emails.
- With more than one instance of Notifications, the list of connections is per process (already so today), so "connected" may be wrong.
- A tab that is open but idle counts as connected: no email. A connection that dropped less than a moment ago counts as disconnected, and the email arrives even if the user returns a second later.
- No setting lets a user switch the emails off (out of scope; the only way is to remove the address, which signs them out of the email login).
- Notifications now needs the mail server password too, so the secret is stored for two services. Not a concern: the owner gives every service the same environment file (2026-12-16).
- The email shows a stranger's words from the app's own sender address. A sender must share a chat with the recipient, and a chat sends at most one email until it is read; links are never made clickable (AS4.4). No further defence is built (one user, owner's server).

## Out of Scope
- A per-user opt-out, a digest of several messages or chats (considered and dropped, 2026-12-16), emails for calls or for link or image previews, a delay before sending (to give a returning user time to connect), and push notifications.
