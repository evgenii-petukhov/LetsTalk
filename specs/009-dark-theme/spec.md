# Feature Spec: Dark theme

**Feature folder**: `specs/009-dark-theme`\
**Status**: Implemented 2026-12-15; walk-through done with mocked data, the items that need the real back end are open (T920)\
**Created**: 2026-12-15\
**Depends on**: nothing (`master` includes specs 001 to 008)

## Problem
The web app is light only. It tells the browser not to darken it, so a person who uses their device in dark mode gets
a bright screen, which is tiring at night and unlike their other apps.

## Goal
The web app looks dark when the device is set to dark, and light when it is set to light. The light look stays as it is.

## User Stories

### US1 - The app matches the device (P1)
As a person whose device is in dark mode, I open the app and see it dark.
- **AS1.1** Given the device is set to dark, when I open any page, then it is shown dark from the first paint, with no
  bright flash.
- **AS1.2** Given the device is set to light, when I open any page, then it looks as it did before this feature.
- **AS1.3** Given the app is open, when the device setting changes (by hand or on a schedule), then the app follows at
  once, without a reload and without losing what I typed.

### US2 - Everything stays readable (P1)
As a user in dark mode, I can read and operate every part of the app.
- **AS2.1** Given dark mode, then the sign-in pages, privacy policy, profile, chat and account lists, chat header,
  messages, link previews, the compose area, the call panels, the empty and error states and the pop-up notes are all
  dark or suit a dark page, with no leftover white areas.
- **AS2.2** Given dark mode, then I can tell apart hovered and selected rows, message bubbles from the chat background,
  enabled from disabled buttons, and the unread counter.

## Functional Requirements
- **FR-001** The app MUST use the dark look when the device prefers dark, and the light look otherwise (also when the
  device states no preference).
- **FR-002** A change of the device preference MUST apply to the open app at once.
- **FR-003** The app MUST NOT offer its own theme setting and MUST NOT store a theme.
- **FR-004** Every page, control and state MUST follow the theme, including the parts the browser draws (form fields,
  scroll bars).
- **FR-005** The light look MUST be unchanged.
- **FR-006** The video call screens and the image viewer, which are already dark, stay the same in both themes.
- **FR-007** The colour identity (the gradient backdrop, the yellow header of the chat list, the green and red call
  buttons) MUST stay recognisable in the dark look.

## Non-Functional Requirements
- **NFR-001** In the dark look, text MUST have a contrast of at least 4.5:1 against its background, and icons and
  large text at least 3:1. The white labels on the green and red call buttons are excepted: these buttons are the same in
  both themes (FR-007) and were below this before the feature.
- **NFR-002** Colours used by the app MUST be defined in one place, so a later change to a theme is made once.
- **NFR-003** No back-end change and no new data.

## Edge Cases
- A browser that cannot report a preference shows the light look.
- Uploaded pictures and link preview images are shown as they are; they are not darkened.
- The default avatar picture is the same in both themes.
- Emoji are drawn by the device and are not changed.

## Success Criteria
- **SC-001** A walk through every page of the quickstart in dark mode finds no white area and no unreadable text.
- **SC-002** The same walk in light mode finds no visible difference from before.

## Out of scope
- A theme selector in the app, and remembering a choice per browser or account.
- `frontend-next/`.
- Redesign of layout, spacing, fonts or icons.
