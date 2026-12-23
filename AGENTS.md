# AGENTS.md (root)

> Scope: This file gives high-level context and guardrails for the repository root. Deeper folders may add their own `AGENTS.md` files which take precedence for their subtrees (e.g., `./src/AGENTS.md`, `./test/AGENTS.md`).

## v3.0.0

## Project overview
- qbtmud is a drop-in replacement for qBittorrent's default WebUI, aiming for full feature parity with a modern UI.
- Primary goals: parity with the default WebUI, excellent UX, reliability, and easy installation.
- Non-goals: diverging from qBittorrent semantics without explicit design approval.

## Repository layout
- Solution: `Lantean.QBTMud.slnx`
- Source projects:
  - `src/Lantean.QBTMud/Lantean.QBTMud.csproj` — Web UI host, startup and published assets.
  - `src/Lantean.QBTMud.Core/Lantean.QBTMud.Core.csproj` — shared domain models and constants.
  - `src/Lantean.QBTMud.Application/Lantean.QBTMud.Application.csproj` — application services, contracts and state management.
  - `src/Lantean.QBTMud.Infrastructure/Lantean.QBTMud.Infrastructure.csproj` — API, storage and browser integrations.
  - `src/Lantean.QBTMud.Presentation/Lantean.QBTMud.Presentation.csproj` — Razor components, pages, layouts and UI workflows.
- Test projects:
  - `test/Lantean.QBTMud.Test/Lantean.QBTMud.Test.csproj` — host and repository integration tests.
  - `test/Lantean.QBTMud.Core.Test/Lantean.QBTMud.Core.Test.csproj` — core tests.
  - `test/Lantean.QBTMud.Application.Test/Lantean.QBTMud.Application.Test.csproj` — application tests.
  - `test/Lantean.QBTMud.Infrastructure.Test/Lantean.QBTMud.Infrastructure.Test.csproj` — infrastructure tests.
  - `test/Lantean.QBTMud.Presentation.Test/Lantean.QBTMud.Presentation.Test.csproj` — component and UI workflow tests.
  - `test/Lantean.QBTMud.TestSupport/Lantean.QBTMud.TestSupport.csproj` — shared test infrastructure.
  - `test/QbtMudTranslations.Test/QbtMudTranslations.Test.csproj` — translation tool tests.
- Tool projects:
  - `tools/QbtMudTranslations/QbtMudTranslations.csproj` — application translation synchronisation and validation.
  - `tools/ReadmeScreenshots/ReadmeScreenshots.csproj` — screenshot fixtures and capture.
  - `tools/WebUiTranslationsConverter/WebUiTranslationsConverter.csproj` — upstream WebUI translation conversion.
- The qBittorrent Web API client is the external `QBittorrent.ApiClient` NuGet package. Its source and tests are maintained separately.
- Config/conventions: `.editorconfig`, `.gitattributes`, `nuget.config`, `global.json` (SDK pin).

## Build, test, publish
- Prerequisites: .NET 10 SDK (use the version pinned by `global.json` if present).
  - Agents must verify the pinned SDK is available in the current environment; if `dotnet --info` does not list the required version, install it (e.g., via `dotnet-install.sh`) before running restore/build/test commands.
  - Agents must include `--artifacts-path=/tmp/artifacts/qbtmud` on all `dotnet` commands (including `dotnet format`).
- After modifying code or tests:
  - Run `dotnet format --include <changed files> --artifacts-path=/tmp/artifacts/qbtmud` for the files changed in the current task only.
  - Do not format unrelated files.
- Restore & build:
  - `dotnet restore --artifacts-path=/tmp/artifacts/qbtmud`
  - `dotnet build  --artifacts-path=/tmp/artifacts/qbtmud`
- Run tests:
  - `dotnet test --artifacts-path=/tmp/artifacts/qbtmud`
- After each behavior-affecting set of changes:
  - Run `dotnet test --artifacts-path=/tmp/artifacts/qbtmud`.
  - Behavior-affecting includes edits to production code, test code, project/package/build configuration, or other runtime-impacting assets.
  - Docs-only/report-only/markdown-only edits do not require restore/build/test unless explicitly requested.

## Coding and test standards
- Source code rules and generation constraints live in `./src/AGENTS.md` (authoritative for code style, design, docs).
- Unit test rules live in `./test/AGENTS.md` (authoritative for test structure, naming, mocks, coverage).
- Implement Blazor component and application behaviour in C# and Razor. Outside host bootstrapping, use JavaScript only for required browser functionality with no suitable Blazor or MudBlazor API. Implement it in qbtmud's shared JavaScript interop layer.
- Use MudBlazor components and their built-in styling options first. When custom CSS is required, scope it to the owning Razor component or create a component to own it.
- If rules conflict, the deeper file (closer to the change) wins; otherwise, follow both.

