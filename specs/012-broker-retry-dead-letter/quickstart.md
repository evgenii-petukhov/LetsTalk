# Quickstart: check retry, dead letters and repeats

Needs the local setup of `RunAll.ps1` in Kafka mode. The commands are for Git Bash.

```
export MSYS_NO_PATHCONV=1
# read a dead letter topic with its headers
docker exec kafka /opt/kafka/bin/kafka-console-consumer.sh --bootstrap-server localhost:9092 \
  --topic letstalk-image-resize-request-topic-dlt --from-beginning --property print.headers=true --timeout-ms 8000
# committed offsets and lag
docker exec kafka /opt/kafka/bin/kafka-consumer-groups.sh --bootstrap-server localhost:9092 --describe --group 1
```

| Row | Do | Expect |
|---|---|---|
| Q1 | Stop the API right after sending a picture, and start it again within the waiting times (lengthen them in settings for this row) | The preview appears; the log shows retries; the dead letter topic is empty |
| Q2 | With the image service stopped, send a picture, rename its file in storage, start the service | Four attempts, then one dead letter with the six headers |
| Q3 | After Q2, send a normal picture | Its preview appears |
| Q4 | Publish a line that is not JSON to the image resize topic | One dead letter, no retries, the service keeps running |
| Q5 | Send a picture and describe the group as soon as the preview appears | Lag is 0 |
| Q6 | Kill the image service (`Stop-Process`) just after a preview appears, start it again | No second preview file |
| Q7 | Reset the group's offset of the notification topic by -1 while Notifications is stopped, start it, with the web app open | No second unread count, no second browser notification |
| Q8 | Run Q7 in GraphQL mode | As Q7 |
| Q9 | Reset the offset of the image resize topic by -1 while the service is stopped, start it (within 1 hour of the picture) | The message keeps its first preview; the extra file is removed |
| Q10 | In AWS mode (if used), make a job fail | Retries, then the message is in the `_error` queue |
