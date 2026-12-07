# Implementation Progress

This file tracks the steps of `docs/plan.md` section 5. It is updated after every step: the status, the tests that ran, the review result, and every place where the work differed from the plan.

Status values: Not started, In progress, In review (findings reported, waiting for the human), Done.

## Latest test run

After step 6: build with warnings as errors is clean; Users unit tests 38 passed, WorkItems unit tests 19 passed, integration tests 18 passed (75 in total, 0 failed).

## Steps

| Step | Work | Status | Skills used | Tests | Review |
|---|---|---|---|---|---|
| Phase 1 and 2 | Plan, architecture, specification, reviewer instructions | Done (approved by the human) | none | none | Human review |
| Before step 2 | `AGENTS.md` and `CLAUDE.md` | Done | `dotnet-agents-md-setup` | Build with warnings as errors: clean | none |
| 1 | Solution scaffold, shared kernel, host; check of the package and build settings | Done | `dotnet-central-package-management` | Build: clean | none |
| 2 | Users domain and persistence | Done | `ddd`, `dotnet-strongly-typed-ids`, `csharp-xunit` | Users unit tests passed | Review 1 |
| 3 | Slice `CreateUser` (criteria 1 to 4) | Done | `dotnet-remove-mediatr`, `dotnet-choose-communication-style` | Unit and integration tests passed | Review 1: 4 medium, 3 low, all fixed |
| 4 | Slice `GetUserById` and `IUsersModuleApi` (criteria 5 and 6) | Done | `dotnet-remove-mediatr` | Unit and integration tests passed | Review 1 (shared with step 3) |
| 5 | WorkItems domain and persistence | In review | `ddd`, `dotnet-strongly-typed-ids`, `csharp-xunit` | WorkItems unit tests: 13 passed | Review 2 (with step 6) |
| 6 | Slice `CreateWorkItem` (criteria 7 to 9) | In review | `dotnet-remove-mediatr`, `csharp-xunit` | WorkItems unit tests 19 passed, integration tests 18 passed | Review 2 (steps 5 and 6) running |
| 7 | Slice `GetWorkItemsByAssignee` (criteria 10 to 12) | Not started | | | |
| 8 | Architecture tests (criterion 13) | Not started | | | |
| 9 | Final review and fixes | Not started | `dotnet-clean-code-review` | | |
| 10 | `.http` file, README, ai-journey (criteria 14 and 15) | Not started | | | |

## Commits

| Commit | Steps |
|---|---|
| `854dcbf` | Phase 1 and 2: plan, architecture, specification, reviewer instructions |
| `01afacb` | Step 1 and `AGENTS.md` |
| `96c825b` | Steps 2 to 4, with the fixes from review 1 |
| `1de71e9` | Step 5 |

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
| 8 Invalid name or assignee returns 400 | Passing | `WorkItemNameTests`, `AssigneeIdTests`, `CreateWorkItem_WithInvalidInput_Returns400`, `CreateWorkItem_WithTooLongName_Returns400`, `CreateWorkItem_WithoutAssignee_Returns400` |
| 9 Unknown assignee returns 404, nothing saved | Passing | `HandleAsync_ForUnknownAssignee_ReturnsNotFoundAndSavesNothing`, `CreateWorkItem_ForUnknownAssignee_Returns404` |
| 10 to 12 | Not started | |
| 13 Module and domain dependency rules | Not started | |
| 14 and 15 README and ai-journey | Not started | |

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

## Differences from the plan

| When | Difference | Reason |
|---|---|---|
| Step 1 | The first commits were made after step 5, not after each step. | Commits were signed with a key that needs a passphrase, which the AI session could not enter. The human turned signing off, and the work so far was committed in four commits that follow the order of the steps. |
| Steps 3 and 4 | The two slices were built and reviewed together. | `CreateUser` returns a `Location` header that points to the `GetUserById` route, so slice 3 does not compile without slice 4. |
| Step 4 | Queries take strongly typed identifiers (`GetUserByIdQuery(UserId)`); the specification was updated first. | Advice from the `dotnet-strongly-typed-ids` skill: type safety belongs in handler parameters. |
| Step 6 | `CreateWorkItemRequestValidator` names `FluentValidation.ValidationContext` in full. | FastEndpoints also has a type called `ValidationContext`. |
| Step 3 | Endpoints use an alias for their handler type. | FastEndpoints has its own `ICommandHandler` for its command bus, and the names clashed. |
| Step 4 | `GetUserById` has a validator that rejects the empty identifier. | The specification requires 400 for an empty identifier; binding only rejects malformed ones. |
