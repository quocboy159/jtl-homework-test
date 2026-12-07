# GraphQL with Hot Chocolate: when it pays

The setup is adapted from a Hot Chocolate 15.1.5 sample (net9.0, May 2025). Hot Chocolate 16 is the
current major (16.7.5, checked Nov 2026): every API name in this file was compiled on net10.0 against
16.7.5, and the security defaults below were measured on it. Re-check them when you upgrade.

## When it pays

- 2+ client apps need different fields of the same connected data (a web app shows rich detail, a
  mobile app needs 5 fields over a slow network).
- Screens make 3+ REST calls to draw one view, and a screen-shaped endpoint per screen would be too many.
- Admin or back-office screens need rich filtering, sorting and paging over many fields.

## When it doesn't

- One SPA doing CRUD. REST plus one screen-shaped endpoint is cheaper.
- A public API for third parties who want HTTP caching, OpenAPI and `curl`.
- Server push only. GraphQL subscriptions run over WebSockets and need the same scale-out work as
  SignalR; SSE is simpler for one-way updates.
- Two clients and a handful of screens: a backend-for-frontend (one set of REST endpoints per client)
  is often enough and keeps HTTP caching.

What it costs: schema governance (breaking changes are now field removals), query cost limits, N+1
queries in nested resolvers (DataLoaders batch them), no GET/CDN caching by default (queries are
POSTs), field errors inside a 200 response (monitoring by status code misses them), and a team that
knows the tooling.

OData is not an option in this skill. For rich admin filtering, Hot Chocolate's filtering, sorting and
projections cover the same need with more flexibility.

## Setup

```csharp
[assembly: Module("ShipmentTypes")]   // HotChocolate.Types.Analyzers generates AddShipmentTypes()

builder.Services
    .AddGraphQLServer()
    .AddQueryType()
    .AddShipmentTypes()
    .AddFiltering()
    .AddSorting()
    .AddProjections()
    .AddQueryContext()
    .AddPagingArguments()
    .AddMaxExecutionDepthRule(10)
    .ModifyPagingOptions(options => options.MaxPageSize = 100);

app.MapGraphQL();
```

Packages: `HotChocolate.AspNetCore`, `HotChocolate.Data`, `HotChocolate.Data.EntityFramework`
(`ToPageAsync`), `HotChocolate.Types.Analyzers`.

## Keep resolvers thin

Returning `IQueryable<T>` straight from the `DbContext` works for a demo. In production, keep the GraphQL
layer thin and let a handler or service own the query. `QueryContext<T>` carries the selection, filter
and sort from the request into that code. Compiled and run on 16.7.5 against EF Core (a filtered,
sorted page came back):

```csharp
[QueryType]
public static class ShipmentQueries
{
    [UsePaging(MaxPageSize = 100)]
    [UseFiltering]
    [UseSorting]
    public static async Task<Connection<ShipmentRow>> GetShipments(
        PagingArguments pagingArguments,
        QueryContext<ShipmentRow> query,
        ShipmentReader reader,
        CancellationToken cancellationToken)
        => await reader.GetShipmentsAsync(pagingArguments, query, cancellationToken).ToConnectionAsync();
}

// ShipmentReader: the handler or service that owns the query
=> await dbContext.Shipments
    .AsNoTracking()
    .OrderByDescending(x => x.CreatedAt)
    .ThenBy(x => x.Id)
    .With(query)
    .ToPageAsync(pagingArguments, cancellationToken);
```

Version notes (checked Nov 2026):
- The 15.1.5 sample put `[UseProjection]` on a `QueryContext<T>` resolver. On 16.x the analyzer
  rejects that with `HC0099`: `QueryContext<T>` already carries the selection.
- The 15.1.5 sample used `OffsetPagingArguments` with `ApplyOffsetPaginationAsync`. Its committed
  schema shows a required `pagingArguments: OffsetPagingArgumentsInput!` argument next to `skip` and
  `take`, and 16.7.5 does the same. Use cursor paging (`PagingArguments`, `ToPageAsync`) as above, or
  check the generated schema before you ship offset paging.
- Order by a unique key last (`ThenBy(x => x.Id)`) so cursors are stable.

Rules:
- Business rules stay in handlers and the domain. Resolvers map arguments and call them.
- Filter by the current user inside the handler, not in the client's `where` argument. Authorization on
  every field that returns user data; run `/security-review` once it is built.

## Security defaults (measured on 16.7.5, Nov 2026)

- Introspection is blocked outside the Development environment (error `HC0046`). The 15.1.5 sample
  turned it off explicitly with `.DisableIntrospection(builder.Environment.IsProduction())`. Keep it
  off in production on every version.
- Cost limits are enforced by default: `MaxFieldCost` 1000, `MaxTypeCost` 10000
  (`ModifyCostOptions`). Don't raise or disable them to make one slow query pass; fix the query.
- Add a depth limit (`AddMaxExecutionDepthRule`) and a `MaxPageSize` on every list.

## Hot Chocolate and EF Core

- Hot Chocolate can run sibling resolvers in parallel, but a `DbContext` allows one operation at a
  time. With an injected `DbContext`, the resolvers of one request run one after another; don't promise
  a parallel speed-up. Check your version's EF Core integration docs before you change the
  `DbContext` registration.
- Nested lists per parent item cause N+1 queries. Use projections or DataLoaders.

## Schema in git

Write the schema to a file at startup and commit it, so every schema change shows up in review:

```csharp
var executor = await app.Services.GetRequestExecutorAsync();
await File.WriteAllTextAsync("schema.graphql", executor.Schema.ToString());
```
