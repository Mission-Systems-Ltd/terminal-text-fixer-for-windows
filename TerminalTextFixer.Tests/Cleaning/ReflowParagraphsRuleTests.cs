using TerminalTextFixer.Cleaning;
using TerminalTextFixer.Cleaning.Rules;

namespace TerminalTextFixer.Tests.Cleaning;

public class ReflowParagraphsRuleTests
{
	private readonly ReflowParagraphsRule _rule = new();

	/// <summary>
	/// Models what a terminal actually does to a long logical line: chops it
	/// into fixed-width rows of the character grid with no regard for word
	/// boundaries, then (because TrimTrailingWhitespaceRule runs before us)
	/// each row arrives with its trailing whitespace already gone.
	/// </summary>
	private static string HardWrap(string logicalLine, int width)
	{

		var rows = new List<string>();

		for (var i = 0; i < logicalLine.Length; i += width)
		{
			var take = Math.Min(width, logicalLine.Length - i);
			rows.Add(logicalLine.Substring(i, take).TrimEnd());
		}

		return string.Join("\n", rows);

	}

	// ---------- Character-grid unwrapping ----------
	//
	// A terminal wraps on the character grid, not on words, so a copied
	// paragraph arrives split mid-word ("...the JS retu" / "rns ..."). Joining
	// every row with a space put that space inside the word. The wrap column is
	// recoverable: wrapped rows are all exactly the pane width, so a full-width
	// row followed by a row starting with a non-space is a mid-word break.

	[Fact]
	public void MidWordWrap_RoundTripsBackToTheOriginalLine()
	{

		var stats = new CleaningStats();
		var original =
			"The clipboard listener registers the message window handle so that it " +
			"receives update notifications, and unregisters it again on dispose to " +
			"avoid leaking a global hook when the tray application finally exits, " +
			"which matters because the handle outlives the window otherwise and " +
			"the whole process would leak.";

		var wrapped = HardWrap(original, 60);

		// Fixture guard: this input is only interesting if the grid really did
		// cut a word in half - a full-width row followed by a non-space.
		var rows = wrapped.Split('\n');
		Assert.Equal(60, rows[0].Length);
		Assert.False(char.IsWhiteSpace(rows[1][0]));

		var result = _rule.Apply(wrapped, stats);

		Assert.Equal(original, result);

	}

	[Fact]
	public void MidWordWrap_RejoinsTheSplitWordWithoutASpace()
	{

		var stats = new CleaningStats();
		// At width 60 this splits "single" across rows one and two.
		var original =
			"Windows Terminal raises four clipboard updates for every single copy " +
			"operation, which the processor has to deduplicate by content before it " +
			"decides that anything genuinely new has arrived, and only then does " +
			"it run the cleaning pipeline over the text.";

		var result = _rule.Apply(HardWrap(original, 60), stats);

		Assert.DoesNotContain("sin gle", result, StringComparison.Ordinal);
		Assert.Contains("every single copy", result, StringComparison.Ordinal);

	}

	[Fact]
	public void WrapAtWordBoundary_KeepsTheSpace()
	{

		var stats = new CleaningStats();
		var original =
			"Each rule in the pipeline is a single pass over the text and every one " +
			"of them reports its own counters upward to the caller so the log line " +
			"can say exactly which rules fired during this clean.";

		// At width 47 this produces all three break types: a space carried to
		// the start of the next row, a space trimmed off the end of a full row
		// (leaving 46), and a genuine mid-word cut.
		var wrapped = HardWrap(original, 47);
		var rows = wrapped.Split('\n');
		Assert.Equal(47, rows[0].Length);
		Assert.True(char.IsWhiteSpace(rows[1][0]));
		Assert.Equal(46, rows[2].Length);

		var result = _rule.Apply(wrapped, stats);

		Assert.Equal(original, result);

	}

	[Fact]
	public void NoConsistentWrapWidth_StillJoinsWithASpace()
	{

		var stats = new CleaningStats();
		// Two lines that happen to share the longest length are a coincidence,
		// not evidence of a wrap column. Gluing them together would corrupt the
		// text, so the conservative space join must win.
		var input =
			"The quick brown fox jumps over the lazy dog once\n" +
			"Another sentence of precisely the same length ok\n" +
			"and a short tail.";

		var result = _rule.Apply(input, stats);

		Assert.Contains("dog once Another", result, StringComparison.Ordinal);

	}

