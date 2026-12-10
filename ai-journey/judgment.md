# Judgment: where AI helped, where it was wrong, where I overrode it

I ran the work as a gated five-phase workflow with Claude Code. Claude proposes; I decide at each gate; nothing moves to the next phase without my approval. This file shows how the gates worked, where the process slipped and how I corrected it, every override, every AI mistake and how it was caught, and the flow I would use next time. The full record of steps, reviews and deviations is in [docs/progress.md](../docs/progress.md).

## The workflow and its gates

| Phase | What Claude produced | Gate: what I checked | What the gate caught |
|---|---|---|---|
| 1. Requirements and plan | A requirements analysis that only asked questions ([01-requirements-analysis.md](01-requirements-analysis.md)), then a plan in plan mode, with multiple-choice decisions ([02-plan.md](02-plan.md)) | Every open behavior answered by me; plan approved | Abbreviations everywhere (override 1); a layered layout I replaced with vertical slices (override 2) |
| 2. Architecture and specification | `docs/architecture.md`, `docs/specification.md` (every acceptance criterion mapped to named tests), `docs/reviewer.md` | Documents approved before more code | Claude had skipped this phase (slip 1) |
| 3. Implementation, one slice at a time | Code and tests per slice, with the skill named for the step | Build with warnings as errors, focused tests, then a read-only reviewer agent with a fresh context; I read every report before any fix | 21 findings over four code reviews, none high; about a third were tests that could pass while the code was wrong |
| 4. Documentation | README, `.http` file, this folder | A fifth read-only review of the documents against the code and the git history | 13 findings: claims the record did not support, such as "more than 110 tests" and "one commit per step" |
| 5. Delivery | Manual run of all four endpoints | I run the `.http` file and read this folder in my own words before submitting | A false alarm from Claude's own test script (mistake 12) |

## Where the process slipped, and how I corrected it

1. **Phase 2 was skipped at first.** I approved the plan before I had given Claude my workflow, so it went straight from the plan to scaffolding code. I stopped it ("you have not create plans or docs as my expected"). The scaffold was kept; the architecture, specification and reviewer documents were written and approved before any business code. Lesson: state the workflow and its gates in the first prompt, not after the first approval.
2. **The project guide came late.** `CLAUDE.md` started as a short import of `AGENTS.md`, as the `dotnet-agents-md-setup` skill advises. Only at the end did I have it rewritten as the complete guide (override 8). Written before step 2, it would have saved repeating conventions in each slice prompt.
3. **Commits came late.** Commit signing needed a passphrase Claude cannot type, so the first commits came after step 5. Claude never bypassed signing; I turned it off and the work was committed in step order.

## Where I overrode or redirected Claude

| # | What Claude did | What I did | Why it mattered |
|---|---|---|---|
| 1 | Wrote the first analysis full of abbreviations ("ID", "AC", "CQRS"). | Set a lasting rule, saved to memory: no abbreviations in any document, except "AI", which the brief uses. | I have to explain every document aloud. [01-requirements-analysis.md](01-requirements-analysis.md) keeps the "before". |
| 2 | Proposed a layered split for each module. | Pointed it to a vertical slice article and asked it to combine the two. | One folder per use case, with the domain still separate. |
| 3 | Began coding right after the plan was approved. | Stopped it and asked for the phase 2 documents. | Code continued only after I approved the architecture and specification. |
| 4 | Used general knowledge for coding. | Asked it to apply the project's skills, mapped to steps in the plan. | Concrete changes, listed in [toolchain.md](toolchain.md); some skill advice rejected on purpose. |
| 5 | Kept the plan's step table as the only record of progress. | Asked for a progress file. | Every status, review and deviation is visible in one place. |
| 6 | Accepted letters from any alphabet in usernames. | Chose the letters a to z only, after the reviewer showed that a Cyrillic "а" lets "аlice" and "alice" both exist. | Closes a look-alike gap and is easier to explain. Evidence: [Username.cs](../src/Modules/Users/WorkItemTracker.Users.Domain/Username.cs) (`char.IsAsciiLetterOrDigit`), the `"аlice"` cases in [UsernameTests.cs](../tests/WorkItemTracker.Users.UnitTests/Domain/UsernameTests.cs) and [UsersEndpointsTests.cs](../tests/WorkItemTracker.IntegrationTests/Users/UsersEndpointsTests.cs). |
| 7 | Was ready to fix review findings directly. | Read each report first and approved the fixes. | No code changed without me seeing why. |
| 8 | Followed the skill: facts in a short `AGENTS.md`, and a `CLAUDE.md` that only imports it. | Asked for a complete `CLAUDE.md` of about 100 lines. | A feature prompt now needs only entities, endpoints and rules; [prompts.md](prompts.md) section 12 shows one. |
| 9 | Added my pasted review standards to `reviewer.md` and, from the same paste, a rule to run `/simplify` after every slice. | Asked where that skill comes from and whether it belongs in a review. The standards I had pasted were written for TypeScript; I asked for C# rules. | `/simplify` edits code itself, which would skip my approval gate, so it was removed. The review now loads `dotnet-clean-code-review` in review mode, and the standards are C# rules (methods over 30 lines, more than 3 related parameters, no `object` or `dynamic`). |

