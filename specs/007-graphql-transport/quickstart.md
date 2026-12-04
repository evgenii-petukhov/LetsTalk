# Quickstart: manual verification

Start with `RunAll.ps1`. "GraphQL mode" means `apiMode: 'graphql'` in `environment.ts`. Use two browser profiles, users A and B.

| # | Step | Expected |
|---|---|---|
| Q1 | A in GraphQL mode: sign in, open chats, page up through messages, edit profile with a new avatar | As in REST mode; network tab shows `/graphql` for requests, `/api/Authentication/*` for the session |
| Q2 | A sends text with a link, then a picture, to B (GraphQL mode) | B gets the message, then the preview, without a reload |
| Q3 | Same with B in REST mode (second app instance), and the reverse | Same |
| Q4 | B in two tabs, one per mode | Both get the notification |
| Q5 | Video call between A (GraphQL) and B (REST), both directions | Rings, connects |
| Q6 | Set a short access-token lifetime, wait, send a message | One renewal, message sent |
| Q7 | Restart the notifications service | The app reconnects and receives again |
| Q8 | Sign out in one tab, then watch the socket | Connection closed, no retries |
| Q9 | Send invalid input and open an unknown chat | Same reaction as REST mode |
| Q10 | Repeat Q1, Q2, Q5 with both users in REST mode | Unchanged |
