# WebSocket Protocol v2

Endpoint: `ws://<host>:5050/ws`

All frames are UTF-8 JSON text. Maximum frame size: configured in `Chat:MaxMessageBytes` (default 65536).

## Client request envelope

```json
{
  "v": 2,
  "action": "register",
  "requestId": "optional-correlation-id",
  "payload": {}
}
```

| Field       | Required | Description                              |
| ----------- | -------- | ---------------------------------------- |
| `v`         | yes      | Must be `2`                              |
| `action`    | yes      | Command name                             |
| `requestId` | no       | Echoed on server responses when provided |
| `payload`   | yes      | Action-specific object (may be `{}`)     |

## Server response envelope

```json
{
  "v": 2,
  "type": "ack",
  "requestId": "optional-correlation-id",
  "payload": {}
}
```

| `type`    | Meaning                                                             |
| --------- | ------------------------------------------------------------------- |
| `ack`     | Command succeeded                                                   |
| `event`   | Server-initiated notification (`payload.name` identifies the event) |
| `message` | Chat message delivered to the client                                |
| `error`   | Failure (`payload.message`)                                         |

## Client actions

| action            | Auth required | payload fields      |
| ----------------- | ------------- | ------------------- |
| `register`        | no            | `username`          |
| `private_message` | yes           | `target`, `message` |
| `join_group`      | yes           | `group`             |
| `leave_group`     | yes           | `group`             |
| `group_message`   | yes           | `group`, `message`  |
| `list_users`      | yes           | `{}`                |
| `list_groups`     | yes           | `{}`                |
| `ping`            | no            | `{}`                |

Registration sets the session username. Other actions require a prior successful `register` on the same connection.

Successful commands respond with `type: ack` and echo `requestId` when provided. `private_message` and `group_message` also send `ack` to the sender after delivery is attempted.

## Server events (`type: event`)

`payload` shape: `{ "name": "<event>", "data": { ... } }`

| name           | When                                                   | data                             |
| -------------- | ------------------------------------------------------ | -------------------------------- |
| `user.online`  | User registered / reconnected                          | `{ "username" }`                 |
| `user.offline` | User disconnected                                      | `{ "username" }`                 |
| `users.list`   | Response to `list_users`                               | `{ "users": ["alice", ...] }`    |
| `groups.list`  | Response to `list_groups` (groups the user has joined) | `{ "groups": ["general", ...] }` |
| `group.joined` | User joined a group                                    | `{ "group", "username" }`        |
| `group.left`   | User left a group                                      | `{ "group", "username" }`        |

## Chat messages (`type: message`)

Private:

```json
{
  "v": 2,
  "type": "message",
  "requestId": null,
  "payload": {
    "kind": "private",
    "from": "alice",
    "to": "bob",
    "text": "hi",
    "sentAt": "2026-06-01T12:00:00.0000000Z"
  }
}
```

Group (sender does not receive echo):

```json
{
  "payload": {
    "kind": "group",
    "group": "general",
    "from": "alice",
    "text": "hello",
    "sentAt": "2026-06-01T12:00:00.0000000Z"
  }
}
```

Offline private messages are queued as serialized `message` envelopes and flushed on reconnect.

## Examples

Register:

```json
{
  "v": 2,
  "action": "register",
  "requestId": "1",
  "payload": { "username": "alice" }
}
```

Private message:

```json
{
  "v": 2,
  "action": "private_message",
  "payload": { "target": "bob", "message": "hi" }
}
```

## Manual smoke checklist

1. `register` → `ack` with `username`; other clients receive `user.online`
2. `list_users` → `users.list`
3. `private_message` / `group_message` → `type: message` JSON
4. `join_group` → `ack` + `group.joined` to group members
5. `leave_group` → `ack` + `group.left` to group members
6. `ping` with `requestId` → `ack` with same `requestId`
7. Disconnect client → others receive `user.offline`
8. Reconnect same username → old socket closed; offline messages flushed as `message` frames
9. Invalid JSON / `v` ≠ 2 / unknown action → `type: error`
