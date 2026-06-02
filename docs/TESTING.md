# Testing

## Prerequisites

- [.NET SDK](https://dotnet.microsoft.com/download) matching `net10.0` (see `server/ParallelChatServer.csproj`)
- **Docker** running locally for integration tests (Testcontainers starts PostgreSQL 16)

## Quick start

```bash
make test
```

Or:

```bash
dotnet test ParallelChatServer.sln
```

## Projects

| Project | Type | What it covers |
| ------- | ---- | -------------- |
| `ParallelChatServer.UnitTests` | Unit | `ConnectionRegistry`, `PrivateDeliveryLock`, `MessageDispatcher`, auth validators, JWT, handlers (mocks) |
| `ParallelChatServer.IntegrationTests` | Integration | HTTP auth, WebSocket v2 flows, offline queue, reconnect, groups, concurrent clients |

Integration tests use `WebApplicationFactory<Program>` with environment `Testing` (`appsettings.Testing.json`) and an ephemeral PostgreSQL container per test collection.

## Code coverage

```bash
dotnet test ParallelChatServer.sln --collect:"XPlat Code Coverage"
```

Coverage reports are written under `TestResults/` (Cobertura/OpenCover depending on collector). Focus areas: `Services/`, `Application/`, `Messaging/`.

## Integration scenarios (PLAN §7 F.2)

1. Register/login → WS `list_users` → `users.list`
2. Private message → delivery → `message_ack` → `Delivered` in DB
3. Group create/member/message
4. Offline user → pending → reconnect flush
5. Reconnect race (second tab replaces first; registry keeps active session)
6. `leave_group` — remaining member keeps history via REST
7. 15 sequential WS clients: connect, `ping`, disconnect
8. Offline overflow — cap 5 pending, older marked `Dropped`

## Troubleshooting

- **Docker not running:** integration fixture fails to start Postgres; start Docker Desktop and retry.
- **Hung WS tests:** integration assembly disables xUnit parallelism (`xunit.runner.json`). Do not run multiple integration assemblies against the same factory concurrently.
- **NU1900 warnings:** NuGet vulnerability cache permission issues on some machines; they do not block the build.

## Client tests

React client smoke tests remain manual (`client/README.md`). Vitest is optional and not part of phase F.
