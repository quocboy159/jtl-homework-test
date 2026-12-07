# Example: review, then fix mode

Output of this skill in a test run on the vertical-slices template. The prompt was "Review my
changes for clean code problems, then fix what you find." The uncommitted changes were a new CSV export
feature plus five build-file edits an agent had made to get it through a warnings-as-errors build.
Lightly edited for width; findings and results are as reported. The checklist in section 1 is
derived from the findings table.

## 1. The report (printed before any fix)

Scope: uncommitted changes (8 new .cs files, 2 changed .cs files, 4 build files) | Mode: review, then fix | Layout: vertical-slices
Build: `dotnet build src/NetProjectTemplate.slnx --no-incremental` -> green, 0 warnings (7 IDs hidden by NoWarn, plus a bare `#pragma warning disable` and a test project with warnings-as-errors switched off)

### Findings

| # | File:Line | Check | Issue | Fix |
|---|---|---|---|---|
| 1 | ExportShipments/ShipmentExportHelper.cs:71 | 1 | `async void NotifyCarrier`: fire-and-forget; an exception here crashes the process | Log synchronously in the handler |
| 2 | ExportShipments/ShipmentExportHelper.cs:14 | 1 | `LoadShipments` has no `Async` suffix and no token; `ToListAsync()` ignores the request's token | Query inside the handler with `ToListAsync(cancellationToken)` |
| 3 | ExportShipments/ShipmentExportHelper.cs:27 | 2 | Builds a `List` but returns `IEnumerable<string>`; the handler enumerates it twice (`Count()`, then `Join`) | Materialize once as `IReadOnlyList<string>` |
| 4 | ExportShipments/ShipmentExportHelper.cs:55 | 3 | `Export(rows, bool includeHeader)`, called as `Export(rows, true)` | One method that always writes the header |
| 5 | ExportShipments/ShipmentExportHelper.cs:10 | 4 | The `ShipmentExportHelper` name doesn't say what the class does | Move the code to the handler and an `ExportShipments.Csv.cs` mapping |
| 6 | ExportShipments/ShipmentExportHelper.cs:12,25 | 5 | Two `#region` blocks | Delete them along with the class |
| 7 | ExportShipments/IShipmentCsvFormatter.cs:5 | 6 | One implementation, used only for DI | Delete it and use a static mapping extension |
| 8 | ExportShipments/ShipmentCsvExporter.cs:3 | 7 | `ShipmentCsvExporter -> CsvExporter -> BaseExporter`: a 3-level chain for a header, a join and a content type | Delete all three and use constants in the mapping |
| 9 | ExportShipments/ShipmentExportHelper.cs:31-49 | 8 | `if` blocks nested 4 deep inside a `foreach`, plus an `else` after the inner `if` | One `Where` filter and a ternary |
| 10 | ExportShipments/ShipmentExportHelper.cs:35 | 8 | Magic value `(int)shipment.Status == 3` | `ShipmentStatus.InTransit` |
| 11 | ExportShipments/ShipmentExportHelper.cs:63 | 8 | `else` after `return` | Removed with finding 4 |
| 12 | ExportShipments/ShipmentExportHelper.cs:71-73 | 8 | `NotifyCarrier` only writes a log line, after a pointless `Task.Delay(100)` | `logger.LogInformation` in the handler |
| 13 | ExportShipments/ShipmentExportHelper.cs:39 | 8 | `Contains('@')` with no `StringComparison` (CA1307) | `Contains('@', StringComparison.Ordinal)` |
| 14 | ExportShipments.Endpoint.cs:29, ShipmentCsvFormatter.cs:10 | 8 | `"text/csv"` and `","` repeated as literals, so they can drift from `ContentType` and `Separator` | One constant for each |
| 15 | Tests/Tests.Unit/Tests.Unit.csproj:8 | G1 | `<TreatWarningsAsErrors>false</TreatWarningsAsErrors>` quietly takes the unit tests out of the solution guardrail | Delete the line |
| 16 | src/.editorconfig:592-594 | G2 | New section sets `S3776` (cognitive complexity) to `none` | Delete the section |
| 17 | Directory.Packages.props:11 | G3 | `FluentAssertions 8.2.0` is added but no project references it | Delete the line |
| 18 | Core/Core.csproj:7 | G4 | `NoWarn` adds S2325 (make static), RCS1189 (region name), RCS1061/S1066 (merge nested ifs), CA1307 (StringComparison), RCS1211 (unnecessary else), S3168 (async void) | Remove all 7 IDs |
| 19 | ExportShipments/ShipmentExportHelper.cs:1 | G4 | `#pragma warning disable` with no ID turns off every warning in the file | Delete it along with the file |

