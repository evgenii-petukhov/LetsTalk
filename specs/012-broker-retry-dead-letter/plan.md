# Plan: Retry, dead letter topics and safe repeats

**Spec**: [spec.md](spec.md).

## What happens today (MassTransit 8.5.10, read from its source)
- A Kafka topic endpoint has auto-commit off and commits after `CheckpointMessageCount` (5000) messages or `CheckpointInterval` (1 minute).
- Its constructor calls `DiscardFaultedMessages()`: the error pipe is `GenerateFaultFilter` then `DiscardErrorTransportFilter`, and `PublishFaults` is false. So a failed message counts as done.
- `DiscardErrorTransportFilter` calls the next filter, so a filter added with `ConfigureError` afterwards runs.
- Deserialization runs inside the same rescue pipe, so unreadable messages reach the error pipe too. `UseMessageRetry` does not cover them.
- A timeout inside a consumer is turned into `ConsumerCanceledException` and handled as a failure. A cancellation by shutdown is not.

## Design

### D1 - A new project `Infrastructure/LetsTalk.Server.Messaging`
Holds the broker rules once, for the four consuming services. Not in `Resilience`, which the Lambdas reference and which must not get MassTransit.
- `ConsumerRetrySettings` (in `Configuration.Models`, defaults `[1, 5, 15]` seconds) and `ConsumerRetrySettingsValidator` (in `Configuration/Validation`; each value positive, total at most 60 seconds), section `Resilience:Consumer`. Notifications ships `[1, 1, 1]` in its `appsettings.json`.
- `UseConsumerRetry(provider)`: `UseMessageRetry(r => r.Intervals(...))`, or `r.None()` for an empty list, configured before `ConfigureConsumer`, on Kafka topic endpoints and SQS receive endpoints.
- `UseCommitPerMessage()`: `CheckpointMessageCount = 1` (FR-009).
- `AddConsumerRetrySettings(configuration)` registers the settings.
- `UseDeadLetterTopic(context, topic)`: reads the keys as bytes and, with `ConfigureError`, adds `DeadLetterFilter` (FR-004). `AddDeadLetterProducer(configuration)` registers its client.
- A retry observer that logs (FR-007).

### D2 - `DeadLetterFilter` (`IFilter<ExceptionReceiveContext>`)
- Produces the raw bytes with a `Confluent.Kafka.IProducer<byte[], byte[]>` (a singleton, `Acks.All`, `AllowAutoCreateTopics`), so the content stays byte for byte, also when it cannot be read as the message type.
- Headers added: `dlt-original-topic`, `dlt-original-partition`, `dlt-original-offset`, `dlt-error-type`, `dlt-error-message`, `dlt-time`.
- If producing fails, it waits (1, 2, 4 ... 30 seconds) and tries again until it succeeds. A failed offset is passed by the next committed one, so it must not give up while other messages can still be handled: it ends only when MassTransit cancels the message, which on a stop happens after the queued messages are skipped, and lets the cancellation through, so the offset is not committed (FR-006). It does not watch the "application stopping" signal, which comes earlier. A stop with an unwritable dead letter topic therefore takes until the stop timeout.
- **Verified in the source (T711):** in the error pipe `TryGetPayload<KafkaConsumeContext>` gives topic, partition and offset, and `TransportHeaders` gives the headers, decoded as UTF-8 text (of a repeated header name only the first value). The key is **not** there: `TopicEndpoint<T>` reads keys as `Ignore`, while the producer sends a string key. So the three job endpoints become `TopicEndpoint<byte[], T>` and the filter takes the key from `KafkaConsumeContext<byte[]>`. Headers are written back from the decoded text, so they are unchanged when they are text, which MassTransit's headers are.

### D3 - Notifications
Retry and commit per message; no dead letter filter. A final failure stays discarded, and is logged by the retry log of D1 (FR-007, AS2.5).

### D4 - Image preview (FR-010 to FR-012)
- New contract method `IMessageAgnosticService.GetImagePreviewAsync(messageId, chatId)` returning `ImagePreviewServiceModel?`, in MySQL, MongoDB and Cosmos DB.
- `SetImagePreviewCommandHandler`, after the sender check:
  - no preview yet: as today;
  - a preview exists: do not save. If the reported file name differs, publish `RemoveImageRequest` with the reported file and storage type.
  - In both cases notify the members (with the kept preview) and clear the cache.
- The check and the save are not atomic; one consumer per partition makes two reports at the same moment unlikely.

### D5 - Link preview and removal (FR-013)
No change needed. Tests pin the behaviour: `SetLinkPreview` twice, and the removal consumer run twice with the local file service. The S3 file service creates its client itself, so it has no unit test; S3 answers the removal of a missing object with success.

### D6 - Web app (FR-014)
`SignalrHandlerService.handleMessageNotification` (used by both transports): when `chats` shows that the chat's `lastMessageId` equals `messageDto.id`, return after `addMessage` (which already ignores a known message). `chats` is read before `setLastMessageInfo`.

## Test plan
- `Messaging.Tests`: settings validator; dead letter headers and unchanged key and value; produce failure repeated, cancellation let through; a consumer test on an in-memory endpoint for the retry count.
- Registration tests of the four services: the settings are read and validated, and the bus builds in both broker modes. MassTransit does not show a Kafka endpoint's settings from outside, so `CheckpointMessageCount` 1 is tested on `UseCommitPerMessage` itself.
- `API.Core.Tests`: the three image preview cases.
- Persistence service tests for `GetImagePreviewAsync` in the three providers.
- `signalr-handler.service.spec.ts`: repeated notification.
- `Messaging.Tests` also run the endpoint rules on the real Kafka pipeline against the mock broker built into librdkafka (no installation): dead letter after the retries, unreadable message, commit after each message, stop before the dead letter is stored. The mock broker cannot create topics on request, so these endpoints leave out `CreateIfMissing`.
- The behaviour of the running services against a real broker is checked by `quickstart.md`.

## Constitution check
No violations. Principle 3: the new method exists in all three providers. Principle 8: no contract change; D6 covers both modes.
