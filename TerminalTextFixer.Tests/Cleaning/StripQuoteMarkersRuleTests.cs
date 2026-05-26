using TerminalTextFixer.Cleaning;
using TerminalTextFixer.Cleaning.Rules;

namespace TerminalTextFixer.Tests.Cleaning;

public class StripQuoteMarkersRuleTests
{
	private readonly StripQuoteMarkersRule _rule = new();

	[Fact]
	public void QuoteMarker_AtStartOfLine_Removed()
	{

		var stats = new CleaningStats();

		var result = _rule.Apply("▎ hello", stats);

		Assert.Equal("hello", result);
		Assert.Equal(1, stats.Quotes);

	}

	[Fact]
	public void IndentedQuoteMarker_RemovedWithLeadingSpaces()
	{

		var stats = new CleaningStats();

		var result = _rule.Apply("  ▎ hello", stats);

		Assert.Equal("hello", result);
		Assert.Equal(1, stats.Quotes);

	}

	[Fact]
	public void MultipleLines_EachCounted()
	{

		var stats = new CleaningStats();

		var result = _rule.Apply("▎ line1\n▎ line2\nplain", stats);

		Assert.Equal("line1\nline2\nplain", result);
		Assert.Equal(2, stats.Quotes);

	}

	[Fact]
	public void QuoteMarker_NotAtStart_NotRemoved()
	{

		var stats = new CleaningStats();

		var result = _rule.Apply("text ▎ more", stats);

		Assert.Equal("text ▎ more", result);
		Assert.Equal(0, stats.Quotes);

	}

	[Fact]
	public void NoQuoteMarker_Unchanged()
	{

		var stats = new CleaningStats();

		var result = _rule.Apply("plain text\nanother line", stats);

		Assert.Equal("plain text\nanother line", result);
		Assert.Equal(0, stats.Quotes);

	}

	[Fact]
	public void QuoteMarkerWithoutSpace_StillRemoved()
	{

		var stats = new CleaningStats();

		var result = _rule.Apply("▎tight", stats);

		Assert.Equal("tight", result);
		Assert.Equal(1, stats.Quotes);

	}
}
