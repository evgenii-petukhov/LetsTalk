# Quickstart: manual verification

Start with `RunAll.ps1`. "GraphQL mode" means `Features:ApiMode` is `graphql` for the API and Notifications and `apiMode: 'graphql'` in `environment.ts`. Use two browser profiles, users A and B. Q1 to Q9 run in GraphQL mode.

| # | Step | Expected |
|---|---|---|
| Q1 | A: sign in, open chats, page up through messages, edit profile with a new avatar | As in REST mode; network tab shows `/graphql` for requests, a `graphql-transport-ws` socket at `/notifications`, `/api/Authentication/*` for the session |
| Q2 | A sends text with a link, then a picture, to B | B gets the message, then the preview, without a reload |
| Q3 | Call a mirrored REST route (e.g. `GET api/Chat`) and `POST /notifications/negotiate` (SignalR) | The route answers 404; SignalR cannot connect |
| Q4 | B in two tabs | Both get the notification |
| Q5 | Video call between A and B, both directions | Rings, connects |
| Q6 | Set a short access-token lifetime, wait, send a message | One renewal, message sent |
| Q7 | Restart the notifications service | The app reconnects and receives again |
| Q8 | Sign out in one tab, then watch the socket | Connection closed, no retries |
| Q9 | Send invalid input and open an unknown chat | Same reaction as REST mode |
| Q10 | Switch back end and app to REST mode; repeat Q1, Q2, Q4, Q5 | Unchanged; the API's `/graphql` answers 404 and a GraphQL client of `/notifications` is never acknowledged |

## Results
2026-12-11, run by the owner with `RunAll.ps1`: **Q1 to Q10 passed**, Q1 to Q9 in GraphQL mode and Q10 in REST mode, including the video call (SC-001, SC-002). An earlier attempt had found that the API kept the services of the first GraphQL request, so sign-in failed on the next one; that was fixed before this run (research 7, `GraphQLRequestScopeTests`).
