# Detection commands (rules 1 to 7)

Run every command, in rule order, from the repository root. They find candidates; the judgement pass
decides which are real. Never skip a command because the previous one returned nothing.

Requirements and exit codes:
- ripgrep 14+ built with PCRE2: `rg --version` shows `+pcre2`. Without it the `-P` commands exit 2.
- Every rg command ends with a path (`.`). Without one, rg reads stdin when stdin is not a terminal
  (agent shells, CI), and the call hangs until it times out.
- Exit `1` = no match = pass. Exit `2` = broken pattern or path: fix the command and rerun. Never
  record a `2` as PASS.
- No ripgrep: `git grep -n -P --untracked -e '<pattern>' -- '*.cs' ':!**/Migrations/**'` accepts the
  same single-line patterns (`--untracked` adds new files). The multi-line recipes (D1c, D6, D7) need rg.

## Scope filters

Every `.cs` command below already carries them:

```bash
-g '*.cs' -g '!**/Migrations/**' -g '!*.g.cs' -g '!*.Designer.cs'
```

- rg skips `bin/` and `obj/` through `.gitignore`. If the repo doesn't ignore them, add
  `-g '!**/bin/**' -g '!**/obj/**'`.
- Write the globs inline. A `X='--glob ...'` variable is not split into words by zsh, and shell
  variables don't survive between tool calls anyway.

- `-g '!**/*Tests*/**'`: skip test projects for rules 1 and 3. Test methods break them by design.
- Repos with GraphQL resolvers (field names come from method names): add `-g '!**/GraphQL/**'` to D1b.
- Diff scope: run the sweep over the whole repo (`.`), then keep the hits in changed files. With a
  saved list (`mktemp`), pipe through `grep -F -f <list>`; otherwise filter by reading. Don't pass the
  changed files to rg as paths instead of `.`: explicit paths bypass the `-g` exclusions above.

## D1: async void, Async suffix, CancellationToken

```bash
# D1a: async void (everywhere, tests included)
rg -n -g '*.cs' -g '!**/Migrations/**' -g '!*.g.cs' -g '!*.Designer.cs' "\basync\s+void\b" .

# D1b: async method without the Async suffix
rg -P -n -g '*.cs' -g '!**/Migrations/**' -g '!*.g.cs' -g '!*.Designer.cs' -g '!**/*Tests*/**' -g '!**/*Endpoint*.cs' -g '!**/Program.cs' \
  "async\s+(?:Task|ValueTask)(?<g><(?:[^<>]++|(?&g))*>)?\s+(?!(?:\w*Async|Execute|Invoke|Handle|Main)\b)\w+\s*[(<]" .

# D1c: async method with no CancellationToken parameter (multi-line signatures)
rg -U -P -n -g '*.cs' -g '!**/Migrations/**' -g '!*.g.cs' -g '!*.Designer.cs' -g '!**/*Tests*/**' \
  "async\s+(?:Task|ValueTask)(?<g><(?:[^<>]++|(?&g))*>)?\s+\w+\s*\((?:(?!CancellationToken|\))[\s\S])*\)" .
```

The `(?<g>...)` group matches nested generics. Without it `Task<List<CarrierResponse>> GetCarriers(`
slips through both D1b and D1c.

## D2: IEnumerable return types

```bash
rg -P -n -g '*.cs' -g '!**/Migrations/**' -g '!*.g.cs' -g '!*.Designer.cs' "^\s*(?:public|internal|protected)\s+(?:static\s+)?(?:async\s+)?(?:Task<|ValueTask<)?IEnumerable<" .
```

Open each hit: if the body builds a `List<T>`, array or `ToList()` result, it is a finding.

## D3: boolean flag parameters

```bash
rg -P -n -g '*.cs' -g '!**/Migrations/**' -g '!*.g.cs' -g '!*.Designer.cs' -g '!**/*Tests*/**' "\b[A-Z]\w*\s*\((?:[^)]*,\s*)?bool\s+[a-z]\w*\s*[,)=]" .
```

Also search the call sites of each hit for a bare `true`/`false` argument; that is where the reader pays.

## D4: Manager, Helper, Utils names

```bash
rg -n -g '*.cs' -g '!**/Migrations/**' -g '!*.g.cs' -g '!*.Designer.cs' -e "\b(class|record|struct|interface)\s+\w*(Manager|Helper|Helpers|Utils|Util|Utility|Utilities)\b" .
```

## D5: #region

```bash
rg -n -g '*.cs' -g '!**/Migrations/**' -g '!*.g.cs' -g '!*.Designer.cs' "^\s*#region" .
```

## D6: single-implementation interfaces

Count the classes that implement each interface, not the files that mention it. A real
single-implementation interface is also mentioned by its consumers and by the DI registration, so a
"mentioned in 2 files or fewer" check misses it.

