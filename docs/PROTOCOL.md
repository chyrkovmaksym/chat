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

| Method | Path                 | Body                         |
| ------ | -------------------- | ---------------------------- |
| POST   | `/api/auth/register` | `{ "username", "password" }` |
| POST   | `/api/auth/login`    | `{ "username", "password" }` |
| POST   | `/api/auth/refresh`  | `{ "refreshToken" }`         |
| POST   | `/api/auth/logout`   | `{ "refreshToken" }`         |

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

| action            | Auth required            | payload fields                                                        |
| ----------------- | ------------------------ | --------------------------------------------------------------------- |
| `authenticate`    | no (establishes session) | `token` (access JWT)                                                  |
| `private_message` | yes                      | `targetUserId` (UUID, preferred) or `target` (username), `message`, optional `contentType`, optional `attachmentIds` |
| `join_group`      | yes                      | **Deprecated** — returns error (invite-only groups)                   |
| `create_group`    | yes                      | `group` (name); creator becomes owner and member                      |
| `add_group_member`| yes                      | `group`, `username` (owner only)                                      |
| `leave_group`     | yes                      | `groupId` (UUID, preferred) or `group` (name); non-owners only (owners delete the group). Repeat call when already not a member is a no-op (ack, no second system message). |
| `group_message`   | yes                      | `groupId` (UUID, preferred) or `group` (name), `message`, optional `contentType`, optional `attachmentIds`  |
| `list_users`      | yes                      | `{}`                                                                  |
| `list_groups`     | yes                      | `{}`                                                                  |
| `message_ack`     | yes                      | `messageId` (UUID)                                                    |
| `edit_message`    | yes                      | `messageId` (UUID), `message`, optional `contentType` (`text/plain` \| `text/markdown`; defaults to existing) |
| `delete_message`  | yes                      | `messageId` (UUID)                                                    |
| `ping`            | no                       | `{}`                                                                  |

Successful commands respond with `type: ack` and echo `requestId` when provided. `private_message` and `group_message` also send `ack` to the sender after the message is persisted; the ack `payload` includes the server-assigned `messageId` (UUID) so clients can reconcile optimistic rows:

| action            | ack `payload` fields        |
| ----------------- | --------------------------- |
| `private_message` | `{ "target", "messageId" }` |
| `group_message`   | `{ "group", "messageId" }`  |
| `edit_message`    | `{ "messageId" }`           |
| `delete_message`  | `{ "messageId" }`           |

## Server events (`type: event`)

`payload` shape: `{ "name": "<event>", "data": { ... } }`

