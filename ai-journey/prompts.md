# Key Prompts

The prompts that shaped the work, grouped by the phase of my workflow and in the order I sent them. My prompts are quoted as typed. For each one: why I wrote it, the technique behind it, and what changed because of it.

All work ran in one main Claude Code session; each review ran in a read-only helper agent with a fresh context, started from that session; the conversation was summarized once when it grew long. Short replies such as "yes" are listed only where they passed a gate. [judgment.md](judgment.md) shows how the gates worked and where the order slipped.

## Phase 1: requirements and plan

### 1. Requirements analysis

**Why:** to get the requirements and the open questions before any design, so that no behavior is chosen silently.

**Technique:** a role, a hard stop ("do not design or write code"), evidence labels (explicit, inference, question), and an instruction to ask instead of choosing.

```text
You are a senior business analyst. Analyze the take-home project brief in
@instructions.md. Do not design the architecture or write code yet.

Use only what the brief states. Do not invent requirements. Clearly distinguish:
- Explicit requirements
- Reasonable inferences (label each as an inference)
- Open questions or ambiguities

Analyze the following:

1. Scope and goals
   - In-scope features and deliverables
   - Explicitly out-of-scope items

2. Functional requirements
   - User: create a user by username; retrieve a user by ID
   - WorkItem: create a work item with a name and assignee user ID; retrieve
     work items assigned to a given user ID
   - For each operation, describe the API-level workflow and expected outcome.
     Do not assume a UI or additional user roles.

3. Domain concepts and relationships
   - Identify entities and relationships supported by the brief.
   - Mark any proposed fields, rules, or lifecycle behavior not stated in the
     brief as assumptions or questions.

4. Business rules, validation, and error cases
   - List only rules explicitly stated or necessarily implied.
   - For unspecified behavior (for example, duplicate usernames, blank names,
     or assigning a work item to a nonexistent user), ask a question rather
     than choosing a behavior.

5. Non-functional and technical constraints
   - Capture the stated .NET version, FastEndpoints, CQRS, DDD, database
     flexibility, time box, and evaluation criteria.
   - Do not add production requirements that the brief excludes.

6. Acceptance criteria
   - Write concise, testable criteria for each of the four API operations and
     the required README and ai-journey deliverables.
   - Mark criteria derived from assumptions as provisional.

7. Clarifications
   - List unresolved questions under [CLARIFICATION NEEDED].
   - For each, explain why the answer affects implementation or testing.
   - Do not proceed to architecture or implementation recommendations.

Return a structured analysis with the sections above. End with a short list
of decisions a human should confirm before planning.
```

**Result:** [01-requirements-analysis.md](01-requirements-analysis.md): 12 open behaviors and 11 questions for me, with no design.

### 2. Answers, and the rule against abbreviations

**Why:** to answer the questions, and to fix the writing style of every document before more were written.

**Technique:** answer by question number; turn a one-off correction into a standing rule, which Claude saved to memory.

```text
please do not use abbreviations in English for any docs or plans because I have to explain it to interviewer
1. this is the assignement I need to complete pefectly for Senior Bank Engineer, please check the github link https://github.com/jtl-software/take-home-tasks/tree/main/senior-backend-engineer, I have update the file
2. yes, a work item's assignee must exist
3. yes, it make sense
4. give me a sample  to understand more?
5. The Id should be generate by system like auto generate like ef core
6. using unit test and integration test for test full case + edge case
```

**Result:** Claude fetched the task repository and its top-level README, which lists what `ai-journey/` must contain. It entered plan mode and asked four multiple-choice questions, with sample error responses for item 4.

### 3. Plan mode answers: the layout redirect

**Why:** Claude offered a layered project split per module; I wanted vertical slices from a known reference.

**Technique:** accept the recommended options, and steer the one I disagreed with by pointing to a concrete source instead of describing the layout myself.

```text
404 for both (Recommended)
Globally unique identifier (Recommended)
Own small interfaces (Recommended)
the option 1 is okay but can you refer to this https://antondevtips.com/blog/building-a-modular-monolith-with-vertical-slice-architecture-in-dotnet to combine with vertical-slice-architecture?
```

**Result:** Claude read the article and changed the layout: per module, Domain, Infrastructure and Features projects, plus a PublicApi project for the contract; one folder per use case. I approved the plan.

## Phase 2: architecture and specification

### 4. The workflow

**Why:** my own five-phase process, so that Claude stops at gates instead of running from brief to code. I sent it after approving the plan; sending it first would have prevented slip 1 in [judgment.md](judgment.md).

**Technique:** explicit phases, a named source of truth (`plan.md`), and stop points ("obtain human approval", "do not let an agent silently modify code during review").

