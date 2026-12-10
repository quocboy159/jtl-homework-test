# Backend Specification: Work Item Tracker

Status: Phase 2 output. This is the contract that the implementation and the tests must follow. If the code and this document disagree, the document is fixed first and then the code.

Changed by change request CR-001 (PostgreSQL instead of the in-memory database, see `docs/adr/0002-postgresql-with-a-schema-per-module.md`). Routes, requests, responses and error codes are unchanged.

## 1. General rules

- Base address when run locally: `http://localhost:5223`.
- Request and response bodies use JavaScript Object Notation (JSON). Property names are written in camel case.
- Identifiers are globally unique identifiers written as text, for example `"3f2a1c9e-7b4d-4e8a-9c1f-2d6b8e0a5f13"`. The server creates them. A client never sends an identifier for a new resource.
- Times are in Coordinated Universal Time, written in the international standard date format (ISO 8601), for example `"2026-12-07T09:30:00+00:00"`. Times are stored to the microsecond. A creation time is cut to whole microseconds before it is saved, so the value a create response returns is the value later reads return.
- Every error uses the Problem Details format (Request for Comments 9457) with the media type `application/problem+json`. Section 3 shows the shape.

## 2. Endpoints

### 2.1 Create user (command)

`POST /users`

Request body:
```json
{ "username": "alice" }
```

| Field | Type | Rules |
|---|---|---|
| `username` | text | Required. Surrounding whitespace is removed first. Then: 3 to 32 characters, only the English letters a to z (in either case), digits, `.`, `_` and `-`. Must not already be taken, compared without regard to letter case. |

Responses:
| Status | When | Body |
|---|---|---|
| 201 Created | The user was created. The `Location` header is `/users/{id}`. | `{ "id": "…", "username": "alice" }` |
| 400 Bad Request | The username breaks a rule. | Problem Details, error name `username` |
| 409 Conflict | The username is taken. This also holds when two requests for the same username arrive at the same moment: the database's unique index decides, and the second request gets this response. | Problem Details, error code `Users.UsernameTaken` |

The response returns the username as stored: trimmed, with the letter case the client sent.

### 2.2 Get user by identifier (query)

`GET /users/{id}`

| Field | Where | Type | Rules |
|---|---|---|---|
| `id` | route | identifier | Required. Must be a valid, non-empty identifier. |

Responses:
| Status | When | Body |
|---|---|---|
| 200 OK | The user exists. | `{ "id": "…", "username": "alice" }` |
| 400 Bad Request | `id` is malformed or empty. | Problem Details, error name `id` (code `Users.IdEmpty` when empty) |
| 404 Not Found | No user has this identifier. | Problem Details, error code `Users.NotFound` |

### 2.3 Create work item (command)

`POST /work-items`

Request body:
```json
{ "name": "Write the report", "assigneeId": "3f2a1c9e-7b4d-4e8a-9c1f-2d6b8e0a5f13" }
```

| Field | Type | Rules |
|---|---|---|
| `name` | text | Required. Surrounding whitespace is removed first. Then: 1 to 200 characters. |
| `assigneeId` | identifier | Required. Must not be empty. Must be an existing user. |

Responses:
| Status | When | Body |
|---|---|---|
| 201 Created | The work item was created. | `{ "id": "…", "name": "Write the report", "assigneeId": "…", "createdAtUtc": "…" }` |
| 400 Bad Request | A field breaks a rule. | Problem Details, error name `name` or `assigneeId` |
| 404 Not Found | The assignee does not exist. Nothing is saved. | Problem Details, error code `WorkItems.AssigneeNotFound` |

There is no endpoint to get a single work item, because the brief does not ask for one. So this response has no `Location` header.

### 2.4 List work items assigned to a user (query)

`GET /work-items?assigneeId={id}`

| Field | Where | Type | Rules |
|---|---|---|---|
| `assigneeId` | query string | identifier | Required. Must be a valid, non-empty identifier. Must be an existing user. |