## Line endings
- Use CRLF line terminators for any files you write or modify.
- After editing any file that is expected to use CRLF, run `unix2dos <changed files>` to normalize the entire file and eliminate any LF or mixed endings introduced by patching tools.
- Do not run `unix2dos` on files that are intentionally LF per `.gitattributes` (for example `*.sh`, `*.bash`, `*.py`, and `justfile`).
- Before finishing, verify every changed CRLF-governed file is `crlf` and not `mixed`.

## Git permissions
- Agents must not perform git write operations unless the user gives explicit permission in the current conversation.
- Git write operations include (but are not limited to): `commit`, `push`, `pull`, `merge`, `rebase`, `cherry-pick`, `reset`, `revert`, `checkout`/`switch` that changes branch or files, tag creation/deletion, and branch creation/deletion.
- Until explicit permission is granted, only read-only git commands are allowed (for example: `git status`, `git diff`, `git log`, `git show`).

## How to work in this repo (for agents)
1. Read this file, then the relevant folder `AGENTS.md` (e.g., `src` or `test`).
2. When referencing MudBlazor or qBittorrent source:
   - Ensure the repos are checked out under `./ref/mudblazor` and `./ref/qBittorrent`.
   - Check out a tagged release, not a branch (do not use `develop`, `dev`, `master`, or `main`).
   - MudBlazor must match the installed package version used by this repo.
   - qBittorrent must match the most recent tag.
2. Before modifying code:
   - Confirm SDK target, nullable context, analyzers, and editorconfig rules.
   - Keep public surface consistent; do not break qBittorrent Web API expectations without approval.
3. When generating code:
   - Follow `./src/AGENTS.md` exactly (naming, formatting, docs, DI, async, security).
   - Prefer minimal, maintainable changes; avoid churn to unrelated files.
4. When writing tests:
   - Follow `./test/AGENTS.md` exactly (class/method naming, `_target`, mocks, coverage).
5. Before opening a PR:
   - Build succeeds, tests are green.
   - Public XML docs added/updated.
   - Changelog notes in the PR description (what changed, why, risks, testing).
   - Prefer the repository PR template in `.github/PULL_REQUEST_TEMPLATE.md`.
   - When drafting a PR summary/body, follow the repository template structure and recent merged-PR style.
   - The target audience for the PR summary/body is the PR reviewer. Write for reviewer context, not for local agent bookkeeping.
   - PR `Testing` sections must describe the test coverage or test changes introduced by the code change (for example, added/updated unit tests, covered workflows, covered UI paths), not merely list commands the agent ran.
   - Exact validation commands may be included additionally when useful, but they must not replace the summary of testing changes.

## PR and review checklist
- [ ] Change is scoped and well-justified; no unrelated edits.
- [ ] Code adheres to `./src/AGENTS.md` standards.
- [ ] Tests adhere to `./test/AGENTS.md` and achieve required coverage.
- [ ] No secrets, tokens, or user-specific paths committed.
- [ ] Builds with the pinned SDK; `dotnet restore`, `build`, `test`, and `publish` succeed.
- [ ] Error messages and logs are clear and actionable.

## Communication & assumptions
- Do not guess. If any requirement, API contract, or behavior is unclear, ask for clarification.
- When linking to files in responses, use paths relative to the repository root so links work from the user's host environment.
- When reviewing pull request feedback, only unresolved review threads/comments are actionable by default; resolved or dismissed threads are informational unless the user explicitly asks to revisit them.
- Prefer concise diffs and explicit rationale in commit messages and PR descriptions.
- When generating PR summaries/bodies, commit messages, review replies, release notes, or other GitHub-facing repository text, use British English spelling and phrasing.
- For PR descriptions, keep `Summary` focused on user-visible or architectural intent, `What Changed` focused on the code/design changes, `Testing` focused on the added or updated coverage and validated scenarios, and `Notes` for risks, migration details, or reviewer guidance.
- Do not include local-worktree status, unrelated modified files, agent-only caveats, or similar implementation-chatter in a PR summary/body unless that information materially affects the branch diff the reviewer is being asked to review.

## GitHub interactions
- When interacting with GitHub repository state (for example PRs, PR comments, reviews, issues, or release metadata), prefer the `gh` CLI where possible instead of manual browsing or ad-hoc API calls.
