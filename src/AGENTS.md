# Code Generation Rules

## Expectations
- Code must be technically precise, unambiguous, and avoid bad practices.
- Keep code consistent with the coding standards below.
- Follow Microsoft's official best practices for C#, Razor, and SQL.
- Adhere to SOLID and DRY principles.
- Avoid security vulnerabilities and common pitfalls.
- Write clean, self-documenting, readable code; use inline comments only where needed.
- Always include XML documentation on public methods with `<summary>`, `<param>`, and `<returns>` tags.
- Structure error and exception messages clearly, with correct grammar and punctuation.
- Design thoughtfully with proper async usage, memory safety, and dependency injection.
- Prioritize maintainability, testability, and scalability.

## Coding Standards

### Naming
- Use PascalCase for classes, records, structs, methods, properties, and public fields.
- Use _camelCase for private fields and private constants.
- Use PascalCase for public constants.
- Use camelCase for local variables and methods.
- Interfaces must begin with `I`.

### Formatting
- Braces on a new line and never omitted.
- Use blank lines where appropriate to improve readability.
- Expression-bodied members are allowed only for get-only properties; methods must use block bodies.
- Member order:
  1. Constants
  2. Static properties/fields
  3. Private fields
  4. Private properties
  5. Public fields
  6. Public properties
  7. Constructor
  8. Public instance methods
  9. Private instance methods
  10. Public static methods
  11. Private static methods 

### Coding Practices
- Use `var` wherever possible unless it harms clarity.
- Enable and properly use nullable reference types.
- Always specify access modifiers, even when the default applies.
- Use `async` only when needed; append `Async` only if a synchronous counterpart exists.
- Prefer LINQ for simple operations; use loops for complex logic.
- Do not use exceptions for flow control.
- Do not use fire-and-forget tasks (discarded `Task`/`ValueTask`, `async void`, or `Task.Run` without awaiting).
  - If an async operation must be triggered from a synchronous API/event, marshal via `InvokeAsync(...)` and await it, or refactor to an async lifecycle method.
  - If you must keep a background task, add explicit exception handling and a clear shutdown/cancellation path.

### Routing Safety (qBittorrent Host)
- Hash routing (default/direct qBittorrent WebUI hosting): qBittorrent only serves the app entry point, so internal force-loads must be handled by the configured hash-routing `NavigationManager` (for example, `login` becomes `/#/login` before reload).
- Proxy/path routing: only use path-style internal URLs or path-routed force-loads when the reverse proxy is explicitly configured to serve the app entry point for every qbtmud route. Without that fallback, deep links such as `/login` or `/details/{hash}` can fail on refresh.
- Never use `NavigationManager.NavigateTo(NavigationManager.Uri, forceLoad: true)`.
- Use `NavigationManager.NavigateToHome(forceLoad: true)` when reloading the app root.
- Do not use `NavigationManager.NavigateTo(..., forceLoad: true)` for external URLs or for routes that are not valid in the active routing setup.

### Blazor and JavaScript
- Keep bootstrap scripts focused on starting the app. Implement component lifecycle, events, rendering, and application behaviour in C# and Razor.
- Use JavaScript after startup only when required browser functionality has no suitable Blazor or MudBlazor API. Implement the JavaScript in qbtmud's shared interop file, `src/Lantean.QBTMud/wwwroot/js/interop.js`, and expose it through a typed .NET interop helper or service.
- Keep Razor components free of inline scripts and direct calls to JavaScript identifiers. Do not add standalone scripts or modules for component features.

### UI Composition (MudBlazor)
- Use MudBlazor components for structure, layout, spacing, and interaction whenever they can meet the requirement. Use their parameters, theme options, and utility classes before adding custom CSS.
- Use custom HTML or CSS only when MudBlazor's built-in options cannot meet the requirement. Keep custom styling limited to the component that needs it.

### Razor Component Structure
- Razor components must keep markup in `.razor` files and C# members in adjacent `.razor.cs` code-behind files using `public partial class <ComponentName>`.
- Do not add inline `@code` blocks to components unless there is an explicit local precedent and a clear reason to keep the component markup-only.
- Component `.razor.cs` files are the allowed exception to the general "avoid partial classes" rule.

