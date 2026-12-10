# Work Item Tracker

A .NET 8 modular monolith with two modules, **Users** and **WorkItems**, built with FastEndpoints, Command Query Responsibility Segregation and Domain-Driven Design. Data is kept in PostgreSQL, one schema per module ([docs/adr/0002](docs/adr/0002-postgresql-with-a-schema-per-module.md)).

## Build, run and test

Needs the .NET 8 software development kit, pinned by [global.json](global.json), and Docker.

```bash
dotnet build WorkItemTracker.sln
dotnet test WorkItemTracker.sln                       # all tests; integration tests start PostgreSQL in Testcontainers
docker compose up -d db                               # PostgreSQL 16 for local runs
dotnet run --project src/Host/WorkItemTracker.Host    # http://localhost:5223, Swagger at /swagger; migrates at startup
```

A GitHub Actions workflow ([.github/workflows/ci-cd.yml](.github/workflows/ci-cd.yml)) runs on pushes to `master` or a version tag, pull requests to `master` and manual runs. It fails below 80% line coverage ([scripts/check-coverage.sh](scripts/check-coverage.sh)), builds the Docker image and publishes it from `master` and version tags. In Production the image reads no connection string and stops at startup without one; with Docker Desktop and the compose database:

```bash
docker build -t workitemtracker .
docker run -p 8080:8080 -e "ConnectionStrings__WorkItemTracker=Host=host.docker.internal;Port=5432;Database=work_item_tracker;Username=work_item_tracker;Password=work_item_tracker" workitemtracker
```

Call `POST /users`, `GET /users/{id}`, `POST /work-items` and `GET /work-items?assigneeId={id}` through Swagger or [requests/WorkItemTracker.http](requests/WorkItemTracker.http). Errors are Problem Details with a stable code such as `Users.UsernameTaken`.

## Key decisions

**Module boundaries.** Each module has Domain, Infrastructure (its own database context, schema and migrations) and Features projects; Features holds one folder per use case. WorkItems may reference only `Users.PublicApi`, one interface with plain types and an `internal` implementation. Architecture tests enforce this.

**Commands and queries.** A validator rejects bad input using the domain value objects, so each rule exists once. The endpoint calls one handler through our own `ICommandHandler` or `IQueryHandler`; there is no mediator. Command handlers build aggregates through factory methods and save through a repository. Query handlers read without change tracking, select only the needed columns and map them to the response. Handlers return `Result<T>`; one helper maps failures to 400, 404 or 409.

**Unique usernames.** The handler checks first; when two requests race, the unique index decides and the repository returns the same 409 `Users.UsernameTaken`.

## Trade-offs

- WorkItems asks Users with an in-process call, because the client needs the answer at once ([docs/adr/0001](docs/adr/0001-work-items-ask-users-in-process.md)).
- Migrations run at startup, which is safe for one instance only. Times are stored to the microsecond.
- Repositories exist only on the write side.
- About 4 hours for the original task, within the time box. With AI writing the code, the time went into the review gates, the specification and the tests, not into extra features: the scope stays at the four endpoints. The move to PostgreSQL (change request CR-001) came later, outside the time box.

## With more time

An outbox with integration events, a handler pipeline for logging, and paging.

See [docs/](docs/) for the specification and [docs/progress.md](docs/progress.md), and [ai-journey/](ai-journey/) for how AI was used.
