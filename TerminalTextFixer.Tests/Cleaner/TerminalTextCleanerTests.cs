// Integration smoke tests for the static TerminalTextCleaner façade.
// Per-rule unit tests live under Tests/Cleaning/.

using TerminalTextFixer.Clipboard;

namespace TerminalTextFixer.Tests.Cleaner;

public class TerminalTextCleanerTests
{
	[Fact]
	public void Clean_EmptyString_ReturnsEmptyString()
	{
		Assert.Equal(string.Empty, TerminalTextCleaner.Clean(string.Empty));
	}

	[Fact]
	public void Clean_WhitespaceOnly_ReturnsInputUnchanged()
	{
		// Deliberate deviation from the JS reference (which returns empty
		// for whitespace-only input). For auto-clean we must not destroy
		// the user's clipboard contents - the caller's idempotency check
		// will short-circuit when cleaned == original.
		const string input = "   \t  \n  ";
		Assert.Equal(input, TerminalTextCleaner.Clean(input));
	}

	[Fact]
	public void Clean_AlreadyCleanText_ReturnsInputUnchanged()
	{
		const string input = "Hello, world.";
		Assert.Equal(input, TerminalTextCleaner.Clean(input));
	}

	[Fact]
	public void Clean_DoesNotThrow_ForLargeInput()
	{

		var input = new string('a', 1024 * 1024);

		var ex = Record.Exception(() => TerminalTextCleaner.Clean(input));

		Assert.Null(ex);

	}

	[Fact]
	public void Clean_RealisticClaudeOutput_StripsAnsiAndTrailingSpaces()
	{

		// A pasted Claude Code snippet: SGR colour around "Done", trailing
		// spaces from the terminal width padding, CRLF endings.
		var input = "\x1b[32mDone\x1b[0m in 2.3s   \r\nNext step: review changes  \r\n";

		var result = TerminalTextCleaner.Clean(input);

		// Use ordinal comparison - the default CurrentCulture comparison treats
		// some control chars (including ESC) as always matchable, which produces
		// false failures here.
		Assert.DoesNotContain("\x1b", result, StringComparison.Ordinal);
		Assert.DoesNotContain("\r", result, StringComparison.Ordinal);
		Assert.DoesNotContain("   \n", result, StringComparison.Ordinal);
		Assert.Contains("Done in 2.3s", result);
		Assert.Contains("Next step: review changes", result);

	}

	[Fact]
	public void Clean_DefaultDoesNotStripShellPrompts()
	{

		// The static façade uses default options, which has StripShellPrompts off
		// per the user's chosen default. Prompts should pass through.
		const string input = "user@host:~$ ls -la";

		var result = TerminalTextCleaner.Clean(input);

		Assert.Contains("user@host:~$", result);

	}

	[Fact]
	public void Clean_ConvertsBoxTableToMarkdown()
	{

		var input =
			"┌──────┬──────┐\n" +
			"│ Name │ Age  │\n" +
			"├──────┼──────┤\n" +
			"│ Bob  │ 25   │\n" +
			"└──────┴──────┘";

		var result = TerminalTextCleaner.Clean(input);

		Assert.Contains("| Name | Age |", result);
		Assert.Contains("| Bob | 25 |", result);
		Assert.DoesNotContain("┌", result);
		Assert.DoesNotContain("│", result);

	}

	// End to end over the shape Claude Code actually emits: rounded corners, a
	// single separator under the header, and consecutive data rows. Exercises
	// ConvertBoxTablesRule and ReflowParagraphsRule together, since the second
	// runs after the first and used to mangle whatever the first left behind.
	[Fact]
	public void Clean_RoundedClaudeCodeTable_ConvertsWithRowsIntact()
	{

		var input =
			"╭───────────────┬───────┬─────────╮\n" +
			"│ File          │ Lines │ Status  │\n" +
			"├───────────────┼───────┼─────────┤\n" +
			"│ session.ts    │ 64    │ updated │\n" +
			"│ middleware.ts │ 22    │ added   │\n" +
			"╰───────────────┴───────┴─────────╯";

		var result = TerminalTextCleaner.Clean(input);

		var expected =
			"| File | Lines | Status |\n" +
			"| --- | --- | --- |\n" +
			"| session.ts | 64 | updated |\n" +
			"| middleware.ts | 22 | added |";
		Assert.Equal(expected, result);

	}

	[Fact]
	public void Clean_ClaudeCodeTaskList_PreservesEachItemOnItsOwnLine()
	{

		// Regression for .testing/issue-001: lines starting with ◼/◻/✔/…
		// were being merged into one paragraph by the reflow heuristic.
		// Now recognised as list markers and kept on separate lines.
		var input =
			"※ recap: Building the Windows tray utility - UI/UX testing pass on the Settings dialog and tray menu, with DPI fixes,\n" +
			"  the new radio Pause toggle, and a Hotkey field UX fix all uncommitted. Next: you test the latest build, then I commit\n" +
			"  the batch.\n" +
			"\n" +
			"  19 tasks (15 done, 2 in progress, 2 open)\n" +
			"  ◼ Fix: tray Pause 30s / Pause 5m menu items don't take effect\n" +
			"  ◼ Hotkey UX: suppress global hotkey while Settings open + auto-focus on Clear\n" +
			"  ◻ Phase 7: Updates and installer (Velopack)\n" +
			"  ◻ Phase 8: Docs, coverage verification, manual test pass\n" +
			"  ✔ Phase 0: Scaffold solution, projects, build scripts, HUMAN.md, first commit\n" +
			"   … +14 completed";

		var result = TerminalTextCleaner.Clean(input);

		// First paragraph still reflows (it's prose, the ※ sigil is not a bullet).
		Assert.Contains("Building the Windows tray utility - UI/UX testing pass on the Settings dialog and tray menu, with DPI fixes, the new radio Pause toggle", result);

		// Each task-list item stays on its own line.
		Assert.Contains("\n◼ Fix:", result);
		Assert.Contains("\n◼ Hotkey UX:", result);
		Assert.Contains("\n◻ Phase 7:", result);
		Assert.Contains("\n◻ Phase 8:", result);
		Assert.Contains("\n✔ Phase 0:", result);
		Assert.Contains("\n… +14 completed", result);

	}
}