	// Real rows copied out of Claude Code's diff view at a 103-column pane.
	// Markdown bullets classify as diff lines, so these travel the list-item
	// branch and get joined by AppendToLast rather than JoinRows - a different
	// path from the prose tests above, and the one the original report hit.
	[Fact]
	public void ClaudeCodeDiffBullets_RejoinSplitWordsAcrossRows()
	{

		var stats = new CleaningStats();
		var rows = new[]
		{
			"- **`TerminalTextCleaner.Clean` deviates from the JS reference for whitespace-only input**: the JS retu",
			"rns `\"\"`, we return input unchanged so auto-clean can't destroy the user's clipboard. Spec §9.5 documen",
			"ts this.",
			"- **xUnit assertion gotcha**: `Assert.DoesNotContain(needle, haystack)` defaults to `StringComparison.C",
			"urrentCulture`, which can produce false failures with control chars like ESC. Always pass `StringCompar",
			"ison.Ordinal` when the needle has non-printable bytes."
		};

		// Fixture guard: the wrapped rows must really be pane-width.
		foreach (var i in new[] { 0, 1, 3, 4 }) Assert.Equal(103, rows[i].Length);

		var result = _rule.Apply(string.Join("\n", rows), stats);

		Assert.Contains("the JS returns", result, StringComparison.Ordinal);
		Assert.Contains("Spec §9.5 documents this.", result, StringComparison.Ordinal);
		Assert.Contains("`StringComparison.CurrentCulture`", result, StringComparison.Ordinal);
		Assert.Contains("`StringComparison.Ordinal`", result, StringComparison.Ordinal);
		Assert.Equal(4, stats.SplitWords);

	}

	[Fact]
	public void FewerThanThreeFullWidthRows_LeavesTheSpaceIn()
	{

		var stats = new CleaningStats();
		// Two full-width rows are not enough to call a wrap column, so this
		// short paragraph keeps its mid-word space. Deliberate: gluing two
		// lines that only coincidentally share a length would silently corrupt
		// the text, and a stray space is the far cheaper mistake.
		var original =
			"The clipboard listener registers the message window handle so that it " +
			"receives update notifications, and unregisters it again on dispose to " +
			"avoid leaking a global hook when the tray application exits normally.";

		var wrapped = HardWrap(original, 60);
		Assert.Equal(2, wrapped.Split('\n').Count(r => r.Length == 60));

		var result = _rule.Apply(wrapped, stats);

		Assert.Contains("handle s o that", result, StringComparison.Ordinal);
		Assert.Equal(0, stats.SplitWords);

	}

	[Fact]
	public void ToolHeader_PreservedExactly()
	{

		var stats = new CleaningStats();
		var input = "● Bash(npm install)\n● Read(file.txt)";

		var result = _rule.Apply(input, stats);

		Assert.Equal(input, result);

	}

	[Fact]
	public void TuiBoxCharacters_Preserved()
	{

		var stats = new CleaningStats();
		var input = "● Bash(npm install)\n  ⎿ Done in 2.3s\n  │ output line";

		var result = _rule.Apply(input, stats);

		Assert.Equal(input, result);

	}

	// A rounded box that ConvertBoxTablesRule left alone (single column, so not a
	// table) must not be reflowed into the prose above it. The square-cornered
	// glyphs were already treated as TUI chrome; the rounded ones were not, so a
	// border line sitting next to a paragraph got swallowed into it.
	[Fact]
	public void RoundedTopBorder_NotReflowedIntoPrecedingProse()
	{

		var stats = new CleaningStats();
		var input =
			"Here is a summary of the changes made to the codebase\n" +
			"╭────────────────────────────────────────╮\n" +
			"│ build passed │\n" +
			"╰────────────────────────────────────────╯";

		var result = _rule.Apply(input, stats);

		Assert.Equal(input, result);

	}

