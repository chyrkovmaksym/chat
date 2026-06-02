# Parallel Chat Server

ASP.NET Core chat server with WebSocket v2 protocol, JWT auth, PostgreSQL persistence, and a React client.

## Run (development)

See [`PLAN.md`](PLAN.md) phase G for Docker/Makefile `dev` target. Typical local setup:

1. Start PostgreSQL (e.g. `docker compose up db` when compose is available).
2. `dotnet run --project ParallelChatServer.csproj`
3. Client: [`client/README.md`](client/README.md)

## Testing

```bash
make test
```

Requires Docker for integration tests. See [`docs/TESTING.md`](docs/TESTING.md).

## Documentation

- [`docs/PROTOCOL.md`](docs/PROTOCOL.md) — WebSocket v2 contract
- [`docs/DEFENSE.md`](docs/DEFENSE.md) — concurrency model for coursework defense
- [`PLAN.md`](PLAN.md) — implementation roadmap