## Where Claude was wrong, and how it was caught

| # | Mistake | Caught by | Fix |
|---|---|---|---|
| 1 | Coded before the phase 2 documents. | Me | Documents first. |
| 2 | Assumed `Endpoint.Send` could be called from a shared helper; it is protected in FastEndpoints 8.3.0. | The compiler | The helper uses the public `HttpResponse.SendErrorsAsync`. |
| 3 | Called `ToTable` on the in-memory provider, which has no tables. | The compiler | Removed. |
| 4 | Did not expect FastEndpoints to have its own `ICommandHandler` and `ValidationContext`. | The compiler | Each endpoint aliases its handler type. Validators use a shared extension (`AddFailureIfAny`), so they never name the clashing type. |
| 5 | Planned slice 3 to be built and reviewed alone, but `CreateUser` returns a `Location` header that needs the `GetUserById` route. | The compiler | Slices 3 and 4 were built and reviewed together; recorded as a deviation. |
| 6 | Problem Details used the same title ("One or more validation errors occurred.") for 404 and 409 as well. | Claude, by checking the specification against the framework defaults | The title and type now follow the status code, and the tests check the exact values. |
| 7 | A unit test passed for the wrong reason: the input `"a!"` was rejected for its length, not for its characters. | Reviewer finding 1.7 | The input is now `"bad!name"` ([CreateUserCommandHandlerTests.cs](../tests/WorkItemTracker.Users.UnitTests/Features/CreateUserCommandHandlerTests.cs)). |
| 8 | `Username.FromDatabase` was public, so any code could skip the rules. | Reviewer finding 1.2 | Made `internal`, visible only to Infrastructure, in both modules ([Username.cs](../src/Modules/Users/WorkItemTracker.Users.Domain/Username.cs), [WorkItemName.cs](../src/Modules/WorkItems/WorkItemTracker.WorkItems.Domain/WorkItemName.cs)); the architecture test `ModuleInternals_AreNotPublic` in [ModuleBoundaryTests.cs](../tests/WorkItemTracker.ArchitectureTests/ModuleBoundaryTests.cs). Commits `96c825b` (Users) and `1de71e9` (WorkItems). |
| 9 | The list had no defined order for items created at the same instant. The in-memory database hid it. | Reviewer finding 3.1 | The specification and the query now order ties by identifier: `ThenBy(workItem => workItem.Id)` in [GetWorkItemsByAssigneeQueryHandler.cs](../src/Modules/WorkItems/WorkItemTracker.WorkItems.Features/GetWorkItemsByAssignee/GetWorkItemsByAssigneeQueryHandler.cs). Commit `82952f7`. |
| 10 | The ordering test first used `SetUtcNow`, which cannot move the clock backwards. | The test run | `AdjustTime`, in `ListWorkItems_ReturnsOnlyAssigneesItemsInOrder` ([ListWorkItemsEndpointTests.cs](../tests/WorkItemTracker.IntegrationTests/WorkItems/ListWorkItemsEndpointTests.cs)). |
| 11 | Architecture tests can pass without checking anything, because NetArchTest accepts a filter that matches no type. | Claude, while writing them | A guard test proves the tool sees the known dependency from WorkItems to Users: `DependencyCheck_FindsTheKnownCallFromWorkItemsToUsers` in [ModuleBoundaryTests.cs](../tests/WorkItemTracker.ArchitectureTests/ModuleBoundaryTests.cs). |
| 12 | During the manual check, Claude reported that valid GET requests returned 400. Its own script had sent a JavaScript Object Notation content type with an empty body. | Claude, by comparing a request with and without the header before reporting a bug | Recorded as a false alarm; the `.http` file sends no content type on GET. |
| 13 | A build comment said unused usings fail the build; they did not, because no severity was set. | Reviewer finding 4.4, proved with a scratch copy | The rule is now a warning, and a planted unused using fails the build ([.editorconfig](../.editorconfig), `IDE0005`). Commit `462a7a3`. |
| 14 | The first drafts of this folder overstated the record ("more than 110 tests", "one commit per step"). | Review 5 | Every claim now matches the tests and the git history. |
| 15 | The toolchain and the progress record listed `csharp-xunit` as used in steps 2 to 8. The plan named it, but the session never loaded it. | A final check of the session record against [toolchain.md](toolchain.md) | Both now list it as planned but not loaded. Lesson: record a skill as used only when it was loaded, not because the plan named it. |

