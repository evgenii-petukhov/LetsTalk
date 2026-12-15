# Tasks: Dark theme

**Inputs**: [spec.md](spec.md), [plan.md](plan.md), [quickstart.md](quickstart.md).\
**Conventions**: tests before code; vitest. `FE` = `frontend/`.\
**Commit message prefix: `Theme: `** (one line).\
**One commit per phase**, only when the owner approves, with the ticked `tasks.md`. Stage files by explicit path.

## Phase 0 - Setup
- [x] **T900** Branch `009-dark-theme` from `master`; commit the spec files alone.

## Phase 1 - Foundation (US1)
Tests first:
- [x] **T901** `theme.spec.ts`: `index.html` declares `light dark`; the two global stylesheets import Bootstrap only
  through `_bootstrap.scss`; light and dark define the same tokens; dark contrast pairs. (FR-001, NFR-001)

Then:
- [x] **T902** `_bootstrap.scss`; use it in `styles.scss` and `app.component.scss`. (D2)
- [x] **T903** `_theme.scss` with the tokens of D3; `color-scheme` in `index.html`. (D1, D3)
- [x] **T904** Backdrop and mobile body in `app.component.scss` use tokens. (FR-007)
- [x] **T905** `npm run test:run`, `npm run build`; the built CSS has the dark media query and no
  `[data-bs-theme=dark]` colour-mode block in the global styles (Bootstrap always writes `[data-bs-theme=light]`
  next to `:root`). **Checkpoint 1.**

## Phase 2 - Components (US2)
Tests first:
- [x] **T910** `theme.spec.ts`: every used token is defined; no colour literal outside the allowed files. (NFR-002)

Then:
- [x] **T911** [P] Shared mixins and partials: `scrollbars`, `center-container`; shared `top-panel`, `avatar`.
- [x] **T912** [P] Pages: `messenger`, `privacy-policy`, `profile`; the outline button rule. (D4)
- [x] **T913** [P] Sidebar: header, rows, selection, new chat button, log out, unread counter.
- [x] **T914** [P] Chat: bubble, compose area and textarea, send and attach, round and call buttons, error and not
  found states. (D4)
- [x] **T915** `npm run test:run`, lint, `npm run build`. Lint is run without `--fix` and must add no finding to
  the ones `master` already has. **Checkpoint 2.**

## Phase 3 - Verification and documentation
- [x] **T920** Walk through [quickstart.md](quickstart.md) in both themes; tune dark values if needed, in the theme
  file and in the table of D3. (SC-001, SC-002)
- [x] **T921** `CLAUDE.md`, "Frontend notes": colours are `--lt-*` tokens with a light and a dark value.
- [x] **T922** Set the spec status. **Checkpoint 3.**