| name           | When                        | data                             |
| -------------- | --------------------------- | -------------------------------- |
| `user.online`  | User connected on WebSocket | `{ "username", "userId" }`       |
| `user.offline` | User disconnected           | `{ "username", "userId" }`       |
| `users.list`   | Response to `list_users`    | `{ "users": ["alice", ...] }`    |
| `groups.list`  | Response to `list_groups`   | `{ "groups": [{ "id", "name", "isOwner" }, ...] }` |
| `group.created`| Group created               | `{ "group", "groupId", "owner" }`           |
| `group.joined` | User added to a group       | `{ "group", "groupId", "username" }`        |
| `group.member_added` | Member invited        | `{ "group", "groupId", "username" }`        |
| `group.left`   | User left a group           | `{ "group", "groupId", "username" }`        |
| `group.deleted`| Group deleted by owner      | `{ "group", "groupId" }`                    |
| `conversation.deleted` | Private thread removed | `{ "kind": "private", "peerUserId", "peer" }` (`peer` = other username for display) |
| `message.deleted` | Single message hard-deleted | `{ "messageId", "kind", "from", "fromId", "groupId"?, "group"?, "toId"?, "to"? }` |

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
    "fromId": "uuid-alice",
    "to": "bob",
    "toId": "uuid-bob",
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
    "groupId": "uuid-general",
    "from": "alice",
    "fromId": "uuid-alice",
    "text": "hello",
    "sentAt": "2026-06-01T12:00:00.0000000Z"
  }
}
```

Group membership notice (server-generated on invite/leave; persisted; no `from`):

```json
{
  "payload": {
    "messageId": "550e8400-e29b-41d4-a716-446655440002",
    "kind": "system",
    "group": "general",
    "groupId": "uuid-general",
    "text": "bob joined the group",
    "contentType": "text/plain",
    "attachments": [],
    "sentAt": "2026-06-01T12:00:00.0000000Z"
  }
}
```

Every chat payload includes `messageId` (UUID). Optional `editedAt` (ISO UTC) is present after the sender edits the message. After a private message, send `message_ack` with that id.

Sender-only `edit_message` / `delete_message` apply to normal private and group messages (not `kind: system`). Edits broadcast an updated `type: message` to all participants (including the sender). Deletes remove the row and broadcast `message.deleted`; attachment files are removed from storage when unreferenced.

## Persistence and delivery (Phase C)

Private messages: PostgreSQL with `Pending` → `Sent` → `Delivered`. Group membership survives restart/disconnect. Group messages: stored; live push to online members only. Audit log in `AuditEvents`.

## Files and formatting (Phase D)

### REST file API (JWT required)

| Method | Path                  | Description                              |
| ------ | --------------------- | ---------------------------------------- |
| POST   | `/api/files`          | `multipart/form-data`, field name `file` |
| GET    | `/api/files/{fileId}` | Download if allowed (see below)          |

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

Allowed MIME types and max size: `FileStorage` section in appsettings (default 50 MB; images, audio/mpeg, audio/wav, video/mp4, video/webm, video/quicktime, pdf). `GET` supports range requests for video seeking.

Files are stored under `storage/` (gitignored, relative to the server content root). Run `dotnet run --project server/ParallelChatServer.csproj` so the folder is writable.

**Download access:** `GET /api/files/{fileId}` returns **403** when denied, **404** when the file id is unknown. Allowed when the authenticated user is the uploader **or** the file is linked via `MessageAttachment` to a `ChatMessage` they may read: private (`SenderId` or `TargetUserId`), or group (member of that message’s group). This lets recipients preview attachments in shared chats without being the upload owner.

### Message options

| Field           | Values                            | Default      |
| --------------- | --------------------------------- | ------------ |
| `contentType`   | `text/plain`, `text/markdown`     | `text/plain` |
| `attachmentIds` | array of UUID strings from upload | `[]`         |

Message payloads include `contentType` and `attachments` (metadata with `fileId`, `fileName`, `mimeType`, `size`, `url`). Binary is not sent over WebSocket; clients download via GET.

Markdown is stored and forwarded as text; rendering is client-side (Phase E React).

## Message history (REST)

JWT required. Messages are stored in PostgreSQL and survive server restart and client page reload.

| Method | Path |
|--------|------|
| GET | `/api/conversations/private/{userId}/messages?limit=100` |
| DELETE | `/api/conversations/private/{userId}` — either participant may delete the full thread (messages and unreferenced attachment files under `storage/`) |
| GET | `/api/conversations/groups/{groupId}/messages?limit=100` |

Response: `{ "messages": [ { "messageId", "kind", "from", "fromId", "to?", "toId?", "group?", "groupId?", "text", "contentType", "attachments", "sentAt" } ] }`. For membership notices, `kind` is `"system"` (no user bubble; `from` may be empty).

### Groups and users (REST)

| Method | Path | Description |
|--------|------|-------------|
| POST | `/api/groups` | Body `{ "name" }` — create group; response `{ "id", "name" }`; caller is owner (409 if name exists) |
| DELETE | `/api/groups/{groupId}` | Owner only — deletes group, messages, memberships, and unreferenced attachment files under `storage/` |
| POST | `/api/groups/{groupId}/members` | Body `{ "username" }` — owner invites user |
| GET | `/api/groups/{groupId}/members` | Members only — `{ "members": ["alice", ...] }` |
| GET | `/api/users/search?q=&limit=20` | Prefix search — `{ "users": [{ "id", "username" }, ...] }` |
| GET | `/api/users/{userId}` | Profile `{ "id", "username" }` (404 if missing) |
| GET | `/api/users/resolve?usernames=a,b` | Batch resolve usernames to ids |

Groups are **invite-only**: `join_group` is rejected. Only the owner can add members.

Limit: `Chat:HistoryLimit` (default 100, max 500 per request).

Private delivery fix: server resolves WebSocket connections by canonical `User.Username` from DB (case-insensitive username lookup).

## React client (Phase E)

Dev UI: `cd client && npm run dev` → http://localhost:5173

Configure `VITE_API_URL` and `VITE_WS_URL` (see `client/.env.example`). For **LAN** in Development, enable automatic LAN CORS (private IPs + localhost):

```json
"Cors": {
  "AllowLocalNetwork": true
}
```

Any origin like `http://192.168.x.x:5173` or `http://10.x.x.x:5173` is then allowed without listing each IP. **Do not enable in production** — use explicit `AllowedOrigins` only.