```text
Recommended Workflow
Phase 1: Requirements and Planning
  Define and clarify requirements (use instructions.md; extract functional and non-functional
  requirements; mark assumptions and unresolved decisions).
  Create a validated implementation plan (acceptance criteria; projects, modules, endpoints, layers,
  test cases and files; estimates and order). Save it as plan.md.
  Stop here and obtain human approval before implementation.
Phase 2: Architecture and Specification
  Design the architecture (module boundaries; entities and invariants; commands, queries,
  repositories and inter-module contracts; keep it small).
  Generate the backend specification (request/response types; validation and error responses;
  project structure and dependencies; verify it covers every acceptance criterion).
Phase 3: Backend Implementation
  Implement in small approved increments: plan.md is the source of truth; one vertical slice at a
  time; after each slice, compile and run focused tests.
  Review and refine: run tests and inspect the Git diff; use reviewer.md for a read-only review;
  send the findings back to the implementation agent; do not let an agent silently modify code
  during review.
Phase 4: Documentation and Verification
  Write the README (architecture, trade-offs, CQRS flow, module boundaries; build, run, endpoint
  and test instructions).
  Complete the AI journey (plan, prompts, tools, models, skills, MCP servers, overrides, issues;
  preserve both good and rejected AI output).
Phase 5: Final Delivery
  Human verification (build and run; exercise all four endpoints; verify tests and acceptance
  criteria; check for scope expansion). Local run instructions only. Create the submission.

This my steps to get all flow with claude, I have not finish it yet
```

(Pasted as a longer list; shortened here to its steps, without changing the wording.)

### 5. The correction: documents before code

**Why:** Claude had started scaffolding right after the plan was approved, skipping phase 2.

**Technique:** stop the run and name the gap; let Claude ask which documents and where, rather than guessing.

```text
you have not create plans or docs as my expected
```

**Result:** Claude stopped coding and asked. I chose `plan.md`, `architecture.md`, `specification.md` and `reviewer.md` in `docs/`, keeping the scaffold. Business code waited for my approval of the documents.

### 6. Skills in the coding phase

**Why:** to make Claude use the curated skills in `.claude/skills` instead of its general knowledge.

**Technique:** ask for the mapping in the plan first, so each skill is tied to a step and can be checked later.

```text
use .claude files and apply relevant skills in the phase of code
```

**Result:** Claude added section 6 to the plan, mapping each skill to its step and saying why the others do not apply, then loaded each skill at its step. [toolchain.md](toolchain.md) lists what each skill changed and which advice I rejected.

### 7. Approval gate

```text
yes
```

**Result:** documents approved; implementation started.

## Phase 3: implementation, one slice at a time

I wrote no prompt per slice. The approved plan, the specification and the workflow drove the slices, and Claude stopped at each review gate. My input in this phase was reading each review report and approving or rejecting its fixes. That is why the prompts below are about the process, not the code.

### 8. Progress tracking

**Why:** the plan said what to do, but nothing showed what had been done.

```text
yes, but where is the file track the progress of the implementation?
```

**Result:** [docs/progress.md](../docs/progress.md), which every session must update after each step: step status, test runs, acceptance criteria, commits, every review finding with my decision, and every difference from the plan.

### 9. Commits

```text
please commit because I have disable it, and please continue in the progress file have mark the status of each steps from claude implementation
```

**Result:** commits had been blocked by commit signing, which needs a passphrase Claude cannot type. Claude never bypassed signing. Once I turned it off, the work was committed in step order, and the progress file gained a commits table.

### 10. Prompts Claude wrote for its reviewers

**Why:** a session that wrote the code is a weak reviewer of it.

**Technique:** a read-only helper agent with a fresh context, so it has not seen the conversation that wrote the code; a pinned commit, because the working tree kept changing; the scope; the decisions already made, so they are not reported again; and a fixed output format ending in a verdict. The standing instructions are [docs/reviewer.md](../docs/reviewer.md). Review 2, shortened:

```text
You are a read-only code reviewer. Follow docs/reviewer.md exactly. You MUST NOT edit, create or
delete any file ... Another session keeps working in the working tree, so read the code ONLY as it
is in commit fd7b078 ... Scope: review 2 = step 5 (WorkItems domain and persistence) and step 6
(slice CreateWorkItem) ... Already reviewed and fixed in review 1: do not repeat those, but do report
if the same kind of problem appears in WorkItems ... Known deliberate choices: ... Return findings in
the output format of reviewer.md ... ending with "Approved" or "Changes requested: N high, N medium, N low".
```

**Result:** five reviews (four of the code, one of the documents) found 34 issues, none high. I read every report and approved each fix before Claude made it ("yes, please"); one finding I chose to keep, with the reason in the code.

## Phase 4: documentation

### 11. A scope question

**Why:** to check whether adding PostgreSQL in Docker would let a Model Context Protocol server help the code.

```text
if I use docker with postgreslq so the MCP will be used but in-memory is fine now.
```

```text
add a line to toolchain.md saying a PostgreSQL MCP server would be the first one to add, and why and continue the next step
```

**Result:** Claude explained that such a server serves the AI, not the service, and estimated the cost. I kept the in-memory database the brief allows and recorded the server in [toolchain.md](toolchain.md) as the first one to add.

