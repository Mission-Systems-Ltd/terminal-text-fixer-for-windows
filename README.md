# Terminal Text Fixer for Windows

[![Tests](https://github.com/Mission-Systems-Ltd/terminal-text-fixer-for-windows/actions/workflows/test.yml/badge.svg)](https://github.com/Mission-Systems-Ltd/terminal-text-fixer-for-windows/actions/workflows/test.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](./LICENSE)
[![.NET](https://img.shields.io/badge/.NET-9-512BD4)](https://dotnet.microsoft.com/)

> **Status (May 2026):** Claude Code now cleans terminal text automatically when you select it. That removes about 99% of the use-case for this tool as far as I envisaged it, but I'll leave it up anyway. It does a few things that the built-in copy doesn't:
>
> - Converts box-drawing tables into real Markdown tables. The native copy leaves the ╭─┬─╮ characters as-is.
> - Cleans text you copy back out of the prompt, not just Claude's responses.
> - Anything outside Claude Code too: SSH, tmux, logs, build output, plain shells, where nothing handles it for you.
>
> It can co-exist alongside the Claude Code cleaning, and will clean the extra bits that Claude Code doesn't. And of course, it works outside of Claude Code for general terminal usage. If that's useful to you, the tool is here for you to use.

A Windows tray utility that automatically cleans up text copied from terminal windows. Companion to the web tool at <https://www.missionsystems.co.uk/tools/terminal-text-fixer.html>.

## What it does

You copy text from your terminal. It still has ANSI colour codes, trailing whitespace from terminal padding, hard line wraps from the 80-column width, box-drawing tables that don't paste into Markdown, and Claude Code's quote markers. By the time it's on your clipboard ready to paste into a doc or chat, it's a mess.

Terminal Text Fixer sits in the system tray and watches the clipboard. Whenever you copy from a recognised terminal, it cleans the text *in place* on the clipboard before you paste it anywhere else. No keyboard shortcut needed for the common path.

For integrated terminals (VS Code, JetBrains, Cursor) where the foreground window isn't actually a terminal, a manual hotkey (Ctrl+Alt+C by default) does the same cleanup on whatever's on the clipboard.

## What gets cleaned

- ANSI escape sequences (SGR colour, OSC titles, cursor movement, character-set selection)
- Carriage-return overwriting (progress bars collapse to their final frame)
- Backspace overprinting (man-page bold / underline resolves to plain text)
- Trailing whitespace on every line
- Tabs normalised to four spaces
- Shell prompts (`user@host:~$`, `PS C:\>`, `>>>`, etc.) - opt-in
- Claude Code's `▎` blockquote markers
- Excessive common leading indent
- Unicode box-drawing tables `┌─┬┐│├┼┤└┴┘` rewritten as Markdown tables
- Soft-wrapped prose reflowed into paragraphs, while preserving:
  - Tool headers (`● Action(...)`)
  - TUI chrome (`│ ⎿ ├` etc.)
  - Markdown table rows
  - Git diffs (headers, `+`/`-` lines, hunks)
  - Gutter line numbers (when three or more appear in a row)
  - Code blocks (indented four spaces or more)
  - Task lists (`- * + ● ○ ◼ ◻ ▪ ▫ ■ □ ✓ ✔ ✗ ✘ …`)

## Installation

Download the latest `Setup.exe` from the [Releases page](https://github.com/Mission-Systems-Ltd/terminal-text-fixer-for-windows/releases/latest), then run it. The installer is self-contained - no .NET runtime install required.

After installation, the tray icon appears automatically. By default it auto-starts with Windows on next sign-in.

### About the SmartScreen warning

The installer is currently unsigned, so Windows SmartScreen may warn you on first run. Click **More info** -> **Run anyway** to proceed. Signing a small free utility is expensive enough that it isn't worth it yet; the source is open and the binary is reproducible from `build.cmd`.

## Requirements

- Windows 11 or Windows 10 1809+
- No prerequisites for end users (self-contained single-file build)
- For development: .NET 9 SDK

## Recognised terminals (out of the box)

Detection is by the foreground window's owning process exe name (basename, case-insensitive), so it survives moves between Program Files, `%LOCALAPPDATA%`, and portable installs.

- Windows Terminal (`WindowsTerminal.exe`)
- Command Prompt (`cmd.exe`)
- Windows PowerShell (`powershell.exe`) and PowerShell 7 (`pwsh.exe`)
- Legacy console host (`conhost.exe`) - the fallback for Windows versions that report the console host rather than the shell
- mintty / Git Bash (`mintty.exe`)
- WezTerm (`wezterm-gui.exe`)
- Alacritty (`alacritty.exe`)
- ConEmu (`ConEmu64.exe` enabled by default; `ConEmu.exe` 32-bit fallback shipped disabled)

Add others via Settings -> Terminals -> Add... -> **Browse...** to pick the terminal's exe. Auto-clean fires when the foreground window's owning process matches any enabled entry.

## Building from source

```
build.cmd
```

Runs tests with coverage, then publishes. Build aborts if any test fails.

To run from source during development:

```
dotnet run --project TerminalTextFixer
```

Or open `TerminalTextFixerForWindows.sln` in Visual Studio and press F5.

## Testing

```
dotnet test TerminalTextFixerForWindows.sln
```

Currently 216 tests, all green, zero warnings.

Manual / end-to-end testing (real clipboard, real terminals, real install / uninstall) is done against a fresh build before each release.

### Coverage

Run with coverage collection:

```
dotnet test TerminalTextFixerForWindows.sln --collect:"XPlat Code Coverage" --settings coverlet.runsettings --results-directory TestResults
```

The cobertura XML is written under `TestResults/<run-id>/coverage.cobertura.xml`.

**Headline: 96.0% line / 91.6% branch** across the covered surface.

`coverlet.runsettings` excludes wiring code that's exercised by the manual test pass instead of the unit suite - WinForms UI, lifecycle / process entry (`TrayAppContext`, `Program`), Win32 P/Invoke wrappers, and OS-integration glue (`HkcuRunRegistry`, `NotifyIconToastService`, `UpdateService`, `ApplicationConfiguration`, `Clock`).

Per-class numbers (sorted ascending):

| Class | Line | Branch |
|---|---:|---:|
| `TerminalTextCleaner` | **70.0%** | 100.0% |
| `ReflowParagraphsRule` | 91.0% | 87.0% |
| `Logger` | 91.2% | 100.0% |
| `SettingsStore` | 94.2% | 91.7% |
| `HotkeyCombinationJsonConverter` | 97.6% | 90.6% |
| `ClipboardProcessor` | 97.8% | 90.9% |
| `StripCommonIndentRule` | 100.0% | 86.4% |
| `ConvertBoxTablesRule` | 100.0% | 91.7% |
| All other business-logic classes | 100.0% | 100.0% |

The `TerminalTextCleaner` gap is its defensive top-level `catch` - dead code under test because the pipeline never throws on valid input.

## Companion to the web tool

The cleaning logic is a C# port of the JavaScript behind <https://www.missionsystems.co.uk/tools/terminal-text-fixer.html>. The web tool is the right choice for one-off cleanup or when you don't have the tray utility installed; the tray utility is the right choice when you're constantly copying terminal output and don't want to round-trip through a web page.

## License

[MIT](./LICENSE). Copyright (c) 2026 Mission Systems.