## Where Claude helped most

- **Questions before answers.** The first analysis asked 11 questions instead of inventing behavior. Every answer became a numbered decision in the plan.
- **Checking facts instead of assuming them.** FastEndpoints 9 targets .NET 10 only, so version 8.3.0 was chosen. FluentAssertions 8 and MediatR 13 need commercial licenses. A throwaway probe showed how FastEndpoints names a malformed identifier in a request body, so the specification is based on real behavior.
- **Separate reviewers.** A read-only agent with a fresh context, pinned to a commit and told which decisions were deliberate, finds what the writing session cannot see in its own work.
- **Tests that check the documents.** `ErrorCatalogueTests` reads the error catalogue from `docs/specification.md` and compares it with the code. Changing one message in the specification made the test fail, as intended.

## The flow I would use next time

What worked stays; the slips above move to the start.

1. **First prompt: the workflow and the gates**, together with the brief, so Claude knows where to stop before it plans anything.
2. **Requirements:** an analysis that may only ask questions. I answer every one; standing preferences go to memory.
3. **Plan, architecture and specification in plan mode**, so nothing is written until I approve. The specification maps every acceptance criterion to a named test.
4. **`CLAUDE.md` before the first line of code:** where code goes, the shape of a use case, the domain patterns, commands, bans, and what a feature prompt must supply. From then on each slice prompt carries only business content.
5. **One slice at a time:** load the skill for the step, build with warnings as errors, run the focused tests, then a read-only reviewer session pinned to the commit. I read the findings before any fix, and commit after each slice.
6. **Documents last, reviewed like code:** README and this folder are checked against the tests and the git history.
7. **Human verification:** I run every endpoint myself and rewrite anything I could not explain aloud.

## Remaining limits

- At submission, usernames were unique only as far as the in-memory database allowed: two simultaneous requests could both pass the check. Change request CR-001 closed this: PostgreSQL enforces the unique index, and a test sends twenty usernames, each twice at once in two letter cases, and expects one 201 and one 409 for each. CR-001 also showed one more limit of local checks: the build passed on this machine's .NET 10 kit and failed in the .NET 8 Docker image, so `global.json` now pins the .NET 8 kit everywhere.
- After the human verification run I added a GitHub Actions workflow and a `Dockerfile`, which the brief lists as not needed. They change no endpoint; the workflow reruns the build and all tests on a clean machine. Recorded as a difference from the plan in [docs/progress.md](../docs/progress.md#differences-from-the-plan).
- On 8 December 2026 I added a coverage gate: continuous integration fails below 80% line coverage of the service's own assemblies, and `CLAUDE.md` tells agents to run the same script before committing. It is a guard against future changes that arrive without tests, not a goal; the brief values a few meaningful tests over a coverage number. Claude's first filter matched every library in the test folders, which made coverage read 10.7%; checking which assemblies the report listed exposed it, and the filter now matches the file name only.
- Claude drafted the README and this folder from the session record; I checked the facts and the wording before submitting.
