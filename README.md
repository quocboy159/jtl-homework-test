# Work Item Tracker

A .NET 8 modular monolith with two modules, **Users** and **WorkItems**, built with FastEndpoints, Command Query Responsibility Segregation and Domain-Driven Design. Data is kept in memory.

## Build, run and test

Needs the .NET 8 runtime and a .NET software development kit (SDK) of version 8 or later.

```bash
dotnet build WorkItemTracker.sln
dotnet test WorkItemTracker.sln                       # unit, integration and architecture tests, no Docker needed
dotnet run --project src/Host/WorkItemTracker.Host    # http://localhost:5223, Swagger at /swagger
```

Call the four endpoints with [requests/WorkItemTracker.http](requests/WorkItemTracker.http) (happy path first, then the error cases) or through Swagger:
`POST /users`, `GET /users/{id}`, `POST /work-items`, `GET /work-items?assigneeId={id}`. Every error is a Problem Details response with a stable code such as `Users.UsernameTaken`.

## Key decisions

**Module boundaries.** Each module has its own Domain, Infrastructure (its own database context) and Features projects. Features holds one folder per use case: endpoint, validator, command or query, handler. WorkItems may reference only `Users.PublicApi`, a single interface `IUsersModuleApi` that uses plain types. Its implementation is `internal`. WorkItems keeps its own `AssigneeId` instead of borrowing the Users `UserId`. Architecture tests enforce these rules from the compiled assemblies.

**Commands and queries.** An endpoint binds the request, and a FastEndpoints validator rejects bad input using the same domain value objects, so each rule exists once. The endpoint then calls one handler through our own small `ICommandHandler` or `IQueryHandler` interface; there is no mediator library. A command handler builds the aggregate through its factory method and saves it through a repository. A query handler reads without change tracking and projects straight into the response. Handlers return `Result<T>`, and one helper turns a failure into 400, 404 or 409.

**Rules.** Usernames are 3 to 32 characters (the letters a to z, digits, `.`, `_` and `-`) and unique without regard to letter case. A work item name is 1 to 200 characters. The assignee must exist (404 otherwise), and listing for an unknown user is 404, not an empty list.

## Trade-offs

- WorkItems asks Users with an in-process call, not through events, because the client needs the answer at once. [docs/adr/0001](docs/adr/0001-work-items-ask-users-in-process.md) records the reasons and when to revisit.
- The in-memory database ignores unique indexes, so two simultaneous requests could both take the same username. A relational database would enforce the unique index that is already configured.
- Repositories exist only on the write side, with only the methods the commands need.

## With more time

A relational database with migrations and Testcontainers. An outbox with integration events once Users can be renamed or deleted. A handler pipeline for logging and tracing. Paging for the list.

## More

- [docs/](docs/): plan, architecture, specification, reviewer instructions, and [progress.md](docs/progress.md), which shows every step, review and deviation.
- [ai-journey/](ai-journey/): how AI was used and checked.