### 12. A complete `CLAUDE.md`, so feature prompts stay short

**Why:** the conventions were spread over the documents and repeated in prompts. One complete guide makes every later prompt carry only business content.

**When:** sent near the end; it belongs right after the plan is approved, before step 2. That is the first thing I would move next time (see [judgment.md](judgment.md), slip 2).

```text
yes, but for the CLAUDE.MD it should be With CLAUDE.md in place, your specification prompt becomes much shorter. Claude already knows your project structure, file naming, patterns, and conventions. The prompt only needs to describe the business-specific content: entities, endpoints, and business rules. around 100 lines?
```

**Result:** [CLAUDE.md](../CLAUDE.md) became the whole project guide (about 100 lines): where code goes, the files of a use case, the domain patterns, the endpoint shape, tests, bans, gotchas and the workflow. It ends with what a feature prompt must still supply. `AGENTS.md` now only points to it.

With that file in place, a new feature needs only its business content. For example (not built; it shows the size of a prompt):

```text
Add "complete a work item" to WorkItems.
- WorkItem gets IsCompleted (false on creation) and CompletedAtUtc (empty until completed).
- PATCH /work-items/{id}/complete, no body. 200 with the work item response, now including both fields.
- Unknown work item: 404, WorkItems.NotFound, "Work item '{id}' was not found."
- Already completed: 409, WorkItems.AlreadyCompleted, "Work item '{id}' is already completed."
- Malformed identifier: 400.
Update the specification and its acceptance criteria first.
```

Folders, file names, the handler, the error catalogue, registration and tests all follow from `CLAUDE.md`.

### 13. Review standards, and rejecting `/simplify`

**Why:** to make the coding standards part of every review, not only the final one.

**Technique:** reuse a standards list I already had, then question what Claude did with it instead of accepting it.

```text
could you add this rule for reviewer.md? it mean the agent will pick it up for each review, right?
Code Review Standards
After completing any implementation, review the code for:
- Functions longer than 30 lines (likely doing too much)
- Logic duplicated more than twice (extract to utility)
- Any `any` type usage in TypeScript (replace with real types)
- Components with more than 3 props that could be grouped into an object
- Missing error handling on async operations
Run /simplify before presenting code to the user.
```

```text
where is simplify skill? it it make sense to add for review? the TypeScript  is not in the project, please change to works with c#
```

**Result:** Claude explained that a reviewer reads `reviewer.md` only when its prompt says so, so `CLAUDE.md` now requires every review prompt to begin "Follow docs/reviewer.md exactly". The standards became C# rules in [docs/reviewer.md](../docs/reviewer.md) section 9. `/simplify` was removed: it is a built-in skill that changes code, which would skip my approval gate. The reviewer loads `dotnet-clean-code-review` in review mode instead ([judgment.md](judgment.md), override 9).

## Phase 5: delivery

I run the service and the `.http` file myself, check the acceptance criteria in [docs/progress.md](../docs/progress.md), and read this folder until I can explain every line aloud.

## Phase 6: change request CR-001, PostgreSQL

### 14. The change request, documents only

**Why:** to replace the in-memory database without breaking the gates the original work used.

```text
CR-001: replace EF Core InMemory with PostgreSQL. Follow CLAUDE.md. Docs only, no code. Decisions: Npgsql 8.x, one database, one schema per module (users, work_items), migrations per DbContext. Unique index on normalized username; duplicate (23505) returns existing Users.UsernameTaken 409. API, routes and error codes unchanged. Unit tests stay InMemory; integration tests use Testcontainers PostgreSQL. Coverage stays 80%. Write docs/adr/0002, update docs/specification.md (acceptance criteria) and docs/plan.md (slices). If anything is unclear, ask me. Then stop for my approval.
```

**Result:** in plan mode Claude asked four questions: when migrations run (at startup), how to run PostgreSQL locally (`docker-compose.yml`), how the tests share containers (one per run, a database per test class), and when the other documents change (in the last slice). Decision record [0002](../docs/adr/0002-postgresql-with-a-schema-per-module.md), six new acceptance criteria and steps 11 to 16 were approved before any code.

### 15. One step at a time

The template I used for each step, with N set to the step number:

```text
Implement CR-001 slice N from docs/plan.md. Follow CLAUDE.md. Only this slice. Done = build -warnaserror, all tests, and scripts/check-coverage.sh pass. No NoWarn, skipped tests or coverage tricks. Update docs/progress.md. Do not commit.
```

**Result:** each step ended with a read-only review and a security review; I read the findings before any fix and said when to commit. Two findings needed my choice: a flaky concurrency test (I chose a connection pool limit over fewer parallel requests), and an analyzer error in the generated migrations that only the .NET 8 Docker build saw (I chose turning the rule off for generated migrations by name over editing them, and a `global.json` pin). Every review and decision is in [docs/progress.md](../docs/progress.md).