```bash
ifaces=$(mktemp)
# step 1: every interface declared (path:name); in diff scope keep the ones declared in changed files
rg -o -N -P -g '*.cs' -g '!**/Migrations/**' -g '!*.g.cs' -g '!*.Designer.cs' "\binterface\s+(I[A-Z]\w*)" -r '$1' . | sort -u > "$ifaces"

# step 2: count implementing classes across the whole repo, tests included
cut -d: -f2 "$ifaces" | sort -u | while read -r i; do
  n=$(rg -U -P -l -g '*.cs' -g '!**/Migrations/**' -g '!*.g.cs' -g '!*.Designer.cs' "\b(?:class|record|struct)\s+\w+(?<g><(?:[^<>]++|(?&g))*>)?(?:\([^)]*\))?\s*:[^{;]*\b$i\b" . | wc -l | tr -d ' ')
  if [ "$n" -le 1 ]; then
    echo "$n impl: $i | $(rg -o -I -N -P -g '*.cs' -g '!**/Migrations/**' -g '!*.g.cs' -g '!*.Designer.cs' "interface\s+$i\b[^{\n]*" . | head -1)"
  fi
done
rm -f "$ifaces"
```

Single-command variant (no loop, no temp file): run step 1 without the redirect, then for each
interface in scope run the step 2 `rg -U -P -l ... .` with its name and count the files listed.

The second column prints the declaration with its base list, so `: IHandler` and other
registration-marker interfaces are visible at a glance. `0 impl` means dead code or a generated
client (Refit, gRPC). `1 impl` is the rule 6 candidate.

## D7: inheritance chains three levels deep

```bash
edges=$(mktemp)
rg -U -P -o -I -N -g '*.cs' -g '!**/Migrations/**' -g '!*.g.cs' -g '!*.Designer.cs' -g '!**/*Tests*/**' \
  "\bclass\s+(\w+)(?<g><(?:[^<>]++|(?&g))*>)?(?:\([^)]*\))?\s*:\s*(\w+)" -r '$1 $3' . | sort -u > "$edges"

# a type that is both a child and a parent = a chain of three or more
comm -12 <(awk '{print $1}' "$edges" | sort -u) <(awk '{print $2}' "$edges" | sort -u)
rm -f "$edges"
```

- Single-command variant: run the `rg -U -P -o -I -N ... -r '$1 $3' .` line alone and read the
  "child parent" pairs; a name that appears on both sides is the middle of a chain.
- `-U` and `(?:\([^)]*\))?` make it match primary constructors and base lists on the next line
  (`internal sealed class Foo(\n IBar bar)\n : BaseFoo`).
- The capture is `$3` because the named generic group is group 2.
- The output includes interfaces as "parents" (`CreateCarrierHandler ICreateCarrierHandler`); only
  a class name in the `comm` output matters. Read the edge list too: one base class with fifteen
  one-override children is worth a note even at two levels.

## Known false positives

Drop these silently. Reporting correct code trains the reader to ignore the report.

**Rule 1, missing `Async` suffix**
- A method whose name a framework fixes: `IJob.Execute`, middleware `Invoke`/`InvokeAsync`,
  `IHostedService` and `BackgroundService` overrides, `DisposeAsync`, `Main`.
- A minimal API route delegate (`Handle` in `*Endpoint.cs`). The route names it, not the method.
- A GraphQL resolver, where the field name comes from the method name.
- Test methods.

**Rule 1, missing `CancellationToken`**
- A signature fixed by a framework or interface (middleware `InvokeAsync(HttpContext)` reads
  `context.RequestAborted`).
- Startup seeding and one-off console code that owns its own lifetime.
- A method with no I/O.

**Rule 2, `IEnumerable<T>` returns**
- An iterator with `yield return` (a real lazy stream), and `IAsyncEnumerable<T>` streaming.
- Parameters typed `IEnumerable<T>`. The rule is about return types.

**Rule 3, boolean parameters**
- Record and primary-constructor properties (data, not a switch).
- A parameter named after a domain fact where the call site reads well:
  `CreateCarrier(name, isActive: true)`.

**Rule 4, names**
- Framework types you don't own: `UserManager<T>`, `SignInManager<T>`, `RoleManager<T>`.

**Rule 6, single-implementation interfaces**
- An interface that extends the project's registration marker (`I<UseCase>Handler : IHandler`): it
  exists so reflection can register the handler.
- A marker interface with no members (`IEvent`, `IApiMarker`).
- A cross-module or cross-service contract in a `PublicApi`/`Contracts` project.
- A Domain or Application abstraction implemented in Infrastructure (dependency inversion across
  projects), e.g. an authorization or email service.
- An interface with a decorator (two implementations: `StockModuleApi` and `TracedStockModuleApi`).
- A generated client (Refit, gRPC): zero implementations by design.
- A test substitutes it (`Substitute.For<IFoo>()`, `new Mock<IFoo>()`): say "kept for a test double"
  only if that test exists.

**Rule 7, inheritance**
- Framework bases: `AbstractValidator<T>`, `DbContext`, `Exception`, `BackgroundService`,
  `ControllerBase`, `WebApplicationFactory<T>`. Count only the levels you own.

**Any rule**
- A rule returning 200 rows found a bad pattern, not 200 problems. Narrow the glob and rerun.
