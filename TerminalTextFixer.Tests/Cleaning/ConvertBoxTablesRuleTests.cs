using TerminalTextFixer.Cleaning;
using TerminalTextFixer.Cleaning.Rules;

namespace TerminalTextFixer.Tests.Cleaning;

public class ConvertBoxTablesRuleTests
{
	private readonly ConvertBoxTablesRule _rule = new();

	// The "grid" style, with a separator between every row. It was the only shape
	// that converted correctly before row splitting was fixed, so it stays here as
	// a regression guard.
	[Fact]
	public void SimpleTwoColumnTable_WithRowSeparators_ConvertedToMarkdown()
	{

		var stats = new CleaningStats();
		var input =
			"┌──────┬──────┐\n" +
			"│ Name │ Age  │\n" +
			"├──────┼──────┤\n" +
			"│ Alice│ 30   │\n" +
			"├──────┼──────┤\n" +
			"│ Bob  │ 25   │\n" +
			"└──────┴──────┘";

		var result = _rule.Apply(input, stats);

		var expected = "| Name | Age |\n| --- | --- |\n| Alice | 30 |\n| Bob | 25 |";
		Assert.Equal(expected, result);
		Assert.Equal(1, stats.Tables);

	}

	// Two consecutive lines that both carry a first-column value are genuinely
	// ambiguous - nothing in the text says whether they are two rows or one
	// wrapped row. They are now read as two rows, which is the safer default: the
	// old behaviour merged them, which silently destroyed every ordinary table.
	// See WrappedCell_WithBlankFirstColumn_JoinedToRowAbove for the join case.
	[Fact]
	public void ConsecutiveLinesWithFirstColumnValues_ReadAsSeparateRows()
	{

		var stats = new CleaningStats();
		var input =
			"┌────────┬────────┐\n" +
			"│ Header │ Value  │\n" +
			"├────────┼────────┤\n" +
			"│ Line   │ part 1 │\n" +
			"│ one    │ part 2 │\n" +
			"└────────┴────────┘";

		var result = _rule.Apply(input, stats);

		Assert.Contains("| Line | part 1 |\n| one | part 2 |", result);
		Assert.Equal(1, stats.Tables);

	}

	[Fact]
	public void TextWithoutTable_Unchanged()
	{

		var stats = new CleaningStats();
		var input = "plain text\nno tables here";

		var result = _rule.Apply(input, stats);

		Assert.Equal("plain text\nno tables here", result);
		Assert.Equal(0, stats.Tables);

	}

	[Fact]
	public void TextSurroundingTable_PreservedAndTableConverted()
	{

		var stats = new CleaningStats();
		var input =
			"before\n" +
			"┌──────┬──────┐\n" +
			"│ a    │ b    │\n" +
			"└──────┴──────┘\n" +
			"after";

		var result = _rule.Apply(input, stats);

		Assert.Equal("before\n| a | b |\n| --- | --- |\nafter", result);
		Assert.Equal(1, stats.Tables);

	}

	[Fact]
	public void TwoTablesInSameInput_BothConverted()
	{

		var stats = new CleaningStats();
		var input =
			"┌──┬──┐\n│ a│ b│\n└──┴──┘\n" +
			"middle\n" +
			"┌──┬──┐\n│ c│ d│\n└──┴──┘";

		var result = _rule.Apply(input, stats);

		Assert.Equal(2, stats.Tables);
		Assert.Contains("| a | b |", result);
		Assert.Contains("| c | d |", result);
		Assert.Contains("middle", result);

	}

	[Fact]
	public void SingleColumnTable_PassedThrough()
	{

		var stats = new CleaningStats();
		// No ┬ in top border => numCols would be 1 => parseBoxTable returns null.
		var input = "┌──────┐\n│ only │\n└──────┘";

		var result = _rule.Apply(input, stats);

		Assert.Equal(input, result);
		Assert.Equal(0, stats.Tables);

	}

