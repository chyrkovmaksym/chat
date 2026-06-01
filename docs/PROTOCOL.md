# WebSocket Protocol v2

Endpoint: `ws://<host>:5050/ws`

All frames are UTF-8 JSON text. Maximum frame size: configured in `Chat:MaxMessageBytes` (default 65536).

## Authentication (Phase B)

1. Create an account and obtain tokens via REST (see below).
2. Connect to WebSocket with either:
   - **Query:** `ws://<host>:5050/ws?access_token=<JWT>`
   - **Message:** send `authenticate` with `payload.token` after connecting without query param.

Until authenticated, only `ping` and `authenticate` are allowed. Other actions return `type: error` with message `Not authenticated`.

### REST auth

| Method | Path | Body |
|--------|------|------|
| POST | `/api/auth/register` | `{ "username", "password" }` |
| POST | `/api/auth/login` | `{ "username", "password" }` |
| POST | `/api/auth/refresh` | `{ "refreshToken" }` |
| POST | `/api/auth/logout` | `{ "refreshToken" }` |

Response (register/login/refresh): `{ "accessToken", "refreshToken", "expiresIn" }`.

Password minimum length: `Auth:MinPasswordLength` (default 8). Usernames: same rules as before (unique in database).

## Client request envelope

```json
{
  "v": 2,
  "action": "authenticate",
  "requestId": "optional-correlation-id",
  "payload": {}
}
```

| Field | Required | Description |
|-------|----------|-------------|
| `v` | yes | Must be `2` |
| `action` | yes | Command name |
| `requestId` | no | Echoed on server responses when provided |
| `payload` | yes | Action-specific object (may be `{}`) |

## Server response envelope

```json
{
  "v": 2,
  "type": "ack",
  "requestId": "optional-correlation-id",
  "payload": {}
}
```

| `type` | Meaning |
|--------|---------|
| `ack` | Command succeeded |
| `event` | Server-initiated notification (`payload.name` identifies the event) |
| `message` | Chat message delivered to the client |
| `error` | Failure (`payload.message`) |

## Client actions

| action | Auth required | payload fields |
|--------|---------------|----------------|
| `authenticate` | no (establishes session) | `token` (access JWT) |
| `private_message` | yes | `target`, `message`, optional `contentType`, optional `attachmentIds` |
| `join_group` | yes | `group` |
| `leave_group` | yes | `group` |
| `group_message` | yes | `group`, `message`, optional `contentType`, optional `attachmentIds` |
| `list_users` | yes | `{}` |
| `list_groups` | yes | `{}` |
| `message_ack` | yes | `messageId` (UUID) |
| `ping` | no | `{}` |

Successful commands respond with `type: ack` and echo `requestId` when provided. `private_message` and `group_message` also send `ack` to the sender after delivery is attempted.

## Server events (`type: event`)

`payload` shape: `{ "name": "<event>", "data": { ... } }`

| name | When | data |
|------|------|------|
| `user.online` | User connected on WebSocket | `{ "username" }` |
| `user.offline` | User disconnected | `{ "username" }` |
| `users.list` | Response to `list_users` | `{ "users": ["alice", ...] }` |
| `groups.list` | Response to `list_groups` | `{ "groups": ["general", ...] }` |
| `group.joined` | User joined a group | `{ "group", "username" }` |
| `group.left` | User left a group | `{ "group", "username" }` |

## Chat messages (`type: message`)

Private:

```json
{
  "v": 2,
  "type": "message",
  "requestId": null,
  "payload": {
    "messageId": "550e8400-e29b-41d4-a716-446655440000",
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
    "messageId": "550e8400-e29b-41d4-a716-446655440001",
    "kind": "group",
    "group": "general",
    "from": "alice",
    "text": "hello",
    "sentAt": "2026-06-01T12:00:00.0000000Z"
  }
}
```

Every chat payload includes `messageId` (UUID). After a private message, send `message_ack` with that id.

## Persistence and delivery (Phase C)

Private messages: PostgreSQL with `Pending` → `Sent` → `Delivered`. Group membership survives restart/disconnect. Group messages: stored; live push to online members only. Audit log in `AuditEvents`.

## Files and formatting (Phase D)

### REST file API (JWT required)

| Method | Path | Description |
|--------|------|-------------|
| POST | `/api/files` | `multipart/form-data`, field name `file` |
| GET | `/api/files/{fileId}` | Download (owner only) |

Upload response:

```json
{
  "fileId": "uuid",
  "url": "/api/files/uuid",
  "fileName": "photo.png",
  "mimeType": "image/png",
  "size": 12345
}
```

Allowed MIME types and max size: `FileStorage` section in appsettings (default 10 MB; images, audio/mpeg, audio/wav, pdf).

Files are stored under `storage/` (gitignored). Run `dotnet run` from project root so the folder is writable.

### Message options

| Field | Values | Default |
|-------|--------|---------|
| `contentType` | `text/plain`, `text/markdown` | `text/plain` |
| `attachmentIds` | array of UUID strings from upload | `[]` |

Message payloads include `contentType` and `attachments` (metadata with `fileId`, `fileName`, `mimeType`, `size`, `url`). Binary is not sent over WebSocket; clients download via GET.

Markdown is stored and forwarded as text; rendering is client-side (Phase E React).

## Examples

Authenticate (fallback when not using query param):

```json
{"v":2,"action":"authenticate","requestId":"1","payload":{"token":"<accessToken>"}}
```

Private message:

```json
{"v":2,"action":"private_message","payload":{"target":"bob","message":"hi"}}
```

Group message with markdown and attachment:

```json
{
  "v": 2,
  "action": "group_message",
  "payload": {
    "group": "general",
    "message": "# Release notes",
    "contentType": "text/markdown",
    "attachmentIds": ["file-uuid-from-upload"]
  }
}
```

Upload file (curl):

```bash
curl -s -X POST http://localhost:5050/api/files \
  -H "Authorization: Bearer $ACCESS_TOKEN" \
  -F "file=@./image.png"
```

```json
{"v":2,"action":"message_ack","payload":{"messageId":"550e8400-e29b-41d4-a716-446655440000"}}
```

## Manual smoke checklist

Prerequisites: `docker compose up -d db` (PostgreSQL on host port **5433** to avoid conflict with a local Postgres on 5432), `dotnet run` (Development profile for JWT key).

1. `POST /api/auth/register` — alice / password123 → tokens
2. `POST /api/auth/login` — same credentials → tokens
3. WS `?access_token=...` → `list_users` → `users.list` event
4. WS without token → `private_message` → error; `authenticate` with token → `ack`
5. `POST /api/auth/refresh` — new pair; old refresh token rejected on reuse
6. Register bob → WS as bob → private message alice ↔ bob
7. `join_group` / `leave_group` — group events
8. `ping` with `requestId` → `ack` with same id
9. Disconnect → other clients receive `user.offline`
10. Alice sends private to offline Bob → `ChatMessages` row with `Pending`
11. Bob connects → receives message → `message_ack` → status `Delivered`
12. `join_group` → restart `dotnet run` → Bob `list_groups` still lists the group
13. Alice disconnects → she remains a group member in DB (`GroupMembers`)
14. `POST /api/files` with JWT → `fileId`; `group_message` with `attachmentIds` → peers receive `attachments` in message payload
15. `GET /api/files/{fileId}` returns file bytes for owner
16. `./scripts/upload-and-send.sh` — automated upload + WS hint

Or run: `./scripts/upload-and-send.sh`