Responses:
| Status | When | Body |
|---|---|---|
| 200 OK | The user exists. The list can be empty. Items are ordered by `createdAtUtc`, oldest first. Items created at the same instant are ordered by `id`, so the same request always returns the same order. | `[ { "id": "…", "name": "…", "assigneeId": "…", "createdAtUtc": "…" } ]` |
| 400 Bad Request | `assigneeId` is missing, malformed or empty. | Problem Details, error name `assigneeId` |
| 404 Not Found | No user has this identifier. | Problem Details, error code `WorkItems.AssigneeNotFound` |

## 3. Error responses

All errors come from the FastEndpoints error pipeline with Problem Details switched on, so every status code has the same shape.

Validation failure (400):
```json
{
  "type": "https://www.rfc-editor.org/rfc/rfc9110#section-15.5.1",
  "title": "One or more validation errors occurred.",
  "status": 400,
  "instance": "/users",
  "traceId": "0HN…",
  "errors": [
    { "name": "username", "reason": "Username must be between 3 and 32 characters.", "code": "Users.UsernameLength" }
  ]
}
```

Business failure (404 or 409):
```json
{
  "type": "https://www.rfc-editor.org/rfc/rfc9110#section-15.5.10",
  "title": "Conflict",
  "status": 409,
  "instance": "/users",
  "traceId": "0HN…",
  "errors": [
    { "name": "generalErrors", "reason": "Username 'Alice' is already taken.", "code": "Users.UsernameTaken" }
  ]
}
```

- `title` and `type` follow the status code.
- When there is exactly one error, FastEndpoints also adds `detail`, which repeats its reason. It is meant for people, like `reason`.
- `code` is stable and meant for programs. `reason` is meant for people and may change.

### Error catalogue
| Code | Status | Message |
|---|---|---|
| `Users.UsernameEmpty` | 400 | Username must not be empty. |
| `Users.UsernameLength` | 400 | Username must be between 3 and 32 characters. |
| `Users.UsernameCharacters` | 400 | Username may only contain the letters a to z, digits, '.', '_' and '-'. |
| `Users.UsernameTaken` | 409 | Username '{username}' is already taken. |
| `Users.IdEmpty` | 400 | User identifier must not be empty. |
| `Users.NotFound` | 404 | User '{id}' was not found. |
| `WorkItems.NameEmpty` | 400 | Work item name must not be empty. |
| `WorkItems.NameTooLong` | 400 | Work item name must be at most 200 characters. |
| `WorkItems.AssigneeEmpty` | 400 | Assignee identifier must not be empty. |
| `WorkItems.AssigneeNotFound` | 404 | User '{id}' was not found. |

### Where each rule is checked
| Rule | Checked by | Reason |
|---|---|---|
| Field present, identifier well formed | FastEndpoints request binding and validator. A malformed identifier is reported under its field name (for example `assigneeId`) without a `code`, because the JSON reader rejects it before any rule runs. | Rules about the shape of the input belong at the edge. |
| Username and work item name rules, assignee not empty | Domain value objects (`Username`, `WorkItemName`, `AssigneeId`). The endpoint validator calls the same value objects. | Each rule is written once, in the domain, and the domain is safe even when used without the web layer. |
| Username unique | Command handler, which checks before saving, and the unique index `ux_users_normalized_username`. When the index rejects a row (PostgreSQL error 23505), `UserRepository` returns `Users.UsernameTaken`. | The rule needs data from outside the aggregate. The check gives a clear answer in the common case; only the index holds when two requests arrive at the same moment. |
| Assignee exists | Command handler, through `IUsersModuleApi` | The rule needs data from another module, which has no foreign key into it (decision record 0002). |
| User exists for a query | Query handler | It needs a lookup. |

## 4. Types per slice

