# Terminal Text Fixer for Windows - Claude Context

Project-specific context for resuming work. The user's global CLAUDE.md already covers code style (tabs, brace placement, blank-line symmetry rules, no em-dashes, animal-friend reviews); don't duplicate those here.

## Where we are

- **All eight build-plan phases complete from a code perspective.** Phase 8's manual test pass is the user's checklist walk via [`TESTING.md`](./TESTING.md).
- **Last completed: Phase 8** — `TESTING.md` from spec §9.6 (with updates for the post-build UX), coverage verified (numbers in README), README polished with Testing section.
- 201 tests, all green, zero warnings.
- Coverage: 96.0% line / 91.6% branch across the covered surface (wiring excluded via `coverlet.runsettings` — verified manually via `TESTING.md`).
- All business-logic classes per spec §9.2 meet the ≥ 90% line-coverage target except `TerminalTextCleaner` (70%, the defensive `catch` block — pipeline never throws on valid input under test; accepted gap, documented in README).
- CI: `.github/workflows/test.yml` runs `dotnet test --settings coverlet.runsettings` on push / PR to `main` (windows-latest, .NET 9 SDK). Badge in README.

## Key docs (read these first when picking up)

- [`README.md`](./README.md) - what the tool does, what gets cleaned, build / test / release.
- [`TESTING.md`](./TESTING.md) - manual-test checklist for end-to-end verification before a release.

## Workflow conventions established for this project

- **TDD per phase**: red (failing test that documents intent) -> green (smallest production code that passes) -> commit.
- **One commit per phase**, pushed after the user OKs. Commit subject: `Phase N: <summary>`. Body covers what landed, design departures from spec, and verification results.
- **No `&&` chaining** of git commands; use separate Bash calls. Use `git -C <path>` (no `cd`). Per user CLAUDE.md.
- **Tests run via** `dotnet test TerminalTextFixerForWindows.sln` (with `--filter` for targeted runs).
- **Manual end-to-end check at runtime boundaries** (Phase 5+): launch the exe, verify settings.json + log file appear under `%APPDATA%\TerminalTextFixer\`, trigger second-instance event to confirm signal handling.

## Architecture notes worth knowing on resume

- **Target framework**: `net9.0-windows` on both projects. Test project can't target plain `net9.0` because it references WinForms types via the main project.
- **Interfaces alongside implementations** (spec section 5). Every OS-touching service has `I{Name}.cs` next to `{Name}.cs`. Tests use hand-written fakes in `TerminalTextFixer.Tests/`, no mocking framework.
- **AppSettings is a `record`** (not a class) - the tray menu mutates via `_settings with { ... }`. Conversion happened in Phase 5.
- **ClipboardProcessor has two cleaning paths**: `Cleaner` (a `Func<string,string>`, default `TerminalTextCleaner.Clean`) used by tests and the static façade; and `Pipeline` (a `CleaningPipeline`, set by `TrayAppContext`) which captures `CleaningStats` for the log line. If Pipeline is set, it wins; otherwise the Func is called.
- **`TerminalTextCleaner.Clean` deviates from the JS reference for whitespace-only input**: the JS returns `""`, we return input unchanged so auto-clean can't destroy the user's clipboard. Spec §9.5 documents this.
- **xUnit assertion gotcha**: `Assert.DoesNotContain(needle, haystack)` defaults to `StringComparison.CurrentCulture`, which can produce false failures with control chars like ESC. Always pass `StringComparison.Ordinal` when the needle has non-printable bytes.
- **ClipboardProcessor.Settings is a settable property**, not constructor-injected. Tray menu and Settings dialog both push updates onto it.
- **Resources**: `tray.ico` is `<EmbeddedResource>` (loaded via `GetManifestResourceStream` so single-file deploys work). `app.ico` stays as `<ApplicationIcon>` for the exe icon.
- **Forms use programmatic UI**, no `.Designer.cs` partials. Properties returning records/delegates need `[DesignerSerializationVisibility(Hidden)]` + `[Browsable(false)]` to silence the WFO1000 analyzer.
- **Hotkey capture**: `HotkeyCaptureBox` captures Ctrl/Alt/Shift modifiers only. Windows intercepts most Win+key combos. `HotkeyCombination` still supports Win in its model so a settings.json hand-edit can opt in - but the UI cannot set it.
- **Terminal detection is by process exe basename**, case-insensitive. `ForegroundProcess` uses `GetForegroundWindow` -> `GetWindowThreadProcessId` -> `OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION)` -> `QueryFullProcessImageName` -> `Path.GetFileName`. The "limited information" right is the cross-elevation enabler - a non-elevated tray app can query an elevated terminal's exe name without itself being elevated. Returns null on any failure (silent failure = correct behaviour). Class-name detection was the original mechanism (changed pre-1.0 because winit-based apps share the generic "Window Class" string - see git history for `feat/process-name-detection`).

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
  Resources/    app.ico, tray.ico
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

Expect 201 passed, 0 failed. If a test fails on resume, stop and investigate before touching new work.
