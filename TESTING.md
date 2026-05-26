# Manual Testing Checklist

The unit suite covers business logic; this document covers what unit tests can't — real clipboard, real terminals, real elevation, real install / uninstall. Walk this list before releasing a new version.

Derived from spec section 9.6 with updates for the post-build UX (radio Auto-clean / Pause toggle, process-name detection, Browse-to-EXE add-terminal flow).

## Setup

- [x] Build a fresh `Setup.exe` via `build.cmd`
- [x] Optional: confirm the self-contained build truly is self-contained (runs on a clean Windows 10 / 11 with no .NET runtime pre-installed). **Covered by inspection** (2026-05-25): the build publishes with `--self-contained true` + `-p:PublishSingleFile=true` + `IncludeNativeLibrariesForSelfExtract=true` (see `build.cmd`), and the published `TerminalTextFixerForWindows.exe` is ~113 MB. A framework-dependent build would be ~1 MB; the bundled .NET 9 runtime accounts for the rest. Self-containment is therefore guaranteed by construction - no clean-VM run required to confirm it.

  If you ever want the belt-and-braces live run anyway, **Windows Sandbox** (Win 11 Pro / Enterprise; enable via `Enable-WindowsOptionalFeature -Online -FeatureName "Containers-DisposableClientVM" -All` in admin PowerShell, then reboot) is the lightest path:
  1. Launch Windows Sandbox from Start menu - fresh Windows 11 desktop opens in a window, no .NET runtime present
  2. Copy `Releases\TerminalTextFixerForWindows-win-Setup.exe` from host → paste into the Sandbox window (clipboard is shared), or drag-and-drop
  3. Run `Setup.exe` → SmartScreen → *More info* → *Run anyway*
  4. Tray icon appears → open Settings → confirm version → smoke-test by copying from the sandbox's Windows Terminal or PowerShell and pasting somewhere clean
  5. Close the Sandbox window when done - the ephemeral instance is destroyed and nothing persists

  Sandbox gotcha: if you hit a *"connection to the Windows Sandbox environment was lost"* reconnect loop, try a `.wsb` config with `<VGpu>Disable</VGpu>` + `<Networking>Disable</Networking>`, or `Restart-Service vmcompute` in admin PowerShell. If it still won't hold a session, fall back to inspection (above) or a spare physical PC.

## Install

