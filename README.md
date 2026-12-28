# LetsTalk - Instant messenger 💬

![C#](https://img.shields.io/badge/c%23-%23239120.svg?style=for-the-badge&logo=c-sharp&logoColor=white)
![.Net](https://img.shields.io/badge/.NET-5C2D91?style=for-the-badge&logo=.net&logoColor=white)
![MySQL](https://img.shields.io/badge/mysql-%2300f.svg?style=for-the-badge&logo=mysql&logoColor=white)
![MongoDB](https://img.shields.io/badge/MongoDB-00684A?style=for-the-badge&logo=mongodb&logoColor=white)
![Apache Kafka](https://img.shields.io/badge/Apache%20Kafka-000?style=for-the-badge&logo=apachekafka)
![Redis](https://img.shields.io/badge/Redis-D82C20?style=for-the-badge&logo=redis&logoColor=white)
![Nginx](https://img.shields.io/badge/nginx-%23009639.svg?style=for-the-badge&logo=nginx&logoColor=white)
![Visual Studio](https://img.shields.io/badge/Visual%20Studio-5C2D91.svg?style=for-the-badge&logo=visual-studio&logoColor=white)
![Debian](https://img.shields.io/badge/Debian-A3002E?style=for-the-badge&logo=debian&logoColor=white)

![scheme](github-title.jpg)

🔴 [Live demo](https://letstalk.petukhov.fyi/)

## Description

LetsTalk is a messaging app for exchanging text messages, images, and video calls.

## Communication modes

The platform supports two ways of bidirectional communication between the front end and the back end:

| Mode | Requests (front end to back end) | Notifications (back end to front end) |
|---|---|---|
| REST API + SignalR | REST | SignalR |
| REST API + GraphQL | GraphQL queries and mutations, REST for the cases below | GraphQL subscriptions |

The back end serves one mode at a time, set by `Features:ApiMode` (`rest`, the default, or `graphql`) in the settings of the Chat API and of Notifications. The front end is built for the same mode (`apiMode` in its environment). The design is in [specs/007-graphql-transport](specs/007-graphql-transport/spec.md).

In both modes the following do not go through GraphQL:

| What | Stays on |
|---|---|
| `generate-login-code`, `email-login`, `refresh`, `logout` under `api/Authentication` | REST |
| `PATCH api/Message/SetLinkPreview` and `SetImagePreview` | REST (called by services and Lambdas) |
| Picture upload and download | gRPC (File Storage service) |

## Technical stack

**Back end**
- C#, .NET 10, ASP.NET Core
- Communication: REST, GraphQL (Hot Chocolate), gRPC, SignalR, WebRTC (Cloudflare TURN)
- CQRS: MediatR
- Databases: MySQL (Entity Framework Core), MongoDB, Azure CosmosDB, and Redis
- Event messaging: Apache Kafka, AWS SNS/SQS (via MassTransit)
- AWS: S3, Lambda, SNS, SQS, CloudWatch
- Azure: AppInsights, CosmosDB

**Front end**
- TypeScript, Angular 21, NgRx
- Testing: Vitest
- In progress: a new front end in `frontend-next/` (Next.js, React 19, Zustand, TanStack Query)

## Architecture

The diagram shows the production deployment, which uses managed cloud services wherever possible.

```mermaid
flowchart TB
    classDef client fill:#dd0031,stroke:#a30022,color:#fff
    classDef svc fill:#e8f1fb,stroke:#2f6fb5,color:#0b2e55
    classDef broker fill:#fff4d6,stroke:#d19a00,color:#5a4200
    classDef db fill:#e6f4ea,stroke:#2e7d32,color:#143d17
    classDef alt fill:#f4f4f4,stroke:#999,color:#444,stroke-dasharray: 4 3
    classDef aws fill:#fff0e0,stroke:#e07b00,color:#5c3000

    user(["Browser<br/><b>Angular SPA</b> · NgRx"]):::client

    subgraph services["Microservices (.NET 10)"]
        direction TB
        api["<b>Chat API</b><br/>REST or GraphQL · CQRS (MediatR)"]:::svc
        auth["<b>Authentication</b><br/>gRPC · JWT"]:::svc
        files["<b>File Storage</b><br/>gRPC"]:::svc
        notif["<b>Notifications</b><br/>SignalR hub or GraphQL subscription"]:::svc
    end

    broker{{"<b>AWS SNS/SQS</b><br/>event broker (MassTransit)"}}:::broker

    subgraph data["Persistence"]
        direction LR
        mongo[("<b>MongoDB Atlas</b><br/>production")]:::db
        sql[("MySQL<br/>EF Core")]:::alt
        cosmos[("Azure CosmosDB")]:::alt
        redis[("Redis<br/>cache")]:::db
    end

    subgraph aws["AWS"]
        direction LR
        s3[/"S3<br/>avatars and images"/]:::aws
        lambdaImg["Lambda<br/>image preview<br/>(SkiaSharp)"]:::aws
        lambdaLink["Lambda<br/>link preview"]:::aws
    end

    %% Synchronous calls
    user -- "REST or GraphQL" --> api
    user -- "gRPC-web" --> files
    user <-. "SignalR or GraphQL (WebSocket)" .-> notif
    api -- "gRPC" --> auth
    files -- "gRPC" --> auth
    notif -- "gRPC: validate token" --> auth
    api --> mongo
    api -.-> sql
    api -.-> cosmos
    api --> redis
    files --> s3

    %% Direct Lambda invocation (no broker)
    api -- "invoke" --> lambdaImg
    api -- "invoke" --> lambdaLink
    lambdaImg --> s3
    lambdaImg -. "REST: result (background JWT)" .-> api
    lambdaLink -. "REST: result (background JWT)" .-> api

    %% Asynchronous events
    api == "publish events" ==> broker
    broker == "Notification" ==> notif
    broker == "RemoveImageRequest" ==> files

    linkStyle 0,1,2,3,4,5 stroke:#2f6fb5
    linkStyle 11,12 stroke:#e07b00
    linkStyle 16,17,18 stroke:#d19a00,stroke-width:3px
```

The front end is an Angular single-page application that uses NgRx for reactive state management. It talks to the Chat API over REST or GraphQL, to File Storage over gRPC-web, and receives real-time updates from Notifications over SignalR or a GraphQL subscription, depending on the communication mode. (A new Next.js front end is in progress in `frontend-next/`.)

The back end follows a microservice, event-driven architecture. In production the event broker is AWS SNS/SQS, and image and link-preview processing runs in AWS Lambda functions that the Chat API invokes directly. The Chat API supports several persistence providers (MongoDB, MySQL via Entity Framework Core, Azure CosmosDB) behind one provider-neutral contract. Production uses MongoDB Atlas.

### Microservices

| Service        | Protocol             | Description                                                                                                                                                 |
| -------------- | -------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Chat API       | REST, GraphQL        | Entry point for the front end: sends messages, manages accounts, profiles and sign-in. Publishes events, invokes the Lambda functions and sends the sign-in emails from a background job.|
| Authentication | gRPC                 | Generates and validates JSON Web Tokens. Called by the Chat API, File Storage and Notifications to validate the caller.                                     |
| Notifications  | AWS SNS/SQS, SignalR, GraphQL | Consumes new-message events and pushes them to the front end via SignalR or the GraphQL subscription. Validates each user's token through Authentication when the connection is opened. Sends an email about a new message to a recipient who has no open connection, in both modes ([specs/011-offline-message-email](specs/011-offline-message-email/spec.md)). |
| File Storage   | gRPC, AWS SNS/SQS    | Saves avatars and images uploaded by users to AWS S3 and serves them on request. Consumes image-removal events.                                             |

### AWS Lambda functions

| Function         | Invoked by | Description                                                                                                                                         |
| ---------------- | ---------- | --------------------------------------------------------------------------------------------------------------------------------------------------- |
| Image processing | Chat API   | Generates image previews with [SkiaSharp](https://github.com/mono/SkiaSharp), stores them in S3, then reports the result to the Chat API over REST. |
| Link preview     | Chat API   | Decorates messages that contain links with the website's name and a picture preview, then reports the result to the Chat API over REST.             |

Both functions authenticate their callback with a separate one-hour background JWT, not the user's session token.

## Failed and repeated messages

The services that consume broker events (File Storage, Notifications, and Image Processing and Link Preview when they run instead of Lambda) treat a message as follows ([specs/012-broker-retry-dead-letter](specs/012-broker-retry-dead-letter/spec.md)):

- **Retry.** A failed message is handled again after 1, 5 and 15 seconds; a notification after 1 second, three times. The waits are the `Resilience:Consumer:IntervalsInSeconds` setting of each service (at most 60 seconds together; an empty list turns retries off).
- **Dead letters with Kafka.** An image resize, link preview or picture removal message that fails on every attempt, or cannot be read, is stored in the topic named after its own with the ending `-dlt`. It keeps its key, content and headers, and `dlt-` headers say where it came from and why. Nothing consumes these topics. A notification is only logged and dropped.
- **Error queues with AWS.** MassTransit moves a failed message to the `_error` queue of its queue. Nothing consumes these queues either.
- **Repeats are possible.** A message is handled at least once: a service that is killed can get its last message again. With Kafka each message is committed as soon as it is done, and handling one twice has the same visible result as once.

## Secure session management

Sign-in uses a one-time code sent by email. The session was hardened in two spec-driven steps (see [specs/001-httponly-cookie-auth](specs/001-httponly-cookie-auth/spec.md) and [specs/002-short-lived-token-refresh](specs/002-short-lived-token-refresh/spec.md)):

- **Credentials that scripts cannot read.** The access token lives in an `HttpOnly`, `SameSite=Strict` cookie, so an XSS flaw cannot steal it. The Angular app learns whether the user is signed in by asking the server.
- **Short-lived access tokens with silent renewal.** The JWT expires after 15 minutes. A separate rotating refresh token, also an `HttpOnly` cookie and scoped to the authentication endpoints, renews it without interrupting the user. The server stores only a hash of each refresh token.
- **Token theft detection.** Every renewal replaces the refresh token. If an already-replaced token is presented after a 30-second grace period (to tolerate several open tabs), the whole sign-in chain is revoked.
- **Real sign-out.** Logging out revokes the session on the server, so a copied token stops working in every service.
- **CSRF protection.** State-changing requests that carry the browser session are accepted only from configured origins, and CORS allows credentials only for an explicit list of origins. The same origin check covers the WebSocket handshake of the notifications, in both modes.
- **Background jobs.** Lambda functions receive a separate one-hour token, so they keep working after the user's 15-minute token expires and never see the user's session.

## Local deployment

The instructions below are for Windows and set up the development configuration, which runs entirely on local resources: Kafka, MySQL, local disk storage, and the Image Processing and Link Preview services instead of Lambda.

### Prerequisites
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js](https://nodejs.org/) and npm
- [Docker Desktop](https://www.docker.com/products/docker-desktop/) (`RunAll.ps1` starts the `redis` and `kafka` containers)
- [MySQL Server](https://dev.mysql.com/downloads/mysql/)
- PowerShell

### Secrets

Secrets are not stored in the `appsettings.json` files. Every back-end service also reads the environment variables that start with `LetsTalk__`. The prefix is removed and `__` stands for a colon, so `LetsTalk__JwtSettings__Key` sets `JwtSettings:Key`. These values win over `appsettings.json` and over variables without the prefix. Set them for your user, then open a new terminal, because a process only sees the variables that existed when it started.

| Variable | Used for |
| --- | --- |
| `LetsTalk__JwtSettings__Key` | Signing key of the access tokens (Authentication service) |
| `LetsTalk__SignPackage__Pepper` | Pepper of the package signatures |
| `LetsTalk__MySql__Password` | Password of the MySQL user |
| `LetsTalk__Redis__Password` | Password of the Redis server (leave unset for a local Redis without a password) |
| `LetsTalk__MongoDB__UserName`, `LetsTalk__MongoDB__Password` | MongoDB user (leave unset for a local MongoDB without authentication) |
| `LetsTalk__Cloudflare__ApiToken`, `LetsTalk__Cloudflare__TurnTokenId` | TURN credentials for video calls |
| `LetsTalk__ApplicationInsights__ConnectionString` | Application Insights, needed only when `Features:Telemetry` is `azure` |
| `LetsTalk__AutoMapper__LicenseKey`, `LetsTalk__MediatR__LicenseKey` | Library licence keys |
| `LetsTalk__FileStorage__BasePath` | Folder for local file storage |
| `LetsTalk__Email__SenderEmail`, `SenderName`, `Server`, `Port`, `UserName`, `Password` | Mail server for the sign-in email (Chat API) and for the email about a missed message (Notifications). Both services refuse to start without them; in Development they can be left unset, and emails are then disabled |

The AWS, link preview and Cosmos DB settings (`Aws__AccessKey`, `LinkPreview__SecretKey`, `CosmosDB__PrimaryKey`, and so on) use the same scheme when you enable those features.

Telemetry is off by default: `Features:Telemetry` is `none` in `appsettings.json`, so the API starts without an Application Insights account. To send video-call telemetry, set `Features:Telemetry` to `azure` (for example with `LetsTalk__Features__Telemetry=azure`) and provide the connection string. With `azure` and no connection string the API stops at start-up with a message that says so.

On a server, add the same sections (without the prefix) to `appsettings.json` at deployment, or use prefixed environment variables.

### Back end
1. Create the Redis and Kafka containers. They must be named `redis` and `kafka`, because `RunAll.ps1` starts them by name, and must expose the default ports (6379 for Redis, 9092 for Kafka):
   ```powershell
   docker run -d --name redis -p 6379:6379 redis
   docker run -d --name kafka -p 9092:9092 apache/kafka
   ```
   A password-protected Redis takes its password in the `Redis:Password` setting, the same way as MySQL below (`LetsTalk__Redis__Password`). MongoDB likewise takes the `MongoDB:UserName` and `MongoDB:Password` settings; each one that is set replaces that part of `ConnectionStrings:MongoDB`.

2. Install MySQL Server and make sure it is running on `localhost:3306`.

3. Set the MySQL user, host and database in the connection string (`ConnectionStrings:MySql`) if they differ from the defaults. It appears in two files:
   - `backend/Applications/LetsTalk.Server.API/appsettings.json`
   - `backend/Persistence/EntityFramework/LetsTalk.Server.Persistence.EntityFramework.MigrationTool/appsettings.json`

   The password is not stored in these files. Provide it in the `MySql:Password` setting, locally through the `LetsTalk__MySql__Password` environment variable (see [Secrets](#secrets)). Set the variable before you start the services (`RunAll.ps1`) or run `dotnet ef`, because a process only sees the variables that existed when it started. On a server, add `"MySql": { "Password": "..." }` to `appsettings.json` at deployment.

4. Create the database schema. Either restore a database backup, or apply the Entity Framework migrations. To apply the migrations, install the EF Core tool once and run the update from the MigrationTool folder:
   ```powershell
   dotnet tool install --global dotnet-ef
   cd backend\Persistence\EntityFramework\LetsTalk.Server.Persistence.EntityFramework.MigrationTool
   dotnet ef database update
   ```

5. Trust the ASP.NET Core development certificate (in an elevated PowerShell):
   ```powershell
   dotnet dev-certs https --trust
   ```

6. Set the secrets as user-level environment variables, as described in [Secrets](#secrets) above. Restart your terminal or IDE afterwards so it picks them up.

7. Allow running local scripts in PowerShell:
   ```powershell
   Set-ExecutionPolicy -ExecutionPolicy RemoteSigned -Scope CurrentUser
   ```

### Front end
1. Install mkcert (in an elevated PowerShell):
   ```powershell
   winget install FiloSottile.mkcert
   ```

2. Install the local certificate authority:
   ```powershell
   mkcert -install
   ```

3. Generate a certificate for `127.0.0.1` and `localhost`:
   ```powershell
   cd frontend
   mkdir certs
   mkcert -cert-file certs/127.0.0.1.pem -key-file certs/127.0.0.1-key.pem 127.0.0.1 localhost
   ```

### Run
Start the services and the Angular app (in its own window, after `npm install`). Run it from the repository root, or from any folder by its path:
```powershell
.\RunAll.ps1
```
Then open <https://127.0.0.1:4200>.
