using TerminalTextFixer.Cleaning;
using TerminalTextFixer.Cleaning.Rules;

namespace TerminalTextFixer.Tests.Cleaning;

public class ProcessCarriageReturnsRuleTests
{
	private readonly ProcessCarriageReturnsRule _rule = new();

	[Fact]
	public void ProgressBarFrames_CollapseToFinal()
	{

		var stats = new CleaningStats();

		var result = _rule.Apply("[##__]\r[####]", stats);

		Assert.Equal("[####]", result);
		Assert.Equal(1, stats.CarriageReturns);

	}

	[Fact]
	public void ShortSegmentAfterLonger_OverlaysFromStart()
	{

		var stats = new CleaningStats();

		var result = _rule.Apply("abcdef\rxy", stats);

		Assert.Equal("xycdef", result);
		Assert.Equal(1, stats.CarriageReturns);

	}

	[Fact]
	public void LongerSegmentAfterShorter_ExtendsResult()
	{

		var stats = new CleaningStats();

		var result = _rule.Apply("ab\rxyz", stats);

		Assert.Equal("xyz", result);
		Assert.Equal(1, stats.CarriageReturns);

	}

	[Fact]
	public void NoCarriageReturn_Unchanged()
	{

		var stats = new CleaningStats();

		var result = _rule.Apply("hello world", stats);

		Assert.Equal("hello world", result);
		Assert.Equal(0, stats.CarriageReturns);

	}

	[Fact]
	public void MultipleCarriageReturnsOnLine_AllCounted()
	{

		var stats = new CleaningStats();

		var result = _rule.Apply("a\rb\rc\rd", stats);

		Assert.Equal("d", result);
		Assert.Equal(3, stats.CarriageReturns);

	}

	[Fact]
	public void EachLineProcessedIndependently()
	{

		var stats = new CleaningStats();

		var result = _rule.Apply("abc\rxy\nfoo\rbar", stats);

		Assert.Equal("xyc\nbar", result);
		Assert.Equal(2, stats.CarriageReturns);

	}
}
