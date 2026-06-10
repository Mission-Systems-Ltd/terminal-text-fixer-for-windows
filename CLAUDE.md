# Terminal Text Fixer for Windows - Claude Context

Project-specific context for resuming work. The user's global CLAUDE.md already covers code style (tabs, brace placement, blank-line symmetry rules, no em-dashes, animal-friend reviews); don't duplicate those here.

## Repo conventions

- Public repo: **`Mission-Systems-Ltd/terminal-text-fixer-for-windows`**. History is append-only - no rewrites.
- **Commit identity** is repo-local: `user.name` = Dan Betts (global), `user.email` = `dan@missionsystems.co.uk` (local override). Keep it so commits don't carry a personal email.
- **Workflow**: branch off `main`, commit freely, then squash-merge via a GitHub PR so `main` stays one-clean-commit-per-change and CI gates each merge.
- CI: `.github/workflows/test.yml` runs `dotnet test --settings coverlet.runsettings` on push / PR to `main` (windows-latest, .NET 9 SDK). Badge in README.
- `TerminalTextCleaner` sits at ~70% line coverage (its defensive `catch` block; the pipeline never throws on valid input under test) - an accepted gap documented in README. Other business-logic classes meet the ≥ 90% target.

## Key docs

- [`README.md`](./README.md) - what the tool does, what gets cleaned, build / test.

## Workflow conventions

- **TDD**: red (failing test that documents intent) -> green (smallest production code that passes) -> commit.
- **No `&&` chaining** of git commands; use separate Bash calls. Use `git -C <path>` (no `cd`). Per user CLAUDE.md.
- **Tests run via** `dotnet test TerminalTextFixerForWindows.sln` (with `--filter` for targeted runs). If a running instance / VS holds a build lock, add `-p:UseAppHost=false -p:OutDir=<temp dir>` to build to a side path.
- **Manual end-to-end check at runtime boundaries**: launch the exe, verify settings.json + log file appear under `%APPDATA%\TerminalTextFixer\`, trigger the second-instance event to confirm signal handling.

## Architecture notes worth knowing on resume

- **Target framework**: `net9.0-windows` on both projects. Test project can't target plain `net9.0` because it references WinForms types via the main project.
- **Interfaces alongside implementations** (spec section 5). Every OS-touching service has `I{Name}.cs` next to `{Name}.cs`. Tests use hand-written fakes in `TerminalTextFixer.Tests/`, no mocking framework.
- **AppSettings is a `record`** (not a class) - the tray menu mutates via `_settings with { ... }`. Conversion happened in Phase 5.
- **ClipboardProcessor has two cleaning paths**: `Cleaner` (a `Func<string,string>`, default `TerminalTextCleaner.Clean`) used by tests and the static façade; and `Pipeline` (a `CleaningPipeline`, set by `TrayAppContext`) which captures `CleaningStats` for the log line. If Pipeline is set, it wins; otherwise the Func is called.
- **`TerminalTextCleaner.Clean` deviates from the JS reference for whitespace-only input**: the JS returns `""`, we return input unchanged so auto-clean can't destroy the user's clipboard. Spec §9.5 documents this.
- **xUnit assertion gotcha**: `Assert.DoesNotContain(needle, haystack)` defaults to `StringComparison.CurrentCulture`, which can produce false failures with control chars like ESC. Always pass `StringComparison.Ordinal` when the needle has non-printable bytes.
- **ClipboardProcessor.Settings is a settable property**, not constructor-injected. Tray menu and Settings dialog both push updates onto it.
- **Resources**: one icon now drives everything. `app.ico` is a multi-resolution (16-256px) ICO, used as `<ApplicationIcon>` (exe icon) AND `<EmbeddedResource>` (loaded at runtime via `GetManifestResourceStream` so single-file deploys work). `Resources/AppIcons.cs` is the shared loader: `AppIcons.Load()` returns the full icon (Settings title bar), `AppIcons.Load(SystemInformation.SmallIconSize)` returns the small frame (tray). The old separate `tray.ico` placeholder was removed when the real logo landed.
- **Forms use programmatic UI**, no `.Designer.cs` partials. Properties returning records/delegates need `[DesignerSerializationVisibility(Hidden)]` + `[Browsable(false)]` to silence the WFO1000 analyzer.
- **Hotkey capture**: `HotkeyCaptureBox` captures Ctrl/Alt/Shift modifiers only. Windows intercepts most Win+key combos. `HotkeyCombination` still supports Win in its model so a settings.json hand-edit can opt in - but the UI cannot set it.
- **Terminal detection is by process exe basename**, case-insensitive. `ForegroundProcess` uses `GetForegroundWindow` -> `GetWindowThreadProcessId` -> `OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION)` -> `QueryFullProcessImageName` -> `Path.GetFileName`. The "limited information" right is the cross-elevation enabler - a non-elevated tray app can query an elevated terminal's exe name without itself being elevated. Returns null on any failure (silent failure = correct behaviour). Class-name detection was the original mechanism (changed pre-1.0 because winit-based apps share the generic "Window Class" string).

## File layout snapshot

```
TerminalTextFixer/
  Cleaning/     CleaningPipeline, CleanerOptions, CleaningStats,
                ICleaningRule, PipelineBuilder
    Rules/      NormalizeLineEndingsRule, StripAnsiCodesRule,
                ProcessCarriageReturnsRule, ProcessBackspacesRule,
                TrimTrailingWhitespaceRule, NormalizeTabsRule,
                StripShellPromptsRule (options-gated),
                StripQuoteMarkersRule, StripCommonIndentRule,
                ConvertBoxTablesRule, ReflowParagraphsRule
  Clipboard/    ClipboardProcessor, ClipboardService, ClipboardListener,
                IClipboardService, TerminalTextCleaner (façade over pipeline)
  Forms/        SettingsForm, HotkeyCaptureBox, EditTerminalDialog
  Hotkeys/      HotkeyCombination, HotkeyModifiers, HotkeyManager,
                HotkeyMessageWindow, HotkeyCombinationJsonConverter
  Resources/    app.ico, AppIcons.cs (shared loader)
  Services/     Clock, IClock, Logger, ILogger, IToastService,
                NotifyIconToastService, PauseManager,
                StartupRegistrar, IStartupRegistrar, IRegistryStore,
                HkcuRunRegistry
  Settings/     AppSettings (record), SettingsStore, ISettingsStore
  Terminals/    ForegroundProcess, IForegroundProcess, TerminalDetector,
                TerminalEntry
  Program.cs    Mutex + --silent + Application.Run
  TrayAppContext.cs  Lifecycle owner

TerminalTextFixer.Tests/  (mirrors structure; fakes named Fake{Name}.cs)
```

## Quick health check on resume

```
dotnet test TerminalTextFixerForWindows.sln
```

Expect 216 passed, 0 failed. If a test fails on resume, stop and investigate before touching new work.
