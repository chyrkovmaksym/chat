.PHONY: dev dev-db down logs migrate test test-coverage

dev:
	docker compose up --build

dev-db:
	docker compose up db

down:
	docker compose down

logs:
	docker compose logs -f server

migrate:
	dotnet ef database update --project server/ParallelChatServer.csproj --startup-project server/ParallelChatServer.csproj

test:
	dotnet test ParallelChatServer.sln

test-coverage:
	dotnet test ParallelChatServer.sln --collect:"XPlat Code Coverage"