	// The overwhelmingly common shape: one separator after the header, then the
	// data rows run consecutively. Previously every one of those rows was merged
	// into a single row, silently destroying the table.
	[Fact]
	public void ConsecutiveDataRows_WithoutSeparators_StayDistinct()
	{

		var stats = new CleaningStats();
		var input =
			"┌───────────────┬───────┬─────────┐\n" +
			"│ File          │ Lines │ Status  │\n" +
			"├───────────────┼───────┼─────────┤\n" +
			"│ session.ts    │ 64    │ updated │\n" +
			"│ middleware.ts │ 22    │ added   │\n" +
			"└───────────────┴───────┴─────────┘";

		var result = _rule.Apply(input, stats);

		var expected =
			"| File | Lines | Status |\n" +
			"| --- | --- | --- |\n" +
			"| session.ts | 64 | updated |\n" +
			"| middleware.ts | 22 | added |";
		Assert.Equal(expected, result);
		Assert.Equal(1, stats.Tables);

	}

	// A cell that overflowed its column wraps onto the next line, and the columns
	// it did not overflow are blank there. A blank first cell is the signal that
	// the line continues the row above rather than starting a new one.
	[Fact]
	public void WrappedCell_WithBlankFirstColumn_JoinedToRowAbove()
	{

		var stats = new CleaningStats();
		var input =
			"┌────────┬──────────────┐\n" +
			"│ Name   │ Notes        │\n" +
			"├────────┼──────────────┤\n" +
			"│ Alice  │ a long note  │\n" +
			"│        │ that wrapped │\n" +
			"│ Bob    │ short        │\n" +
			"└────────┴──────────────┘";

		var result = _rule.Apply(input, stats);

		var expected =
			"| Name | Notes |\n" +
			"| --- | --- |\n" +
			"| Alice | a long note that wrapped |\n" +
			"| Bob | short |";
		Assert.Equal(expected, result);
		Assert.Equal(1, stats.Tables);

	}

	// Claude Code, gum and most modern TUIs draw rounded boxes. The corner glyphs
	// are the only difference from the square style, so these must convert too.
	[Fact]
	public void RoundedCorners_ConvertedToMarkdown()
	{

		var stats = new CleaningStats();
		var input =
			"╭──────┬──────╮\n" +
			"│ Name │ Age  │\n" +
			"├──────┼──────┤\n" +
			"│ Alice│ 30   │\n" +
			"│ Bob  │ 25   │\n" +
			"╰──────┴──────╯";

		var result = _rule.Apply(input, stats);

		var expected = "| Name | Age |\n| --- | --- |\n| Alice | 30 |\n| Bob | 25 |";
		Assert.Equal(expected, result);
		Assert.Equal(1, stats.Tables);

	}

	[Fact]
	public void RoundedSingleColumnTable_PassedThrough()
	{

		var stats = new CleaningStats();
		var input = "╭──────╮\n│ only │\n╰──────╯";

		var result = _rule.Apply(input, stats);

		Assert.Equal(input, result);
		Assert.Equal(0, stats.Tables);

	}

	[Fact]
	public void RoundedTable_SurroundingTextPreserved()
	{

		var stats = new CleaningStats();
		var input =
			"before\n" +
			"╭──────┬──────╮\n" +
			"│ a    │ b    │\n" +
			"╰──────┴──────╯\n" +
			"after";

		var result = _rule.Apply(input, stats);

		Assert.Equal("before\n| a | b |\n| --- | --- |\nafter", result);
		Assert.Equal(1, stats.Tables);

	}

	// A blank first cell cannot continue a row that does not exist yet, so the
	// first line of a group always starts one.
	[Fact]
	public void GroupStartingWithBlankFirstCell_StartsARow()
	{

		var stats = new CleaningStats();
		var input =
			"┌──────┬──────┐\n" +
			"│      │ Age  │\n" +
			"├──────┼──────┤\n" +
			"│ Bob  │ 25   │\n" +
			"└──────┴──────┘";

		var result = _rule.Apply(input, stats);

		Assert.Equal("|   | Age |\n| --- | --- |\n| Bob | 25 |", result);
		Assert.Equal(1, stats.Tables);

	}
}
