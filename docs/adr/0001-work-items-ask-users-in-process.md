# 0001. WorkItems asks Users through an in-process call, not through events

**Status:** Accepted (the facts below were confirmed by the human in the plan, decisions 1 and 3)
**Date:** 2026-12-07

## Context

- Both modules run in one process, the `WorkItemTracker.Host`. There is no message broker, and the brief does not ask for one.
- The code has two edges between the modules. Both go from WorkItems to Users, and both use `IUsersModuleApi.UserExistsAsync` in `WorkItemTracker.Users.PublicApi`:

| Caller | Callee | Why | What the caller does with the answer |
|---|---|---|---|
| `CreateWorkItemCommandHandler` | `IUsersModuleApi.UserExistsAsync` | The assignee must be an existing user (plan, decision 1). | Saves the work item, or returns 404 and saves nothing. |
| `GetWorkItemsByAssigneeQueryHandler` | `IUsersModuleApi.UserExistsAsync` | An unknown user must give 404, not an empty list (plan, decision 3). | Returns the list, or 404. |

- There is no edge from Users to WorkItems. Users can be neither renamed nor deleted, so WorkItems never needs to react to a change in Users.
- Dual writes (save, then publish a message): none. No handler publishes anything.
- Volume: a take-home service with one client at a time. Both edges are one indexed lookup per request.

## Options considered

| Option | Caller waits | Coupling when Users fails | Consistency | Standing cost |
|---|---|---|---|---|
| In-process call through `IUsersModuleApi` | Yes, for one lookup in memory | None: same process, so Users cannot be down while WorkItems is up | The answer is current | Lowest |
| WorkItems keeps a local copy of user identifiers, filled by a `UserCreated` event | No | None | Eventual: a user created a moment ago may be rejected as unknown | An event publisher, a handler, a second store, a test that the same event delivered twice changes nothing |
| Network call (if the modules became separate services) | Yes | Availability multiplies, needs a timeout and a circuit breaker | Current | Timeouts, retries, a breaker |

## Decision

| Edge | Ruling | Contract | Transport | Budget | Deciding question | Owner |
|---|---|---|---|---|---|---|
| Create work item → does the user exist? | Synchronous | Query on the public application programming interface of Users | In-process method call | No staleness allowed: the client must be able to create a user and assign work to it at once | Is a user blocked? Yes: the answer decides between 201 and 404. | Users module |
| List work items → does the user exist? | Synchronous | The same query | In-process method call | No staleness allowed | Is a user blocked? Yes: the answer decides between 200 and 404. | Users module |

Callee-down test: "Users is down for 10 minutes: fail, wait, or carry on?" In one process this cannot happen without WorkItems being down too. If the modules were split, the right answer is "fail": a work item for an unknown user would be wrong.

## Consequences

Positive:
- The rule "the assignee must exist" holds the moment a request is answered, with no delay and no extra infrastructure.
- WorkItems depends only on one interface with plain types (`Guid`, `bool`). It never sees the Users domain, database context or entities. Architecture tests enforce this.
- `IUsersModuleApi` is the single place to change if Users becomes a separate service.

Negative:
- WorkItems cannot answer either request without Users. That is acceptable in one process.
- Checking first and then saving has a small window: a user deleted between the check and the save would leave a work item without a user. It cannot happen today, because users cannot be deleted.

## Revisit when

- Users can be deleted or renamed. WorkItems must then react, for example to a `UserDeleted` event. That event needs an outbox, so the change in Users and the message are saved together, and a handler that does nothing when the same event arrives twice.
- The modules are split into separate services. The call then becomes a network call with a timeout and a circuit breaker, or a local copy of user identifiers with a stated staleness budget.
- Another module needs to react when a user is created. That is a fan-out, which suits an in-process event.