| Slice | Request | Command or query | Handler | Response |
|---|---|---|---|---|
| `Users.Features/CreateUser` | `CreateUserRequest(string Username)` | `CreateUserCommand(string Username)` | `CreateUserCommandHandler` | `UserResponse(Guid Id, string Username)` |
| `Users.Features/GetUserById` | `GetUserByIdRequest(Guid Id)` | `GetUserByIdQuery(UserId UserId)` | `GetUserByIdQueryHandler` | `UserResponse` |
| `WorkItems.Features/CreateWorkItem` | `CreateWorkItemRequest(string Name, Guid AssigneeId)` | `CreateWorkItemCommand(string Name, Guid AssigneeId)` | `CreateWorkItemCommandHandler` | `WorkItemResponse(Guid Id, string Name, Guid AssigneeId, DateTimeOffset CreatedAtUtc)` |
| `WorkItems.Features/GetWorkItemsByAssignee` | `GetWorkItemsByAssigneeRequest(Guid AssigneeId)` | `GetWorkItemsByAssigneeQuery(AssigneeId AssigneeId)` | `GetWorkItemsByAssigneeQueryHandler` | `IReadOnlyList<WorkItemResponse>` |

Each slice folder also holds its endpoint class (for example `CreateUserEndpoint`) and its validator (for example `CreateUserRequestValidator`). The query validators only reject an empty identifier.

Commands carry the raw input, because the handler builds the value objects and returns their validation errors. Queries carry strongly typed identifiers, because the endpoint has already checked the identifier, and a typed parameter stops a work item identifier from being passed where a user identifier is expected.

Requests are kept separate from commands on purpose. The request is the web contract, and the command is the application contract. They can change independently, and handlers can be tested without the web layer.

## 5. Project structure and dependencies

```
WorkItemTracker.sln
Directory.Build.props          net8.0, nullable reference types, warnings treated as errors
Directory.Packages.props       one place for every package version
src/
  Host/WorkItemTracker.Host
  Shared/WorkItemTracker.SharedKernel
  Shared/WorkItemTracker.SharedKernel.Endpoints
  Modules/Users/WorkItemTracker.Users.{Domain, Infrastructure, Features, PublicApi}
  Modules/WorkItems/WorkItemTracker.WorkItems.{Domain, Infrastructure, Features}
tests/
  WorkItemTracker.Users.UnitTests
  WorkItemTracker.WorkItems.UnitTests
  WorkItemTracker.IntegrationTests
  WorkItemTracker.ArchitectureTests
requests/WorkItemTracker.http
docker-compose.yml             PostgreSQL 16 for running the service locally
.config/dotnet-tools.json      dotnet-ef 8, the migration tool
docs/  ai-journey/  README.md
```

Each Infrastructure project keeps its migrations in `Persistence/Migrations`.

### Allowed project references
| Project | May reference |
|---|---|
| `SharedKernel` | nothing |
| `SharedKernel.Endpoints` | `SharedKernel`, FastEndpoints |
| `Users.PublicApi` | nothing |
| `Users.Domain` | `SharedKernel` |
| `Users.Infrastructure` | `Users.Domain`, Entity Framework Core, Npgsql |
| `Users.Features` | `Users.Domain`, `Users.Infrastructure`, `Users.PublicApi`, `SharedKernel.Endpoints` |
| `WorkItems.Domain` | `SharedKernel` |
| `WorkItems.Infrastructure` | `WorkItems.Domain`, Entity Framework Core, Npgsql |
| `WorkItems.Features` | `WorkItems.Domain`, `WorkItems.Infrastructure`, `Users.PublicApi`, `SharedKernel.Endpoints` |
| `Host` | `Users.Features`, `WorkItems.Features`, FastEndpoints, FastEndpoints.Swagger |

