# Implementation Progress

This file tracks the steps of `docs/plan.md` section 5. It is updated after every step: the status, the tests that ran, the review result, and every place where the work differed from the plan.

Status values: Not started, In progress, In review (findings reported, waiting for the human), Done.

## Latest test run

After CR-001 step 16 (10 December 2026, documents only; the same as after the review 9 fixes of step 15), on the .NET 8 software development kit (8.0.428, pinned by `global.json`): build with warnings as errors is clean; `docker build .` passes; Users unit tests 44 passed, WorkItems unit tests 33 passed, integration tests 37 passed (against PostgreSQL 16 in Testcontainers), architecture tests 21 passed (135 in total, 0 failed, 0 skipped). `bash scripts/check-coverage.sh`: line coverage 93.6% (748 of 799 lines), minimum 80%. Docker must be running.

## Steps

| Step | Work | Status | Skills used | Tests | Review |
|---|---|---|---|---|---|
| Phase 1 and 2 | Plan, architecture, specification, reviewer instructions | Done (approved by the human) | none | none | Human review |
| Before step 2 | `AGENTS.md` and `CLAUDE.md` | Done | `dotnet-agents-md-setup` | Build with warnings as errors: clean | none |
| 1 | Solution scaffold, shared kernel, host; check of the package and build settings | Done | `dotnet-central-package-management` | Build: clean | none |
| 2 | Users domain and persistence | Done | `ddd`, `dotnet-strongly-typed-ids` | Users unit tests passed | Review 1 |
| 3 | Slice `CreateUser` (criteria 1 to 4) | Done | `dotnet-remove-mediatr`, `dotnet-choose-communication-style` | Unit and integration tests passed | Review 1: 4 medium, 3 low, all fixed |
| 4 | Slice `GetUserById` and `IUsersModuleApi` (criteria 5 and 6) | Done | `dotnet-remove-mediatr` | Unit and integration tests passed | Review 1 (shared with step 3) |
| 5 | WorkItems domain and persistence | Done | `ddd`, `dotnet-strongly-typed-ids` | WorkItems unit tests: 13 passed | Review 2, all fixed |
| 6 | Slice `CreateWorkItem` (criteria 7 to 9) | Done | `dotnet-remove-mediatr` | WorkItems unit tests 19 passed, integration tests 18 passed | Review 2 (steps 5 and 6): 0 high, 0 medium, 3 low, all fixed |
| 7 | Slice `GetWorkItemsByAssignee` (criteria 10 to 12) | Done | `dotnet-remove-mediatr`, `dotnet-strongly-typed-ids` | WorkItems unit tests 22 passed, integration tests 24 passed | Review 3: 0 high, 0 medium, 2 low, all fixed |
| 8 | Architecture tests (criterion 13) | Done, reviewed in step 9 | none | Architecture tests 20 passed | Part of the final review |
| 9 | Final review and fixes | Done | `dotnet-clean-code-review` | 110 passed | Review 4: 0 high, 0 medium, 9 low; 8 fixed, 1 kept |
| 10 | `.http` file, README, ai-journey (criteria 14 and 15) | Done; the human reads the final wording before submitting | none | Service run by hand: all four endpoints and the main errors give the specified status codes | Review 5: 0 high, 3 medium, 10 low, all fixed |

### Change request CR-001: PostgreSQL (`docs/plan.md` section 5.1)

| Step | Work | Status | Skills used | Tests | Review |
|---|---|---|---|---|---|
| CR-001 documents | Decision record 0002, specification, plan | Done (approved by the human) | none | none | Human review |
| 11 | Packages, `docker-compose.yml`, `dotnet-ef` local tool, connection string, module registration that requires it | Done; committed in `c975785` | `dotnet-central-package-management` | 118 passed; coverage 92.5%; compose database healthy (PostgreSQL 16.16); service started with the connection string and answered `POST /users` with 201; without it, startup stops with "The Users module needs the connection string 'ConnectionStrings:WorkItemTracker'." | Review 6 (steps 11 and 12): 0 high, 0 medium, 6 low, all fixed. Security review: no findings |
| 12 | Users persistence on PostgreSQL, startup migration, error 23505 translation; the integration test fixture | Done; committed in `c975785` | `dotnet-skills:efcore-patterns` | 121 passed; coverage 88.3%; criteria 1 to 6 and 17 pass. Service run against the compose database: 201, then 409 for the same name in upper case; schema `users` holds `users` and `__EFMigrationsHistory`, with index `ux_users_normalized_username` | Review 6 (steps 11 and 12): 0 high, 0 medium, 6 low, all fixed. Security review: no findings |
| 13 | WorkItems persistence on PostgreSQL, creation time cut to whole microseconds, startup migration | Done; committed in `ea6c0b7` | `ddd`, `dotnet-skills:efcore-patterns` | 129 passed; coverage 85.2%; criteria 7 to 12 pass. Service run against the compose database: create user, create work item, list returns it; schemas `users` and `work_items` each hold their table and migration history, with index `ix_work_items_assignee_id_created_at_utc_id` | Review 7: 0 high, 1 medium, 1 low, both fixed. Security review: no findings |
| 14 | Tests for simultaneous creates, module schemas, migrations against the model and a restart (criteria 16, 18, 19, 20) | Done; committed in `b562c56` | none (the fixture and its skill were done in step 12) | 134 passed; coverage 93.6%; criteria 16, 18, 19 and 20 pass | Review 8: 0 high, 1 medium, 4 low, all fixed. Security review: no findings |
| 15 | Architecture test for Npgsql references (criterion 21); continuous integration check | Committed and pushed in `1bcd25a`. Workflow run 48475547792 (manual, step 14 code) was red: the image build failed. Open: a green manual run on `1bcd25a` or later | none | 135 passed; coverage 93.6%; criterion 21 passes; local `docker build` passes | Review 9: 1 high, 2 medium, 2 low, all fixed. Security review: no findings |
| 16 | Documents to match the code: `CLAUDE.md`, `AGENTS.md`, `README.md`, `docs/architecture.md`, `ai-journey/` | Review fixes done; not committed | `dotnet-agents-md-setup` | 135 passed; coverage 93.6%; both `dotnet ef migrations add` commands, the compose run and the README `docker run` command checked by running them | Review 10: 0 high, 3 medium, 11 low, all fixed. Security review: no findings |

