using TerminalTextFixer.Cleaning;
using TerminalTextFixer.Cleaning.Rules;

namespace TerminalTextFixer.Tests.Cleaning;

public class TrimTrailingWhitespaceRuleTests
{
	private readonly TrimTrailingWhitespaceRule _rule = new();

	[Fact]
	public void TrailingSpaces_Trimmed_CountedOnce()
	{

		var stats = new CleaningStats();

		var result = _rule.Apply("hello   ", stats);

		Assert.Equal("hello", result);
		Assert.Equal(1, stats.WhitespaceLines);

	}

	[Fact]
	public void TrailingTabs_Trimmed()
	{

		var stats = new CleaningStats();

		var result = _rule.Apply("hello\t\t", stats);

		Assert.Equal("hello", result);
		Assert.Equal(1, stats.WhitespaceLines);

	}

	[Fact]
	public void MultipleLines_EachCountedSeparately()
	{

		var stats = new CleaningStats();

		var result = _rule.Apply("a  \nb   \nc\nd \t", stats);

		Assert.Equal("a\nb\nc\nd", result);
		Assert.Equal(3, stats.WhitespaceLines);

	}

	[Fact]
	public void NoTrailingWhitespace_Unchanged()
	{

		var stats = new CleaningStats();

		var result = _rule.Apply("clean", stats);

		Assert.Equal("clean", result);
		Assert.Equal(0, stats.WhitespaceLines);

	}

	[Fact]
	public void LeadingWhitespace_NotTouched()
	{

		var stats = new CleaningStats();

		var result = _rule.Apply("    indented", stats);

		Assert.Equal("    indented", result);
		Assert.Equal(0, stats.WhitespaceLines);

	}

	[Fact]
	public void WhitespaceOnlyLine_BecomesEmpty()
	{

		var stats = new CleaningStats();

		var result = _rule.Apply("hello\n    \nworld", stats);

		Assert.Equal("hello\n\nworld", result);
		Assert.Equal(1, stats.WhitespaceLines);

	}
}
