# Implementation Plan: Work Item Tracker

Status: Phase 1 output. It must be approved by a human before implementation continues.

Writing rule: every word is written in full. Code names such as `UserId` or `PublicApi` stay as they are.

## 1. Goal

Build a small .NET 8 service, organized as a modular monolith, with two modules:

- **Users**: create a user by username, and get a user by identifier.
- **WorkItems**: create a work item with a name and an assignee (a user identifier), and list all work items assigned to a user.

The service must use FastEndpoints, Command Query Responsibility Segregation and Domain-Driven Design. The reviewers judge architecture quality and clarity, not the number of features. They give the `ai-journey/` folder as much weight as the code.

Source of the task: `instructions.md` and https://github.com/jtl-software/take-home-tasks/tree/main/senior-backend-engineer

## 2. Requirements

### Functional requirements (stated in the brief)
1. Create a user by username.
2. Get a user by identifier.
3. Create a work item with a name and an assignee user identifier.
4. Get all work items assigned to a given user identifier.

### Non-functional requirements (stated in the brief)
- .NET 8.
- FastEndpoints for the web layer.
- Design that follows Domain-Driven Design.
- Command Query Responsibility Segregation, with a library of our choice.
- Any database. An in-memory database is acceptable.
- Time box of about 2 to 4 hours.
- A few meaningful tests rather than full coverage.
- Out of scope: authentication, authorization, continuous integration and delivery, logging infrastructure, metrics, containers, user interface.

### Decisions confirmed by the human (these replace open questions)
| Number | Decision |
|---|---|
| 1 | A work item's assignee must be an existing user. |
| 2 | Usernames are unique without regard to letter case. A username is trimmed and must be 3 to 32 characters long, using only the English letters a to z (in either case), digits, `.`, `_` and `-`. |
| 3 | A work item name is trimmed and must be 1 to 200 characters long. |
| 4 | Errors use the Problem Details format. Status 400 for invalid input, 404 for an unknown user (also when it is the assignee or the user whose list is requested), 409 for a username that is taken. |
| 5 | The server generates identifiers as globally unique identifiers. The client never sends an identifier for a new resource. |
| 6 | Commands and queries use our own small interfaces. MediatR is not used because it needs a commercial license from version 13 onwards. |
| 7 | Each module is split into Domain, Features, Infrastructure and PublicApi projects, with vertical slices inside Features. This follows https://antondevtips.com/blog/building-a-modular-monolith-with-vertical-slice-architecture-in-dotnet |
| 8 | Tests include unit tests and integration tests for the normal cases and the edge cases, plus architecture tests for the module boundaries. |

### Assumptions (documented in the README)
- Data lives in memory and is lost when the service stops.
- A work item records its creation time, so the list has a stable order (oldest first).
- The list of work items is not paged, because the brief asks for all of them.

## 3. Acceptance criteria

Every criterion is covered by at least one automated test. `docs/specification.md` section 8 maps each criterion to its tests.

| Number | Criterion |
|---|---|
| 1 | Creating a user with a valid username returns 201, a `Location` header pointing to the new user, and a body with `id` and `username`. The server generates the identifier. |
| 2 | A username that is empty, only whitespace, shorter than 3 characters, longer than 32 characters, or that contains other characters than the English letters a to z, digits, `.`, `_` and `-`, is rejected with 400. |
| 3 | Surrounding whitespace is removed from a username before it is checked and stored. |
| 4 | A username that is already taken, compared without regard to letter case, is rejected with 409. |
| 5 | Getting an existing user returns 200 with the same identifier and username that creation returned. |
| 6 | Getting an unknown user returns 404. A malformed identifier returns 400. |
| 7 | Creating a work item with a valid name and an existing assignee returns 201 with `id`, `name`, `assigneeId` and `createdAtUtc`. |
| 8 | A work item name that is empty, only whitespace or longer than 200 characters, or a missing or empty assignee identifier, is rejected with 400. |
| 9 | Creating a work item for an assignee that does not exist returns 404, and nothing is saved. |
| 10 | Listing work items for a user returns 200 with only that user's work items, oldest first. |
| 11 | Listing work items for an existing user who has none returns 200 with an empty list. |
| 12 | Listing work items for an unknown user returns 404. A missing or malformed `assigneeId` returns 400. |
| 13 | The WorkItems module depends only on `Users.PublicApi`, and on no other Users project. The Users module does not depend on WorkItems. Domain projects depend on neither FastEndpoints nor Entity Framework Core. |
| 14 | `README.md` explains the module boundaries, the command and query flow, the trade-offs and the future work, and it gives instructions to build, run and test the service and to call the four endpoints. |
| 15 | `ai-journey/` contains the plan, the key prompts, the toolchain and the places where AI output was overridden. |

