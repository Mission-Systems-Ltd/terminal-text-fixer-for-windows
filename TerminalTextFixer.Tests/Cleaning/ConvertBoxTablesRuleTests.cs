using TerminalTextFixer.Cleaning;
using TerminalTextFixer.Cleaning.Rules;

namespace TerminalTextFixer.Tests.Cleaning;

public class ConvertBoxTablesRuleTests
{
	private readonly ConvertBoxTablesRule _rule = new();

	[Fact]
	public void SimpleTwoColumnTable_WithRowSeparators_ConvertedToMarkdown()
	{

		var stats = new CleaningStats();
		// JS treats consecutive │ lines (no ├ between) as a single multi-line
		// row. To get two distinct data rows we need explicit row separators.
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

	[Fact]
	public void MultiLineCells_JoinedWithSpace()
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

		Assert.Contains("| Line one | part 1 part 2 |", result);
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
}
