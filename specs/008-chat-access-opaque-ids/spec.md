# Feature Spec: Chat access checks and non-guessable identifiers

**Feature folder**: `specs/008-chat-access-opaque-ids`\
**Status**: Draft for the owner's review (2026-12-14). Findings and options are in `research.md`.\
**Created**: 2026-12-14\
**Depends on**: none (specs 001 to 007 are merged)

## Problem
With the MySQL database, the addresses of the app show counting numbers (`/messenger/chat/44`), so anybody can name a
chat, a message or an account that is not theirs by trying the next number.

The numbers only make the targets easy to name. The weakness is that several operations do not check whether the
signed-in user may act on the target. Today any signed-in user can:

- send a message into any chat, including a chat between two other people;
- record "read" marks in any chat, for any message number;
- ring the members of any chat, and send data into their calls;
- attach a link preview or a picture preview to any message of anybody. A link preview is stored per link and reused,
  so a false title or picture for a link can also appear under other people's messages with the same link.

Reading the messages of a chat is already limited to its members.

## Goal
1. Every operation that acts on a chat or a message is allowed only to those who have that right, in every database
   and both communication modes. A refusal does not reveal whether the chat or message exists.
2. With MySQL, the identifiers that leave the server are random-looking values in the GUID form, from which the next
   or previous one cannot be worked out. The stored data is not changed: no database migration.

Goal 2 is a second line of defence. It does not replace goal 1.

## User Stories

### US1 - Only members act on a chat (P1)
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
without waiting for it, and it reports the preview back on behalf of the sender (how it is started: `research.md`).

- **AS2.1** Given a signed-in user sends a preview for any message, their own included, with their session credential,
  then it is refused.
- **AS2.2** Given a background process reports a preview for the message it was started for, then it is accepted and the
  chat members are notified, as before.
- **AS2.3** Given a background process reports a preview for a message that was not sent by the account it works for, or
  that is not in the named chat, then it is refused and nothing is stored.

### US3 - Identifiers cannot be guessed (P1)
- **AS3.1** Given the database is MySQL, then every chat, message, account and link preview identifier in addresses,
  responses, notifications and session credentials has the GUID form; none is a counting number.
- **AS3.2** Given the same stored item, then its identifier is the same every time and in every instance of the
  service, so bookmarks and open pages keep working across restarts.
- **AS3.3** Given a number (`44`), a made-up GUID or the identifier of another kind of item (an account identifier
  used as a chat), then the answer is the same as for an item that does not exist, never a server error.
- **AS3.4** Given the database is MongoDB or Cosmos DB, then identifiers are as before.

### US4 - The switch is safe to roll out (P2)
- **AS4.1** Given a user was signed in before the update, then after it they are asked to sign in once; no page shows a
  server error because of an old session.
- **AS4.2** Given MySQL is selected and the secret for identifiers is missing or too short, then the service stops at
  start with a message that names the setting (as spec 005).

## Functional Requirements
- **FR-001** Sending a message, marking as read, starting a call, answering a call and reporting a call connection or
  error MUST be refused unless the signed-in account is a member of the named chat.
- **FR-002** Marking as read MUST also be refused unless the message belongs to the named chat.
- **FR-003** A refusal under FR-001 or FR-002 MUST be indistinguishable from "no such chat".
- **FR-004** The two preview reports MUST be accepted only with a background credential, which the app issues to its
  own background processes and never to a browser.
- **FR-005** A preview report MUST be refused unless the message is in the named chat and was sent by the account of
  the credential.
- **FR-006** With MySQL, every identifier of a chat, message, account or link preview that leaves the database layer
  MUST have the GUID form, and the stored numbers MUST NOT leave it.
- **FR-007** The identifier MUST be derived from the stored number and a secret of the installation, MUST be
  reversible only with that secret, MUST differ between kinds of item, and MUST need no stored mapping and no change to
  the database structure or data.
- **FR-008** Only the exact form the app issues (lower case) MUST be accepted.
- **FR-009** The secret MUST NOT be committed, MUST NOT be logged and MUST be required only with MySQL.
- **FR-010** A session credential that names an account in another form (issued before the update, or under another
  secret) MUST be treated as not signed in.
- **FR-011** Routes, request and response shapes, the GraphQL schema and the front ends MUST NOT change.

## Success Criteria
- **SC-001** With two test accounts that share no chat with a third, every operation of FR-001 against the third one's
  chat is refused, in both communication modes (quickstart Q1).
- **SC-002** With MySQL, a walk through the app (sign-in, chat list, messages, picture, link, call) shows no counting
  number in addresses, responses or notifications (Q3).
- **SC-003** The database structure and the stored rows are the same before and after the update (Q4).

## Out of Scope
- Changing identifiers in MongoDB or Cosmos DB, or the identifiers of stored pictures (already random).
- Who may download a picture: any signed-in user who knows its random identifier, as today.
- Who may start a chat with whom: any account with any account, as today.
- Cleaning up data that may already have been written through the gaps above.
- Rate limiting, and an audit log of refused attempts.
- Changing the secret without signing everybody out.

## Assumptions (the owner confirms or changes these at review)
- A1: The access checks (US1, US2) belong to this feature, although the request was about identifiers, because
  non-guessable identifiers alone leave the weakness in place.
- A2: One forced sign-in at the update is acceptable.
- A3: Old bookmarks with numbers stop working.
- A4: One more secret to manage (for MySQL installations) is acceptable.
