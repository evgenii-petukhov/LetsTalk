# Feature Spec: Send sign-in emails from a background job in the API

**Feature folder**: `specs/010-email-background-job`\
**Status**: Draft 2026-12-15. Decision of the owner: the API hands each email to an in-process queue that a background job sends, with retries; the separate Email service and its broker topic and queue are removed.\
**Created**: 2026-12-15\
**Depends on**: none (specs 001 to 009 are merged)

## Problem
Sending an email is the whole job of the Email service: it receives a request from the API through the event broker and passes it to the mail server. It has no state, no interface of its own and no other caller. Yet it is a separate service, and that costs:
- one more process to host, monitor and restart (production runs on free tiers, spec 004);
- one more broker topic and queue, with their own settings in two places;
- a second copy of the broker wiring and of the start-up code.

Nothing in this job needs a service of its own: it does not need independent scaling, a different security boundary or a different release cycle.

## Goal
The API sends the sign-in email itself, from a background job, so that no Email service has to run, and the person who asks for a code still gets the email as before, also when the mail server is briefly unavailable.

## User Stories

### US1 - The sign-in email still arrives (P1)
As a user, when I ask for a sign-in code, I receive the email with the code, with the same sender, subject and text as today.
- **AS1.1** Given a code was created for an address, then one email with that code is sent to that address.
- **AS1.2** Given a code already exists and is still valid (no new code was created), then no email is sent, as today.
- **AS1.3** Given the request for the code is answered, then the answer does not wait for the mail server: it is as fast as when the mail server is slow.

### US2 - A short problem at the mail server does not lose the email (P1)
- **AS2.1** Given the mail server refuses or does not answer at the first attempt, then the job tries again, a limited number of times, with a growing wait between attempts, and the email is sent when an attempt succeeds.
- **AS2.2** Given every attempt fails, then the failure is logged as an error that names the attempts but never the address, the code or a password, and the job continues with the next email.
- **AS2.3** Given one email keeps failing, then the emails behind it in the queue are still sent (they are not blocked for longer than the attempts of that one email).

