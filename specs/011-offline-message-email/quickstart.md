# Quickstart: offline message email

Set the `LetsTalk__Email__*` variables for the API and for Notifications, and start all services. Use two accounts, A and B, both with an address you can read.

| # | Steps | Expected |
|---|---|---|
| Q1 | B has no tab open. A sends B a text message. | B gets one email: subject `New message from <A>`, one chat, A's name and the text. |
| Q2 | A sends B two more messages in the same chat. | No further email (the chat has unread messages). |
| Q3 | A writes to B in a second chat (B is still offline, chat 1 still unread). | A new email lists both chats, each with its latest message; chat 1 shows the newest of its messages. |
| Q4 | B opens the app, opens the chat so that the messages are read, then closes the tab. A writes again. | One email again. |
| Q4b | B opens the app without reading the chat, and closes the tab. A writes again. | No email (the chat still has unread messages). |
| Q5 | B has the app open. A writes. | No email; B sees the message. |
| Q6 | B has no tab open. A sends only a picture. | An email that says A sent a picture, with no text. |
| Q7 | A sends the text `<b>hi</b> & bye`. | The email shows it literally, not in bold. |
| Q8 | Repeat Q1 in the other mode (set `Features:ApiMode` and `apiMode` to the other value on all three). | The same result. |
| Q9 | Remove B's address from the data (or use an account without one) and send. | No email, no error in the logs. |
| Q10 | Check the logs of Notifications after Q1 to Q9. | No address, name or text. |
| Q11 | A sends a message of 400 characters that ends in emojis, and one with `😀 ❤️ 🇫🇮`. | The long one is cut with `…` without a broken character; the emojis show unchanged. |
| Q12 | A sends `look https://example.com/a?b=1&c=2`. | The email shows the URL as text, escaped, with no link tag from us (the mail client may still make it clickable). |
