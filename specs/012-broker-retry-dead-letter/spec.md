# Feature Spec: Retry failed messages, keep the ones that still fail, and make repeated messages harmless

**Feature folder**: `specs/012-broker-retry-dead-letter`\
**Status**: Draft 2026-12-27. Decisions of the owner (2026-12-27): no dead letter topic for notifications, no store of handled message ids, no replay tool.\
**Created**: 2026-12-27\
**Depends on**: specs 001 to 011 (merged).

## Problem
The services exchange work through an event broker. With Kafka, the default:
- **A failed message is lost.** A handler that fails once logs the error, and the message is counted as done. There is no second attempt and no copy. An image keeps no preview, a removed picture may stay in storage.
- **A crash repeats finished work.** The broker is told what was handled only once a minute (or every 5000 messages). After a crash or a kill, everything handled since then arrives again.
- **Repeated work is not always harmless.** A second resize of the same image stores a second file and abandons the first. A second new-message notification raises the unread counter and shows the browser notification again.

The AWS broker mode already keeps failed messages in an error queue, but it does not wait and try again in any way the project has chosen.

## Goal
A short failure heals by itself, a lasting failure leaves the message where the owner can find it, and a message that arrives twice has the same visible result as one that arrives once.

## Delivery promise
A message is handled **at least once**. Exactly once is not possible: a handler changes things outside the broker (files, the database through the API, emails, open connections), and it can stop between the change and the report to the broker. So this feature makes repeats **rare** (FR-009) and **harmless** (FR-010 to FR-014).

## User Stories

### US1 - A short problem does not lose work (P1)
- **AS1.1** Given a handler fails and the cause passes within the retries, then the work is done, with no action by anybody.
- **AS1.2** Given a handler fails, then each retry waits longer than the one before, or as long, as configured.
- **AS1.3** Given the service stops while a message waits for a retry, then the message is handled again after the restart.

### US2 - A lasting problem leaves a trace (P1)
As the owner, I can see which work failed, and why.
- **AS2.1** Given an image resize, link preview or picture removal fails on every attempt, then a copy of the message is stored in that job's dead letter topic, with the original content, the place it came from and the reason.
- **AS2.2** Given a message of those three jobs cannot be read at all, then it is stored the same way.
- **AS2.3** Given the dead letter topic cannot be written to, then the message is not counted as done, and the service keeps trying.
- **AS2.4** Given a message was stored in a dead letter topic, then the following messages are handled as usual.
- **AS2.5** Given a live notification (a new message, a preview, a call) fails on every attempt, then it is logged and dropped: the client loads the stored state when it next connects, and an old call must not ring.

### US3 - A crash repeats as little as possible (P1)
- **AS3.1** Given a service is killed, then at most the messages that were being handled, and not yet reported, arrive again: normally one per topic partition.

### US4 - A repeated message changes nothing visible (P1)
- **AS4.1** Given an image preview is reported twice for one message, then the message keeps its first preview, and the extra file is removed from storage.
- **AS4.2** Given the same file is reported twice (a repeated call), then the file is not removed.
- **AS4.3** Given a link preview is reported twice, then the message has one preview.
- **AS4.4** Given a picture removal runs twice, then the second run succeeds.
- **AS4.5** Given the web app receives a notification of a message it already has, then the unread counter does not grow and no browser notification is shown.

## Functional Requirements
- **FR-001** A handler failure MUST be followed by further attempts, with a configured list of waiting times. Shipped values: 1, 5 and 15 seconds for the three jobs; 1, 1 and 1 second for notifications (a waiting notification holds back every user's notifications).
- **FR-002** The waiting times MUST be settings with defaults and validation, as in spec 005. An empty list turns retries off.
- **FR-003** Both broker modes (Kafka, AWS) MUST retry in the same way.
- **FR-004** With Kafka, image resize, link preview and picture removal MUST each have a dead letter topic named after its topic with the ending `-dlt`. A message goes there after the last attempt fails, or at once when it cannot be read.
- **FR-005** A dead letter MUST hold the original key, content and headers unchanged, and add: the original topic, partition and offset, the error type and message, and the time.
- **FR-006** A message MUST NOT be counted as done before its dead letter is stored.
- **FR-007** Every retry, dead letter and dropped notification MUST be logged with topic, partition, offset and error type. Logs hold no token, address, name or message text.
- **FR-008** In AWS mode the existing error queues stay the place for failed messages; this feature adds no dead letter code there.
- **FR-009** With Kafka, each handled message MUST be reported to the broker as soon as it is done, not in batches.
- **FR-010** A message MUST keep the first image preview saved for it. A later report MUST NOT replace it.
- **FR-011** A later report with a different file MUST queue the removal of that file. A report with the file already saved MUST queue nothing.
- **FR-012** A later image preview report MUST still notify the chat members and clear the cache (the first handling may have stopped before it did).
- **FR-013** Link preview saving and picture removal MUST succeed when repeated.
- **FR-014** The web app MUST ignore the effects of a new-message notification whose message is already the chat's last known one, in both communication modes.
- **FR-015** No REST, GraphQL or SignalR contract changes.

## Non-Functional Requirements
- **NFR-001** A dead letter holds what the original message holds, including the background token of image and link jobs (valid 1 hour). Dead letter topics stay as private as the original topics and keep messages no longer than the broker's retention.
- **NFR-002** No new data store.

## Decisions (confirmed by the owner, 2026-12-27)
1. **Notifications get no dead letter topic.** Replaying them is useless, and they carry addresses and message text.
2. **No store of handled message ids.** With FR-009 the repeat window is very small, and such a store has the same gap between doing the work and recording it. Each handler is made safe to repeat instead.
3. **No replay tool.** The owner reads a dead letter with the broker's own tools.

## Known trade-offs
- A retry holds back the messages behind it in the same partition.
- Reporting every message costs one more broker call per message.
- A repeated notification may reach a client twice, and a very narrow crash window may send a second email about a missed message.
- A resize that saved its file but could not report it leaves that file in storage.
- A dead-lettered image or link job cannot be replayed after its token expired.
- A permanent error (for example a deleted message) is retried like a temporary one.

## Out of Scope
- Exactly-once delivery, a replay tool or a screen for dead letters, alerts on dead letters.
- The Lambda paths for image processing and link previews (they do not use the broker).
- Failures when a message is published.
- Where a new consumer group starts to read.
