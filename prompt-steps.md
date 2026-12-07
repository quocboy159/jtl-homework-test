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


Skills: the coding phase will use these from .claude/skills:

dotnet-agents-md-setup, which writes AGENTS.md and CLAUDE.md so every coding session follows docs/
dotnet-central-package-management
dotnet-strongly-typed-ids, adapted to .NET 8
dotnet-remove-mediatr, for handlers without a mediator library
dotnet-choose-communication-style, which records the call from WorkItems to Users as a decision record in docs/adr/
dotnet-clean-code-review, together with reviewer.md
From your user-level skills it will also use ddd, csharp-xunit, csharp-async and dotnet-best-practices.
