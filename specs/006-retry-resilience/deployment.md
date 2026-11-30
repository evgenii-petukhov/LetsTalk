# Deployment notes: retry of short-lived failures

Applies to the release of `specs/006-retry-resilience`. No secret, connection string, database or API contract change.

## What changes
A call between services that fails for a reason that usually passes within seconds is now repeated before it is reported as failed.

| Where | Calls that repeat | Repeated when | Not repeated |
|---|---|---|---|
| ImageProcessing service | the report of a finished image to the API | connection lost or refused, an attempt that takes longer than 30 s, answers 408, 429, 502, 503, 504 | any other answer (400, 401, 403, 404, 500 ...) |
| LinkPreview service | the report of a finished preview to the API, and the download of the page | the same | the same |
| Image and link Lambdas | the same calls | the same, with the default numbers | the same |
| API, FileStorage service, Notifications (calls to the Authentication service) | validating, revoking and issuing a token, ending a session | the Authentication service cannot be reached (gRPC status `Unavailable`) | starting a session, renewing a session, generating a login code, checking a login code (always one attempt), and any refusal by the service |

The pauses grow with a random variation, and no pause is longer than the maximum (10 s). With the defaults the HTTP pauses average about 0.9 s, 1.2 s and 2.1 s (measured over 400 runs; the first is 0.04 to 1.4 s, the third 0.2 to 4 s), about 4 s in all. The gRPC pauses are random between 0 and a ceiling that doubles (1 s, 2 s, 4 s), about 3.5 s in all on average and 7 s at most. An HTTP answer that states how long to wait (`Retry-After`) is obeyed up to 10 s. There is no circuit breaker or rate limit.

One effect to know: a repeated image or link report may reach the API twice, so a chat member can get the notification twice. The stored data is the same either way.

## Order of the release
1. Deploy the services (ImageProcessing, LinkPreview, API, FileStorage, Notifications). They may go in any order: the change is local to each caller.
2. **Redeploy both Lambda packages** (`LetsTalk.Server.ImageProcessing.Lambda`, `LetsTalk.Server.LinkPreview.Lambda`). They carry their own copy of the code, and nothing changes for them until their packages are replaced. The Lambda packages now include `Polly.Core.dll`.

## Settings
All optional, with defaults in the code; the shipped `appsettings.json` of each service lists them. Change them in the **deployed** `appsettings.json`, or with an environment variable that has the `LetsTalk__` prefix (such a variable wins over the file), for example `LetsTalk__Resilience__Http__MaxRetryAttempts=5`.

```json
"Resilience": {
  "Http": {
    "MaxRetryAttempts": 3,
    "Delay": "00:00:01",
    "MaxDelay": "00:00:10",
    "AttemptTimeout": "00:00:30",
    "TotalTimeout": "00:01:40"
  }
}
```
(`Resilience:Http` in the ImageProcessing and LinkPreview services.)

```json
"Resilience": {
  "Grpc": {
    "MaxAttempts": 4,
    "InitialBackoff": "00:00:01",
    "MaxBackoff": "00:00:10"
  }
}
```
(`Resilience:Grpc` in the API, FileStorage and Notifications services.)

| Setting | Default | Allowed | Meaning |
|---|---|---|---|
| `Http:MaxRetryAttempts` | 3 | 0 to 10 | repeats after the first attempt; `0` switches the repeat off |
| `Http:Delay` | 1 s | 100 ms to 1 min | the typical first pause; later pauses grow, with a random variation (not a plain doubling) |
| `Http:MaxDelay` | 10 s | the `Delay` to 5 min | the longest pause, also when the answer asks for a longer one |
| `Http:AttemptTimeout` | 30 s | 1 s to 10 min | the longest wait for one attempt |
| `Http:TotalTimeout` | 100 s | the `AttemptTimeout` to 30 min | the longest wait for the whole call (equal to the time a call could take before this release) |
| `Grpc:MaxAttempts` | 4 | 1 to 5 | all attempts including the first; `1` switches the repeat off |
| `Grpc:InitialBackoff` | 1 s | 100 ms to 1 min | the ceiling of the first pause; the real pause is random between 0 and the ceiling, and the ceiling doubles each time |
| `Grpc:MaxBackoff` | 10 s | the `InitialBackoff` to 5 min | the highest ceiling of a pause |

A value outside its range stops the service at its start, and the message names the key (as in spec 005). The Lambdas read no configuration; to change their numbers, change the defaults in `HttpRetrySettings` and redeploy.

## What you will see in the log
- **Every repeat** of an HTTP call: a warning `Retry <client>: attempt <n> after <reason>, next try in <s> s`. The client is `ImageResizeRequestConsumer`, `LinkPreviewApiClient` or `HttpClientService`; the reason is `HTTP 503` or an exception type. The Lambda log has the same text with the Lambda's name. The resilience library writes its own lines under the category `Polly` (for one repeat after a timeout: an error and two warnings, two of them with a stack trace). They show no address, token or message text, and they say what our line says, so the shipped `appsettings.json` of the two services silences them (`Serilog:MinimumLevel:Override:Polly` = `Fatal`). Remove that line to see them.
- **gRPC repeats** are written by the gRPC library at information level, one line `Call failed with gRPC error status. Status code: 'Unavailable' ...` for each failed attempt (the last one is followed by the error). The successful attempt writes no extra line. Turn on the `Grpc.Net.Client` category at debug level for the decisions behind them.
- **A call that still fails** after the last attempt ends as before: the consumer fails, the Lambda fails, the user's request gets the error. The number of attempts is the number of `Retry` warnings of that call plus one (the last attempt writes no warning of its own, only the error); with the defaults a call that never succeeds shows three warnings. In AWS the failed Lambda run is started again by the Lambda service itself (about 1 minute and about 3 minutes later, for an asynchronous call), which runs the whole job and its attempts again.

## Limits
- Repeats lengthen the time a failing call takes, up to `TotalTimeout` (100 s) for HTTP. `TotalTimeout` and `AttemptTimeout` are the only time limits of these clients: the `HttpClient`'s own 100 s limit is switched off for them, so a `TotalTimeout` above 100 s takes effect. A consumer that waits on a dead API therefore holds its message up to that long.
- A repeat does not help when the other side is down for longer than the total time. The message broker's own redelivery was left out of this release (see `research.md`).
- The window of the repeats is short: about 4 s of pauses for HTTP (plus the time of each attempt, up to `AttemptTimeout`), and 3.5 s on average for gRPC (7 s at most). A service that needs longer to start again is not covered; raise `Delay`, `MaxRetryAttempts` and, for gRPC, `MaxAttempts` and `InitialBackoff`.
- Only a service that refuses or drops the connection is repeated. A service that is stalled (suspended, held at a breakpoint) accepts the connection and does not answer: nothing fails, so nothing is repeated, and the call waits (HTTP: up to `AttemptTimeout`, then it is repeated; gRPC: without a limit).

## Rollback
Set `Resilience:Http:MaxRetryAttempts` to `0` and `Resilience:Grpc:MaxAttempts` to `1` in the deployed `appsettings.json` of each service and restart it, or deploy the previous build. For the Lambdas, redeploy the previous package. Nothing needs to be cleaned up.
