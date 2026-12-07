# AI Journey

How AI was directed and checked while building this service. The structure follows the four parts the task asks for.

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
3. **Implementation:** one slice at a time, each with the project skill for that step. After every slice: build, focused tests, then a read-only review in a separate session. I read each review before any fix.
4. **Documentation:** README, `.http` file and this folder, reviewed against the tests and the git history like code.
5. **Delivery:** I run every endpoint myself. [docs/progress.md](../docs/progress.md) holds the status of every step, the test runs, the commits, every review finding with its decision, and every difference from the plan.

## Results

- 15 acceptance criteria: 13 are covered by tests; 14 and 15 (this folder and the README) are checked by a human.
- 110 unit, integration and architecture tests, run with one command and no Docker.
- The git history follows the order of the steps. The first commits came after step 5, because commit signing needed a passphrase the AI could not type; after that, each step or round of review fixes has its own commit.
