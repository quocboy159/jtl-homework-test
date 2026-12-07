# Key Prompts

The prompts that shaped the work, in order. The human's prompts are quoted exactly as typed, spelling included. For each one: why it was written, and what changed because of it.

All work ran in one main Claude Code session, with separate sessions for the reviews; the conversation was summarized once when it grew long. Short replies such as "yes" are listed only where they approved a gate.

## 1. Requirements analysis

**Why:** to get the requirements and the open questions before any design, so that no behavior is chosen silently.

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

**Result:** [01-requirements-analysis.md](01-requirements-analysis.md): 12 open behaviors and 11 questions for the human, with no design.

## 2. Answers, and the rule against abbreviations

**Why:** to answer the questions, and to fix the writing style of every document before more were written.

```text
please do not use abbreviations in English for any docs or plans because I have to explain it to interviewer
1. this is the assignement I need to complete pefectly for Senior Bank Engineer, please check the github link https://github.com/jtl-software/take-home-tasks/tree/main/senior-backend-engineer, I have update the file
2. yes, a work item's assignee must exist
3. yes, it make sense
4. give me a sample  to understand more?
5. The Id should be generate by system like auto generate like ef core
6. using unit test and integration test for test full case + edge case
```

**Result:** the AI fetched the task repository and its top-level README, which lists what `ai-journey/` must contain. It then entered plan mode and asked four multiple-choice questions, showing sample error responses for item 4. The rule against abbreviations was saved as a lasting preference and applies to every document after this point.

## 3. Plan mode answers: the layout redirect

**Why:** the AI offered a layered project split per module; the human wanted vertical slices from a known reference.

```text
404 for both (Recommended)
Globally unique identifier (Recommended)
Own small interfaces (Recommended)
the option 1 is okay but can you refer to this https://antondevtips.com/blog/building-a-modular-monolith-with-vertical-slice-architecture-in-dotnet to combine with vertical-slice-architecture?
```

**Result:** the AI read the article and changed the layout: per module, Domain, Infrastructure and Features projects, plus a PublicApi project for the contract. Features has one folder per use case. The human approved the plan.

## 4. The workflow

**Why:** the human's own five-phase process, to make the AI stop at gates instead of running from brief to code.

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

## 5. The correction: documents before code

**Why:** the AI had started coding right after the plan was approved, skipping the documents of phases 1 and 2.

```text
you have not create plans or docs as my expected
```

**Result:** the AI stopped coding and asked which documents and where. The human chose `plan.md`, `architecture.md`, `specification.md` and `reviewer.md`, in `docs/`, keeping the code written so far. Coding resumed only after the human approved the documents.

## 6. Skills in the coding phase

**Why:** to make the AI use the curated skills in `.claude/skills` instead of its general knowledge.

```text
use .claude files and apply relevant skills in the phase of code
```

**Result:** the AI added section 6 to the plan, mapping each skill to the step where it applies and saying why the others do not apply. It then loaded each skill at its step. [toolchain.md](toolchain.md) lists what each skill changed.

## 7. Approval gate

```text
yes
```

**Result:** documents approved; coding started with `AGENTS.md`, then the Users module.

## 8. Progress tracking

**Why:** the plan said what to do, but nothing showed what had been done.

```text
yes, but where is the file track the progress of the implementation?
```

**Result:** [docs/progress.md](../docs/progress.md), which `CLAUDE.md` now requires every session to update after each step. It holds the step status, test runs, acceptance criteria, commits, every review finding with the human's decision, and every difference from the plan.

## 9. Commits

```text
please commit because I have disable it, and please continue in the progress file have mark the status of each steps from claude implementation
```

**Result:** commits had been blocked by commit signing, which needs a passphrase the AI cannot type. The AI never bypassed signing. Once the human turned it off, the work was committed in the order of the steps, and the progress file gained a commits table.

## 10. Prompts the AI wrote for its reviewers

The review after each slice ran in a separate AI session that could read but not change anything. Its standing instructions are [docs/reviewer.md](../docs/reviewer.md). Each review prompt added the scope, pinned the commit to read, and listed decisions already made, so they would not be reported again. For example (review 2, shortened):

```text
You are a read-only code reviewer. Follow docs/reviewer.md exactly. You MUST NOT edit, create or
delete any file ... Another session keeps working in the working tree, so read the code ONLY as it
is in commit fd7b078 ... Scope: review 2 = step 5 (WorkItems domain and persistence) and step 6
(slice CreateWorkItem) ... Already reviewed and fixed in review 1: do not repeat those, but do report
if the same kind of problem appears in WorkItems ... Known deliberate choices: ... Return findings in
the output format of reviewer.md ... ending with "Approved" or "Changes requested: N high, N medium, N low".
```

The human read every report and approved each fix before the AI made it ("yes, please").

## 11. A complete `CLAUDE.md`, so feature prompts stay short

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
