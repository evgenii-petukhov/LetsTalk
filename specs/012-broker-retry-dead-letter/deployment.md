# Deployment notes: retry and dead letter topics

- New Kafka topics: `letstalk-image-resize-request-topic-dlt`, `letstalk-link-preview-request-topic-dlt`, `letstalk-remove-image-request-topic-dlt`. They are created on first use if the broker allows it; otherwise create them before the deployment, with access as restricted as the original topics.
- New optional settings `Resilience:Consumer` (waiting times) in the four consuming services. Nothing is required.
- No change of messages or contracts, so the services can be deployed in any order. Deploy the API first if possible: it holds the rule that makes a repeated image preview harmless.
