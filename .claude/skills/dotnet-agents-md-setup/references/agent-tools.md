# How each agent loads instruction files (checked Nov 2026)

Tool behavior changes every few months. Re-check the source page before you rely on a detail, and
keep the "checked" date when you copy a fact.

## Claude Code

Source: Claude Code docs, "How Claude remembers your project" (code.claude.com/docs/en/memory).

- Reads `CLAUDE.md` and `.claude/CLAUDE.md` from the working directory and every directory above it at
  session start; `CLAUDE.local.md` (personal, gitignored) loads after them.
- `CLAUDE.md` files in subdirectories load on demand, when Claude reads or edits a file in that folder.
- Reads `AGENTS.md` directly since v2.1.277, by default only when there is no `CLAUDE.md`,
  `.claude/CLAUDE.md` or `CLAUDE.local.md` in the working directory or above. If one exists, Claude
  reads the CLAUDE.md files only. Your `~/.claude/CLAUDE.md` and `.claude/rules/` don't count for this check.
- Some sessions can't read `AGENTS.md` directly: older versions, the built-in AGENTS.md plugin disabled,
  sometimes the first session after an upgrade. The `/config` setting "Project instructions" can change
  the default (for example to read both files).
- `@path` imports: relative to the file that contains them, up to four hops deep. Import parsing skips
  code spans and fenced code blocks, so `` `@AGENTS.md` `` in backticks is plain text.
- A `CLAUDE.md` containing `@AGENTS.md` never makes Claude read AGENTS.md twice, whatever the setting.
- A `CLAUDE.md` that only says "read AGENTS.md" in words: Claude sees AGENTS.md only if it decides to open it.
- Symlink `CLAUDE.md -> AGENTS.md` also works, but breaks on Windows clones without `core.symlinks`, and
  Claude's edit tools refuse to write through the link. Prefer the import for .NET teams on Windows.
- The docs target under 200 lines per CLAUDE.md. Imports don't reduce context cost: imported files load
  with the file that imports them. This skill keeps AGENTS.md under 100 lines because CLAUDE.md, rules
  and skills descriptions share the same context.
- `/init` reads `.cursor/rules/`, `.cursorrules` and `.github/copilot-instructions.md` and folds them into
  the CLAUDE.md it generates. Check what it copied.
- Skills: `.claude/skills/<name>/SKILL.md` in the repo, shared through git.

What to write: `AGENTS.md` with the facts, `CLAUDE.md` with `@AGENTS.md` on the first line and only
Claude-specific lines under it.

## Codex (OpenAI)

Source: Codex docs, "AGENTS.md" (developers.openai.com/codex/guides/agents-md, redirects to the current page).

- Global: `~/.codex/AGENTS.override.md`, else `~/.codex/AGENTS.md` (`CODEX_HOME` changes the folder).
- Project: walks from the project root (usually the git root) down to the working directory. In each
  directory it takes at most one file: `AGENTS.override.md`, else `AGENTS.md`, else a configured
  fallback name (`project_doc_fallback_filenames`).
- Files are concatenated root first, so a nested file later in the prompt overrides the root.
- Stops adding files at `project_doc_max_bytes`, 32 KiB by default. Empty files are skipped.
- Codex does not read `CLAUDE.md` unless you list it as a fallback name.

What to write: `AGENTS.md`. Nested `AGENTS.md` only where a module's rules differ.

## GitHub Copilot

Sources: GitHub docs, "Support for different types of custom instructions"
(docs.github.com/en/copilot/reference/custom-instructions-support) and "Adding repository custom
instructions"; VS Code docs, "Custom instructions reference".

| Surface | `.github/copilot-instructions.md` | `.github/instructions/*.instructions.md` | `AGENTS.md` |
|---|---|---|---|
| Copilot cloud agent (GitHub.com, VS Code, JetBrains, Eclipse, Xcode) | yes | yes | yes (also `CLAUDE.md`, `GEMINI.md`) |
| Copilot code review on GitHub.com | yes | yes | yes |
| Copilot CLI | yes | yes | yes |
| VS Code Copilot Chat | yes | yes | yes, root `AGENTS.md` (setting `chat.useAgentsMdFile`; nested files need `chat.useNestedAgentsMdFiles`, experimental) |
| Visual Studio Copilot Chat | yes | yes | **no** |
| JetBrains Copilot Chat | yes | yes | **no** |
| Copilot Chat on GitHub.com | yes | no | no |

- With several `AGENTS.md` files, the nearest one in the directory tree wins.
- Copilot combines applicable instruction files without a fixed precedence. Contradictions between
  `copilot-instructions.md` and `AGENTS.md` make the answer random. Keep one source.
- A Markdown link inside an instructions file doesn't guarantee the linked content reaches the model.

What to write: nothing extra for teams on VS Code, the CLI or the cloud agent. For teams using Copilot
Chat in Visual Studio or JetBrains, `.github/copilot-instructions.md` as a copy of AGENTS.md, first line:
`<!-- Copy of AGENTS.md. Edit AGENTS.md, then copy it here. -->`.

## Cursor

Source: Cursor docs, "Rules" (cursor.com/docs/context/rules).

- Reads `AGENTS.md` in the project root and in subdirectories. A nested file applies when working with
  files in that directory, combined with its parents; the more specific one wins.
- Project rules live in `.cursor/rules/*.mdc` (with metadata). A plain `.md` file in `.cursor/rules` is ignored.
- `AGENTS.md` is plain Markdown without metadata.

What to write: nothing extra. Keep existing `.cursor/rules/` and remove only lines that duplicate or
contradict AGENTS.md.

## Files that don't count

- `AGENTS.local.md`, `AGENTS.override.md` and `.agents/` are not read by Claude Code.
- `.cursorrules` is not mentioned on the current Cursor rules page; treat it as legacy and move its
  true lines into AGENTS.md.