	[Fact]
	public void MarkdownTableRows_Preserved()
	{

		var stats = new CleaningStats();
		var input = "| Name | Age |\n| --- | --- |\n| Alice | 30 |";

		var result = _rule.Apply(input, stats);

		Assert.Equal(input, result);

	}

	[Fact]
	public void DiffHeaderAndContent_Preserved()
	{

		var stats = new CleaningStats();
		var input = "diff --git a/foo b/foo\n--- a/foo\n+++ b/foo\n@@ -1,3 +1,3 @@\n- old line\n+ new line";

		var result = _rule.Apply(input, stats);

		Assert.Equal(input, result);

	}

	[Fact]
	public void ThreeConsecutiveGutterLines_PreservedAsBlock()
	{

		var stats = new CleaningStats();
		var input = "  1 line one of code\n  2 line two of code\n  3 line three of code";

		var result = _rule.Apply(input, stats);

		Assert.Equal(input, result);

	}

	[Fact]
	public void TwoGutterLines_NotConfirmed_TreatedAsNormalProse()
	{

		var stats = new CleaningStats();
		// Only two consecutive numbered lines - JS requires 3+ to confirm as gutter.
		// Falls back to normal prose; short lines so no reflow, but leading spaces trimmed.
		var input = "  1 short\n  2 short";

		var result = _rule.Apply(input, stats);

		Assert.Equal("1 short\n2 short", result);

	}

	[Fact]
	public void SingleShortLine_Unchanged()
	{

		var stats = new CleaningStats();

		var result = _rule.Apply("hello", stats);

		Assert.Equal("hello", result);
		Assert.Equal(0, stats.Reflowed);

	}

	[Fact]
	public void ShortLines_NotReflowed_TrimmedToContent()
	{

		var stats = new CleaningStats();
		var input = "hi\nbye\nok";

		var result = _rule.Apply(input, stats);

		Assert.Equal("hi\nbye\nok", result);
		Assert.Equal(0, stats.Reflowed);

	}

	[Fact]
	public void LongWrappedProse_ReflowedToSingleLine()
	{

		var stats = new CleaningStats();
		var input =
			"This is the first paragraph that has plenty of text to make\n" +
			"it long enough that the reflow logic will kick in for it and\n" +
			"merge these lines into one nice paragraph for easy pasting.";

		var result = _rule.Apply(input, stats);

		Assert.Equal(
			"This is the first paragraph that has plenty of text to make it long enough that the reflow logic will kick in for it and merge these lines into one nice paragraph for easy pasting.",
			result);
		Assert.Equal(1, stats.Reflowed);

	}

	[Fact]
	public void TabularDataWithColumnGaps_NotReflowed()
	{

		var stats = new CleaningStats();
		var input =
			"Column1            Column2            Column3\n" +
			"Value-aaa          Value-bbb          Value-ccc\n" +
			"Value-ddd          Value-eee          Value-fff";

		var result = _rule.Apply(input, stats);

		// Each line has internal multi-space gaps -> tabular -> not reflowed.
		Assert.Equal(input, result);
		Assert.Equal(0, stats.Reflowed);

	}

	[Fact]
	public void DeeplyIndentedCodeBlock_NotReflowed()
	{

		var stats = new CleaningStats();
		var input =
			"    var x = 1;\n" +
			"    var y = 2;\n" +
			"    var z = x + y;";

		var result = _rule.Apply(input, stats);

		// 4+ space indent on majority -> not reflowed. Original kept (useOriginal=true).
		Assert.Equal(input, result);
		Assert.Equal(0, stats.Reflowed);

	}

	[Fact]
	public void ListItems_PreservedAsSeparateLines()
	{

		var stats = new CleaningStats();
		var input = "- item one\n- item two\n- item three";

		var result = _rule.Apply(input, stats);

		Assert.Equal(input, result);

	}

	[Fact]
	public void ListItemWithShallowIndentContinuation_Joined()
	{

		var stats = new CleaningStats();
		var input = "- This is a list item that wraps onto\n  a second line for length reasons";

		var result = _rule.Apply(input, stats);

		Assert.Equal("- This is a list item that wraps onto a second line for length reasons", result);

	}

