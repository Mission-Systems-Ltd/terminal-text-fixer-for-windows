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
- **One copy != one `WM_CLIPBOARDUPDATE`.** Two separate multipliers, both confirmed from `%APPDATA%\TerminalTextFixer\logs`:
  - `Clipboard.SetText` raises **two** updates - `SetDataObject(copy: true)` does `OleSetClipboard` then `OleFlushClipboard`.
  - Windows Terminal raises **four** per copy - one immediately, then three ~235ms later, and the later ones re-write the *original* text. A plain conhost `powershell.exe` window raises one, so it's source-specific (multi-format write, possibly amplified by clipboard history / `cbdhsvc`).

  The original one-shot `_suppressNextUpdate` bool ate exactly one of the eight, so every copy that changed anything was cleaned twice and toasted twice. Replaced with content-based dedupe (`_lastWritten` / `_lastHandled` + `IClock`, 1-second `DuplicateWindow`). **Don't reintroduce a counted or one-shot suppressor** - the number of updates is not knowable in advance. The manual hotkey deliberately bypasses the guard; "clean it again" is an explicit instruction.

  **We are not the last writer, and that is the whole problem.** The trailing burst does not merely re-announce the copy - it puts the source's *original* text back over ours ~235ms after we replaced it. So the second clean in the old double-clean behaviour was load-bearing: it was what made the cleaned text stick. Suppressing it as "duplicate work" produced a silent regression where the log and the toast both reported a successful clean while the user's clipboard still held the uncleaned original. Seeing `_lastHandled` again therefore means **the clipboard has reverted**, not "nothing to do": `ReassertLastClean` re-writes the cached `_lastCleaned` (silently - one copy earns one toast and one log line). Convergence is guaranteed because any further source write raises another update, which triggers another re-assert.

  Diagnosing this from the log alone is impossible - the log said success. What settled it was dumping the actual clipboard with `Get-Clipboard -Raw` and finding the original still there. **Reach for that first** when behaviour and log disagree. Note also that `FakeClipboardService` has no competing writer, so no test could catch it until one explicitly replayed the source's late re-write (`AutoClean_SourceRestoresOriginalAfterOurWrite_ReassertsTheCleanedText`).
- **Terminals wrap on the character grid, not on words.** A copied paragraph arrives cut mid-word (`...the JS retu` / `rns ...`), and joining rows with a space put that space *inside* the word - worse than leaving the newline. `ReflowParagraphsRule` now recovers the pane width (`DetectWrapWidth`) and picks the separator per join (`SeparatorBetween`):
  - Row is exactly the wrap column **and** the next row starts with a non-space -> mid-word cut, join with nothing.
  - Anything else -> real word gap, join with a space. Either the space rode over to the start of the next row, or it sat in the row's last cell and `TrimTrailingWhitespaceRule` already removed it - which is why such rows measure exactly one short of the wrap column.

  Width detection needs **3+ lines of equal maximum length** (`MinWrapRows`) and a width of 40+. Two lines that happen to share the longest length are a coincidence, and gluing them corrupts text silently; a stray space is the far cheaper mistake. Don't lower the threshold - `FewerThanThreeFullWidthRows_LeavesTheSpaceIn` pins it. Note the list-item branch joins via `AppendToLast` while prose goes through `JoinRows`; both need the separator, and only the real-world test covers the former.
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

Expect 240 passed, 0 failed. If a test fails on resume, stop and investigate before touching new work.
