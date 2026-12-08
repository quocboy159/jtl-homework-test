# Implementation Progress

This file tracks the steps of `docs/plan.md` section 5. It is updated after every step: the status, the tests that ran, the review result, and every place where the work differed from the plan.

Status values: Not started, In progress, In review (findings reported, waiting for the human), Done.

## Latest test run

After the fixes of reviews 4 and 5: build with warnings as errors is clean; Users unit tests 38 passed, WorkItems unit tests 23 passed, integration tests 29 passed, architecture tests 20 passed (110 in total, 0 failed).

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
