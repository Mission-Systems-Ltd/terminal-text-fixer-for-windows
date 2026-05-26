using TerminalTextFixer.Cleaning;
using TerminalTextFixer.Cleaning.Rules;

namespace TerminalTextFixer.Tests.Cleaning;

public class NormalizeTabsRuleTests
{
	private readonly NormalizeTabsRule _rule = new();

	[Fact]
	public void SingleTab_BecomesFourSpaces()
	{

		var stats = new CleaningStats();

		var result = _rule.Apply("a\tb", stats);

		Assert.Equal("a    b", result);
		Assert.Equal(1, stats.Tabs);

	}

	[Fact]
	public void MultipleTabs_AllReplaced_AllCounted()
	{

		var stats = new CleaningStats();

		var result = _rule.Apply("a\tb\tc", stats);

		Assert.Equal("a    b    c", result);
		Assert.Equal(2, stats.Tabs);

	}

	[Fact]
	public void NoTabs_Unchanged()
	{

		var stats = new CleaningStats();

		var result = _rule.Apply("no tabs here", stats);

		Assert.Equal("no tabs here", result);
		Assert.Equal(0, stats.Tabs);

	}

	[Fact]
	public void TabsAcrossLines_AllCounted()
	{

		var stats = new CleaningStats();

		var result = _rule.Apply("a\tb\nc\td", stats);

		Assert.Equal("a    b\nc    d", result);
		Assert.Equal(2, stats.Tabs);

	}
}
