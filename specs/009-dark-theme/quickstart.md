# Quickstart: Dark theme

Start the back end (`RunAll.ps1`) and the app, then open `https://127.0.0.1:4200`.

To switch the theme without changing Windows: Chrome DevTools, "Rendering" tab, "Emulate CSS media feature
prefers-color-scheme". Also check once with the real setting (Windows Settings, Personalization, Colors).

## Walk-through, in dark and then in light
In light, compare with a build of `master`: there must be no visible difference (SC-002).

1. Sign-in page and login by email: empty, filled, invalid field, disabled button, outline button. (AS2.1)
2. Privacy policy, including its scroll bar.
3. Profile: fields, disabled email, floating labels, avatar upload on hover.
4. Chat list and account list: header, hover, selected row, unread counter, new chat button, log out.
5. A chat: header, own and received messages, link preview, image, emoji-only message, scroll bar.
6. Compose area: typing, send enabled and disabled, attach button.
7. Chat that does not exist (not found state) and, with the API stopped, the error state.
8. A pop-up note (error or new message).
9. Call: incoming call, ongoing call panel, video call; image viewer. (FR-006)
10. A narrow window (below 576 px): mobile body and panels.

## Live change and first paint
- With a half-typed message, switch the theme: the app changes at once and the text stays. (AS1.3)
- In dark, reload with network throttling: no white flash. (AS1.1)
- In light and dark, the browser's local storage holds nothing about a theme. (FR-003)