### Packages and versions
| Package | Version | Reason |
|---|---|---|
| FastEndpoints, FastEndpoints.Swagger | 8.3.0 | Version 9 supports only .NET 10 and later. 8.3.0 is the newest version for .NET 8. |
| Npgsql.EntityFrameworkCore.PostgreSQL | 8.0.11 | The PostgreSQL provider for Entity Framework Core 8 (decision record 0002). Infrastructure projects, with `PrivateAssets="compile"` so no other project of the service compiles against it; the integration tests reference it directly. |
| Microsoft.EntityFrameworkCore.Design | 8.0.34 | Lets `dotnet ef` create migrations. Infrastructure projects only, as a private asset, so it does not flow to other projects. |
| Microsoft.EntityFrameworkCore.Relational | 8.0.34 | Referenced directly by the Infrastructure projects. Npgsql 8.0.11 alone brings version 8.0.11, which would mix two patch levels of Entity Framework Core in the host. |
| Microsoft.EntityFrameworkCore.InMemory | 8.0.34 | Unit tests only: a fresh database per handler test, with no Docker. |
| Testcontainers.PostgreSql | 4.17.0 | Starts PostgreSQL in Docker for the integration tests. |
| xunit | 2.9.3 | Test framework. |
| Shouldly | 4.3.0 | Readable assertions under an open license. FluentAssertions version 8 needs a commercial license. |
| Microsoft.AspNetCore.Mvc.Testing | 8.0.34 | Runs the whole service in memory for integration tests. |
| Microsoft.Extensions.TimeProvider.Testing | 9.10.0 | A clock that tests control. |
| NetArchTest.Rules | 1.3.2 | Architecture tests. |

Npgsql 8.0.11 and Testcontainers 4.17.0 were the newest matching releases on NuGet when step 11 was built.

### Persistence

One PostgreSQL database, `work_item_tracker`, with one schema per module. Each module's database context sets its schema with `HasDefaultSchema` and keeps its migration history table in that schema. Column names are lowercase with underscores, set in each `<Aggregate>Configuration`.

| Schema | Table | Columns | Indexes |
|---|---|---|---|
| `users` | `users` | `id uuid` primary key, `username varchar(32)` not null, `normalized_username varchar(32)` not null | unique `ux_users_normalized_username` on `normalized_username` |
| `work_items` | `work_items` | `id uuid` primary key, `name varchar(200)` not null, `assignee_id uuid` not null, `created_at_utc timestamptz` not null | `ix_work_items_assignee_id_created_at_utc_id` on (`assignee_id`, `created_at_utc`, `id`), which serves the list query and its order |

- There is no foreign key between the schemas. Whether an assignee exists is checked through `IUsersModuleApi` (decision record 0001); each module owns its tables (decision record 0002).
- The connection string is `ConnectionStrings:WorkItemTracker`. For local runs it is in `appsettings.Development.json` and points to the database from `docker-compose.yml`. It holds no password used outside a developer's machine.

## 6. Module registration

Each module has one public entry point in its Features project:

```csharp
builder.Services.AddUsersModule(builder.Configuration);
builder.Services.AddWorkItemsModule(builder.Configuration);

var app = builder.Build();
await app.Services.MigrateUsersModuleAsync();
await app.Services.MigrateWorkItemsModuleAsync();
```

Each `Add` method reads the connection string and registers the module's database context, repository, handlers and (for Users) the `IUsersModuleApi` implementation. Each `Migrate` method applies that module's migrations when the service starts, so the host still references only the Features projects. FastEndpoints finds the endpoints in both Features assemblies.

## 7. Testing approach

| Level | Tool | Database | Purpose |
|---|---|---|---|
| Unit tests for the domain | xunit, Shouldly | none | Every value object rule and its boundary values. |
| Unit tests for handlers | xunit, Shouldly, fakes | a fresh in-memory database per test, or a fake `IUsersModuleApi` | The rules that need other data, and what gets saved. |
| Integration tests | `WebApplicationFactory<Program>`, Testcontainers | PostgreSQL in one container for the whole test run; each test class gets its own database, which the host migrates when it starts | The real web contract: routes, status codes, headers, bodies, Problem Details. Also what only PostgreSQL does: the unique index, schemas, migrations, data kept across a restart. |
| Architecture tests | NetArchTest | none | The allowed references in section 5. |

