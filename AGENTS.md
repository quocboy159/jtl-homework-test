# AGENTS.md

The project guide for every coding agent is [CLAUDE.md](CLAUDE.md): stack, where code goes, the shape of a use case,
domain patterns, commands, tests, bans and gotchas. Read it before changing code. `docs/` is the source of truth for behavior.

- Build: `dotnet build WorkItemTracker.sln -warnaserror`
- Test: `dotnet test WorkItemTracker.sln` (Docker must be running: integration tests use PostgreSQL in Testcontainers)
- Run: `docker compose up -d db`, then `dotnet run --project src/Host/WorkItemTracker.Host`
