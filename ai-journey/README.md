# AI Journey

How AI was directed and checked while building this service. The structure follows the four parts the task asks for.

| Part | File |
|---|---|
| The plan the work followed | [02-plan.md](02-plan.md), a copy of [docs/plan.md](../docs/plan.md). Before it: [01-requirements-analysis.md](01-requirements-analysis.md), the first AI output, kept word for word. |
| The key prompts | [prompts.md](prompts.md) |
| Tools, models, skills and Model Context Protocol servers | [toolchain.md](toolchain.md) |
| Where AI helped, was wrong, and was overridden | [judgment.md](judgment.md) |

## How the work ran

1. **Requirements:** the AI analyzed the brief and listed questions, without designing anything. The human answered them and set the rule against abbreviations.
2. **Plan:** plan mode, multiple-choice decisions, and a layout change to vertical slices asked for by the human. The human approved the plan.
3. **Architecture and specification:** written in `docs/` after the human pointed out they were missing, then approved. The specification maps every acceptance criterion to named tests.
4. **Implementation:** one step at a time, each with the project skill that applies to it. After every slice: build, focused tests, then a read-only review in a separate AI session. The human read each review before any fix.
5. **Record:** [docs/progress.md](../docs/progress.md) holds the status of every step, the test runs, the commits, every review finding with its decision, and every difference from the plan.

## Results

- 15 acceptance criteria: 13 are covered by tests; 14 and 15 (this folder and the README) are checked by a human.
- 110 unit, integration and architecture tests, run with one command and no Docker.
- The git history follows the order of the steps. The first commits came after step 5, because commit signing needed a passphrase the AI could not type; after that, each step or round of review fixes has its own commit.
