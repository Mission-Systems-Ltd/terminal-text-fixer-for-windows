using TerminalTextFixer.Cleaning;
using TerminalTextFixer.Cleaning.Rules;

namespace TerminalTextFixer.Tests.Cleaning;

public class ReflowParagraphsRuleTests
{
	private readonly ReflowParagraphsRule _rule = new();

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
