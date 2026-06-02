# Parallel Chat Server

ASP.NET Core chat server with WebSocket v2 protocol, JWT auth, PostgreSQL persistence, and a React client.

## Quick start (Docker)

Requires [Docker](https://www.docker.com/) and Docker Compose.

```bash
make dev
```

- UI: http://localhost:5173
- API / WebSocket: http://localhost:5050, `ws://localhost:5050/ws`
- Health: http://localhost:5050/health

Stop the stack:

```bash
make down
```

Other targets: `make logs`, `make test`, `make migrate`, `make dev-db` (PostgreSQL only).

### Environment (Docker / override)

| Variable | Example | Purpose |
| -------- | ------- | ------- |
| `ConnectionStrings__Default` | `Host=db;Port=5432;...` | PostgreSQL (set in `docker-compose.yml` for `server`) |
| `Jwt__SigningKey` | ≥32 characters | JWT signing (required) |
| `VITE_API_URL` | `http://localhost:5050` | REST base URL for browser (client service) |
| `VITE_WS_URL` | `ws://localhost:5050/ws` | WebSocket URL for browser |

For LAN demos, point `VITE_*` at the host machine IP (see [`client/README.md`](client/README.md)).

## Run (local, without full compose)

1. Database: `make dev-db` or `docker compose up db` (Postgres on host port **5433**).
2. API: `dotnet run --project server/ParallelChatServer.csproj`
3. Client: [`client/README.md`](client/README.md) (`npm run dev` in `client/`)

Apply migrations manually if needed:

```bash
make migrate
```

## Testing

```bash
make test
```

Requires Docker for integration tests. See [`docs/TESTING.md`](docs/TESTING.md).

## Defense / smoke checklist (15 points)

Before presenting the project:

1. [`make test`](Makefile) — all automated tests pass (requires Docker).
2. [`make dev`](Makefile) — open http://localhost:5173, register two users, send private + group messages.
3. [`docs/LAN_DEMO.md`](docs/LAN_DEMO.md) — repeat with 3+ clients (tabs or LAN devices).
4. Settings → **Recent server events** — audit log visible (`user.connected`, `message.sent`, …).
5. Read [`docs/AUDIT_COMPLIANCE.md`](docs/AUDIT_COMPLIANCE.md) — methodology mapping.
6. Prepare [`docs/DEFENSE.md`](docs/DEFENSE.md) — parallelism narrative + optional latency table.

## Documentation

- [`docs/PROTOCOL.md`](docs/PROTOCOL.md) — WebSocket v2 + REST contract
- [`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md) — components and data flows
- [`docs/DEFENSE.md`](docs/DEFENSE.md) — concurrency model for oral defense
- [`docs/AUDIT_COMPLIANCE.md`](docs/AUDIT_COMPLIANCE.md) — full coursework requirements matrix
- [`docs/LAN_DEMO.md`](docs/LAN_DEMO.md) — multi-client demo script
- [`docs/TESTING.md`](docs/TESTING.md) — automated tests
- [`PLAN.md`](PLAN.md) — implementation roadmap

## Repository layout

```
server/          # ASP.NET Core API + WebSocket
server/tests/    # unit + integration tests
client/          # React (Vite)
docs/
```