Docker must be running for the integration tests, so also for `dotnet test WorkItemTracker.sln`, `scripts/check-coverage.sh` and continuous integration (the `ubuntu-latest` runner has Docker). Unit tests need no Docker. The 80% line coverage minimum is unchanged.

Test names follow `Method_Scenario_ExpectedResult`, for example `CreateUser_WhenUsernameIsTakenInOtherCase_ReturnsConflict`.

## 8. Acceptance criteria coverage

Since change request CR-001, the integration tests for criteria 1 to 12 run against PostgreSQL, with the same test names. Criteria 16 to 21 come from CR-001.

| Criterion (from `docs/plan.md`) | Covered by |
|---|---|
| 1 Create user returns 201 with `Location` and body | Integration: `CreateUser_WithValidUsername_Returns201WithLocation` |
| 2 Invalid usernames rejected with 400 | Unit: `Username` theory over empty, whitespace, length 2, length 33, invalid characters. Integration: `CreateUser_WithInvalidUsername_Returns400` |
| 3 Username trimmed | Unit: `Create_WithSurroundingWhitespace_TrimsWhitespace` in `UsernameTests`. Integration: response shows the trimmed value |
| 4 Taken username returns 409, without regard to letter case | Unit: handler tests. Integration: `CreateUser_WhenUsernameTakenInOtherCase_Returns409` |
| 5 Get existing user returns 200 with the same data | Integration: `GetUser_AfterCreate_ReturnsSameUser` |
| 6 Unknown user 404, malformed identifier 400 | Unit: handler not found. Integration: `GetUser_Unknown_Returns404`, `GetUser_MalformedId_Returns400` |
| 7 Create work item returns 201 with body | Unit: handler with a fixed clock. Integration: `CreateWorkItem_ForExistingUser_Returns201` |
| 8 Invalid name or assignee returns 400 | Unit: `WorkItemName` and `AssigneeId` theories. Integration: `CreateWorkItem_WithInvalidInput_Returns400` |
| 9 Unknown assignee returns 404, nothing saved | Unit: handler with a fake Users module checks that nothing is saved. Integration: `CreateWorkItem_ForUnknownAssignee_Returns404` |
| 10 List returns only that user's items, oldest first | Unit: query handler. Integration: `ListWorkItems_ReturnsOnlyAssigneesItemsInOrder` |
| 11 Existing user with no items returns an empty list | Integration: `ListWorkItems_ForUserWithoutItems_ReturnsEmptyList` |
| 12 Unknown user 404, missing or malformed identifier 400 | Integration: `ListWorkItems_ForUnknownUser_Returns404`, `ListWorkItems_WithoutAssigneeId_Returns400` |
| 13 Module and domain dependency rules | Architecture tests |
| 14 README content | Human check, listed in `docs/reviewer.md` |
| 15 ai-journey content | Human check, listed in `docs/reviewer.md` |
| 16 Two requests that create the same username at the same moment (in different letter case) give one 201 and one 409 `Users.UsernameTaken` | Integration: `CreateUser_WhenSameUsernameSentConcurrently_ReturnsOneCreatedAndOneConflict` |
| 17 A unique index violation on the normalized username becomes `Users.UsernameTaken`, even when the check before saving is passed | Integration (`Persistence/`): `AddAsync_WhenNormalizedUsernameExists_ReturnsUsernameTaken` |
| 18 Each module's tables and migration history are in its own schema | Integration: `Migrate_OnStartup_CreatesTablesOnlyInModuleSchemas` |
| 19 The migrations match the model: no model change is missing a migration | Integration: `Model_ComparedWithSnapshot_HasNoChangesMissingFromMigrations`, once per database context |
| 20 Data survives a restart of the service | Integration: `GetUser_AfterHostRestart_ReturnsSameUser` |
| 21 Only Infrastructure projects reference Npgsql; Domain projects reference neither Entity Framework Core nor Npgsql | Architecture: `Npgsql_IsReferencedOnlyByInfrastructureProjects` (compiled references of every project, the host included), `Domain_DoesNotDependOnWebOrDatabase` (types, now also checked against Npgsql) |