## 4. What will be built

### Projects
| Project | Purpose |
|---|---|
| `WorkItemTracker.Host` | Starts the web application, configures FastEndpoints, Swagger and Problem Details, and registers both modules. |
| `WorkItemTracker.SharedKernel` | Building blocks with no web or database code: `Entity`, `AggregateRoot`, `Result`, `Error`, command and query interfaces. |
| `WorkItemTracker.SharedKernel.Endpoints` | Turns a failed `Result` into a Problem Details response. |
| `WorkItemTracker.Users.Domain` | `User`, `UserId`, `Username`, `UserErrors`, `IUserRepository`. |
| `WorkItemTracker.Users.Infrastructure` | `UsersDbContext` and `UserRepository`. |
| `WorkItemTracker.Users.Features` | The `CreateUser` and `GetUserById` slices, the module registration, and the internal implementation of the public module contract. |
| `WorkItemTracker.Users.PublicApi` | `IUsersModuleApi`, the only Users project other modules may use. |
| `WorkItemTracker.WorkItems.Domain` | `WorkItem`, `WorkItemId`, `WorkItemName`, `AssigneeId`, `WorkItemErrors`, `IWorkItemRepository`. |
| `WorkItemTracker.WorkItems.Infrastructure` | `WorkItemsDbContext` and `WorkItemRepository`. |
| `WorkItemTracker.WorkItems.Features` | The `CreateWorkItem` and `GetWorkItemsByAssignee` slices and the module registration. |

There is no `WorkItems.PublicApi` project yet, because no other module needs anything from WorkItems. It would be added when a consumer appears.

### Endpoints
| Operation | Method and route | Kind |
|---|---|---|
| Create user | `POST /users` | Command |
| Get user | `GET /users/{id}` | Query |
| Create work item | `POST /work-items` | Command |
| List work items of a user | `GET /work-items?assigneeId={id}` | Query |

### Test projects and test cases
| Project | What it tests |
|---|---|
| `WorkItemTracker.Users.UnitTests` | `Username` rules and boundary values, `User.Create`, the `CreateUser` handler (success, taken username, taken username in other letter case), the `GetUserById` handler (found, not found). |
| `WorkItemTracker.WorkItems.UnitTests` | `WorkItemName` rules and boundary values, `AssigneeId` rejects an empty value, `WorkItem.Create`, the `CreateWorkItem` handler with a fake Users module (assignee missing so nothing saved, assignee present), the `GetWorkItemsByAssignee` handler (filters by assignee, orders by time, unknown user). |
| `WorkItemTracker.IntegrationTests` | All four endpoints through real web requests that run in memory: success cases, every error status code, response headers and bodies. |
| `WorkItemTracker.ArchitectureTests` | The dependency rules of acceptance criterion 13. |

### Other files
- `requests/WorkItemTracker.http`: ready-made requests for all four endpoints and the main error cases.
- `README.md`: the half-page architecture summary and the run instructions.
- `ai-journey/`: the plan, prompts, toolchain and judgment.

## 5. Implementation order and estimates

Work proceeds one vertical slice at a time. After each slice: build, run the focused tests, run the read-only review described in `docs/reviewer.md`, and fix the findings only after the human has seen them.

