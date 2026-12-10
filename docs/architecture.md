# Architecture: Work Item Tracker

Status: Phase 2 output. Read it together with `docs/plan.md` and `docs/specification.md`.

Goal of this document: describe the design in as few parts as the task needs, and explain why each part exists.

## 1. Style in one paragraph

The service is a **modular monolith**: one process and one deployment, split into modules that each own their data and their rules, and that talk to each other only through a small published contract. Inside each module, code is organized as **vertical slices**: each use case (for example "create user") keeps its endpoint, request, command or query, handler and response together in one folder. A change to one use case then touches one folder. The **domain model** of each module sits in its own project and has no knowledge of the web or the database.

## 2. Module boundaries

```mermaid
flowchart TB
    Host["<b>Host</b><br/>Program.cs: FastEndpoints, Swagger,<br/>AddUsersModule, AddWorkItemsModule"]

    subgraph Users["Users module"]
        direction TB
        UF["Users.Features<br/>(slices, endpoints, UsersModuleApi)"]
        UD["Users.Domain"]
        UI["Users.Infrastructure<br/>(UsersDbContext)"]
        UP["Users.PublicApi<br/>(IUsersModuleApi)"]
        UF --> UD
        UF --> UI
        UI --> UD
        UF -- implements --> UP
    end

    subgraph WorkItems["WorkItems module"]
        direction TB
        WF["WorkItems.Features<br/>(slices, endpoints)"]
        WD["WorkItems.Domain"]
        WI["WorkItems.Infrastructure<br/>(WorkItemsDbContext)"]
        WF --> WD
        WF --> WI
        WI --> WD
    end

    subgraph Shared["Shared"]
        direction TB
        SKE["SharedKernel.Endpoints"]
        SK["SharedKernel"]
        SKE --> SK
    end

    Host --> UF
    Host --> WF
    WF -- "calls UserExistsAsync" --> UP
    UF --> SKE
    WF --> SKE
    UD --> SK
    WD --> SK
```

Arrows point from a project to the project it references. The only arrow that crosses from one module into another is WorkItems calling `Users.PublicApi`.

| Rule | Why |
|---|---|
| Each module has its own database context, its own PostgreSQL schema (`users`, `work_items`) and its own migrations. There is no foreign key between the schemas. | A module cannot read or change another module's data, even by accident, and a module could move to its own database by changing its connection string. |
| WorkItems uses Users only through `Users.PublicApi`. | The contract between the modules is one small interface. Users can change its internals freely. |
| The implementation of `IUsersModuleApi` is `internal sealed` in `Users.Features`. | Other modules cannot reach the implementation, only the contract. |
| Users knows nothing about WorkItems. | Dependencies go one way only, so there is no cycle. |
| WorkItems keeps its own word for a user: `AssigneeId`. It does not reuse `UserId`. | Each module speaks its own language. A user identifier only crosses the boundary as a plain `Guid`. |
| Domain projects reference only `SharedKernel`; only Infrastructure projects use Npgsql. | Business rules can be tested without the web or a database. |

Architecture tests check every rule in this table that can be checked automatically.

### Why these two modules communicate synchronously
Creating a work item must fail at once if the assignee does not exist (decision 1 in the plan). That needs an answer during the request, so WorkItems asks Users directly through `IUsersModuleApi.UserExistsAsync`. Both modules run in the same process, so the call is an ordinary method call. If the modules were ever split into separate services, this interface is the single place to replace with a network call or a locally kept copy of user identifiers fed by events.

## 3. Domain model

### Users module
| Type | Kind | Rules (invariants) |
|---|---|---|
| `User` | Aggregate root | Has an identifier and a username. Created only through `User.Create(Username)`, which generates a new identifier. No public setters. |
| `UserId` | Value object (strongly typed identifier) | Wraps a `Guid`. Cannot be confused with a `WorkItemId` at compile time. |
| `Username` | Value object | Created only through `Username.Create(string)`, which returns success or a validation error. Trimmed. Not empty. 3 to 32 characters. Only the English letters a to z (in either case), digits, `.`, `_` and `-`. Keeps `Value` as written and `NormalizedValue` in lowercase for comparisons. Two usernames are equal when their normalized values are equal. |

**Rule that the aggregate cannot check alone:** a username must be unique. A single `User` cannot know about all other users, so the `CreateUser` command handler checks it with `IUserRepository.IsUsernameTakenAsync` before it creates the user. Two requests at the same moment could both pass that check, so the unique index `ux_users_normalized_username` decides: `UserRepository.AddAsync` turns the PostgreSQL unique violation (error 23505) on that index into the same `Users.UsernameTaken` error ([docs/adr/0002](adr/0002-postgresql-with-a-schema-per-module.md)).