What step 11 changed:
- `Directory.Packages.props`: `Npgsql.EntityFrameworkCore.PostgreSQL` 8.0.11, `Microsoft.EntityFrameworkCore.Design` 8.0.34, `Microsoft.EntityFrameworkCore.Relational` 8.0.34, `Testcontainers.PostgreSql` 4.17.0 (version only in step 11; the integration tests reference it since step 12, see below).
- Both Infrastructure projects reference the Npgsql provider, the relational package and the design package (as a private asset). The provider is not used yet.
- `AddUsersModule(IConfiguration)` and `AddWorkItemsModule(IConfiguration)` read `ConnectionStrings:WorkItemTracker` and throw `InvalidOperationException` naming it when it is missing or blank; `Program.cs` passes `builder.Configuration`. The Infrastructure methods take the connection string and reject a blank one.
- `appsettings.Development.json` holds the local connection string; `docker-compose.yml` starts PostgreSQL 16 on `127.0.0.1:5432` with the same development-only credentials and a health check.
- `.config/dotnet-tools.json` pins `dotnet-ef` 8.0.34.
- New tests: `UsersModuleTests` and `WorkItemsModuleTests` (registration with a connection string; missing, empty and blank connection string throw with its name).

What step 12 changed:
- `UsersDbContext` uses `UseNpgsql` with default schema `users` and the migration history table in that schema; the provider setup is in one method, `UsersInfrastructureExtensions.UsePostgreSql`, shared with `UsersDbContextDesignTimeFactory`, which lets `dotnet ef` run from the Infrastructure project, so the host needs no design package.
- `UserConfiguration`: table `users`, columns `id`, `username`, `normalized_username`, unique index `ux_users_normalized_username`. First migration `InitialUsers`, created with `dotnet ef migrations add` and not edited.
- `IUserRepository.AddAsync` returns `Result<User>`. `UserRepository` turns a `DbUpdateException` from that index (error 23505) into `Users.UsernameTaken`; other database errors are not caught. `CreateUserCommandHandler` returns that error.
- `UsersModule.MigrateUsersModuleAsync` applies the migrations; `Program.cs` calls it after `Build()` and now ends with `await app.RunAsync()`.
- The in-memory package moved from `Users.Infrastructure` to `Users.UnitTests`, the only place that still uses it for Users. WorkItems still runs on the in-memory provider until step 13.
- Integration tests: `PostgreSqlServer` starts one `postgres:16` container per test run; `WorkItemTrackerFactory` gives each test class its own database name, set through `UseSetting`, and the host's startup migration creates it. All integration test classes use this factory.
- New tests: `HandleAsync_WhenSaveFindsUsernameTaken_ReturnsConflict` (handler, hand-written fake repository), `CreateDbContext_UsesPostgreSqlWithEverythingInUsersSchema` (design-time factory), `AddAsync_WhenNormalizedUsernameExists_ReturnsUsernameTaken` (criterion 17, against PostgreSQL, bypassing the handler's check).
- Not covered by a test yet: the generated `UsersDbContextModelSnapshot` (step 14's model check, criterion 19, will run it), the migration's `Down` method, and the branch of `UserRepository` where a database error that is not this index is rethrown.

What step 13 changed:
- `WorkItemsDbContext` uses `UseNpgsql` with default schema `work_items` and its migration history in that schema, through `WorkItemsInfrastructureExtensions.UsePostgreSql`, shared with the new `WorkItemsDbContextDesignTimeFactory`.
- `WorkItemConfiguration`: table `work_items`, columns `id`, `name`, `assignee_id`, `created_at_utc`, index `ix_work_items_assignee_id_created_at_utc_id` on (`assignee_id`, `created_at_utc`, `id`), which replaces the earlier index on (`AssigneeId`, `CreatedAtUtc`). No foreign key to the Users schema. First migration `InitialWorkItems`, created with `dotnet ef migrations add` and not edited.
- `WorkItem.Create` cuts the creation time to whole microseconds after converting it to universal time. The specification allowed the handler or the domain; the domain was chosen, following the `ddd` skill, so the rule holds for every caller and sits next to the conversion to universal time.
- `WorkItemsModule.MigrateWorkItemsModuleAsync` applies the migrations; `Program.cs` calls it after the Users migration.
- The in-memory package moved from `WorkItems.Infrastructure` to `WorkItems.UnitTests`. No Infrastructure project references it any more.
- New tests: `Create_WithTicksBelowOneMicrosecond_CutsToWholeMicroseconds` (theory over 0, 1, 9, 10 and 19 extra ticks), `CreateDbContext_UsesPostgreSqlWithEverythingInWorkItemsSchema`, and `ListWorkItems_WhenClockHasTicksBelowOneMicrosecond_ReturnsCreationTimeAsCreated` (against PostgreSQL). The last one was checked to fail when the cut is removed: the list then returns a different time than the create response.
- Not covered by a test yet: the generated `WorkItemsDbContextModelSnapshot` (step 14, criterion 19) and the migration's `Down` method.
- Items created at the same instant are ordered by `id` in both the in-memory unit tests and PostgreSQL: .NET 8 compares a `Guid` in the same order as PostgreSQL compares a `uuid`. `ListWorkItems_WithSameCreationTime_OrdersByIdentifier` (added after review 7) checks this against PostgreSQL. A first version of this note said the two could differ; review 7 found that was wrong.

What step 14 changed (tests only, no production code):
- `CreateUser_WhenSameUsernameSentConcurrently_ReturnsOneCreatedAndOneConflict` (criterion 16) sends 20 pairs of requests at once, each pair the same username in two letter cases, and expects exactly one 201 and one 409 `Users.UsernameTaken` per pair. The service log showed inserts rejected by the unique index, so real races happen in the run. With the translation of error 23505 switched off, the test failed with a 201 and a 500 in one pair.
- `GetUser_AfterHostRestart_ReturnsSameUser` (criterion 20): one host creates a user and is disposed; a second host on the same database migrates again (nothing to do) and returns the same user.
- `Persistence/MigrationTests`: `Migrate_OnStartup_CreatesTablesOnlyInModuleSchemas` (criterion 18) lists every table outside the system schemas and expects exactly `users.__EFMigrationsHistory`, `users.users`, `work_items.__EFMigrationsHistory` and `work_items.work_items`, so nothing lands in `public`. `Model_ComparedWithSnapshot_HasNoChangesMissingFromMigrations` (criterion 19) compares each database context's model with its migration snapshot through `IMigrationsModelDiffer`, the Entity Framework Core 8 way (version 9 adds `HasPendingModelChanges`). Renaming a WorkItems column without a migration made it fail for `WorkItemsDbContext` only.
- Both checks against broken code were made on a temporary copy of the file, which was then restored; `git diff` showed no change afterwards.
- Both model snapshots are now covered by tests, which raised line coverage from 85.2% to 93.6%.
- After review 8: the test connection string caps each host at 10 pooled connections (`PostgreSqlServer.MaxConnectionsPerHost`). Without the cap, the concurrency test opened about 40 new connections at once through Docker's port proxy and sometimes failed to connect on Windows (`SocketException` 10048), which turned a 409 into a 500. With the cap it passed 30 runs in a row, and every pair now reaches the unique index: each of 5 logged runs showed 20 inserts rejected by `ux_users_normalized_username`.

What step 15 changed (tests and documents only):
- `ProjectReferenceTests.Npgsql_IsReferencedOnlyByInfrastructureProjects` (criterion 21) reads the compiled references of every project, the host included, and expects exactly the two Infrastructure projects to reference an `Npgsql` assembly. Expecting exactly two also guards the test itself: it fails if the references stop being visible. With a real Npgsql use added to `Users.Features` for a moment, it failed and named that project; the file was then restored.
- A first probe, `_ = typeof(Npgsql.NpgsqlConnection)`, did not fail the test: the compiler dropped the expression, so no reference was kept. Such code creates no dependency at run time either, so the test is right to pass it.
- `LayerTests` also forbids `Npgsql` types in the Domain projects and the shared kernel, next to Entity Framework Core.
- Specification section 8, row 21, now names these tests instead of "new rows in the `ModuleBoundaryTests` table".
- The test job runs on `ubuntu-latest`, which has Docker, and `scripts/check-coverage.sh` runs every test, the Testcontainers tests included. The workflow runs on a push to master, a pull request to master or a manual start, not on a push to this branch; a green run is shown by a manual start or a pull request.
- After review 9: `global.json` pins the 8.0 software development kit (any 8.0 feature band), which the workflow (`global-json-file`) and the Dockerfile also use; `.editorconfig` turns IDE0005 off by name for generated migrations; the Npgsql package is `PrivateAssets="compile"` in both Infrastructure projects, and the integration tests reference it directly; the image is pushed only from master and version tags.

What step 16 changed (documents only, no code):
- `CLAUDE.md` (with `dotnet-agents-md-setup`): stack (PostgreSQL, schema per module, `global.json`, Testcontainers), where migrations and design-time factories go, the repository turning error 23505 into an `Error`, snake-case names and microsecond times, a new module's schema and migration, commands that need Docker and the ones that do not, `dotnet ef migrations add` for each database context, the integration test fixture, and gotchas (in-memory handler tests, the model check, Npgsql kept to Infrastructure). The in-memory gotcha and "no Docker needed" are gone. `AGENTS.md`: the test line needs Docker; a run line.
- Checked by running them: a throwaway migration for each database context (empty, snapshot unchanged, build still clean, then deleted); the three test projects that need no Docker; `docker compose up -d db` and `dotnet run` (listening, migrations applied); the README `docker run` command against the compose database (`POST /users` returned 201).
- `README.md`: PostgreSQL and Docker in build, run and test; how the image gets its connection string; how the workflow is triggered; unique usernames under concurrent requests; the username trade-off replaced by startup migration and microsecond precision; CR-001 outside the time box; "a relational database with migrations and Testcontainers" removed from "With more time".
- `docs/architecture.md`: the module rule (schema, migrations, no foreign key), Npgsql only in Infrastructure, the unique index deciding races, microsecond creation time, `AddAsync` returning `Result<User>`, registration and startup migration; "A real database" removed from what is left out.
- `ai-journey/`: the history stays as it was; statements written as current facts now say what changed in CR-001 (results, the remaining limit on usernames, the `global.json` pin, skills and tools used), and `prompts.md` has a phase 6 with the CR-001 prompts.

## Commits

The first commits came after step 5 (see "Differences from the plan"); after that, each step or each round of review fixes has its own commit.

| Commit | Content |
|---|---|
| `854dcbf` | Phase 1 and 2: plan, architecture, specification, reviewer instructions |
| `01afacb` | Step 1 and `AGENTS.md` |
| `96c825b` | Steps 2 to 4, with the fixes from review 1 |
| `1de71e9` | Step 5 |
| `fd7b078` | Step 6 |
| `652d7dc` | Step 7 |
| `afb7a5f` | Step 8 |
| `82952f7` | Fixes from reviews 2 and 3 |
| `b0b11a3` | Step 10 drafts: README, `.http` file, ai-journey; review 4 recorded |
| `462a7a3` | Fixes from review 4 |
| `e275987` | Toolchain: the first Model Context Protocol server to add |
| `fdf2887` | Fixes from review 5 and the complete `CLAUDE.md` |
| `dc800dc` | `CLAUDE.md`, reviewer instructions and ai-journey notes; removes `prompt-steps.md`, which repeated [ai-journey/prompts.md](../ai-journey/prompts.md) |
| `9dcf6d8` | README: the time spent |
| `9b0aeb1` | Brings this table up to date after a final technical lead review |
| `6675773` | Unit tests follow the arrange-act-assert pattern |
| `5d2f686` | Folds two housekeeping commits into their neighbours and updates this table |
| `61a33c1` | `docs/architecture.md`: diagrams redrawn in Mermaid |
| `2ba6619` | After delivery: GitHub Actions workflow and `Dockerfile` (see "Differences from the plan") |
| `1e59fd3` | `ai-journey/toolchain.md`: the software development kit line no longer names the versions on one machine |
| `2eb2447` | `ErrorCatalogueTests` also checks error methods, such as `WorkItems.AssigneeNotFound(id)`, not only error fields |
| `c975785` | CR-001: decision record 0002, specification and plan; steps 11 and 12 with the fixes from review 6 |
| `ea6c0b7` | CR-001 step 13, with the fixes from review 7 |
| `b562c56` | CR-001 step 14, with the fixes from review 8 |
| `1bcd25a` | CR-001 step 15, with the fixes from review 9 |

## Acceptance criteria

| Criterion | Status | Tests |
|---|---|---|
| 1 Create user returns 201 with `Location` and body | Passing | `CreateUser_WithValidUsername_Returns201WithLocation` |
| 2 Invalid usernames rejected with 400 | Passing | `UsernameTests`, `CreateUser_WithInvalidUsername_Returns400` |
| 3 Username trimmed | Passing | `Create_WithSurroundingWhitespace_TrimsWhitespace`, integration test of criterion 1 |
| 4 Taken username returns 409, without regard to letter case | Passing | `CreateUserCommandHandlerTests`, `CreateUser_WhenUsernameTakenInOtherCase_Returns409` |
| 5 Get existing user returns 200 with the same data | Passing | `GetUser_AfterCreate_ReturnsSameUser` |
| 6 Unknown user 404, malformed or empty identifier 400 | Passing | `GetUser_Unknown_Returns404`, `GetUser_MalformedId_Returns400`, `GetUser_EmptyId_Returns400` |
| 7 Create work item returns 201 with body | Passing | `CreateWorkItemCommandHandlerTests` (fixed clock), `CreateWorkItem_ForExistingUser_Returns201` |
| 8 Invalid name or assignee returns 400 | Passing | `WorkItemNameTests`, `AssigneeIdTests`, `CreateWorkItem_WithInvalidInput_Returns400`, `CreateWorkItem_WithTooLongName_Returns400`, `CreateWorkItem_WithoutAssignee_Returns400`, `CreateWorkItem_WithoutName_Returns400`, `CreateWorkItem_WithMalformedAssigneeId_Returns400` |
| 9 Unknown assignee returns 404, nothing saved | Passing | `HandleAsync_ForUnknownAssignee_ReturnsNotFoundAndSavesNothing`, `CreateWorkItem_ForUnknownAssignee_Returns404` |
| 10 List returns only that user's items, oldest first | Passing | `HandleAsync_WithItemsForSeveralUsers_ReturnsOnlyAssigneesItemsOldestFirst`, `ListWorkItems_ReturnsOnlyAssigneesItemsInOrder` (fake clock, items created out of order) |
| 11 Existing user with no items returns an empty list | Passing | `HandleAsync_ForExistingUserWithoutItems_ReturnsEmptyList`, `ListWorkItems_ForUserWithoutItems_ReturnsEmptyList` |
| 12 Unknown user 404, missing or malformed identifier 400 | Passing | `ListWorkItems_ForUnknownUser_Returns404`, `ListWorkItems_WithoutAssigneeId_Returns400`, `ListWorkItems_WithEmptyAssigneeId_Returns400`, `ListWorkItems_WithMalformedAssigneeId_Returns400` |
| 13 Module and domain dependency rules | Passing | `ProjectReferenceTests` (the allowed references table, read from the compiled assemblies), `ModuleBoundaryTests`, `LayerTests` |
| 14 README content | Met; checked by review 5 | Human check, `docs/reviewer.md` section 9 |
| 15 ai-journey content | Met; checked by review 5 | Human check, `docs/reviewer.md` section 9 |
| 16 Same username sent twice at once: one 201, one 409 `Users.UsernameTaken` | Passing | `CreateUser_WhenSameUsernameSentConcurrently_ReturnsOneCreatedAndOneConflict` (PostgreSQL) |
| 17 A unique index violation on the normalized username becomes `Users.UsernameTaken` | Passing | `AddAsync_WhenNormalizedUsernameExists_ReturnsUsernameTaken` (PostgreSQL), `HandleAsync_WhenSaveFindsUsernameTaken_ReturnsConflict` |
| 18 Each module's tables and migration history are in its own schema | Passing | `Migrate_OnStartup_CreatesTablesOnlyInModuleSchemas` (PostgreSQL) |
| 19 The migrations match the model | Passing | `Model_ComparedWithSnapshot_HasNoChangesMissingFromMigrations`, once per database context |
| 20 Data survives a restart of the service | Passing | `GetUser_AfterHostRestart_ReturnsSameUser` (PostgreSQL) |
| 21 Only Infrastructure projects reference Npgsql | Passing | `Npgsql_IsReferencedOnlyByInfrastructureProjects`, `Domain_DoesNotDependOnWebOrDatabase` |

## Review 1: Users module (steps 2 to 4)

The review ran in a separate, read-only AI session using `docs/reviewer.md`. Result: 0 high, 4 medium, 3 low. The human read the findings and approved all seven fixes, with usernames limited to English letters for finding 5.

| # | Severity | Finding | Decision | Status |
|---|---|---|---|---|
| 1 | Medium | The test helper skipped the content type check when the header was missing. | Fix | Fixed |
| 2 | Medium | `Username.FromDatabase` was public, so any code could skip the rules. | Fix, and the same for the WorkItems value objects | Fixed |
| 3 | Medium | Error code `Users.IdEmpty` was missing from the error catalogue. | Fix: move it into `UserErrors` and the catalogue | Fixed |
| 4 | Medium | Some 400 tests did not check the error name, code and exact title. | Fix | Fixed |
| 5 | Low | Usernames accepted letters from any alphabet, so names that look alike could both be created. | Fix: only the English letters a to z, in either case | Fixed |
| 6 | Low | A test name differed from the coverage table in the specification. | Fix the table | Fixed |
| 7 | Low | The handler test for an invalid username checked only the error type. | Fix | Fixed. The stricter assertion showed that the test input `"a!"` failed on length, not on characters; the input is now `"bad!name"`. |

## Review 2: WorkItems domain and `CreateWorkItem` (steps 5 and 6)

Read-only AI session, pinned to commit `fd7b078`. Result: 0 high, 0 medium, 3 low. None of the problems from review 1 came back. The human approved all three fixes.

| # | Severity | Finding | Decision | Status |
|---|---|---|---|---|
| 1 | Low | The handler success test reads the saved work item back but does not check its name and assignee, so a wrong column mapping would pass. | Fix | Fixed |
| 2 | Low | No test for a missing `name` or a malformed `assigneeId` in the body. It is unverified whether a malformed identifier in a body is reported under the name `assigneeId` or `serializerErrors`. | Fix | Fixed. A throwaway probe test showed FastEndpoints reports it under `assigneeId`, without a code, so the specification already held; it now says so. New tests: `CreateWorkItem_WithoutName_Returns400`, `CreateWorkItem_WithMalformedAssigneeId_Returns400`. |
| 3 | Low | No test checks error message text against the catalogue, so a message could drift from the specification unnoticed. | Fix | Fixed. `ErrorCatalogueTests` reads the catalogue from `docs/specification.md` and compares code, status and message of every error. Changing one message in the specification made it fail, as intended. |

## Review 3: `GetWorkItemsByAssignee` (step 7)

Read-only AI session, pinned to commit `652d7dc`. Result: 0 high, 0 medium, 2 low. The human approved both fixes.

| # | Severity | Finding | Decision | Status |
|---|---|---|---|---|
| 1 | Low | Items with the same creation time have no defined order; the in-memory database hides this, a relational one would not. | Fix | Fixed. The specification now orders ties by `id`; the query adds `ThenBy(Id)`, and `WorkItemId` became comparable. New test: `HandleAsync_WithSameCreationTime_OrdersByIdentifier`. |
| 2 | Low | The ordering integration test does not compare `id` and every `createdAtUtc` with what was created. | Fix | Fixed |

## Review 4: final review of the whole repository (step 9)

Read-only AI session, pinned to commit `82952f7`, using the `dotnet-clean-code-review` skill and `docs/reviewer.md` sections 1 to 8. Build: clean, 0 warnings. Tests: 110 passed. Result: 0 high, 0 medium, 9 low. The human approved fixing 4.2 to 4.9 and keeping 4.1.

| # | Source | Finding | Decision | Status |
|---|---|---|---|---|
| 4.1 | Clean code, rule 7 | `User` and `WorkItem` derive from `AggregateRoot`, which derives from `Entity`: three levels, and `AggregateRoot` adds no members. | Keep, with the reason in the code comment | Kept |
| 4.2 | Clean code, rule 8 | The same mapping from a failed `Result` to a validation failure is written in three validators. | Fix | Fixed: one extension, `ValidationContextExtensions.AddFailureIfAny`, in `SharedKernel.Endpoints` |
| 4.3 | Clean code, rule 8 | `Result.Success()`, `Result.Failure(...)` and their generic forms have no callers; handlers use the implicit conversions. | Fix | Fixed: removed; `Result` is now abstract |
| 4.4 | Clean code, G2 | `Directory.Build.props` says unused usings fail the build, but `.editorconfig` sets no severity for them, so nothing fails. The reviewer proved it with a scratch copy. | Fix | Fixed: `.editorconfig` sets the rule to warning. A planted unused using failed the build, as intended, and was removed. |
| 4.5 | Reviewer, section 1 | The specification says FastEndpoints always adds `detail`; it does so only when there is exactly one error. | Fix | Fixed in the specification |
| 4.6 | Reviewer, section 7 | The specification says each test class gets a "uniquely named" database; isolation comes from one database root per test host. | Fix | Fixed in the specification |
| 4.7 | Reviewer, section 2 | `docs/architecture.md` shows the contract with `= default` on the cancellation token; the code has none. | Fix | Fixed in the architecture document |
| 4.8 | Reviewer, section 8 | `requests/WorkItemTracker.http` was not committed yet (it was being written in parallel). | Fixed by the step 10 commit | Fixed |
| 4.9 | Reviewer, section 7 | One unit test name has no scenario part. | Fix | Fixed: renamed to `HandleAsync_WithItemsForSeveralUsers_ReturnsOnlyAssigneesItemsOldestFirst` |

## Review 5: README, `.http` file and ai-journey (step 10)

Read-only AI session over the step 10 documents and `docs/progress.md`. Result: 0 high, 3 medium, 10 low. The reviewer also asked whether "AI" counts as an abbreviation; the human kept it as the one exception, because the brief uses it. The human approved all fixes.

| # | Severity | Finding | Status |
|---|---|---|---|
| 5.1 | Medium | `ai-journey/README.md` said "more than 110" tests; there are exactly 110. | Fixed |
| 5.2 | Medium | Two files said "one commit per step"; the first commits came after step 5. | Fixed: both say the commits follow the order of the steps, and why the first ones came late |
| 5.3 | Medium | The commits table here listed 4 of the 11 commits. | Fixed: all commits listed |
| 5.4 | Low | `judgment.md` and this file still said the validator names `FluentValidation.ValidationContext` in full, which fix 4.2 removed. | Fixed: both say the shared extension avoids the clash |
| 5.5 | Low | `judgment.md` said "most" review findings were weak tests; it was about a third. | Fixed |
| 5.6 | Low | `toolchain.md` said "two small" fake classes; there is one. | Fixed |
| 5.7 | Low | `judgment.md` row 12 used the abbreviation "JSON" in prose. | Fixed: spelled out |
| 5.8 | Low | Three entries here were out of date (step 10 status, criteria 14 and 15). | Fixed |
| 5.9 | Low | The review 4 table had decisions in the wrong column after a scripted edit. | Fixed: rows rebuilt |
| 5.10 | Low | `prompts.md` said all work ran in one session, but the reviews ran in separate sessions. | Fixed: "one main session, with separate sessions for the reviews" |
| 5.11 | Low | The README said query handlers "project straight into the response", which is unclear. | Fixed: "select only the needed columns and map them to the response" |
| 5.12 | Low | The README was about 460 words, a full page against the brief's half page. | Fixed: about 300 words |
| 5.13 | Low | A link in `01-requirements-analysis.md` pointed to a missing file. | Fixed: only the link target changed; the analysis text stays word for word |

## Human verification run (step 10)

The service was started with `dotnet run` and called by hand. `POST /users` gave 201 with `Location`; `GET /users/{id}` 200; two `POST /work-items` 201; `GET /work-items?assigneeId=` 200; a duplicate username 409; a malformed identifier 400; an unknown assignee 404; a missing assignee 400; Swagger listed all routes.

The first attempt reported 400 for both GET requests. The cause was the AI's own test script, not the service: it sent `Content-Type: application/json` with an empty body on GET, which FastEndpoints then tries to read as a JavaScript Object Notation body. A GET without that header returns 200. The `.http` file sends no content type on GET.

## Review 6: CR-001 steps 11 and 12

A separate session ran the read-only review (prompt beginning "Follow docs/reviewer.md exactly"), with the `dotnet-clean-code-review` and `dotnet-skills:testcontainers` skills. It rebuilt with warnings as errors (0 warnings) and ran all 121 tests (all passed); it did not run the coverage script, which writes files. The human read the findings and asked for all of them to be fixed.

| Number | Severity | Finding | Decision | Result |
|---|---|---|---|---|
| 6.1 | Low | The shared test container is never disposed; cleanup depends only on the Testcontainers resource reaper. | Fix | Kept the reaper on purpose and wrote the reason in the `PostgreSqlServer` remarks: xunit 2 has no fixture that ends with the run, and a process-exit handler would block on asynchronous work. |
| 6.2 | Low | Decision record 0002 still had the status "Proposed". | Fix | Fixed: "Accepted, approved by the human on 2026-12-09". |
| 6.3 | Low | Decision record 0002 said three packages were added; there are four. | Fix | Fixed: four, with the reason for the relational package. |
| 6.4 | Low | The step 11 notes said the integration tests reference Testcontainers from step 14. | Fix | Fixed: since step 12. |
| 6.5 | Low | `AddAsync_WithNewUser_SavesUser` ignored the new `Result<User>`. | Fix | Fixed: asserts success and the returned user identifier. |
| 6.6 | Low | (a) The criterion 17 test asserted inside its Arrange part. (b) `appsettings.Development.json` changed from Windows to Unix line endings, so the whole file showed as changed. | Fix | Fixed: the check moved to Assert; Windows line endings restored, the diff now shows the 3 added lines only. |

After the fixes: build with warnings as errors is clean; 121 tests passed; line coverage 88.3% (599 of 678 lines).

`/security-review` of the same changes found no vulnerability; no candidate reached confidence 8. Rejected candidates included SQL injection (all queries go through Entity Framework with parameters), the development-only credentials (bound to `127.0.0.1`, no connection string in production settings; correction from review 10.1: the image does contain `appsettings.Development.json`, which the Production environment does not read) and leaking database details from the error 23505 catch (only the existing 409 is returned; other errors stay a generic 500).

## Review 7: CR-001 step 13

A separate session ran the read-only review (prompt beginning "Follow docs/reviewer.md exactly") with the `dotnet-clean-code-review` skill. It rebuilt with warnings as errors (0 warnings), ran all 128 tests (all passed) and ran `dotnet ef migrations has-pending-model-changes` for WorkItems (no changes). It did not run the coverage script. The human read the findings and asked for both to be fixed.

| Number | Severity | Finding | Decision | Result |
|---|---|---|---|---|
| 7.1 | Medium | No integration test against PostgreSQL checked that items created at the same instant are ordered by `id`; only an in-memory unit test did. | Fix | New test `ListWorkItems_WithSameCreationTime_OrdersByIdentifier`: three items at one instant come back in ascending `id` order. It passed three runs in a row with fresh random identifiers. |
| 7.2 | Low | The step 13 note that the in-memory provider and PostgreSQL may order ties differently was very likely wrong. | Fix | The test from 7.1 confirmed both order the same way; the note was corrected. |

After the fixes: build with warnings as errors is clean; 129 tests passed; line coverage 85.2% (681 of 799 lines).

The reviewer also noted that `CLAUDE.md` (lines 9, 57 and 94) and `docs/architecture.md` still describe the in-memory database, and that `CLAUDE.md` line 57 now contradicts the code. Step 16 covers them.

`/security-review` of step 13 found no vulnerability; no candidate reached confidence 8. Rejected candidates included SQL injection (all queries go through Entity Framework with parameters), the missing foreign key to the Users schema (by design, decision records 0001 and 0002) and the missing per-user access check on the list (no authentication by design).

## Review 8: CR-001 step 14

A separate session ran the read-only review (prompt beginning "Follow docs/reviewer.md exactly") with the `dotnet-clean-code-review` skill. It rebuilt with warnings as errors (0 warnings), ran the integration tests (37 passed) and re-ran the five new tests about 40 times. It did not run the coverage script. The human read the findings and asked for all of them to be fixed, the first one with a connection pool limit.

| Number | Severity | Finding | Decision | Result |
|---|---|---|---|---|
| 8.1 | Medium | The concurrency test failed in 2 of about 40 runs with a 500: about 40 new connections at once through Docker's port proxy, and some failed to connect on Windows (`SocketException` 10048). Not the error 23505 path. | Fix, with a connection pool limit (the human's choice) | The test connection string caps each host at 10 pooled connections. 30 runs in a row passed; every logged run still showed 20 inserts rejected by the unique index, so the test still proves the database guarantee. |
| 8.2 | Low | The restart test did not check that the first create succeeded, and hid it with `created!`. | Fix | It checks the status code and uses `ShouldNotBeNull()`. |
| 8.3 | Low | Two test names did not follow `Method_Scenario_ExpectedResult`. | Fix | Renamed to `Migrate_OnStartup_CreatesTablesOnlyInModuleSchemas` and `Model_ComparedWithSnapshot_HasNoChangesMissingFromMigrations`; specification section 8 updated in the same change. |
| 8.4 | Low | The step 14 block in this file was inserted in the middle of step 13's list. | Fix | Moved; the tie-order bullet is back under step 13. |
| 8.5 | Low | Steps 11 to 13 still said "not committed", and the acceptance criteria table stopped at criterion 15. | Fix | Steps marked with their commits; criteria 16 to 21 added. |

The reviewer also confirmed that the model check uses only public Entity Framework Core interfaces, the same steps as `HasPendingModelChanges` in version 9; a comment now says to switch to that method after an upgrade to Entity Framework Core 9 or later.

After the fixes: build with warnings as errors is clean (one retry: the first attempt failed because another process held a file in the host's `obj` folder); 134 tests passed; line coverage 93.6% (748 of 799 lines).

`/security-review` of step 14 found no vulnerability; no candidate reached confidence 8. The one raw SQL query is a constant string that reads `information_schema` in a test database, and the rest is test-only code.

## Review 9: CR-001 step 15

A separate session ran the read-only review (prompt beginning "Follow docs/reviewer.md exactly") with the `dotnet-clean-code-review` skill. It rebuilt with warnings as errors, ran the architecture tests (21 passed) and read the logs of workflow run 48475547792, which the AI started by hand on this branch at `b562c56` (step 14) after pushing it. In that run the build and test job passed (37 integration tests against Testcontainers on Linux, coverage 93.1% in Release) and the image job failed. The human read the findings and asked for all of them to be fixed.

| Number | Severity | Finding | Decision | Result |
|---|---|---|---|---|
| 9.1 | High | The image build failed: `dotnet publish` in the Dockerfile reported IDE0005 on the generated `using System;` in both migrations. `IDE0005 = warning` in `[*.cs]` names the rule, so it wins over the general `dotnet_analyzer_diagnostic.severity = none` of the `Migrations` section. | Fix in `.editorconfig` (the human's choice over editing the migrations) | The `Migrations` section turns IDE0005 off by name. With the line removed for one build, the .NET 8 build failed with the same two errors; with it, `docker build .` passes. |
| 9.2 | Medium | No `global.json`: local builds and the test job used the .NET 10 software development kit, the image used 8.0, so only the image build saw error 9.1. | Fix | `global.json` pins 8.0 (roll forward to the newest 8.0 feature band); the workflow reads it and the Dockerfile copies it. The 8.0.428 kit was installed on this machine. `CLAUDE.md` changes in step 16. |
| 9.3 | Medium | This file said a push would run the workflow and that continuous integration needed no change. | Fix | Corrected in the step 15 block and the steps table. |
| 9.4 | Low | Npgsql used only at compile time (a constant such as `PostgresErrorCodes.UniqueViolation`) compiled in Features and left no reference for the architecture test to see. | Fix | `PrivateAssets="compile"` on the Npgsql package in both Infrastructure projects; the integration tests reference it directly. A probe with that constant in `Users.Features` then failed to build (CS0103) and was removed. |
| 9.5 | Low | A manual run on a feature branch would push an image to the GitHub container registry. | Fix | Login and push only on master and version tags. |

After the fixes: build with warnings as errors is clean on the .NET 8 kit; `docker build .` passes; 135 tests passed; line coverage 93.6% (748 of 799 lines).

`/security-review` of step 15 found no vulnerability.

## Review 10: CR-001 step 16

A separate session ran the read-only review (prompt beginning "Follow docs/reviewer.md exactly") with the `dotnet-clean-code-review` skill in review mode. It rebuilt with warnings as errors (0 warnings), ran all tests (135 passed), checked both migration command shapes with `dotnet ef migrations has-pending-model-changes` (no changes), published the host and read the workflow runs of the branch. No code changed, so code rules 1 to 8 had nothing in scope. The human read the findings and asked for all of them to be fixed.

| Number | Severity | Finding | Decision | Result |
|---|---|---|---|---|
| 10.1 | Medium | The README said the image holds no connection string, but the published output contains `appsettings.Development.json`; the Production environment only ignores it. Security review 6 said the same. | Fix the wording; keeping the file out of the image would be a code change, left as a possible follow-up | The README says the image reads no connection string in Production; review 6 carries a correction. |
| 10.2 | Medium | The `CLAUDE.md` gotcha sent agents to `IntegrationTests/Persistence/` for ordering and precision tests. | Fix | It names `Persistence/UserRepositoryTests`, `Users/UsersEndpointsTests` and `WorkItems/ListWorkItemsEndpointTests`. |
| 10.3 | Medium | The step 15 row said "not pushed"; `1bcd25a` is on the remote. | Fix | Says pushed; the missing green workflow run stays open. |
| 10.4 | Low | `judgment.md` described the race test wrongly. | Fix | Twenty usernames, each twice at once in two letter cases. |
| 10.5 | Low | `toolchain.md` claimed a test reads indexes and that `psql` was used; neither is in the record. | Fix | `MigrationTests` reads which tables each schema holds; "queries against the compose database". |
| 10.6 | Low | `toolchain.md` said `global.json` pins 8.0.428. | Fix | Any 8.0 feature band; 8.0.428 is the kit installed. |
| 10.7 | Low | `dotnet-skills:testcontainers` was missing from `toolchain.md`. | Fix | Listed as planned but not loaded, with its use in review 6. |
| 10.8 | Low | `ai-journey/README.md` totals (five reviews, 15 criteria) read as current. | Fix | Marked "at submission"; the CR-001 line names reviews 6 to 10 and the one high finding. |
| 10.9 | Low | Prompt 15 in `prompts.md` has a placeholder but looked verbatim; "slices" where the plan says "steps". | Fix | Labelled as the template used for each step; "steps". The "four questions" in plan mode stay: the session record has four answers. |
| 10.10 | Low | The README `docker run` example works only with Docker Desktop (`host.docker.internal`). | Fix | Says "with Docker Desktop". |
| 10.11 | Low | The README list of workflow triggers was incomplete. | Fix | Pushes to master or a version tag, pull requests to master, manual runs. |
| 10.12 | Low | "(SDK)" in README prose; the README grew from 383 to 542 words. | Fix | Abbreviation removed; new paragraphs tightened to 461 words. |
| 10.13 | Low | `CLAUDE.md` banned severity downgrades without naming the approved migrations exception. | Fix | Names it and says not to widen or remove it. |
| 10.14 | Low | A stale "open question for the human" in the differences table (step 11 row). | Fix | Marked resolved, pointing to the step 12 row. |

`/security-review` of step 16 found no vulnerability: the change is Markdown only, and the only credentials shown are the local compose ones already committed and bound to `127.0.0.1`.

## Differences from the plan

| When | Difference | Reason |
|---|---|---|
| Step 1 | The first commits were made after step 5, not after each step. | Commits were signed with a key that needs a passphrase, which the AI session could not enter. The human turned signing off, and the work so far was committed in four commits that follow the order of the steps. |
| Steps 3 and 4 | The two slices were built and reviewed together. | `CreateUser` returns a `Location` header that points to the `GetUserById` route, so slice 3 does not compile without slice 4. |
| Step 3 | Endpoints use an alias for their handler type. | FastEndpoints has its own `ICommandHandler` for its command bus, and the names clashed. |
| Step 4 | Queries take strongly typed identifiers (`GetUserByIdQuery(UserId)`); the specification was updated first. | Advice from the `dotnet-strongly-typed-ids` skill: type safety belongs in handler parameters. |
| Step 4 | `GetUserById` has a validator that rejects the empty identifier. | The specification requires 400 for an empty identifier; binding only rejects malformed ones. |
| Step 6 | The first validator had to name `FluentValidation.ValidationContext` in full. | FastEndpoints also has a type called `ValidationContext`. Since fix 4.2 the shared `ValidationContextExtensions` avoids the clash, and no validator names the type. |
| Step 7 | The list test replaces the service clock with a fake clock and creates work items out of order. | It proves the order comes from the creation time, not from the order of the requests. The first attempt used `SetUtcNow`, which refuses to move a clock backwards; `AdjustTime` does. |
| Step 8 | Architecture tests check the compiled assembly references as well as type dependencies, and one guard test proves the dependency check can see a dependency at all. | NetArchTest passes a rule whose filter matches no type, so a rule could pass without checking anything. |
| Step 10 | No database in Docker and no PostgreSQL Model Context Protocol server. | The human asked whether PostgreSQL in Docker would let a Model Context Protocol server be used in the code. It would not: such a server serves the AI, not the service. Switching would add one to one and a half hours and containers, which the brief lists as not needed. The human chose to record it in `ai-journey/toolchain.md` as the first server to add. |
| Step 10 | `CLAUDE.md` holds the whole project guide (about 100 lines) and `AGENTS.md` only points to it. | The human wanted `CLAUDE.md` to carry the structure, file naming, patterns and conventions, so a feature prompt only has to describe the business content. The `dotnet-agents-md-setup` skill puts the facts in `AGENTS.md`; Claude Code is the only agent used here, so one file avoids keeping two in step. |
| Steps 2 to 8 | The `csharp-xunit`, `csharp-async` and `dotnet-best-practices` skills were not loaded, although the plan named them. This table first listed `csharp-xunit` for steps 2 to 8; a check of the session record showed it was never loaded, and the table was corrected. | The test conventions were already fixed in the plan and the specification, and the reviews checked them. Rule 1 of `dotnet-clean-code-review` covers the async points. |
| Step 10 | Review standards (method length, parameter count, real types, async handling) were added to `docs/reviewer.md` section 9, and `CLAUDE.md` requires every review prompt to begin "Follow docs/reviewer.md exactly". A proposed `/simplify` step was not adopted. | `/simplify` changes code, which would skip the human approval gate; the reviewer loads `dotnet-clean-code-review` in review mode instead. |
| After step 10, 7 December 2026 | A GitHub Actions workflow ([.github/workflows/ci-cd.yml](../.github/workflows/ci-cd.yml)) and a [Dockerfile](../Dockerfile) were added in commit `2ba6619`. They were not in the plan, and the brief lists continuous integration and containers as not needed. | Added after the human verification run, so they are not counted in the time box and did not change any endpoint. The workflow builds with warnings as errors and runs all 110 tests on a clean Linux machine on every push, which gives a reviewer a test receipt that does not depend on this machine. It has passed on GitHub for every commit since it was added (`2ba6619`, `1e59fd3`, `2eb2447`). |
| After step 10, 8 December 2026 | A coverage gate: [scripts/check-coverage.sh](../scripts/check-coverage.sh) runs every test with [coverage.runsettings](../coverage.runsettings) and fails below 80% line coverage; continuous integration runs it, and `CLAUDE.md` tells agents to run it before every commit and never to lower the minimum or widen the exclusions. | The human asked for a check that keeps agents from adding code without tests. Only the service's own assemblies are measured; test projects and packages are left out. Coverage when the gate was added: 91.2% (426 of 467 lines) in the Release build that continuous integration measures; 92.3% in a Debug build. The test results file (`trx`) is no longer uploaded, because with that logger the test platform writes one coverage report per test project instead of one merged report. The brief warns against chasing a coverage number, so 80% is a floor for future changes, not a target. |
| CR-001 step 11, 9 December 2026 | The service keeps the in-memory provider in step 11; the switch to PostgreSQL moved to steps 12 and 13. The "done when" of step 11 in `docs/plan.md` was changed to match. | Switching in step 11 would fail every integration test until the tables (steps 12 and 13) and the test container (step 14) exist. The human chose this option. Steps 12 and 13 still need the container fixture of step 14 first: an open question for the human (resolved: see the step 12 row below). |
| CR-001 step 11 | `Microsoft.EntityFrameworkCore.Relational` 8.0.34 is a direct reference of both Infrastructure projects, a package the specification did not list; the specification now lists it. | Npgsql 8.0.11 depends on version 8.0.11, while the in-memory and design packages are on 8.0.34. The host resolved `Relational` 8.0.11 next to `EntityFrameworkCore` 8.0.34, two patch levels of one library. |
| CR-001 step 11 | `dotnet new tool-manifest` on the .NET 10 software development kit wrote `dotnet-tools.json` to the repository root; it was moved to `.config/dotnet-tools.json`, where the specification puts it. `dotnet tool restore` and `dotnet ef --version` (8.0.34) work from there. | Newer software development kits changed the default location. |
| CR-001 step 11 | The Docker image (`Dockerfile`, Production environment) now stops at startup unless `ConnectionStrings__WorkItemTracker` is set. Continuous integration only builds the image, so it stays green. | No credentials go into the image. The README explains this in step 16. |
| CR-001 step 12, 10 December 2026 | The integration test fixture (one container per run, one database per test class) was built in step 12 instead of step 14; step 14 keeps only its tests. `docs/plan.md` section 5.1 changed to match. | Once `UsersDbContext` uses PostgreSQL, the integration tests need a database, and the done-bar of every step is that all tests pass. The human was asked after step 11 and answered "continue", so the AI chose this option; the human can still reverse it. |
| CR-001 step 12 | `dotnet-skills:testcontainers` was not loaded for the fixture, although the plan names it. | The fixture uses only the container builder and its connection string. The read-only review should check the fixture against the skill. |
| CR-001 step 12 | The skill `dotnet-skills:efcore-patterns` advises a dedicated migration service instead of migrating at startup. Not followed. | Decision record 0002, approved by the human, chose startup migration for one instance and lists the move to a separate step under "Revisit when". |
| CR-001 step 12 | `IUserRepository.AddAsync` now returns `Result<User>` instead of `Task`. | The repository is the only place that can see error 23505, and business failures are `Error` values, not exceptions (`CLAUDE.md`). |
| CR-001 step 12 | `dotnet test` and `scripts/check-coverage.sh` now fail without Docker. On 10 December Docker Desktop was not running and every integration test failed with `DockerUnavailableException`; the AI started Docker Desktop and the run passed. | Expected since decision record 0002. `CLAUDE.md` still says "no Docker needed"; that changes in step 16. |
| CR-001 step 15 | The branch was pushed before step 15 was committed, and workflow run 48475547792 was started by hand on the step 14 commit. | The human asked to review and push; the run showed the image build failure (review 9.1) that local builds on the .NET 10 kit could not see. |
| CR-001 step 15 | Files outside the plan for step 15 changed: `global.json` (new), `.editorconfig`, `Dockerfile`, `.github/workflows/ci-cd.yml` and three project files. | Fixes for review 9, approved by the human. |
