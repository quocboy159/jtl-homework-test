# 01. Requirements Analysis (first AI output, kept word for word)

> **Why this file is kept as it was.** This is the first answer the AI gave, to the prompt in [prompts.md](prompts.md#1-requirements-analysis).
> It is not edited, so the reader can compare it with what happened next.
>
> - **What was good:** it kept to the brief. It marked each point as stated, inferred or open, and asked 11 questions instead of choosing behavior silently. Every question led to a decision in the plan (see [02-plan.md](02-plan.md), section 2).
> - **What the human rejected:** the analysis is full of abbreviations ("ID", "API", "AC", "DDD", "CQRS", "FR-U1"). The candidate has to explain every document to interviewers, so the very next prompt set a standing rule: no abbreviations in documents. Every later document follows that rule; this one shows the "before".
> - **What it could not know:** it could not read the task repository's top-level README (question C-1). In the next turn the AI fetched it from GitHub. That README defines what `ai-journey/` must contain.

---
# Requirements Analysis: Modular Monolith Take-Home (User and WorkItem)

**Source:** [instructions.md](../instructions.md) only. Labels used below:
- **[E]** is stated in the brief.
- **[I]** is an inference. Each one comes with its reasoning.
- **[Q]** is an open question. Section 7 explains each one.

**Missing reference:** the brief links to `../README.md` twice, for the AI-journey details and for submission. That file is not in the workspace or its parent folder, so this analysis cannot use what it says.

---

## 1. Scope and goals

**Goal [E]:** Show architectural quality and clarity. Feature scope is explicitly not the focus ("The focus is architectural quality and clarity, not feature scope").

**In scope [E]**

| # | Item |
|---|------|
| 1 | A .NET 8 service built as a modular monolith with two modules: User and WorkItem |
| 2 | Four API operations: create user, get user by ID, create work item, list work items by assignee ID |
| 3 | Source code in the candidate's repository |
| 4 | A README of about half a page covering module boundaries, how commands and queries flow, trade-offs, and what you would do differently with more time |
| 5 | Instructions to build and run the service locally |
| 6 | Instructions to call the four endpoints (examples given: `.http` file, curl or Swagger) |
| 7 | An `ai-journey/` folder with the plan, key prompts, tools, models, skills and MCP servers used, and where AI output was overridden. It is **required and weighs significantly** |
| 8 | "A few tests that show how you would test the design" |

- **[I]** Item 8 is not listed under "Deliverables". It comes from "What you do NOT need to do", which says a few tests are "worth more than chasing a coverage number", and testability is one of the evaluation criteria. So tests are strongly expected even though the brief never says "must".

**Out of scope [E]**
- Authentication, authorization, and user management beyond the two User endpoints
- CI/CD
- Logging infrastructure, metrics, containerization
- Exhaustive test coverage
- UI

**Time box [E]:** about 2 to 4 hours. Going over is optional and not expected.

---

## 2. Functional requirements

The brief describes only API-level behavior, with no actors or roles. **[I]** Each operation is called directly by an API client.

### FR-U1: Create a user by username [E]
- **Input:** a username [E]. The brief names no other fields.
- **Workflow [I]:** the client sends a create request with the username. The User module accepts it and stores a new user.
- **Outcome:** a user exists [E]. **[I]** The client must get the new user's ID back somehow, because FR-U2 and FR-W1 both need it, and nothing in the brief says the client supplies the ID itself.
- **Not specified [Q]:** response shape, status code, who generates the ID, and the ID format.

### FR-U2: Retrieve a user by ID [E]
- **Input:** a user ID [E].
- **Workflow [I]:** the client asks for one user by ID and the User module looks it up.
- **Outcome:** the matching user is returned [E]. **[I]** At least the ID and username, since those are the only attributes the brief mentions.
- **Not specified [Q]:** what happens when the user is not found, and what happens with a malformed ID.

### FR-W1: Create a work item with a name and an assignee [E]
- **Input:** a name and an assignee user ID [E].
- **Workflow [I]:** the client sends the name and assignee ID, and the WorkItem module stores a new work item linked to that ID.
- **Outcome:** a work item exists and is assigned to the given user ID [E]. **[I]** It needs its own identity, but the brief never asks to retrieve one by ID.
- **Not specified [Q]:** whether the assignee must be an existing user, the response shape, and whether the assignee is optional.

### FR-W2: Retrieve all work items assigned to a given user ID [E]
- **Input:** a user ID [E].
- **Workflow [I]:** the client asks for the work items of a user ID, and the WorkItem module returns every item whose assignee matches.
- **Outcome:** all matching work items [E]. **[I]** An empty collection is a valid result when there are none.
- **Not specified [Q]:** the result when the user ID does not exist (empty list or error), ordering, paging, and which fields each item includes.

---

## 3. Domain concepts and relationships

| Concept | Supported by the brief | Status |
|---|---|---|
| **User** | Has a username [E] and an ID [E] | Entity. **[I]** It has identity because it is retrieved by ID |
| **WorkItem** | Has a name [E] and an assignee given as a user ID [E] | Entity. **[I]** It needs its own identity to exist as a separate record |
| **Assignee** | A WorkItem refers to a user **by ID** [E] | Relationship |
| **Module** | User and WorkItem are separate modules [E] | Structural boundary |

**Relationships**
- **[E]** A work item has one assignee, given as a user ID. The brief says "an assignee", singular.
- **[I]** A user can have zero or more assigned work items, because FR-W2 returns "all" items for a user.
- **[I]** The brief only ever has the WorkItem side hold the user's ID, never a User object. That fits the requirement that modules are "genuinely separated". This is about how data is shared between modules, not an architecture decision.

**Assumptions or questions, not stated in the brief**
- Other User fields (email, display name, created date): **[Q]**, none stated
- Other WorkItem fields (description, status, due date, created date): **[Q]**, none stated
- Lifecycle: reassignment, completion, deletion, status changes: **[Q]**, none stated. The brief defines only creation.
- Whether a work item can exist without an assignee: **[Q]**. "with a name and an assignee" suggests the assignee is required at creation **[I]**, but that is not certain.
- **[I]** The evaluation asks for "entities, value objects, invariants". It does not say which concepts should be value objects, so choosing them is a design decision and is deferred here.

---

## 4. Business rules, validation and error cases

**Stated or necessarily implied**

| ID | Rule | Basis |
|---|---|---|
| BR-1 | A user is created from a username | [E] |
| BR-2 | A work item is created with a name **and** an assignee user ID | [E] |
| BR-3 | Users can be retrieved by ID | [E] |
| BR-4 | Work items can be retrieved by assignee user ID, returning **all** matches | [E] |
| BR-5 | The WorkItem module refers to users only through a user ID, with no access to User internals | [I], from "no leaking of internals" and "clear contracts between them" |
| BR-6 | Domain concepts should enforce invariants instead of being anemic data bags | [E] as an evaluation criterion. **The invariants themselves are not listed** |

**Unspecified behavior. Each is a question, with no behavior chosen.**

| ID | Scenario | Question |
|---|---|---|
| Q-V1 | Duplicate username | Should usernames be unique? If so, compared case-sensitively or not? |
| Q-V2 | Blank or whitespace-only username | Rejected? |
| Q-V3 | Username format and length | Any limits on length, allowed characters, or trimming? |
| Q-V4 | Blank work item name | Rejected? |
| Q-V5 | Work item name length | Is there a maximum? |
| Q-V6 | Assignee user ID does not exist | Reject the create, or accept it without checking? |
| Q-V7 | Assignee ID missing or empty | Rejected? |
| Q-V8 | Get user with an unknown ID | Return a "not found" result, or something else? |
| Q-V9 | Get user with a malformed ID | Validation error, or "not found"? |
| Q-V10 | List work items for an unknown user ID | Empty list, or an error? |
| Q-V11 | Duplicate work item names, for one assignee or globally | Allowed? |
| Q-V12 | Error response format | Is a standard error shape expected? |

---

## 5. Non-functional and technical constraints

**Stated [E]**

| Constraint | Detail |
|---|---|
| Runtime | .NET 8 |
| API layer | FastEndpoints |
| Architecture style | Modular monolith with exactly two modules, User and WorkItem |
| Design approach | DDD-oriented |
| Command/query | CQRS. The library is the candidate's choice |
| Persistence | Any database; in-memory is acceptable |
| Time box | About 2 to 4 hours |
| Testing | A few illustrative tests. Coverage is explicitly not a goal |

**Evaluation criteria [E]**
1. Module boundaries: genuine separation, clear contracts, no leaked internals
2. DDD: deliberate entities, value objects and invariants, not anemic models
3. CQRS: a clean, consistent split between commands and queries
4. FastEndpoints usage: thin endpoints, with logic in the right layer
5. Maintainability and testability: easy to extend and to test
6. Clarity: naming, project and folder layout, and a readable README
7. AI journey: how deliberately AI was directed and how its output was checked

**Explicitly excluded:** auth, CI/CD, logging infrastructure, metrics, containerization, UI, exhaustive tests. Nothing about production readiness is added here.

- **[I]** The brief mentions no persistence across restarts, concurrency, or performance targets, so none are assumed.

---

## 6. Acceptance criteria

**(P)** marks a provisional criterion that depends on an answer from section 7.

**AC-U1: Create user**
- U1.1 A request with a username creates a user.
- U1.2 The response gives the client the new user's ID, so it can call AC-U2 and AC-W1. (P: the response shape is unspecified)
- U1.3 A blank username is rejected. (P: Q-V2)
- U1.4 A duplicate username is rejected. (P: Q-V1)

**AC-U2: Get user by ID**
- U2.1 Given a user created through AC-U1, a request with its ID returns that user with the same username.
- U2.2 An unknown ID returns a "not found" outcome. (P: Q-V8)

**AC-W1: Create work item**
- W1.1 A request with a name and an assignee user ID creates a work item assigned to that ID.
- W1.2 A blank name is rejected. (P: Q-V4)
- W1.3 A missing assignee is rejected. (P: Q-V7)
- W1.4 An assignee ID that matches no user is rejected. (P: Q-V6)

**AC-W2: List work items by assignee**
- W2.1 Given work items created for user A and user B, a request for A returns **all** of A's items and **none** of B's.
- W2.2 A user with no work items gets an empty collection. (P: depends on whether an empty result counts as success)
- W2.3 An unknown user ID gets an empty collection or an error. (P: Q-V10)

**AC-D: Deliverables**
- D1 The service builds and runs locally on .NET 8, following the README instructions.
- D2 All four operations can be called through a documented method, such as a `.http` file, curl or Swagger.
- D3 The README is about half a page and covers module boundaries, how commands and queries flow, the trade-offs made, and what would change with more time.
- D4 `ai-journey/` exists and contains the plan, key prompts, the tools, models, skills and MCP servers used, and the places where AI output was overridden. (P: the external README may require more; see C-1)
- D5 The repository includes a few tests that show how the design is tested.
- D6 The four operations are exposed through FastEndpoints, and the codebase has the two modules (User, WorkItem) with a command/query split.

---

## 7. Clarifications

**[CLARIFICATION NEEDED]**

| ID | Question | Why it matters for implementation or testing |
|---|---|---|
| **C-1** | What does the top-level README (`../README.md#ai-journey-required`, `#submitting`) say? It is not in the workspace. | The AI journey "weighs significantly", and this file may set its required structure or the submission format. Without it, D4 and the submission steps cannot be confirmed as complete. |
| **C-2** | Must the assignee be an existing user when a work item is created? (Q-V6) | This decides whether WorkItem has to query User across the module boundary at create time. That shapes the contract between the two modules, which is the most heavily weighted criterion, and it adds or removes a whole failure-path test. |
| **C-3** | Should usernames be unique, and compared case-sensitively or not? (Q-V1) | It decides whether there is a uniqueness invariant, whether a duplicate check is needed before saving, and which conflict-path tests to write. |
| **C-4** | What validation applies to the username and the work item name: required, trimmed, length, characters? (Q-V2 to Q-V5) | These are the main candidate invariants for the "DDD, not anemic" criterion. They decide what the domain must enforce and which tests reject bad input. |
| **C-5** | What should listing return for an unknown user ID: an empty list or an error? (Q-V10) | It affects the query's behavior, whether the WorkItem side needs to know if the user exists, and the expected test result. |
| **C-6** | What is the expected not-found and error contract: status codes and error body shape? (Q-V8, Q-V9, Q-V12) | Endpoint tests and the documented examples assert against these. Choosing them inconsistently weakens the "clarity" criterion. |
| **C-7** | What format do IDs use, and who generates them, server or client? | IDs appear in three of the four operations and in the link between modules. The format affects how malformed input is validated and how tests are written. |
| **C-8** | Should the create operations return only the ID, or the full created resource? | It fixes the response contract in the AC tests and in the documented examples. |
| **C-9** | Does the list query need ordering or paging? | "All" items suggests no paging [I]. Ordering affects whether test assertions can depend on order. |
| **C-10** | Are tests a firm deliverable or just encouraged? Which kinds are expected: domain, handler, or endpoint? | They appear under "What you do NOT need to do", not under "Deliverables". The answer decides how much of the 2 to 4 hours goes to tests. |
| **C-11** | Does in-memory data need to survive a restart? | "In-memory is fine" suggests not [I]. If it must, persistence and test setup change. |

---

## Decisions to confirm before planning

1. **The missing top-level README (C-1):** get it, or confirm that the `ai-journey/` contents listed in the brief are enough.
2. **Whether a work item's assignee must exist (C-2):** this has the biggest effect on the module contract.
3. **Username uniqueness and validation rules, and work item name rules (C-3, C-4):** these define the domain invariants.
4. **Not-found and error behavior for the get and list operations (C-5, C-6).**
5. **ID format and generation, and what the create operations return (C-7, C-8).**
6. **How much testing to expect within the time box (C-10).**

Where a question is left unanswered, the safest approach is to record the chosen default as an explicit assumption in the README. It then also counts as evidence of deliberate decision-making for the AI-journey criterion.