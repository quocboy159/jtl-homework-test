# Work Item Tracker

A .NET 8 modular monolith with two modules, **Users** and **WorkItems**, built with FastEndpoints, Command Query Responsibility Segregation and Domain-Driven Design. Data is kept in memory.

## Build, run and test

Needs the .NET 8 runtime and a .NET software development kit (SDK) of version 8 or later.

```bash
dotnet build WorkItemTracker.sln
dotnet test WorkItemTracker.sln                       # unit, integration and architecture tests, no Docker needed
dotnet run --project src/Host/WorkItemTracker.Host    # http://localhost:5223, Swagger at /swagger
```

A GitHub Actions workflow ([.github/workflows/ci-cd.yml](.github/workflows/ci-cd.yml)) builds and tests every push and pull request, fails when line coverage drops below 80% ([scripts/check-coverage.sh](scripts/check-coverage.sh)), then publishes a Docker image to the GitHub Container Registry from `master` and version tags. Locally: `docker build -t workitemtracker .` and `docker run -p 8080:8080 workitemtracker`.

Call `POST /users`, `GET /users/{id}`, `POST /work-items` and `GET /work-items?assigneeId={id}` through Swagger or [requests/WorkItemTracker.http](requests/WorkItemTracker.http). Errors are Problem Details with a stable code such as `Users.UsernameTaken`.

## Key decisions

**Module boundaries.** Each module has Domain, Infrastructure (its own database context) and Features projects; Features holds one folder per use case. WorkItems may reference only `Users.PublicApi`, one interface with plain types and an `internal` implementation. Architecture tests enforce this.

**Commands and queries.** A validator rejects bad input using the domain value objects, so each rule exists once. The endpoint calls one handler through our own `ICommandHandler` or `IQueryHandler`; there is no mediator. Command handlers build aggregates through factory methods and save through a repository. Query handlers read without change tracking, select only the needed columns and map them to the response. Handlers return `Result<T>`; one helper maps failures to 400, 404 or 409.

## Trade-offs

- WorkItems asks Users with an in-process call, because the client needs the answer at once ([docs/adr/0001](docs/adr/0001-work-items-ask-users-in-process.md)).
- The in-memory database ignores unique indexes, so two simultaneous requests could take the same username.
- Repositories exist only on the write side.
- About 4 hours, within the time box. With AI writing the code, the time went into the review gates, the specification and the tests, not into extra features: the scope stays at the four endpoints.

## With more time

A relational database with migrations and Testcontainers, an outbox with integration events, a handler pipeline for logging, and paging.

See [docs/](docs/) for the specification and [docs/progress.md](docs/progress.md), and [ai-journey/](ai-journey/) for how AI was used.
