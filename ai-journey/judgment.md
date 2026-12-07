# Judgment: where AI helped, where it was wrong, where it was overridden

The AI drafted this file from the session; the candidate reviews and edits it before submitting. The full record of every step, review finding and deviation is in [docs/progress.md](../docs/progress.md).

## Where the human overrode or redirected the AI

| # | What the AI did | What the human did | Why it mattered |
|---|---|---|---|
| 1 | Wrote the first analysis full of abbreviations ("ID", "AC", "CQRS"). | Set a lasting rule: no abbreviations in any document. | The candidate has to explain every document aloud. [01-requirements-analysis.md](01-requirements-analysis.md) keeps the "before". |
| 2 | Proposed a layered split for each module. | Pointed to a vertical slice article and asked to combine the two. | The final layout has one folder per use case, with the domain still separate. |
| 3 | Began coding right after the plan was approved. | "you have not create plans or docs as my expected" | The AI stopped. The architecture, specification and reviewer documents were written, and the code continued only after approval. |
| 4 | Used general knowledge for coding. | Asked the AI to apply the project's skills at each coding step. | The skills produced concrete changes, listed in [toolchain.md](toolchain.md), and some advice was rejected on purpose. |
| 5 | Kept the plan's step table as the only record of progress. | Asked for a progress file. | Every status, review and deviation is now visible in one place. |
| 6 | Accepted letters from any alphabet in usernames. | Chose the letters a to z only, after the reviewer showed that a Cyrillic "а" lets "аlice" and "alice" both exist. | It closes a look-alike gap and is easier to explain. |
| 7 | Every review fix | The human read each review report and approved the fixes first. | No AI changed code without a human seeing why. |
| 8 | Followed the `dotnet-agents-md-setup` skill: facts in a short `AGENTS.md`, and a `CLAUDE.md` that only imports it. | Asked for a complete `CLAUDE.md` of about 100 lines, so that a feature prompt needs only entities, endpoints and rules. | `CLAUDE.md` now holds the whole guide and ends with what a feature prompt must supply; [prompts.md](prompts.md) section 11 shows a six-line feature prompt. |

## Where the AI was wrong, and how it was caught

| # | Mistake | Caught by | Fix |
|---|---|---|---|
| 1 | Coded before the documents (above). | The human | Documents first. |
| 2 | Assumed `Endpoint.Send` could be called from a shared helper; it is protected in FastEndpoints 8.3.0. | The compiler | The helper uses the public `HttpResponse.SendErrorsAsync`. |
| 3 | Called `ToTable` on the in-memory provider, which has no tables. | The compiler | Removed. |
| 4 | Did not expect FastEndpoints to have its own `ICommandHandler` and `ValidationContext`. | The compiler | Each endpoint aliases its handler type. Validators use a shared extension (`AddFailureIfAny`), so they never name the clashing type. |
| 5 | Planned slice 3 to be built and reviewed alone, but `CreateUser` returns a `Location` header that needs the `GetUserById` route. | The compiler | Slices 3 and 4 were built and reviewed together; recorded as a deviation. |
| 6 | Problem Details used the same title ("One or more validation errors occurred.") for 404 and 409 as well. | The AI, by checking the specification against the framework defaults | The title and type now follow the status code, and the tests check the exact values. |
| 7 | A unit test passed for the wrong reason: the input `"a!"` was rejected for its length, not for its characters. | Reviewer finding 1.7, which asked for a stricter assertion | The input is now `"bad!name"`. |
| 8 | `Username.FromDatabase` was public, so any code could skip the rules. | Reviewer finding 1.2 | Made `internal`, visible only to Infrastructure, in both modules. |
| 9 | The list had no defined order for items created at the same instant. The in-memory database hid it. | Reviewer finding 3.1 | The specification and the query now order ties by identifier. |
| 10 | The ordering test first used `SetUtcNow`, which cannot move the clock backwards. | The test run | `AdjustTime`. |
| 11 | Architecture tests can pass without checking anything, because NetArchTest accepts a filter that matches no type. | The AI, while writing them | A guard test proves the tool sees the known dependency from WorkItems to Users. |
| 12 | During the manual check, the AI reported that valid GET requests returned 400. Its own script had sent a JavaScript Object Notation content type with an empty body. | The AI, by comparing a request with and without the header before reporting a bug | Recorded as a false alarm; the `.http` file sends no content type on GET. |
| 13 | A build comment said unused usings fail the build; they did not, because no severity was set. | Reviewer finding 4.4, which proved it with a scratch copy | The rule is now a warning, and a planted unused using fails the build. |

## Where the AI helped most

- **Questions before answers.** The first analysis asked 11 questions instead of inventing behavior. Every answer became a numbered decision in the plan.
- **Checking facts instead of assuming them.** FastEndpoints 9 targets .NET 10 only, so version 8.3.0 was chosen. FluentAssertions 8 and MediatR 13 need commercial licenses. A throwaway probe showed how FastEndpoints names a malformed identifier in a request body, so the specification is based on the real behavior.
- **Separate reviewers.** Four read-only sessions found 21 issues: 4 medium, 17 low, none high. None was a broken feature. About a third were tests that could pass while the code was wrong, which is the kind of gap a self-review misses.
- **Tests that check the documents.** `ErrorCatalogueTests` reads the error catalogue from `docs/specification.md` and compares it with the code. Changing one message in the specification made the test fail, as intended.

## Remaining limits

- Usernames are unique only as far as the in-memory database allows. Two simultaneous requests could both pass the check. The unique index is already configured for a relational database.
- The AI wrote the README and this journey from the session record. The candidate checks the facts and the wording before submitting.
