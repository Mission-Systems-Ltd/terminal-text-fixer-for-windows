using TerminalTextFixer.Cleaning;

namespace TerminalTextFixer.Tests.Cleaning;

public class CleaningStatsTests
{
	[Fact]
	public void ToSummary_EmptyStats_ReturnsEmptyString()
	{
		Assert.Equal(string.Empty, new CleaningStats().ToSummary());
	}

	[Fact]
	public void ToSummary_SingleAnsiCode_UsesSingularForm()
	{
		Assert.Equal("stripped 1 ANSI code", new CleaningStats { Ansi = 1 }.ToSummary());
	}

	[Fact]
	public void ToSummary_MultipleAnsiCodes_UsesPluralForm()
	{
		Assert.Equal("stripped 5 ANSI codes", new CleaningStats { Ansi = 5 }.ToSummary());
	}

	[Fact]
	public void ToSummary_AllCountersSet_JoinsWithCommas()
	{

		var stats = new CleaningStats
		{
			Ansi = 3,
			CarriageReturns = 2,
			Backspaces = 1,
			WhitespaceLines = 4,
			Tabs = 6,
			Prompts = 2,
			Quotes = 1,
			Dedented = 2,
			Tables = 1,
			Reflowed = 3
		};

		var summary = stats.ToSummary();

		Assert.Contains("stripped 3 ANSI codes", summary, StringComparison.Ordinal);
		Assert.Contains("merged 2 carriage returns", summary, StringComparison.Ordinal);
		Assert.Contains("resolved 1 backspace line", summary, StringComparison.Ordinal);
		Assert.Contains("trimmed 4 trailing spaces", summary, StringComparison.Ordinal);
		Assert.Contains("converted 6 tabs", summary, StringComparison.Ordinal);
		Assert.Contains("stripped 2 prompts", summary, StringComparison.Ordinal);
		Assert.Contains("stripped 1 quote marker", summary, StringComparison.Ordinal);
		Assert.Contains("dedented 2 spaces", summary, StringComparison.Ordinal);
		Assert.Contains("converted 1 table", summary, StringComparison.Ordinal);
		Assert.Contains("reflowed 3 paragraphs", summary, StringComparison.Ordinal);

		Assert.Contains(", ", summary, StringComparison.Ordinal);

	}

	[Fact]
	public void ToSummary_DedentedOne_UsesSingularSpace()
	{
		Assert.Equal("dedented 1 space", new CleaningStats { Dedented = 1 }.ToSummary());
	}

	[Fact]
	public void ToSummary_DedentedMultiple_UsesPluralSpaces()
	{
		Assert.Equal("dedented 4 spaces", new CleaningStats { Dedented = 4 }.ToSummary());
	}

	[Theory]
	[InlineData(1, "trimmed 1 trailing space")]
	[InlineData(2, "trimmed 2 trailing spaces")]
	public void ToSummary_WhitespaceLines_SingularAndPlural(int count, string expected)
	{
		Assert.Equal(expected, new CleaningStats { WhitespaceLines = count }.ToSummary());
	}

	[Theory]
	[InlineData(1, "reflowed 1 paragraph")]
	[InlineData(2, "reflowed 2 paragraphs")]
	public void ToSummary_Reflowed_SingularAndPlural(int count, string expected)
	{
		Assert.Equal(expected, new CleaningStats { Reflowed = count }.ToSummary());
	}
}
