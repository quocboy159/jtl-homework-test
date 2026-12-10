# 0002. PostgreSQL, one database with a schema per module

**Status:** Accepted (change request CR-001, approved by the human on 2026-12-09)
**Date:** 2026-12-09

## Context

- Both modules keep their data in the Entity Framework Core in-memory provider, one database context per module (`UsersDbContext`, `WorkItemsDbContext`). The brief allows this.
- The in-memory provider loses all data when the service stops.
- It ignores unique indexes. The `CreateUser` command handler checks that a username is free and then saves, so two requests at the same moment can both pass the check and store the same username. `docs/architecture.md` and the README list this as a trade-off.
- It behaves unlike a relational database in ways that hide bugs. Review finding 1 in `docs/progress.md` (work items created at the same instant had no defined order) was hidden by it.
- The application programming interface, the routes and the error codes must not change.
- The modules must stay separate: WorkItems learns about users only through `IUsersModuleApi` (decision record 0001).

## Options considered

| Option | Separation between modules | Unique username guaranteed | Cost to run | Cost to test |
|---|---|---|---|---|
| Keep the in-memory provider | Separate database names | No | None | None |
| SQLite, one file per module | Separate files | Yes | Low | Low, but the engine differs from a production database |
| PostgreSQL, one database per module | Strongest | Yes | Two databases to create and connect | Two databases per test class |
| PostgreSQL, one database with a schema per module | A schema per module, no reference across schemas | Yes | One database | One database per test class |

## Decision

- **Provider:** Npgsql.EntityFrameworkCore.PostgreSQL, version 8, which matches Entity Framework Core 8 and .NET 8.
- **Layout:** one database, `work_item_tracker`. `UsersDbContext` uses the schema `users`, and `WorkItemsDbContext` uses the schema `work_items` (`HasDefaultSchema`). Each database context has its own migrations, in `<Module>.Infrastructure/Persistence/Migrations`, and its own migration history table inside its own schema.
- **No foreign key between modules:** `work_items.work_items.assignee_id` has no foreign key to `users.users`. Each module owns its data. Whether the assignee exists stays a check through `IUsersModuleApi`, as decision record 0001 describes. Because nothing crosses the schema boundary, moving a module to its own database later is a change of connection string.
- **Unique username:** the column `normalized_username` (the lowercase username, already kept by `UsersDbContext`) gets the unique index `ux_users_normalized_username`. The command handler keeps its check before saving, because it gives the common case a clear and cheap answer. The index is the guarantee. When the index rejects a row, PostgreSQL reports error 23505 (unique violation). `UserRepository` catches the `DbUpdateException` whose inner `PostgresException` has that error code and that index name, and returns the existing `Users.UsernameTaken` error, so the client gets the same 409 as today. Any other database error is not caught and gives 500.
- **Migrations:** the host applies the migrations of both database contexts when it starts (`Database.MigrateAsync`). Each module offers one method for this in its Features project (`MigrateUsersModuleAsync`, `MigrateWorkItemsModuleAsync`), so the host still references only the Features projects.
- **Running locally:** a `docker-compose.yml` starts PostgreSQL 16. The connection string `ConnectionStrings:WorkItemTracker` is in `appsettings.Development.json`.
- **Tests:** unit tests keep the in-memory provider, so they stay fast and need no Docker. Integration tests run against PostgreSQL in a Testcontainers container: one container for the whole test run, and one database per test class, migrated by the host when it starts. The 80% line coverage minimum stays.

## Consequences

Positive:
- Data survives a restart of the service.
- Two simultaneous requests can no longer store the same username: the database decides, and the client sees the documented 409.
- Integration tests run against the engine the service uses, so differences such as ordering, precision and constraints show up in tests.
- The module boundary is visible in the database: each module's tables are in its own schema.

Negative:
- Docker must run for the integration tests, for `scripts/check-coverage.sh` and for running the service locally. The continuous integration runner (`ubuntu-latest`) has Docker.
- Migrating at startup is safe only while one instance of the service runs. Two instances starting together could both try to migrate.
- PostgreSQL stores times (`timestamptz`) to the microsecond, while .NET keeps ten times finer steps. A creation time returned by `POST /work-items` could differ from the same time read back by the list. The creation time is therefore cut to whole microseconds before it is saved, so both responses show the same value.
- The translation of error 23505 can only be tested against a real PostgreSQL, so only integration tests cover it.
- Package count grows by four: the Npgsql provider, the Entity Framework Core design package for migrations, Testcontainers for PostgreSQL, and the Entity Framework Core relational package. The last one is referenced directly so that all Entity Framework Core packages stay on one patch level; the Npgsql provider alone would bring an older one.

## Revisit when

- More than one instance of the service runs. Migrations then move out of startup, into a migration bundle or an idempotent script that the delivery pipeline runs once.
- A module becomes a separate service. It then gets its own database; only its connection string changes.
- A module needs data from another module. It still asks through that module's public interface, never through a query or a foreign key across schemas.
