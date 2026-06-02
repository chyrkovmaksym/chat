# Parallel Chat — React client (Phase E)

Vite + React 19 + TypeScript UI for ParallelChatServer.

## Quick start (local)

1. Start PostgreSQL: `docker compose up -d db` (from repo root)
2. Start API: `dotnet run --project server/ParallelChatServer.csproj` (listens on `http://0.0.0.0:5050`)
3. Copy env: `cp .env.example .env`
4. Install & run:

```bash
cd client
npm install
npm run dev
```

Open http://localhost:5173 — register two users in different tabs to test private/group chat.

## Environment

| Variable       | Default                  | Description        |
| -------------- | ------------------------ | ------------------ |
| `VITE_API_URL` | `http://localhost:5050`  | REST base URL      |
| `VITE_WS_URL`  | `ws://localhost:5050/ws` | WebSocket endpoint |

Runtime overrides: **Settings** page stores `chat.apiUrl` / `chat.wsUrl` in `localStorage` (reload after save).

## LAN demo (3+ clients)

1. Find host IP: `ipconfig getifaddr en0` (macOS) or `hostname -I`
2. Server already binds `0.0.0.0:5050`
3. Development profile has `Cors:AllowLocalNetwork: true` — any client on `http://<private-IP>:5173` (192.168/10/172.16) is allowed; restart the API if you changed CORS
4. On each machine/tab, open Settings and set:
   - API: `http://<LAN-IP>:5050`
   - WS: `ws://<LAN-IP>:5050/ws`
5. Or build with env: `VITE_API_URL=http://192.168.1.10:5050 VITE_WS_URL=ws://192.168.1.10:5050/ws npm run build`

## Features

- Login / Register (JWT + refresh)
- Online users sidebar (WebSocket presence)
- Private and group chat keyed by user/group UUID in URLs (`/chat/p/…`, `/chat/g/…`)
- Incoming message toasts, tab title unread count, optional desktop notifications (Settings)
- Markdown composer with formatting toolbar and sanitized preview (`react-markdown` + `rehype-sanitize`)
- File upload via `POST /api/files`, attachments in messages (images, audio, video inline preview, PDF download)
- Private delivery hints (sent / offline)
- Auto `message_ack` for incoming private messages
- Chat history from REST after reload; unread badges (localStorage + live WS)
- Responsive layout (bottom nav on mobile)
- Online users update via WS events (no manual refresh)

## Scripts

| Command           | Description                                  |
| ----------------- | -------------------------------------------- |
| `npm run dev`     | Dev server (port 5173, `host: true` for LAN) |
| `npm run build`   | Production build to `dist/`                  |
| `npm run preview` | Preview production build                     |

## Smoke checklist (manual)

1. Register `alice` and `bob` in two browsers
2. Both see each other under **Online**
3. Private message both ways; offline user gets queue after reconnect
4. Create group on one client, invite the other; group message visible to peer (not echoed to sender)
5. Send markdown `# Hi` using the toolbar or preview tab
6. With Bob on another chat, Alice receives a toast when Bob messages her; enable desktop notifications in Settings and background the tab to test browser alerts
7. Upload image → send in group → peer sees image preview
8. Settings: switch to LAN IP URLs and reconnect
