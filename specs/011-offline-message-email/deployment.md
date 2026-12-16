# Deployment notes: offline message email

- Everything is deployed at once (owner, 2026-12-15).
- **Notifications now needs the mail server settings.** Set the six `Email` values (`Host`, `Port`, `UserName`, `Password`, `SenderAddress`, `SenderName`; same names as for the API) in the deployed Notifications `appsettings.json`, or as `LetsTalk__Email__*` environment variables locally. The services share one environment file, so the values are probably there already. Outside Development the service does not start without them; in Development it starts with emails disabled and a warning.
- The email has no link to the app, because the app address is not a setting of the Notifications service.
- A waiting email is lost when the service stops, and one extra email per chat is possible after a restart.
- The broker topic and queue of notifications are the same; the message only gains two optional fields, so the API and Notifications can be deployed in any order (an old Notifications ignores the fields; an old API sends none and no email follows).
