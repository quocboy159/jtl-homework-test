# Consistency: how fresh each piece of data must be

Load this when you answer interview question 2 ("what does a stale answer cost?") or when an option
relies on replicas, caches or projections.

Freshness is a per-data-type decision, not one setting for the whole system. A stock count and a
carrier rating don't need the same guarantee. Treat them the same and you either overpay for the
ratings or underprotect the stock.

## The models

| Model | What you are promised | Typical data |
|---|---|---|
| Strong (linearizable) | Every read sees the latest committed write | Payments, balances, stock counts, seat or slot booking |
| Read-after-write | A user always sees their own last write | "My listing", "my order" right after saving |
| Monotonic reads | Once you saw a value, you never see an older one | Feeds, order status pages |
| Causal | If A caused B, everyone sees A before B | Comment threads, chat |
| Eventual | Copies converge given time | Search results, counters, ratings, analytics |

What breaks each one in practice:

- Reading from a replica right after a write breaks read-after-write. Route "my data" reads to the
  primary, or read from the write result.
- A cache with a TTL is eventual by definition. Its staleness is bounded by the TTL plus eviction.
- A search index fed by an outbox or CDC lags by the feed delay. Show search results as eventual and
  load the detail page from the system of record.

## Per data type, in a typical Orders / Stocks / Shipments system

| Data | Cost of a stale answer | Needs | Lives in |
|---|---|---|---|
| Payment state, refunds | Money and trust | Strong, atomic with the order | System of record, same transaction |
| Stock reservation | Overselling | Strong, atomic with the order | System of record, same transaction |
| Order and its lines | Wrong fulfilment | Strong | System of record |
| Shipment tracking events | A late status update | Eventual is fine, append-only | System of record (partitioned table) |
| Search results and facets | A listing shows a few seconds late | Eventual | Projection (index or search engine) |
| Counters, ratings, view counts | Nothing | Eventual | Projection or cache |

Rule: the data whose writes must succeed or fail together is the data that must share one store and
one transaction. That usually decides the system of record before any product is named.

## CAP and PACELC in one minute

- CAP's "pick two of three" is misleading. Networks fail, so partition tolerance is not optional. During
  a partition you choose: keep accepting writes and risk divergence (AP), or refuse them to stay correct
  (CP).
- PACELC is the everyday version: if Partition, Availability or Consistency; Else, Latency or
  Consistency. When the network is healthy, every synchronous replica or quorum write trades latency
  for consistency: a few milliseconds inside a region, tens to hundreds across regions.
- Most systems use both: CP for payments, orders and auth; AP for catalog, recommendations and activity.

## The 4 questions for one piece of data

1. **What does stale data cost?** An old balance leads to a bad decision; an old like count leads to nothing.
2. **What does downtime cost?** If 30 seconds unavailable costs real sales, lean towards availability.
3. **Can you reconcile later?** Merging two carts is easy; merging two conflicting payments is not.
4. **How long do partitions last?** Short ones favor CP; long multi-region ones favor AP.

## Mapping to engines

- One relational primary gives strong consistency and multi-row transactions for free. That is why the
  default keeps money, stock and orders together in it.
- MongoDB and RavenDB give atomic single-document writes and multi-document transactions; model so the
  hot invariants fit in one document.
- Cosmos DB offers five consistency levels; stronger levels cost more RU and latency, and multi-region
  strong consistency has extra limits. Pick the level per container on purpose.
- Redis and search engines are eventual projections. Never the source of truth for strong data.
