# Quickstart: manual checks

Set the secret once (any random text of 32 characters or more), for example in PowerShell:
`[Environment]::SetEnvironmentVariable('LetsTalk__EntityIds__Key', [guid]::NewGuid().ToString('N') + [guid]::NewGuid().ToString('N'), 'User')`,
then open a new terminal and start the app with `RunAll.ps1` (MySQL mode).

Accounts: A and B share a chat; C shares no chat with them.

- **Q1 Members only.** As C, with C's session, send `POST /api/Message` with the id of the A-B chat, then `MarkAsRead`,
  `StartOutgoingCall` and `HandleIncomingCall` with it. Each is refused like an unknown chat; A and B receive nothing.
  Repeat in GraphQL mode.
- **Q2 Previews.** Send a message with a link and one with a picture: both previews appear. Then call
  `PATCH /api/Message/SetLinkPreview` with a signed-in user's session: 403.
- **Q3 No numbers.** Sign in, open the chat list, a chat, older messages, a picture, a link, a call. Addresses,
  responses and notifications (browser developer tools) show only GUIDs. `/messenger/chat/44` shows no chat and no
  server error.
- **Q4 Data untouched.** No new migration; the `id` columns still hold numbers.
- **Q5 Old session and start-up.** Sign in on `master`, switch to the branch without flushing Redis, reload: the app
  asks to sign in, no error page. Remove the variable and start the API: it stops and names `EntityIds:Key`.
