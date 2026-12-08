# GraphQL contract (design sketch)

The exported files in `schemas/` become the source of truth once they exist. Fields of output types are the properties of the DTOs, with the same nullability.

## REST to GraphQL

| REST | GraphQL |
|---|---|
| `GET api/Account` | `Query.accounts` |
| `GET api/Chat` | `Query.chats` |
| `GET api/Message/{chatId}?page` | `Query.messages(chatId, page = 0)` |
| `GET api/Profile` | `Query.profile` |
| `GET api/Call/CallSettings` | `Query.callSettings` |
| `POST api/Chat` | `Mutation.createIndividualChat` |
| `POST api/Message` | `Mutation.sendMessage` |
| `PATCH api/Message/MarkAsRead` | `Mutation.markAsRead` |
| `PUT api/Profile` | `Mutation.updateProfile` |
| `POST api/Call/StartOutgoingCall` | `Mutation.startOutgoingCall` |
| `POST api/Call/HandleIncomingCall` | `Mutation.handleIncomingCall` |
| `POST api/Call/LogConnectionEstablished` | `Mutation.logConnectionEstablished` |
| `POST api/Call/LogRtcError` | `Mutation.logRtcError` |
| `api/Authentication/*` (4) | stays REST |
| `PATCH api/Message/SetLinkPreview`, `SetImagePreview` | stays REST |

## API schema

```graphql
type Query {
  accounts: [Account!]!
  chats: [Chat!]!
  messages(chatId: String!, page: Int! = 0): [Message!]!
  profile: Profile!
  callSettings: CallSettings!
}

type Mutation {
  createIndividualChat(input: CreateIndividualChatInput!): ChatReference!
  sendMessage(input: SendMessageInput!): Message!
  markAsRead(chatId: String!, messageId: String!): Boolean!
  updateProfile(input: UpdateProfileInput!): Profile!
  startOutgoingCall(input: StartOutgoingCallInput!): StartOutgoingCallResult!
  handleIncomingCall(input: HandleIncomingCallInput!): Boolean!
  logConnectionEstablished(input: LogConnectionEstablishedInput!): Boolean!
  logRtcError(input: LogRtcErrorInput!): Boolean!
}
```

Inputs mirror the REST request models: strings and objects are optional, so the REST validators decide; numbers and booleans must be sent. `RtcErrorType` keeps its REST spelling (`NotSet`, `Connection`, `IceServer`, `Media`). `created` and `lastMessageDate` are `Long`.

## Notifications schema

```graphql
union NotificationEvent = Message | LinkPreview | ImagePreview | IncomingCall | EstablishConnection

type Subscription {
  notifications: NotificationEvent!
}
```

A schema needs a query type, so this one has a single `Query.version: String!`, which nothing uses. The endpoint accepts WebSockets only, so it can be reached only by a signed-in connection.

## Errors

`errors[].extensions.code`: `UNAUTHENTICATED`, `BAD_REQUEST` (plus `validationErrors`), `NOT_FOUND`, `SERVICE_UNAVAILABLE`, `INTERNAL`.
