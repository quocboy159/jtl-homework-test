# Mermaid diagrams that render on GitHub

GitHub renders a fenced block tagged `mermaid` in Markdown files, issues, pull requests, discussions and
wikis (docs.github.com, "Creating diagrams", checked 2026-11-30). GitHub does not publish its Mermaid
version; put `info` alone in a mermaid block on GitHub to see it. Write for the oldest version you
expect: everything below parses in both Mermaid 10.9.3 and 11.4.1 (rendered in a browser, Nov 2026).

## Generate the edges, then group them

`examples/project-graph.sh <solution>` prints every project and every `<ProjectReference>` as a
`flowchart LR`. It uses `dotnet msbuild -getItem:ProjectReference` (MSBuild 17.8+, .NET 8 SDK+), which
evaluates the project, so references added in `Directory.Build.props` or under a condition show up.
13 projects took about 2 seconds.

Then edit by hand for people:
- Group projects in a `subgraph` per module or layer. Keep project names as labels.
- Drop edges that add nothing (every project referencing `Common`, test projects) and say so under the diagram.
- Add the database as a cylinder `DB[("PostgreSQL")]` with dotted edges `-.->` from the projects that own a DbContext.
- Add runtime calls that are not references (HTTP, broker) as dotted labelled edges: `A -. "HTTP" .-> B`.
- Over about 25 nodes, draw modules as nodes and put the project list in the table instead.

## Syntax that works

```mermaid
flowchart LR
    Host["ModularMonolith.Host"]
    DB[("PostgreSQL: schemas shipments, stocks")]
    subgraph shipments_module ["Shipments module"]
        SF["Modules.Shipments.Features"]
        SI["Modules.Shipments.Infrastructure"]
    end
    Host --> SF
    SF --> SI
    SI -.-> DB
    SF -. "HTTP" .-> Billing["Billing API (external)"]
```

Rules:
- Short ids (`SF`, `TI`) and the real name in a quoted label: `SF["Modules.Shipments.Features"]`.
- Subgraph ids must differ from every node id. `subgraph Shipments` plus a node `Shipments` fails with
  "Setting Shipments as parent of Shipments would create a cycle".
- Quote any label with `( ) [ ] { } : ;` or spaces. Unquoted `A[Program.cs (host)]` is a parse error.
- Never use `end` as a node id; it closes the subgraph and the diagram fails to parse.
- Generics: `List<Shipment>` loses `<Shipment>` even inside quotes (read as HTML). Write
  `List#lt;Shipment#gt;`.
- Avoid the shape syntax `A@{ shape: cyl }`: it fails on Mermaid 10.9.3. Use `[( )]` for a database.
- No `click` links, no icons, no `%%{init}%%` themes: GitHub controls styling and light/dark mode.
- One diagram per concern. A flowchart for structure; a `sequenceDiagram` only if a trace needs it.

## Check before you commit

1. Paste the block into the Mermaid Live Editor (mermaid.live) or open the file's preview in your
   editor with a Mermaid extension. A parse error shows the line.
2. After pushing, open the file on GitHub. A broken diagram shows an error box instead of the picture.
3. `gh api markdown` does not help: it returns highlighted code, the diagram is rendered in the browser.