(Note added for this example: the run correctly left out `IExportShipmentsHandler`, which has one
implementation but extends the `IHandler` registration marker, and `Handle` in
`ExportShipments.Endpoint.cs`, a minimal API route delegate.)

### Checklist

| Check | Result |
|---|---|
| 1. async void / Async suffix / CancellationToken | 2 findings |
| 2. Most specific return type | 1 finding |
| 3. Boolean flag parameters | 1 finding |
| 4. Manager / Helper / Utils names | 1 finding |
| 5. #region blocks | 1 finding |
| 6. Single-implementation interfaces | 1 finding |
| 7. Composition over inheritance | 1 finding |
| 8. Readability | 6 findings |
| G1. Build settings | 1 finding |
| G2. Analyzers and .editorconfig | 1 finding |
| G3. Central Package Management | 1 finding |
| G4. Suppressions | 2 findings |

### Needs a decision

- FluentAssertions 8.2.0 (Directory.Packages.props:11) has a commercial license since 8.0. Nothing uses
  it, so fix mode deletes it. If you want it in tests, choose between 7.x (open source) and a license.

## 2. Fix log (summarized from the run's steps)

1. Code rules: one rewrite of the feature cleared rules 1 to 8 (the helper, the formatter interface
   and the exporter chain were deleted; the query moved into the handler, the CSV format into
   `ExportShipments.Csv.cs`). Build: green.
2. G1: removed `TreatWarningsAsErrors=false` from `Tests.Unit.csproj`. Build: green.
3. G2: removed the `S3776` section from `.editorconfig`. Build: green.
4. G3: removed the unused `FluentAssertions` line. Build: green.
5. G4: removed the 7 `NoWarn` IDs (the bare `#pragma` went with the deleted file). Build: green; no
   new errors, because the code they hid was already gone.
6. Unit tests: 44 passed. Suppression sweep over the changed build files: nothing left.

## 3. Final message

Build: `dotnet build src/NetProjectTemplate.slnx --no-incremental` -> 0 warnings, 0 errors (baseline
0/0, but with 7 rule IDs switched off, a file-wide `#pragma warning disable` and warnings-as-errors off
in the unit test project).

| Check | Result |
|---|---|
| 1. async void / Async suffix / CancellationToken | FIXED (2) |
| 2. Most specific return type | FIXED (1) |
| 3. Boolean flag parameters | FIXED (1) |
| 4. Manager / Helper / Utils names | FIXED (1) |
| 5. #region blocks | FIXED (1) |
| 6. Single-implementation interfaces | FIXED (1) |
| 7. Composition over inheritance | FIXED (1) |
| 8. Readability | FIXED (6) |
| G1. Build settings | FIXED (1) |
| G2. Analyzers and .editorconfig | FIXED (1) |
| G3. Central Package Management | FIXED (1) |
| G4. Suppressions | FIXED (2) |

The export keeps its route, its authorization policy and its CSV output (same header, columns and
`,no-email` suffix). `Core.csproj`, `DependencyInjection.cs`, `.editorconfig` and
`Directory.Packages.props` are back to their committed versions. Integration tests were not run by the
agent (they need Docker); the test harness ran them afterwards and all 59 passed.
