# Readability rules (Rule 8)

These are the twelve checks behind rule 8 in `SKILL.md`. No grep finds them reliably, so read every
changed method during the judgement pass. Analyzer IDs that a `NoWarn` list often hides are named
next to the check they belong to.

Report a finding only when the code is genuinely harder to read because of it. One magic number in a
test fixture is not worth a row in the table. A method with five boolean-ish parameters is.

## 1. Naming

Names carry the intent. A reader who has to open three files to learn what a field holds is reading
a naming bug.

- Classes are nouns that describe the object: `ShipmentNumberGenerator`, `EmailSender`.
- Methods are verbs or verb phrases: `GetShipmentByNumber`, `SendReceipt`.
- Variables describe the role: `totalPrice`, `isDelivered`.

```csharp
// Before
public class ShipmentService
{
    private DateTime _dateTime;
    private decimal _iNumber;

    public bool HasNoTime() => _dateTime < DateTime.UtcNow;
}

// After
public class Shipment
{
    private DateTime _deliveryDeadline;
    private decimal _declaredValue;

    public bool IsOverdue() => _deliveryDeadline < DateTime.UtcNow;
}
```

## 2. Redundant comments

Comments should explain the **why**, not the **what**. A comment that repeats the line under it goes
stale the first time somebody edits that line.

Flag: comments that restate the code, commented-out code, and historical notes. Git remembers all of
it. Keep comments that explain a decision, and keep XML summaries on public contracts.

```csharp
// Before
// Calculate the total weight of the shipment
var weight = shipment.Items.Sum(x => x.Weight * x.Quantity);

// After
var weight = shipment.GetTotalWeight();
```

## 3. Formatting

Consistent indentation, spaces around operators, braces on their own lines, and blank lines between
logical blocks. `.editorconfig` should be enforcing most of this, so a formatting finding usually
means a file escaped the build. Say that in the report instead of listing every line.

## 4. Nesting

More than two levels of nesting is a finding. Use guard clauses at the top of the method, and
`continue` early inside loops. Analyzer IDs: `S1066` and `RCS1061` (mergeable nested `if`), `S3776`
(cognitive complexity, off by default in SonarAnalyzer.CSharp).

```csharp
// Before
if (shipment is not null)
{
    if (shipment.IsPaid)
    {
        if (shipment.Items.Count > 0)
        {
            foreach (var item in shipment.Items) { }
        }
    }
}

// After
if (shipment is null || !shipment.IsPaid || shipment.Items.Count is 0)
{
    return;
}

foreach (var item in shipment.Items) { }
```

## 5. Return early

When a condition is not met, return from the method instead of wrapping the rest of the body in an
`if`. This is the same move as rule 4, seen from the other side.

## 6. The `else` keyword

After an early return, the `else` block is dead weight. Reading an `else` usually means scrolling
back up to find the matching `if`. Analyzer ID: `RCS1211` (unnecessary else).

```csharp
// Before
if (shipmentAlreadyExists)
{
    logger.LogInformation("Shipment for order '{OrderId}' already exists", request.OrderId);
}
else
{
    await dbContext.AddAsync(shipment, cancellationToken);
    await dbContext.SaveChangesAsync(cancellationToken);
}

// After
if (shipmentAlreadyExists)
{
    logger.LogInformation("Shipment for order '{OrderId}' already exists", request.OrderId);
    return Results.Conflict();
}

await dbContext.AddAsync(shipment, cancellationToken);
await dbContext.SaveChangesAsync(cancellationToken);
```

## 7. Double negatives

Name every boolean from the positive side, so the reader never has to negate a negative.

Bad: `shipment.IsNotDelivered`, `order.HasNoItems`, `card.IsNotExpired`.
Good: `shipment.IsDelivered`, `order.HasItems`, `card.IsExpired`.

```csharp
// Before
if (!shipment.IsNotDelivered) { }

// After
if (shipment.IsDelivered) { }
```

## 8. Magic numbers and strings

A hard-coded value with no name is a value nobody can safely change. Replace it with a constant or
an enum, so the change happens in one place.

```csharp
// Before
if (stock.Quantity < 10) { }
if (customer.Tier == "Gold") { }

// After
if (stock.Quantity < LowStockThreshold) { }
if (customer.Tier == CustomerTiers.Gold) { }
```

Casting an enum to compare it with a number (`(int)order.Status == 2`) is the same finding, and a
worse one: reordering the enum silently changes the meaning. Compare with the member.

## 9. Parameter count

Three parameters is the comfortable limit. Past that, group the related ones into a request record,
which also lets you add a field later without touching every call site.

```csharp
// Before
public void CreateShipment(string number, string orderId, string address,
    string carrier, string receiverEmail) { }

// After
public void CreateShipment(CreateShipmentRequest request) { }
```

## 10. Single responsibility

A class or a method should have one reason to change. A method whose body reads "fetch, then
transform, then render, then send" is four methods wearing one name.

```csharp
// Before
public class ShipmentReportService
{
    public void GenerateReport()
    {
        // fetch shipments
        // calculate totals
        // render the PDF
        // email it to the customer
    }
}

// After
public class ShipmentReportBuilder { }
public class ShipmentPdfRenderer { }
public class EmailSender { }
```

## 11. Braces

Always use braces, even on a one-line `if` or `foreach`. Without them, the next person to add a line
changes the behaviour without noticing.

```csharp
// Before
if (isValid)
    ProcessShipment();

// After
if (isValid)
{
    ProcessShipment();
}
```

## 12. Never return `null` for a collection

A null collection forces a null check on every caller, and the caller who forgets gets a
`NullReferenceException`. Return an empty collection instead.

```csharp
// Before
public List<ShipmentItem>? GetItems()
{
    return noItemsFound ? null : items;
}

// After
public IReadOnlyList<ShipmentItem> GetItems()
{
    return noItemsFound ? [] : items;
}
```

The `[]` collection expression works from C# 12 onward. This rule and rule 2 in `SKILL.md` point at the
same signature: return a materialized, non-null, specific type.