### CSS Ownership
- Put custom CSS in the adjacent `.razor.css` file of the Razor component that owns the markup. Create a component to own the markup and styles if none exists. Use a shared component for styles needed across pages.
- Do not add global styles or utility classes for component UI. Use `src/Lantean.QBTMud/wwwroot/css/app.css` when maintaining existing host or global styles.
- If a MudBlazor child renders the target element, use `::deep` anchored to an HTML element owned by the Razor component.
- For content rendered outside the component scope by a dialog, popover, snackbar, provider, or portal, use MudBlazor's configuration options first. If custom styling is needed, create or update a component inside the rendered content so it can own the styles. Verify that the rendered DOM carries the expected scope.
- Do not assume `Class`, `ContentClass`, `PopoverClass`, `BackgroundClass`, `HeaderClass`, or generated row/cell class strings are scope-safe. Verify the rendered DOM receives the component scope attribute before moving those selectors out of `app.css`.
- `::deep` selectors must always be anchored from a component-owned HTML element, for example `.search-page ::deep .mud-card-content`.
- Avoid isolated selectors whose rightmost target is produced by a child component unless the final DOM has been verified. Prefer wrapping the child component in a local `<div class="...">`.
- After moving CSS out of `app.css`, remove the old selector only after confirming the scoped replacement is present in the generated scoped CSS bundle and affects the page.

### Design
- Use constructor injection only, unless absolutely necessary (for example, in Blazor).
- Static methods and classes are acceptable when appropriate.
- Avoid partial classes in user code unless generated or used for Razor component code-behind.
- Use `record` for data-only objects.
- Do not use positional record syntax (for example, `public record MyModel(string Name)`).
- For records and classes with constructors, declare explicit properties and constructor bodies.
- Constructor parameter names must use `camelCase` (even when assigned to PascalCase properties).
- Extension methods are permitted and should follow standard naming conventions.

### Documentation
- XML documentation comments are required on all public methods:
  - Include `<summary>`, `<param>` (if applicable), and `<returns>` (when needed).
- Use inline comments sparingly and only to explain complex or non-obvious logic.
- Place attributes one per line.
- Only one type per file; the file name must match the type.
  - Exception: multiple generic variants of the same type may share a file if small and strongly related.

### Localization (Copy)
- Any user-facing copy (labels, button text, tooltips, empty states, alerts, errors) must be localized.
- When replicating qBittorrent WebUI functionality, prefer using qBittorrent's existing language keys and text via `ILanguageLocalizer.Translate(context, source, ...)` so translations come from the bundled WebUI language files.
- Before adding any new override key, explicitly verify the text is not already available in qBittorrent WebUI locale files (context + source), and reuse an existing key whenever possible.
- Do not add entries to `qbtmud_*.json` for convenience, wording preference, or duplicate text that already exists upstream under another usable context.
- Only when no suitable upstream translation key exists, add the English source to `src/Lantean.QBTMud/wwwroot/i18n/qbtmud_en.json` and reference it via `ILanguageLocalizer.Translate(...)` using a stable context/source pair (do not hardcode strings in Razor/C#).

## Line endings
- Use CRLF line terminators for any files you write or modify.
- After editing any source file that is expected to use CRLF, run `unix2dos <changed files>` to normalize the entire file and eliminate any LF or mixed endings introduced by patching tools.
- Do not run `unix2dos` on files that are intentionally LF per `.gitattributes` (for example `*.sh`, `*.bash`, `*.py`, and `justfile`).
- Before finishing, verify every changed CRLF-governed file is `crlf` and not `mixed`.
- After modifying source files, run `dotnet format --include <changed files> --artifacts-path=/tmp/artifacts/qbtmud` for the files changed in the current task only.
- Do not format unrelated files.

## Enforcement
- Generate C# code that follows these standards exactly.
- If existing code does not follow these rules, call it out explicitly before proceeding.

## Pre-flight checklist (agents must confirm)
- [ ] Standards here are applied to all generated code.
- [ ] Nullable reference types are enabled and used correctly.
- [ ] Public methods include XML docs with proper tags.
- [ ] Braces are never omitted; no expression-bodied methods (except get-only properties).
- [ ] Async usage is justified; `Async` suffix only when a sync counterpart exists.
- [ ] Member order matches the specified list.
- [ ] Access modifiers are explicit everywhere.
- [ ] LINQ used for simple ops; loops for complex logic.
- [ ] No exceptions are used for flow control.
- [ ] Design follows DI, SOLID, DRY; security pitfalls avoided.
- [ ] Positional records are not used; explicit properties/constructors are used and constructor parameters are camelCase.
- [ ] Localization keys were checked against qBittorrent WebUI locale files before adding any override entries.
- [ ] Any conflicts with existing code are reported for clarification.