### US3 - The API stops and starts simply (P2)
- **AS3.1** Given the API is asked to stop while emails are waiting, then it stops promptly and the waiting emails are not sent (owner's decision, 2026-12-15: acceptable, see the trade-off).
- **AS3.2** Given the API starts, then the job is running; there is nothing to start by hand.

### US4 - The operator has one service less (P1)
- **AS4.1** Given the new version is deployed, then no Email service runs, and no broker topic or queue for emails is needed.
- **AS4.2** Given the API runs in any environment other than Development and the mail settings are missing or wrong, then the API does not start and the message names the missing key, never a value (as spec 005 does for the Email service today).
- **AS4.3** Given the API runs in Development and the mail settings are missing or wrong, then the API starts, a warning at the start says that emails are disabled and names the keys that are missing (never a value), and a request for a code still succeeds but sends nothing (owner's decision, 2026-12-15).

## Functional Requirements
- **FR-001** The API MUST send the sign-in email from a background job that runs for as long as the API runs. The request for a code MUST NOT wait for the mail server (AS1.3).
- **FR-002** The email MUST have the same sender, subject, plain text and HTML as today. The text of the emails does not change.
- **FR-003** The handler MUST put an email on the queue only when a new code was created (AS1.2), as today.
- **FR-004** A failed attempt MUST be repeated up to a configured number of attempts (default 3), with a wait that grows between attempts (default first wait 5 seconds, doubling). The attempts and the first wait are settings with defaults in code, checked at start (spec 005).
- **FR-005** The queue MUST be limited in size (default 1000 emails). When it is full, putting an email on it MUST fail visibly (the request for the code answers 503 Service Unavailable with a message, and no stack trace), and MUST NOT drop the email silently. The code is already stored when the queue refuses the email, so a new request before the code expires creates no new code and sends no email (FR-003); the 503 message MUST say so, and MUST NOT promise that asking again sends the email (owner's decision, 2026-12-16, after the review comment on pull request 30).
- **FR-006** One failing email MUST NOT stop the job or block the other emails for longer than its own attempts (AS2.3).
- **FR-007** On shutdown the job MUST stop promptly. Emails still waiting, and an attempt that is running, are abandoned without being sent (AS3.1).
- **FR-008** A failure MUST be logged as a warning per attempt and as an error after the last one. The logs MUST NOT contain the address, the code, the body or any mail server credential (constitution 1). A success MUST be logged at the information level without the address.
- **FR-009** The mail server settings keep their six keys and their validation (spec 005), but the section is renamed from `EmailService` to `Email` (owner's decision, 2026-12-15), because there is no Email service any more, and they are read by the API. This is a breaking change of the configuration only: the old names (`EmailService:*`, `LetsTalk__EmailService__*`) are no longer read, and the operator sets the values again under `Email` (once, in the deployed `appsettings.json` and in the local environment variables). Validation: outside Development the API MUST NOT start when one is missing or out of range (AS4.2). In Development the same failure MUST disable emails instead of stopping the API (FR-012).
- **FR-012** In Development, when the mail settings fail validation, the API MUST start with emails disabled: no job runs, putting an email on the queue succeeds and discards it, and the start-up warning of AS4.3 is logged once. The warning and the discard MUST NOT carry the address, the code or any value. Any other environment never disables emails.
- **FR-010** The Email service project, its entries in the solution, the solution filter and `RunAll.ps1`, the send-email message, and the `SendEmailRequest` topic and queue (with their settings) MUST be removed, because nothing uses them any more (AS4.1).
- **FR-011** No REST, GraphQL or notification contract changes (constitution 8): the answer of `generate-login-code` is the same.

## Non-Functional Requirements
- **NFR-001** The mail server password is read by the API process after this change, so it joins the other required secrets of the API (constitution 1). It is never logged and never returned.
- **NFR-002** The load is the same as today: one email per created code.
- **NFR-003** Application code depends on one small contract for putting an email on the queue, not on the mail library (constitution 3).

## Known trade-off (accepted by the owner, 2026-12-15)
The queue lives in the memory of the API. If the API stops or crashes while an email is waiting, the email is lost; nothing is sent on shutdown (FR-007). The person who asked for the code then has no email, and gets a new code only after the old one has expired. This is accepted because the retries (FR-004) cover the usual causes, the window is a few seconds, and a user can ask again. The broker-based alternative (the API consumes its own event) was considered and rejected: it keeps the topic and queue and adds nothing but durability for a one-off code.

## Edge Cases
- Several API instances behind one address each hold their own queue and send their own emails; nothing is shared, so nothing is sent twice.
- The mail server is down for longer than all attempts take: those emails are lost (AS2.2); users ask again.
- A burst of requests faster than the mail server accepts them fills the queue; the requests over the limit fail (FR-005) instead of piling up without limit. Their codes stay stored, so those users get an email only by asking again after the code has expired, as with any lost email (see the trade-off). Removing the stored code on a refusal was considered and rejected: it needs a new call to the Authentication service, for a case that needs as many waiting emails as the queue holds.
- A restart that happens while an attempt is running: the attempt is cancelled with the shutdown and the email is lost (FR-007).
- Development with only some of the mail keys set: the settings fail validation, so emails are disabled and the warning names the missing keys (FR-012). In Development without mail settings a sign-in code is created but not delivered; locally the owner reads it from the Redis cache (owner's statement, 2026-12-15), so nothing is logged for that.

## Success Criteria
- **SC-001** With no Email service running, a sign-in code arrives by email.
- **SC-002** The quickstart shows: the email arrives; a request for a code answers quickly with a slow mail server; a mail server that fails once is retried and the email arrives; a mail server that always fails gives the error log and the next email still goes; outside Development the API refuses to start without a mail setting, and in Development it starts with emails disabled and says so.
- **SC-003** The solution builds and all tests pass without the Email service project.

## Out of scope
- Other kinds of email (only the sign-in code exists today) and a template system.
- A durable queue, an outbox or a dead-letter queue (see the trade-off).
- Alerting on failed emails (a log entry is enough for now).
- Changing the sender, the texts or the mail server.
- Splitting the job out again later: it stays easy to do, because the job depends only on the queue contract.
