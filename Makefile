.PHONY: test test-coverage

test:
	dotnet test ParallelChatServer.sln

test-coverage:
	dotnet test ParallelChatServer.sln --collect:"XPlat Code Coverage"
