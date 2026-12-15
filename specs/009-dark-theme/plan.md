# Implementation Plan: Dark theme

**Spec**: [spec.md](spec.md)

## Summary
CSS only. The browser's `prefers-color-scheme` media query selects the theme. Bootstrap 5.3 is switched to its
media-query colour mode, the app's own colours become custom properties with a light and a dark value, and the
component stylesheets use those properties. No TypeScript in the app changes.

## Technical Context
Angular 21, SCSS, Bootstrap 5.3.8, ngx-toastr, vitest. Back end, API contracts, state and storage are not touched.

## Constitution Check
| Principle | Status |
|---|---|
| 1 Security first | Not affected. |
| 2 Generated code | Not affected. |
| 3 Provider-neutral persistence | Not affected. |
| 4 Test-first | Pass. Guard specs before the styles (D6); what only a browser can show is in the quickstart. |
| 5 Front-end conventions | Pass. Lint and stylelint must pass. `frontend-next/` untouched. |
| 6 Backward compatibility | Not affected. |
| 7 Spec-driven | Pass. |
| 8 Two communication modes | Not affected (no operation or notification changes). |

## Design Decisions

### D1. No script
The theme is chosen by CSS alone (FR-001 to FR-003): nothing to store, no start-up code, no flash, and a change of the
device setting applies at once. `index.html` changes `<meta name="color-scheme" content="light only">` to
`light dark`, so native fields and scroll bars follow too (FR-004).

### D2. Bootstrap in media-query mode
A new partial `src/app/shared-styles/_bootstrap.scss` forwards Bootstrap configured with
`$color-mode-type: media-query`. `styles.scss` and `app.component.scss` use it instead of `bootstrap/scss/bootstrap`.

Both must change together: `app.component.scss` has `ViewEncapsulation.None`, so it emits a second global copy of
Bootstrap that loads after `styles.scss`. Left in the default mode, its light `:root` variables would override the
dark ones.

The component stylesheets that import Bootstrap for its breakpoint mixins keep doing so: their copies are scoped to
the component, so their `:root` rules match nothing.

### D3. One theme file
`src/app/shared-styles/_theme.scss`, used once from `styles.scss`, defines `--lt-*` properties: the light values on
`:root`, the dark values on `:root` inside `@media (prefers-color-scheme: dark)`. Custom properties are inherited
through Angular's view encapsulation, so components only write `var(--lt-...)` (NFR-002). Light values are exactly
today's colours (FR-005). `--lt-surface` is `var(--bs-body-bg)` in both themes, so our panels match the background
Bootstrap gives floating labels.