Alternatively add specific origins under `AllowedOrigins`. Restart the server after changing CORS. Full checklist: [`client/README.md`](../client/README.md).

### Client routes and UX

| Chat type | URL path | Conversation key |
| --------- | -------- | ---------------- |
| Private   | `/chat/p/{userId}` | `private:{userId}` |
| Group     | `/chat/g/{groupId}` | `group:{groupId}` |

Legacy bookmarks `/chat/u/{username}` redirect to `/chat/p/{userId}` after resolve. Group names in old URLs redirect when the segment is not a UUID.

**Incoming message notifications (client-only):** when a message arrives from another user and the chat is not active or the tab is hidden, the UI shows a Sonner toast (with Open action), updates `document.title` with unread count, and optionally a browser `Notification` (Settings → Desktop notifications; requires permission).

**Markdown composer:** Markdown tab includes a formatting toolbar (bold, italic, code, link, list, heading). Server `contentType` remains `text/plain` or `text/markdown`.

## Examples

Authenticate (fallback when not using query param):

```json
{
  "v": 2,
  "action": "authenticate",
  "requestId": "1",
  "payload": { "token": "<accessToken>" }
}
```

Private message:

```json
{
  "v": 2,
  "action": "private_message",
  "payload": { "targetUserId": "uuid-bob", "message": "hi" }
}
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
{
  "v": 2,
  "action": "message_ack",
  "payload": { "messageId": "550e8400-e29b-41d4-a716-446655440000" }
}
```

## Manual smoke checklist

Prerequisites: `make dev-db` or `docker compose up -d db` (PostgreSQL on host port **5433**), then `dotnet run --project server/ParallelChatServer.csproj` (Development profile for JWT key). Or use `make dev` for the full stack.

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
12. `join_group` → restart API → Bob `list_groups` still lists the group
13. Alice disconnects → she remains a group member in DB (`GroupMembers`)
14. `POST /api/files` with JWT → `fileId`; `group_message` with `attachmentIds` → peers receive `attachments` in message payload
15. `GET /api/files/{fileId}` returns bytes for uploader and for chat participants on messages with that attachment
16. `./scripts/upload-and-send.sh` — automated upload + WS hint

Or run: `./scripts/upload-and-send.sh`

### Phase E UI smoke

17. `cd client && npm run dev` — register two users in two tabs
18. Private chat + group `general` + markdown message
19. Upload image or video in UI → group message → peer sees inline preview (image / video / audio)
20. LAN: set URLs in client Settings, add `http://<LAN-IP>:5173` to `Cors:AllowedOrigins`, test from second device