- [x] **Fresh install**: run `Releases/TerminalTextFixerForWindows-win-Setup.exe`. SmartScreen warning is expected (unsigned) — click *More info* → *Run anyway*
- [x] After install, tray icon appears automatically
- [x] Open Settings → About: version `1.0.0.0` shown; web tool + GitHub links work; *Licensed under the MIT License.* visible
- [x] *Open log folder* button opens `%APPDATA%\TerminalTextFixer\logs\`

## Auto-clean from recognised terminals

Detection is by exe basename of the foreground window's owning process. Defaults: `WindowsTerminal.exe`, `conhost.exe`, `mintty.exe`, `wezterm-gui.exe`, `alacritty.exe`, `ConEmu64.exe`, `ConEmu.exe` (disabled).

- [x] **Windows Terminal** (`WindowsTerminal.exe`): copy text → paste into Notepad → text is cleaned (ANSI gone, trailing whitespace gone, etc.)
- [x] **conhost** (`conhost.exe`, cmd or PowerShell): same
- [x] **mintty / Git Bash** (`mintty.exe`): same
- [x] **WezTerm** (`wezterm-gui.exe`): same
- [x] **Alacritty** (`alacritty.exe`): same
- [~] **ConEmu** (`ConEmu64.exe`, if installed): same

## Auto-clean from non-allowlisted apps

- [x] Copy from **Notepad** → paste → text is **unchanged** (Notepad isn't in the allow-list, so auto-clean stays out of the way)
- [x] Copy from a **web browser** → paste → text is unchanged
- [x] Copy from your **code editor** (VS Code, etc.) → paste → text is unchanged

## Cross-elevation

- [x] Open an **elevated Windows Terminal** (Run as admin) while the tray app is running non-elevated. Copy from the elevated terminal → paste somewhere → still cleaned. (`OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION)` was specifically designed for non-elevated callers to query elevated processes, so this should just work.)

## Manual hotkey

- [x] Manual hotkey works **from any source app** — copy something from a non-allowlisted app, press the hotkey (e.g. Ctrl+Alt+C), paste → cleaned
- [x] Works for **integrated terminals**: copy from a terminal inside VS Code / JetBrains / Cursor (which isn't recognised as a top-level terminal window) → press hotkey → cleaned
- [x] Works while paused (pause only affects auto-clean, not manual)
- [x] Works while Auto-clean is disabled via Settings

## Pause (the new radio UX)

- [x] Right-click tray → click **Pause** → duration dialog opens with 30s / 5m / 10m / 60m / Indefinitely / Cancel buttons (full-width)
- [x] Pick **30 seconds**: toast appears (*"Auto-clean paused for 30 seconds"*); tray tooltip changes to *"Paused (0m 28s remaining)"* counting down; right-click menu shows ✓ next to *Pause (0m Ys remaining)*, no ✓ on *Auto-clean*
- [x] Wait for it to expire: toast (*"Auto-clean resumed"*); menu ticks flip back to *Auto-clean*; auto-clean works again
- [x] **Click Pause while paused → resumes immediately** (toggle behaviour)
- [x] **Click Auto-clean while paused → resumes immediately** (the two are mutually exclusive)
- [x] Pause **Indefinitely**: menu shows just *Pause* with ✓ (no countdown); auto-clean stays off until you click again to resume
- [x] Manual hotkey **still works while paused**

## Settings dialog

- [x] General tab toggles persist after closing Settings + reopening it
- [x] **Settings persist across app restart**: change something, quit via tray, relaunch, change is still there
- [x] **Hotkey change**: open Settings → Hotkey tab → Clear → press new combo (e.g. Ctrl+Shift+V) → OK. Old combo no longer works; new combo cleans clipboard.
- [x] **Conflicting hotkey**: run the PowerShell snippet below to register Ctrl+Alt+J globally, then in Settings → Hotkey tab → Clear → try to press Ctrl+Alt+J. HotkeyCaptureBox refuses to write the combo to the field (PowerShell already owns it). Press Enter in the PowerShell window when done to release. Note: most Ctrl/Alt/Shift combos aren't system-reserved on Windows, so an external app is needed to simulate the failure path; Win+key combos can't be used because HotkeyCaptureBox only captures Ctrl/Alt/Shift modifiers.

      ```powershell
      Add-Type @"
      using System;
      using System.Runtime.InteropServices;
      public static class HK {
          [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
      }
      "@
      # MOD_ALT (0x1) | MOD_CONTROL (0x2) = 0x3; J = 0x4A
      [void][HK]::RegisterHotKey([IntPtr]::Zero, 1, 0x3, 0x4A)
      Write-Host "Holding Ctrl+Alt+J. Press Enter to release."
      Read-Host
      ```
- [x] **Strip shell prompts** toggle: enable, then copy `user@host:~$ ls -la` from a terminal → paste → prompt is stripped. Toggle off → prompt preserved.

## Single-instance behaviour

- [x] First instance runs in tray. Launch `TerminalTextFixerForWindows.exe` again from anywhere → the new instance signals the existing one (which opens Settings) and exits immediately. Only one tray icon visible.

## Add custom terminal via Browse

- [x] Settings → Terminals → **Add...** → click **Browse...** → file picker opens filtered to `.exe`
- [x] Pick any exe (e.g. `notepad.exe` for the test) → Process name field populates with `notepad.exe`; Display name auto-fills with `notepad` (if it was empty)
- [x] OK → entry appears in the list with the chosen process name
- [x] Cancel from the file picker → dialog returns to manual entry, no fields touched

## Allow-list editing

- [x] **Add** → manually type a display name + process name → saves
- [x] **Edit** → modify an entry's display name or process name → saves
- [x] **Remove** → entry disappears
- [x] **Reset to defaults** → list returns to the built-in entries (5 enabled + 1 disabled 32-bit ConEmu fallback)
- [x] Disable an entry via checkbox → auto-clean stops firing for that process

## Idempotency

- [x] Copy already-clean text from a terminal (e.g. paste-from-Notepad text back into a terminal then copy again) → no second clipboard write happens. Verify via a clipboard history utility (Win+V) that there's no duplicate entry.

## Updates

- [ ] On launch, check `%APPDATA%\TerminalTextFixer\logs\app-YYYY-MM-DD.log` for an update-check log line. If the feed isn't published yet, line reads *"Update check: feed at https://... returned non-JSON content. Feed may not be published yet."* (INFO, not WARN with stack trace).
- [ ] **Full update flow**: requires publishing a 1.0.1 release to the feed URL after installing 1.0.0. On next 1.0.0 launch, a toast should appear: *"Update downloaded - v1.0.1 will install on next launch"*. Quit + relaunch → running 1.0.1.

## Auto-start with Windows

- [x] Check HKCU Run key:
      ```
      Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' | Select-Object -ExpandProperty TerminalTextFixerForWindows
      ```
      Should return a path ending in `\current\TerminalTextFixerForWindows.exe" --silent`
- [ ] Sign out + sign back in (or restart) → app auto-launches silently into the tray (no welcome toast on `--silent` startup)
- [ ] Toggle *Start with Windows* off in Settings → HKCU Run entry disappears
- [ ] Toggle back on → HKCU Run entry reappears

## Uninstall

- [ ] Settings → Apps → Apps & features → uninstall *Terminal Text Fixer for Windows* (or run `Update.exe --uninstall`)
- [ ] After uninstall:
  - [ ] Tray icon disappears
  - [ ] `%LOCALAPPDATA%\TerminalTextFixerForWindows\` is removed
  - [ ] **HKCU Run entry is removed** (the `OnBeforeUninstallFastCallback` in `Program.cs` handles this)
  - [ ] `%APPDATA%\TerminalTextFixer\` (settings + logs) — may or may not be removed depending on Velopack defaults. User data is often preserved deliberately. Document the actual behaviour you see.

## Error handling

- [ ] Force a hotkey collision (e.g. another global hotkey app holds the same combo) → toast on startup, Settings opens with Hotkey tab focused
- [ ] Manually corrupt `settings.json` (e.g. invalid JSON) → on next launch, backed up as `settings.json.bad-YYYYMMDD-HHMMSS` and defaults regenerated
- [ ] Disable network connectivity → app still launches and runs; update check logs as INFO, not WARN

---

When walking this list for a release, record the date and any deviations alongside the version number being tested.
