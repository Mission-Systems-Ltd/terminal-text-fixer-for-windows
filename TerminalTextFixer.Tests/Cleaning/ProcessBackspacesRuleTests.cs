using TerminalTextFixer.Cleaning;
using TerminalTextFixer.Cleaning.Rules;

namespace TerminalTextFixer.Tests.Cleaning;

public class ProcessBackspacesRuleTests
{
	private readonly ProcessBackspacesRule _rule = new();

	[Fact]
	public void ManPageBoldOverprinting_ResolvesToCleanText()
	{

		var stats = new CleaningStats();

		// "bold" rendered as bold via overprinting: each char written twice with \b between.
		var result = _rule.Apply("b\bbo\bol\bld\bd", stats);

		Assert.Equal("bold", result);
		Assert.Equal(1, stats.Backspaces);

	}

	[Fact]
	public void SingleCharacterOverprint_ResolvesToFinal()
	{

		var stats = new CleaningStats();

		var result = _rule.Apply("a\bb", stats);

		Assert.Equal("b", result);
		Assert.Equal(1, stats.Backspaces);

	}

	[Fact]
	public void BackspaceAtStartOfLine_PopOnEmptyIsNoop()
	{

		var stats = new CleaningStats();

		var result = _rule.Apply("\bx", stats);

		Assert.Equal("x", result);
		Assert.Equal(1, stats.Backspaces);

	}

	[Fact]
	public void MultipleConsecutiveBackspaces_PopMultiple()
	{

		var stats = new CleaningStats();

		var result = _rule.Apply("abc\b\b\b", stats);

		Assert.Equal("", result);
		Assert.Equal(1, stats.Backspaces);

	}

	[Fact]
	public void NoBackspace_Unchanged()
	{

		var stats = new CleaningStats();

		var result = _rule.Apply("plain text", stats);

		Assert.Equal("plain text", result);
		Assert.Equal(0, stats.Backspaces);

	}

	[Fact]
	public void StatsCountedPerLineNotPerBackspace()
	{

		var stats = new CleaningStats();

		var result = _rule.Apply("a\bb\bc\nx\by", stats);

		Assert.Equal("c\ny", result);
		Assert.Equal(2, stats.Backspaces);

	}
}