### WorkItems module
| Type | Kind | Rules (invariants) |
|---|---|---|
| `WorkItem` | Aggregate root | Has an identifier, a name, an assignee and a creation time. Created only through `WorkItem.Create(WorkItemName, AssigneeId, DateTimeOffset)`, which keeps the creation time in whole microseconds, the precision PostgreSQL stores. No public setters. |
| `WorkItemId` | Value object (strongly typed identifier) | Wraps a `Guid`. |
| `WorkItemName` | Value object | Created only through `WorkItemName.Create(string)`. Trimmed. Not empty. At most 200 characters. |
| `AssigneeId` | Value object | Wraps a `Guid`. Cannot be empty. |

**Rule that the aggregate cannot check alone:** the assignee must exist. The `CreateWorkItem` command handler asks `IUsersModuleApi` before it creates the work item.

The creation time comes from an injected `TimeProvider`, so tests can set the clock.

## 4. Commands and queries

| Name | Kind | Module | Input | Output |
|---|---|---|---|---|
| `CreateUserCommand` | Command | Users | `Username` (text) | `UserResponse` |
| `GetUserByIdQuery` | Query | Users | `UserId` (`Guid`) | `UserResponse` |
| `CreateWorkItemCommand` | Command | WorkItems | `Name` (text), `AssigneeId` (`Guid`) | `WorkItemResponse` |
| `GetWorkItemsByAssigneeQuery` | Query | WorkItems | `AssigneeId` (`Guid`) | list of `WorkItemResponse` |

The shared kernel defines four small interfaces: `ICommand<TResponse>`, `ICommandHandler<TCommand, TResponse>`, `IQuery<TResponse>` and `IQueryHandler<TQuery, TResponse>`. Every handler returns `Result<TResponse>`. Expected failures, such as "not found" or "taken", are returned as values, not thrown as exceptions.

### How a command flows
1. The FastEndpoints endpoint receives the request.
2. The endpoint's validator checks the input with the same domain value objects, so each rule is written once.
3. The endpoint turns the request into a command and calls the command handler.
4. The handler creates the value objects, checks the rules that need other data (unique username, assignee exists), creates the aggregate and saves it through the repository.
5. The handler returns `Result<TResponse>`. The endpoint sends 201 on success, or a Problem Details response through `SharedKernel.Endpoints` on failure.

### How a query flows
1. The endpoint receives the request, and FastEndpoints checks that the identifier is a valid `Guid`.
2. The endpoint turns the request into a query and calls the query handler.
3. The handler reads straight from the module's database context without change tracking, and maps the rows into response records. It does not load aggregates, because reading does not need business rules.
4. The endpoint sends 200 with the data, or a Problem Details response on failure.

**Why this split:** the write side protects the rules through aggregates and repositories. The read side stays simple and fast. Each side can change without affecting the other, for example by adding a separate read model later.

### Why handlers are injected directly
Each endpoint receives its one handler through the constructor. A mediator that looks handlers up at run time would add a layer without adding value for four use cases. Cross-cutting behavior, such as logging around every handler, can later be added with decorators on the same interfaces.

## 5. Repositories and persistence

| Interface (in Domain) | Implementation (in Infrastructure) | Methods |
|---|---|---|
| `IUserRepository` | `UserRepository` over `UsersDbContext` | `AddAsync(User)` (returns `Result<User>`), `IsUsernameTakenAsync(Username)` |
| `IWorkItemRepository` | `WorkItemRepository` over `WorkItemsDbContext` | `AddAsync(WorkItem)` |

- Repositories exist only for the write side, and they hold only the methods the commands need.
- `AddAsync` also saves the changes, because each command changes exactly one aggregate. A separate unit of work would be added once a command changes more than one aggregate.
- Entity Framework Core value converters store the strongly typed identifiers and value objects as plain columns.
- Each module registers its database context for PostgreSQL with the connection string `ConnectionStrings:WorkItemTracker`, a default schema (`users`, `work_items`) and its migrations history table in that schema. Tables, columns and indexes have snake-case names.
- Migrations live in each Infrastructure project under `Persistence/Migrations`. The host applies them at startup through `MigrateUsersModuleAsync` and `MigrateWorkItemsModuleAsync`, which is safe for one instance only.

## 6. The contract between modules

```csharp
namespace WorkItemTracker.Users.PublicApi;

public interface IUsersModuleApi
{
    Task<bool> UserExistsAsync(Guid userId, CancellationToken cancellationToken);
}
```

- It uses only built-in types (`Guid`, `bool`). No Users domain type leaks out.
- It holds only what another module needs today. More methods are added only when a consumer needs them.

## 7. Shared kernel

Only code that every module needs, and that has no business meaning, goes here: `Entity`, `AggregateRoot`, `Result`, `Error`, `ErrorType` and the command and query interfaces. Business concepts never go in the shared kernel, because that would couple the modules again.

## 8. What is deliberately left out
| Left out | Reason | Would add when |
|---|---|---|
| Domain events and integration events | Nothing reacts to a change yet. | Another module needs to react to a user or work item being created. |
| A mediator library and a pipeline | Four use cases do not need one. | Several cross-cutting concerns appear. |
| A unit of work | Each command changes one aggregate. | A command changes more than one aggregate. |
| Paging | The brief asks for all work items. | Lists grow large. |
