using TerminalTextFixer.Cleaning;
using TerminalTextFixer.Cleaning.Rules;

namespace TerminalTextFixer.Tests.Cleaning;

public class StripCommonIndentRuleTests
{
	private readonly StripCommonIndentRule _rule = new();

	[Fact]
	public void AllLinesIndentedBy4_StripsFour()
	{

		var stats = new CleaningStats();
		var input = "    line 1\n    line 2\n    line 3";

		var result = _rule.Apply(input, stats);

		Assert.Equal("line 1\nline 2\nline 3", result);
		Assert.Equal(4, stats.Dedented);

	}

	[Fact]
	public void MixedIndents_StripsMinimum()
	{

		var stats = new CleaningStats();
		var input = "  a\n    b\n  c";

		var result = _rule.Apply(input, stats);

		Assert.Equal("a\n  b\nc", result);
		Assert.Equal(2, stats.Dedented);

	}

	[Fact]
	public void OutlierAtIndentZero_GetsLeadingSpacesStrippedToo()
	{

		var stats = new CleaningStats();
		// Header at indent 0 should still produce a no-leading-space line
		// after we strip the common (>=2) indent from the rest.
		var input = "header\n    body 1\n    body 2\n    body 3";

		var result = _rule.Apply(input, stats);

		Assert.Equal("header\nbody 1\nbody 2\nbody 3", result);
		Assert.Equal(4, stats.Dedented);

	}

	[Fact]
	public void IndentOfOne_IgnoredAsCopyArtifact()
	{

		var stats = new CleaningStats();
		// indent-1 lines are filtered out; only indent-2+ counts toward majority.
		var input = " line a\n  line b\n  line c\n  line d";

		var result = _rule.Apply(input, stats);

		Assert.Equal("line a\nline b\nline c\nline d", result);
		Assert.Equal(2, stats.Dedented);

	}

	[Fact]
	public void LessThanMajorityIndented_LeftAlone()
	{

		var stats = new CleaningStats();
		// Two indented lines out of five non-blank - not a majority, nothing stripped.
		var input = "a\nb\nc\n    d\n    e";

		var result = _rule.Apply(input, stats);

		Assert.Equal("a\nb\nc\n    d\n    e", result);
		Assert.Equal(0, stats.Dedented);

	}

	[Fact]
	public void BlankLinesPreserved()
	{

		var stats = new CleaningStats();
		var input = "    a\n\n    b";

		var result = _rule.Apply(input, stats);

		Assert.Equal("a\n\nb", result);
		Assert.Equal(4, stats.Dedented);

	}

	[Fact]
	public void NoIndentAnywhere_LeftAlone()
	{

		var stats = new CleaningStats();
		var input = "a\nb\nc";

		var result = _rule.Apply(input, stats);

		Assert.Equal("a\nb\nc", result);
		Assert.Equal(0, stats.Dedented);

	}
}
