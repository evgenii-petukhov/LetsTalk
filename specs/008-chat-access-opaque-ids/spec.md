# Feature Spec: Chat access checks and non-guessable identifiers

**Feature folder**: `specs/008-chat-access-opaque-ids`\
**Status**: In progress (started 2026-12-15). Findings and options are in `research.md`.\
**Created**: 2026-12-14\
**Depends on**: none (specs 001 to 007 are merged)

## Problem
With the MySQL database, the addresses of the app show counting numbers (`/messenger/chat/44`), so anybody can name a
chat, a message or a user that is not theirs by trying the next number.

The numbers only make this easy. The real weakness is that several operations do not check whether you are allowed to
use that chat or message. Today any signed-in user can:

- send a message into any chat, including a chat between two other people;
- mark any message in any chat as read;
- ring the members of any chat, and answer their calls;
- put a link preview or a picture preview on anybody's message. A link preview is saved once per link and reused, so a
  false title or picture can also show up under other people's messages with the same link.

Reading the messages of a chat is already limited to its members.

## Goal
1. Only the members of a chat can act in it, and only the app itself can add previews, in every database and both
   communication modes. A refusal does not reveal whether the chat or message exists.
2. With MySQL, the IDs the app sends out look random (GUIDs), so nobody can work out the next one. The stored data is
   not changed: no database migration.

Goal 2 is a second line of defence. It does not replace goal 1.

## User Stories

### US1 - Only members act in a chat (P1)
- **AS1.1** Given I am not a member of a chat, when I send a message to it, then it is refused exactly as for a chat
  that does not exist, nothing is stored and nobody is notified.
- **AS1.2** Given I am not a member of a chat, when I mark a message in it as read, start a call in it, answer a call
  in it, or report a call connection or error for it, then it is refused and nothing is stored, sent or recorded.
- **AS1.3** Given I am a member of chat X, when I ask to mark a message as read and name chat X, but the message is
  in chat Y, then it is refused and nothing is stored.
- **AS1.4** Given I am a member, then sending, reading, marking and calling work as before.

### US2 - Previews are set only by the app's own background processes (P1)
A **preview** is what the app adds to a message shortly after it is sent: the card with a title and picture for a link,
or a smaller copy of a sent picture. A **background process** makes it: the app starts it when the message is sent,
without waiting for it, and it reports the preview back on behalf of the user who posted the message (how it is
started: `research.md`). For this, the app gives it a **background token**, which a browser never receives.

- **AS2.1** Given I am signed in, when I try to set a preview on any message, even my own, then it is refused.
- **AS2.2** Given I posted a message with a link or a picture, when the background process reports its preview, then it
  is accepted and the chat members are notified, as before.
- **AS2.3** Given a background process works for one user, when it reports a preview for a message that someone else
  posted, or that is not in the named chat, then it is refused and nothing is stored.

### US3 - IDs cannot be guessed (P1)
- **AS3.1** Given the database is MySQL, then every chat, message, user and link preview ID in addresses, responses,
  notifications and sign-in tokens is a GUID; none is a counting number.
- **AS3.2** Given the same stored item, then its ID is the same every time and on every server, so bookmarks and open
  pages keep working across restarts.
- **AS3.3** Given a number (`44`), a made-up GUID or an ID of the wrong kind (a user's ID used as a chat ID), then the
  answer is the same as for something that does not exist, never a server error.
- **AS3.4** Given the database is MongoDB or Cosmos DB, then IDs are as before.

### US4 - The switch is safe to roll out (P2)
- **AS4.1** Given I was signed in before the update, then after it I am asked to sign in once; no page shows a server
  error because of the old sign-in.
- **AS4.2** Given MySQL is selected and the secret key for IDs is missing or too short, then the service stops at start
  with a message that names the setting (as spec 005).

## Functional Requirements
- **FR-001** Sending a message, marking as read, starting a call, answering a call and reporting a call connection or
  error MUST be refused unless the signed-in user is a member of the named chat.
- **FR-002** Marking as read MUST also be refused unless the message is in the named chat.
- **FR-003** A refusal under FR-001 or FR-002 MUST look the same as for a chat that does not exist.
- **FR-004** The two preview reports MUST be accepted only with a background token, which the app gives to its own
  background processes and never to a browser.
- **FR-005** A preview report MUST be refused unless the message is in the named chat and was posted by the user the
  token was issued for.
- **FR-006** With MySQL, outside the database every chat, message, user and link preview ID MUST be a GUID, and the
  stored numbers MUST NOT appear.
- **FR-007** The GUID MUST be made from the stored number and a secret key of the installation, MUST be turned back into
  the number only with that key, MUST differ between kinds of item, and MUST need no lookup table and no change to the
  database structure or data.
- **FR-008** Only the exact form the app issues (lower case) MUST be accepted.
- **FR-009** The secret key MUST NOT be committed, MUST NOT be logged and MUST be required only with MySQL.
- **FR-010** A sign-in from before the update, or made under another secret key, MUST be treated as signed out.
- **FR-011** Routes, request and response shapes, the GraphQL schema and the front ends MUST NOT change.

## Success Criteria
- **SC-001** With two test users who share no chat with a third, every operation of FR-001 against the third one's chat
  is refused, in both communication modes (quickstart Q1).
- **SC-002** With MySQL, a walk through the app (sign-in, chat list, messages, picture, link, call) shows no counting
  number in addresses, responses or notifications (Q3).
- **SC-003** The database structure and the stored rows are the same before and after the update (Q4).

## Out of Scope
- Changing IDs in MongoDB or Cosmos DB, or the IDs of stored pictures (already random).
- Who may download a picture: any signed-in user who knows its random ID, as today.
- Who may start a chat with whom: anyone with anyone, as today.
- Cleaning up data that may already have been written through the gaps above.
- Rate limiting, and an audit log of refused attempts.
- Changing the secret key without signing everybody out.

## Assumptions (the owner confirms or changes these at review)
- A1: The access checks (US1, US2) belong to this feature, although the request was about IDs, because hard-to-guess
  IDs alone leave the weakness in place.
- A2: One forced sign-in at the update is acceptable.
- A3: Old bookmarks with numbers stop working.
- A4: One more secret key to manage (for MySQL installations) is acceptable.