| Token | Light (today) | Dark | Used by |
|---|---|---|---|
| `--lt-page-bg` | `#4158d0` | `#1b2250` | backdrop |
| `--lt-page-gradient` | `#4158d0`, `#c850c0`, `#ffcc70` | `#1b2250`, `#4a1f48`, `#5c4320` | backdrop |
| `--lt-surface` | `var(--bs-body-bg)` | `var(--bs-body-bg)` | messenger, profile, sign-in, privacy, mobile body |
| `--lt-surface-ring` | `rgb(255 255 255 / 40%)` | `rgb(255 255 255 / 12%)` | ring around panels |
| `--lt-text` | `#000` | `#dee2e6` | top panel, list rows, log out |
| `--lt-icon` | `#5a5a5a` | `#c4c7cc` | send, attach |
| `--lt-icon-disabled` | `#aaa9a9` | `#6c7078` | send, disabled |
| `--lt-border` | `rgb(0 0 0 / 40%)` | `rgb(255 255 255 / 30%)` | compose box, avatar ring |
| `--lt-panel-tint` | `rgb(0 0 0 / 10%)` | `rgb(255 255 255 / 7%)` | chat and account headers |
| `--lt-hover` | `rgb(0 0 0 / 5%)` | `rgb(255 255 255 / 6%)` | rows |
| `--lt-selected` | `rgb(0 0 0 / 10%)` | `rgb(255 255 255 / 12%)` | rows |
| `--lt-shadow` | `rgb(0 0 0 / 20%)` | `rgb(0 0 0 / 50%)` | sidebar, top panel |
| `--lt-control-bg` | `rgb(248 248 248)` | `#373b41` | round and call buttons |
| `--lt-control-shadow` | `rgb(0 0 0 / 35%)` | `rgb(0 0 0 / 60%)` | buttons, avatars, new chat icon |
| `--lt-bubble-bg` | `#ffffeb` | `#36342a` | message |
| `--lt-bubble-shadow` | `rgb(0 0 0 / 70%)` | `rgb(0 0 0 / 80%)` | message |
| `--lt-header-from` / `-to` | `rgb(255 197 35)` / `rgb(255 211 86)` | `#6e5310` / `#7c601a` | chat list header |
| `--lt-accent` | `#ffc523` | `#ffc523` | new chat button |
| `--lt-badge-bg` / `-text` | `#ffd356` / `#000` | `#ffd356` / `#212529` | unread counter |
| `--lt-accept` / `--lt-decline` / `--lt-on-call` | `#44b351` / `red` / `white` | same | call buttons |
| `--lt-error-icon` | `rgb(0 0 0 / 70%)` | `rgb(255 255 255 / 70%)` | error state |
| `--lt-empty-icon` | `rgb(0 0 0 / 30%)` | `rgb(255 255 255 / 40%)` | not found state |
| `--lt-overlay` / `-text` | `rgb(0 0 0 / 40%)` / `rgb(255 255 255 / 80%)` | same | avatar upload |
| `--lt-scrollbar-thumb` / `-border` | `rgb(0 0 0 / 10%)` / `rgb(0 0 0 / 20%)` | `rgb(255 255 255 / 15%)` / `rgb(255 255 255 / 25%)` | scroll bars |

The dark values are a starting point. They may be tuned during the walk-through as long as NFR-001 holds; a changed
value is changed in this table too.

### D4. Places that set no colour today
- `auto-resize-text-area` textarea: `background: transparent; color: var(--lt-text)` (black today), so it matches
  the compose box.
- Round and call buttons: `color: var(--lt-text)`, the black the browser gives them today.
- `.btn-outline-primary` in dark: Bootstrap keeps `#0d6efd`, which is below 4.5:1 on the dark surface. The theme file
  sets its text and border to `#6ea8fe` inside the media query (NFR-001). The selector is
  `:root .btn.btn-outline-primary`, because pages that import Bootstrap carry a scoped copy of the button rule that
  outranks a plain class selector.

### D5. Always dark
`video-call`, `incoming-call`, `ongoing-call-panel` and `image-viewer` keep their fixed colours (FR-006). Buttons
inside them follow the theme like all other buttons.

### D6. Guard specs
`src/app/shared-styles/theme.spec.ts` reads the files with `node:fs` (jsdom cannot evaluate SCSS or media queries):
- the light and dark blocks of `_theme.scss` define the same tokens;
- every `var(--lt-*)` in a stylesheet is defined;
- no colour literal in a stylesheet outside `_theme.scss` and the four files of D5;
- contrast of the text and icon pairs in dark (NFR-001), computed from the token values;
- `index.html` declares `light dark`; `styles.scss` and `app.component.scss` import Bootstrap only through D2.

## Risks
- A colour that comes from Bootstrap or the browser and is not in the inventory shows up only in the walk-through.
- Component style size budgets: none are set in `angular.json`, so no build limit is affected.

## Project Structure
```
frontend/src/
  index.html                          color-scheme
  styles.scss                         uses _bootstrap, _theme
  app/app.component.scss              uses _bootstrap, tokens
  app/shared-styles/_bootstrap.scss   new
  app/shared-styles/_theme.scss       new
  app/shared-styles/theme.spec.ts     new
  app/shared-styles/**, app/components/**/*.scss   literals to tokens
```