	[Fact]
	public void BlankLineSeparatesParagraphs()
	{

		var stats = new CleaningStats();
		var input =
			"First paragraph with enough text here to definitely\n" +
			"qualify for reflowing into a single output line.\n" +
			"\n" +
			"Second paragraph one liner.";

		var result = _rule.Apply(input, stats);

		var expected =
			"First paragraph with enough text here to definitely qualify for reflowing into a single output line.\n" +
			"\n" +
			"Second paragraph one liner.";
		Assert.Equal(expected, result);

	}

	// ---------- Extended bullet characters (Claude Code task lists etc.) ----------

	[Fact]
	public void SquareAndCheckBullets_PreservedAsSeparateLines()
	{

		var stats = new CleaningStats();
		var input =
			"◼ first filled-square item that is long enough to plausibly reflow\n" +
			"◻ second open-square item that is also long enough to plausibly reflow\n" +
			"✔ third checkmark item that is also long enough to plausibly reflow";

		var result = _rule.Apply(input, stats);

		Assert.Equal(input, result);

	}

	[Fact]
	public void EllipsisAsListItem_PreservedAsSeparateLine()
	{

		var stats = new CleaningStats();
		var input =
			"◼ first long-enough item to plausibly reflow\n" +
			"◼ second long-enough item to plausibly reflow\n" +
			"… +14 more completed";

		var result = _rule.Apply(input, stats);

		Assert.Equal(input, result);

	}

	[Fact]
	public void HeadingSigil_NotTreatedAsBullet()
	{

		var stats = new CleaningStats();
		// "※" looks bullet-like but is a heading sigil - the long sentence
		// after it should reflow normally, not be preserved as a "list item".
		var input =
			"※ recap: this is a long paragraph that should reflow normally\n" +
			"because the heading sigil at the start is not a list bullet\n" +
			"and the lines after the sigil are wrapped prose.";

		var result = _rule.Apply(input, stats);

		Assert.Equal(1, stats.Reflowed);
		Assert.DoesNotContain("\n", result, StringComparison.Ordinal);

	}

	[Fact]
	public void IntroLineThenBulletList_IntroAndBulletsPreserved()
	{

		var stats = new CleaningStats();
		var input =
			"19 tasks (15 done, 2 in progress, 2 open)\n" +
			"◼ Fix: tray Pause 30s / Pause 5m menu items don't take effect\n" +
			"◼ Hotkey UX: suppress global hotkey while Settings open\n" +
			"◻ Phase 7: Updates and installer (Velopack)\n" +
			"✔ Phase 0: Scaffold solution, projects, build scripts\n" +
			"… +14 completed";

		var result = _rule.Apply(input, stats);

		Assert.Equal(input, result);

	}

	// ---------- Block-continuation lookahead branches ----------

	[Fact]
	public void ToolHeaderFollowedByDeeplyIndented_BothPreservedInBlock()
	{

		var stats = new CleaningStats();
		// 4+ spaces of indent makes the line a block continuation even
		// without TUI / gutter / diff prefix.
		var input = "● Bash(npm install)\n    deep code-style indent line";

		var result = _rule.Apply(input, stats);

		Assert.Equal(input, result);

	}

	[Fact]
	public void ToolHeaderThenBlankThenMorePre_BlockSpansTheBlank()
	{

		var stats = new CleaningStats();
		// Look-ahead branch: blank line is included in the preformatted
		// block because the next non-blank line is still pre (TUI).
		var input = "● Bash(ls)\n\n  ⎿ output line";

		var result = _rule.Apply(input, stats);

		Assert.Equal(input, result);

	}

	[Fact]
	public void ToolHeaderThenBlankThenNormalProse_BlockEndsAtBlank()
	{

		var stats = new CleaningStats();
		// Look-ahead branch: blank line followed by normal prose means
		// the block ends. Prose still flushes through reflow rules.
		var input = "● Bash(ls)\n\nThis is just a short prose paragraph.";

		var result = _rule.Apply(input, stats);

		// Tool header preserved on its own line; blank preserved; prose
		// passed through (short, so not reflowed).
		Assert.Equal("● Bash(ls)\n\nThis is just a short prose paragraph.", result);

	}
}