| Step | Work | Estimate | Done when |
|---|---|---|---|
| 1 | Solution scaffold, shared kernel, host | 30 minutes | The solution builds (already done) |
| 2 | Users domain and persistence, with unit tests | 25 minutes | Domain tests pass |
| 3 | Slice `CreateUser`, with handler and integration tests | 20 minutes | Criteria 1 to 4 pass |
| 4 | Slice `GetUserById` and `IUsersModuleApi`, with tests | 15 minutes | Criteria 5 and 6 pass |
| 5 | WorkItems domain and persistence, with unit tests | 20 minutes | Domain tests pass |
| 6 | Slice `CreateWorkItem`, with tests | 20 minutes | Criteria 7 to 9 pass |
| 7 | Slice `GetWorkItemsByAssignee`, with tests | 15 minutes | Criteria 10 to 12 pass |
| 8 | Architecture tests | 15 minutes | Criterion 13 passes |
| 9 | Final review pass and fixes | 20 minutes | No open findings of high severity |
| 10 | `.http` file, README, ai-journey | 30 minutes | Criteria 14 and 15 met |

Total: about 3 hours and 30 minutes.

## 6. Skills applied during coding

The project folder `.claude/skills` and the user-level skills are loaded at the step where each one applies. The ai-journey records each use and every place where a skill's advice was not followed.

| Step | Skill | How it is used |
|---|---|---|
| Before step 2 | `dotnet-agents-md-setup` | Write a short `AGENTS.md` and a `CLAUDE.md` that imports it. Every coding session then reads the project map, the commands and the rules that point to `docs/`. |
| 1 (check what exists) | `dotnet-central-package-management` | Check `Directory.Build.props` and `Directory.Packages.props` against the skill: analyzers, package audit, warnings treated as errors. |
| 2 and 5 | `ddd` (user level) | Aggregates, value objects, factory methods and invariants. |
| 2 and 5 | `dotnet-strongly-typed-ids` | `UserId`, `WorkItemId` and the Entity Framework Core value converters. The skill targets .NET 10, so `Guid.CreateVersion7` is replaced by `Guid.NewGuid` on .NET 8. |
| 3, 4, 6 and 7 | `dotnet-remove-mediatr` | The plain handler pattern: inject one handler into each endpoint, with explicit registration and no mediator. |
| 3 and 4 | `dotnet-choose-communication-style` | Confirm that the synchronous in-process call from WorkItems to Users is the right choice, and record it as a decision record in `docs/adr/`. |
| 2 to 8 | `csharp-xunit` (user level) | Test structure, theories with data for boundary values, test naming. |
| 2 to 8 | `csharp-async`, `dotnet-best-practices` (user level) | Cancellation tokens, the `Async` suffix, sealed classes, nullable reference types. |
| 9 | `dotnet-clean-code-review` together with `docs/reviewer.md` | The read-only review: findings are reported first and fixed only after a human has read them. |

Skills that do not apply, and why: `aspnetcore-11` and `efcore-11` need .NET 11, but the brief requires .NET 8. `distributed-lock`, `dotnet-dapr-pubsub`, `dotnet-masstransit-messaging` and `dotnet-wolverine-messaging` are not needed, because there is one process and no message broker. `dotnet-controllers-to-minimal-apis` and `dotnet-replace-automapper` are not needed, because there are no controllers and no AutoMapper. `dotnet-choose-architecture`, `dotnet-choose-api-style` and `dotnet-choose-database` are not needed, because the brief already sets the modular monolith, the web style and the in-memory database. `dotnet-explain-codebase` is not needed, because `docs/architecture.md` is written by hand.

## 7. Verification
- `dotnet build WorkItemTracker.sln` succeeds. Warnings are treated as errors.
- `dotnet test WorkItemTracker.sln` passes every test.
- `dotnet run --project src/Host/WorkItemTracker.Host` starts the service. Every request in `requests/WorkItemTracker.http` returns the status code given in `docs/specification.md`, and `/swagger` shows all four endpoints.

## 8. Related documents
- `docs/architecture.md`: module boundaries, domain model, commands, queries and contracts.
- `docs/specification.md`: requests, responses, validation, errors, project dependencies and test coverage.
- `docs/reviewer.md`: instructions for the read-only review after each slice.
- `docs/progress.md`: the status of every step, test results, review findings and differences from this plan.
- `docs/adr/`: decision records, starting with why WorkItems asks Users through an in-process call.
