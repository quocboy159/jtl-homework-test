# AI Journey

How AI was directed and checked while building this service. The structure follows the four parts the task asks for.

## Judgment in brief

Claude Code wrote almost all of the code, the tests and the first drafts of these documents. I owned the decisions and the gates. **It helped most** by asking 11 questions before designing anything, by checking facts instead of assuming them (framework versions, licenses, how FastEndpoints really reports a malformed identifier), and by running reviews in agents that had not written the code. **It was wrong** in ways that compiled or passed: a test that passed for the wrong reason, a list order the in-memory database hid, a public method that skipped the domain rules, and documents that claimed more than the record showed. Five read-only reviews found 34 issues in all, none of high severity. **I overrode it** on the project layout (vertical slices), on usernames (letters a to z only, after a look-alike Cyrillic letter got through), on fixing review findings without my approval, and on a self-editing `/simplify` step in the review. **My own slip:** I gave Claude my workflow only after approving the plan, so it started coding before the architecture documents existed; I stopped it, and that is the first thing I would change ([judgment.md](judgment.md)).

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

- 15 acceptance criteria: 13 are covered by tests; 14 and 15 (this folder and the README) are checked by a human.
- 110 unit, integration and architecture tests, run with one command and no Docker.
- The git history follows the order of the steps. The first commits came after step 5, because commit signing needed a passphrase the AI could not type; after that, each step or round of review fixes has its own commit.
