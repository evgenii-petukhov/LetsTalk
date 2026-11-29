# Quickstart: Retry short-lived failures

Run after the implementation, with the services started as usual (`RunAll.ps1`). Fill the Result column.

**"Stop a service" means end its process** (close the window, or stop debugging). Do not suspend it, and do not hold it at a breakpoint: a stalled service accepts the connection and never fails, so no repeat is started (an HTTP call is repeated after `AttemptTimeout`, a gRPC call just waits). The default windows are short (about 4 s of pauses for HTTP, 3.5 s on average for gRPC), so for a manual run start the service again quickly, or lengthen the numbers for the run, for example `LetsTalk_Resilience__Grpc__MaxAttempts=5`, `LetsTalk_Resilience__Grpc__InitialBackoff=00:00:05`, `LetsTalk_Resilience__Grpc__MaxBackoff=00:00:10` for the API (up to about 35 s), and `LetsTalk_Resilience__Http__MaxRetryAttempts=6` with `LetsTalk_Resilience__Http__Delay=00:00:05` for ImageProcessing or LinkPreview.

| # | Steps | Expected | Result |
|---|---|---|---|
| Q1 | Stop the API. Send an image in a chat (the upload goes through the API, so first send the image, then stop the API before the preview is ready; or stop the API for 10 seconds right after sending). Start the API again within about 30 seconds. | The ImageProcessing log shows warnings `Retry ImageResizeRequestConsumer: attempt N after ...`, then `New image preview added: message ..., image ...`, and the preview appears in the chat. | |
| Q2 | Same as Q1 for a link in a message. | The LinkPreview log shows retry warnings for `LinkPreviewApiClient`; the preview appears. | |
| Q3 | Keep the API stopped for longer than the total time (`TotalTimeout`, 100 s by default; about 2 minutes). | The consumer fails once, as before this feature, when the last attempt fails or `TotalTimeout` is reached; the log shows the retry warnings, and the error is a timeout of the retry pipeline, not `HttpClient.Timeout`. | |
| Q4 | With the longer gRPC numbers of the note above on the API, end the Authentication process, call any authenticated endpoint (a token check) and start the service again within about 20 s. Then repeat with the defaults and the service left down. | First run: the API log shows one `Call failed with gRPC error status ... Unavailable` line for each failed attempt, then the request succeeds. Second run: four such lines (`MaxAttempts`), the last failure reaches the user as an error, in about 3.5 s on average. | |
| Q5 | With the Authentication service stopped, request a login code. | One quick failure; no repeat; after starting the service the next request works and the e-mail is sent. | |
| Q6 | Send a link whose page returns 404. | One attempt only, no retry warning. | |
| Q7 | Set `Resilience:Http:MaxRetryAttempts` to `0` in the LinkPreview `appsettings.json` and repeat Q2. | No repeat; the failure appears at once. | |
| Q8 | Set `Resilience:Http:Delay` to `00:00:00` and start the service. | The service stops at start with a message that names `Resilience:Http:Delay`. | |
| Q9 | Redeploy both Lambdas; stop the API briefly while a preview is being made. | The Lambda log shows the repeat warning; the preview arrives after the API is back. | |
| Q10 | Check the retry warnings in all logs. | They contain the client name, the attempt and the reason, and no address, token or message text. | |
