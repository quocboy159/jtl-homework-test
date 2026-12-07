# Document modeling: embed or reference

Load this when a document database (MongoDB, RavenDB, Cosmos DB) wins, or when you put nested data in a
PostgreSQL `jsonb` / SQL Server JSON column. Put the modeling plan in the ADR Consequences so the team
doesn't model the documents like SQL tables.

## Model by query, not by entity

In SQL you design tables first and write queries later. In a document database you do the opposite:
write down the top 5 queries, then shape documents that answer each one in one read.

No foreign keys, no cascade deletes, no joins in a normal query. Delete a parent and its children stay
behind. The model has to carry what the schema used to enforce.

## Two tools: embed and reference

| Embed when | Reference when |
|---|---|
| Both are read together almost every time | The child is often read on its own |
| The list has a known upper limit | The list can grow without limit |
| The child changes with the parent | The child changes on its own schedule |
| The child belongs to one parent | Many parents share the child |
| The data is small | The data is large |

Hard limit: a MongoDB document can't exceed **16 MB**. A list that can outgrow it is never embedded.
A good model embeds some things and references others; don't apply one style everywhere.

## One-to-one: embed by default

A shipment's delivery address belongs to that shipment and is read with it:

```json
{ "number": "12345678", "status": "Dispatched",
  "address": { "street": "Main St 15", "city": "Warsaw", "zip": "00-001" } }
```

Split it out only for a large field read rarely (a scanned delivery slip: blob storage, URL in the
document) or a field with different access or retention rules (tax ids, personal data).

## One-to-many: three sizes

- **One-to-few: embed the array.** A shipment's 5-20 items, always shown with it. Append with `$push`
  on the server; children need no ids if nothing else points at them.
- **One-to-many: reference from the child.** A customer's orders grow for years and are searched on
  their own. `Order.CustomerId` sits on the many side; the customer document stays the same size.
  Index the reference (`CustomerId`, `CreatedAtUtc desc`); a reference without an index is a full scan.
- **One-to-zillions: own collection, never an array.** Tracking events per shipment. Keep the last few
  on the parent if the screen needs them (subset pattern, trimmed with `$slice`), the full history in
  its own collection. Bucket documents (one per shipment per day) only for real time-series load.

## Many-to-many: extended reference

An order holds many products; a product appears in many orders. Store the link on the side you query
from and copy the few fields you display:

```json
{ "number": "ORD-9931", "customerId": "b1f0e4a2-...",
  "lines": [ { "productId": "7a21c9d4-...", "name": "Laptop", "price": 1299.00, "quantity": 1 } ] }
```

Ask per copied field: snapshot or live value? The price paid and the name on the invoice are snapshots
and must not change. Current stock is live and is read from its owner.

Use a real link collection only when both sides are large and queried from both directions, or when
the link carries its own data (a discount for this product in this order).

## Reading related data without joins

1. **Two queries, batched** (default): load the orders, collect the product ids, load those products in
   one `$in` query. Never one query per order (N+1).
2. **`$lookup` in an aggregation**: a server-side left outer join, run per input document. Needs an
   index on the joined field. Fine for reports and admin screens, not the hottest read path.
3. **No second read**: the extended reference already carries the display fields.

Joining three collections on every page load means the model is wrong, not the query.

## Keeping copies correct

Pick per field:

- **Accept staleness** when a stale copy costs nothing (an old product name on an old order).
- **One transaction** when both copies must agree: MongoDB multi-document transactions (replica set
  required). Use the callback API (`WithTransactionAsync`), pass the session to every write, and keep
  side effects (cache eviction, logging, HTTP calls) outside the callback because it can be replayed.
- **Propagate in the background** for large fan-out: write the owner first, then update copies from a
  change stream or an outbox.

Same two rules as everywhere: one system of record per fact, and never two independent writes.

## 4 mistakes that break document models

1. **Unbounded embedded arrays.** Comments, events, logs and audit trails hit 16 MB eventually and slow
   every write long before that. If you don't know the maximum size, don't embed.
2. **Modeling by entity instead of by query.** Draw the screens' queries first.
3. **Referencing everything and joining in C#.** The SQL model on a document store: no engine joins, no
   constraints and no single-read advantage. Embed what is small, bounded and read together.
4. **Updating copies with two independent writes.** A crash between them leaves data wrong silently.

## The same rules elsewhere

- **PostgreSQL `jsonb` / SQL Server JSON:** embed small bounded data that varies per row (category
  attributes, carrier-specific fields) in a JSON column; keep anything you join on, report on or
  enforce as real columns with foreign keys. Index the JSON paths you filter on (GIN in PostgreSQL),
  and promote the hottest 3-5 filters to real columns.
- **Cosmos DB:** a document model close to MongoDB's plus the partition key. Data that shares a
  partition key is cheap to read and write together; cross-partition queries cost more RU.
- **DynamoDB:** single-table design; keys carry the relationships; every access pattern is planned
  before the table exists.
- **Cassandra:** one table per query, the same data written to several tables. Duplication is the design.
