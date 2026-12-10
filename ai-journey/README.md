# AI Journey

How AI was directed and checked while building this service. The structure follows the four parts the task asks for.

## Start here: one decision traced from the brief to the tests

**What happens when a work item is assigned to a user who does not exist?** The brief does not say.

| Stage | Where to see it |
|---|---|
| The AI asked instead of choosing | My first prompt told it to ask about unspecified behavior rather than choose ([prompts.md, prompt 1](prompts.md#1-requirements-analysis)). Its analysis raised question C-2, "Must the assignee be an existing user?", because the answer decides whether WorkItems has to ask Users across the module boundary ([01-requirements-analysis.md](01-requirements-analysis.md), section 7). |
| I decided | "yes, a work item's assignee must exist" ([prompts.md, prompt 2](prompts.md#2-answers-and-the-rule-against-abbreviations)). This became decision 1 and acceptance criterion 9 in [02-plan.md](02-plan.md): 404, and nothing is saved. |
| How WorkItems asks Users | An in-process call through `IUsersModuleApi`, which uses only plain types ([decision record 0001](../docs/adr/0001-work-items-ask-users-in-process.md), [IUsersModuleApi.cs](../src/Modules/Users/WorkItemTracker.Users.PublicApi/IUsersModuleApi.cs)). |
| The code | [CreateWorkItemCommandHandler.cs](../src/Modules/WorkItems/WorkItemTracker.WorkItems.Features/CreateWorkItem/CreateWorkItemCommandHandler.cs) checks `UserExistsAsync` before it creates the aggregate and returns the error `WorkItems.AssigneeNotFound` instead of throwing. |
| The evidence | `HandleAsync_ForUnknownAssignee_ReturnsNotFoundAndSavesNothing` in [CreateWorkItemCommandHandlerTests.cs](../tests/WorkItemTracker.WorkItems.UnitTests/Features/CreateWorkItemCommandHandlerTests.cs) checks the error and that nothing was saved. `CreateWorkItem_ForUnknownAssignee_Returns404` in [CreateWorkItemEndpointTests.cs](../tests/WorkItemTracker.IntegrationTests/WorkItems/CreateWorkItemEndpointTests.cs) checks the 404 and its error code. `WorkItems_UsesNothingFromUsersExceptPublicApi` in [ModuleBoundaryTests.cs](../tests/WorkItemTracker.ArchitectureTests/ModuleBoundaryTests.cs) checks that WorkItems uses only the public interface. |
| Run it | `dotnet test WorkItemTracker.sln`: 110 passed. The same run passes in the GitHub Actions workflow on every push. |

What is not proven: the integration test checks the 404 response but does not list the work items afterward. That "nothing is saved" is checked only by the unit test, against the repository.

## Judgment in brief

Claude Code wrote almost all of the code, the tests and the first drafts of these documents. I owned the decisions and the gates. **It helped most** by asking 11 questions before designing anything, by checking facts instead of assuming them (framework versions, licenses, how FastEndpoints really reports a malformed identifier), and by running reviews in agents that had not written the code. **It was wrong** in ways that compiled or passed: a test that passed for the wrong reason, a list order the in-memory database hid, a public method that skipped the domain rules, and documents that claimed more than the record showed. At submission, five read-only reviews had found 34 issues in all, none of high severity. **I overrode it** on the project layout (vertical slices), on usernames (letters a to z only, after a look-alike Cyrillic letter got through), on fixing review findings without my approval, and on a self-editing `/simplify` step in the review. **My own slip:** I gave Claude my workflow only after approving the plan, so it started coding before the architecture documents existed; I stopped it, and that is the first thing I would change ([judgment.md](judgment.md)).

| Part | File |
|---|---|
| The plan the work followed | [02-plan.md](02-plan.md), a copy of [docs/plan.md](../docs/plan.md). Before it: [01-requirements-analysis.md](01-requirements-analysis.md), the first AI output, kept word for word. |
| The key prompts | [prompts.md](prompts.md) |
| Tools, models, skills and Model Context Protocol servers | [toolchain.md](toolchain.md) |
| Where AI helped, was wrong, and was overridden | [judgment.md](judgment.md) |

## How the work ran

I ran a gated five-phase workflow with Claude Code: Claude proposes, I decide at each gate.

1. **Requirements and plan:** Claude analyzed the brief and only asked questions. I answered them, set the rule against abbreviations, and redirected the layout to vertical slices in plan mode. I approved the plan.
2. **Architecture and specification:** in `docs/`, approved before any business code. Claude had started scaffolding before this phase; I stopped it ([judgment.md](judgment.md) records the slip and what I would do first next time). The specification maps every acceptance criterion to named tests.
3. **Implementation:** one slice at a time, each with the project skill for that step. After every slice: build, focused tests, then a read-only review by a helper agent with a fresh context. I read each review before any fix.
4. **Documentation:** README, `.http` file and this folder, reviewed against the tests and the git history like code.
5. **Delivery:** I run every endpoint myself. [docs/progress.md](../docs/progress.md) holds the status of every step, the test runs, the commits, every review finding with its decision, and every difference from the plan.

## Results

- At submission, 15 acceptance criteria: 13 are covered by tests; 14 and 15 (this folder and the README) are checked by a human.
- 110 unit, integration and architecture tests at submission, run with one command and no Docker.
- Change request CR-001, after submission, moved the data from the in-memory database to PostgreSQL ([docs/adr/0002](../docs/adr/0002-postgresql-with-a-schema-per-module.md)): six more acceptance criteria (16 to 21), 135 tests, and the integration tests now need Docker. It went through the same gates: documents approved first, one step at a time, a read-only review and a security review after each (reviews 6 to 10, one of them with a high finding: an image build that only the .NET 8 kit caught).
- The git history follows the order of the steps. The first commits came after step 5, because commit signing needed a passphrase the AI could not type; after that, each step or round of review fixes has its own commit.
