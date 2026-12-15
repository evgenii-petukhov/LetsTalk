# Quickstart: manual checks

**Result:** Q1 to Q5 passed (run by the owner, 2026-12-15, on `ce9f59d2`).

Set the secret once (any random text of 32 characters or more), for example in PowerShell:
`[Environment]::SetEnvironmentVariable('LetsTalk__EntityIds__Key', [guid]::NewGuid().ToString('N') + [guid]::NewGuid().ToString('N'), 'User')`,
then open a new terminal and start the app with `RunAll.ps1` (MySQL mode).

Accounts: A and B share a chat; C shares no chat with them.

- **Q1 Members only.** Signed in as C, send `POST /api/Message` with the id of the A-B chat, then `MarkAsRead`,
  `StartOutgoingCall` and `HandleIncomingCall` with it. Each is refused like an unknown chat; A and B receive nothing.
  Repeat in GraphQL mode.
- **Q2 Previews.** Checks what the tests do not: a real token travelling from the Authentication service to the API.
  1. Restart everything with `RunAll.ps1`, so the Authentication service and the API both run the new code.
  2. Send one message with a link and one with a picture. Both previews appear. Use a link you have not sent before:
     a known link reuses its stored preview without calling the route.
  3. In the browser's developer console on the signed-in app, run this. It prints `403`.

     ```js
     fetch('https://127.0.0.1:5000/api/Message/SetLinkPreview', {
       method: 'PATCH',
       credentials: 'include',
       headers: { 'Content-Type': 'application/json' },
       body: JSON.stringify({ messageId: 'any', chatId: 'any', url: 'https://example.com', title: 'x' })
     }).then(r => console.log(r.status))
     ```
- **Q3 No numbers.** Sign in, open the chat list, a chat, older messages, a picture, a link, a call. Addresses,
  responses and notifications (browser developer tools) show only GUIDs. `/messenger/chat/44` shows no chat and no
  server error.
- **Q4 Data untouched.** No new migration; the `id` columns still hold numbers.
- **Q5 Old session and start-up.** Sign in on `master`, switch to the branch without flushing Redis, reload: the app
  asks to sign in, no error page. Remove the variable and start the API: it stops and names `EntityIds:Key`.
