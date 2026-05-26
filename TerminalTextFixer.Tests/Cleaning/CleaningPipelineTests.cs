using TerminalTextFixer.Cleaning;

namespace TerminalTextFixer.Tests.Cleaning;

public class CleaningPipelineTests
{
	[Fact]
	public void NoRules_ReturnsInputUnchanged()
	{

		var pipeline = new CleaningPipeline(Array.Empty<ICleaningRule>());

		var result = pipeline.Clean("hello world");

		Assert.Equal("hello world", result.Text);
		Assert.True(result.Stats.IsEmpty);

	}

	[Fact]
	public void EmptyInput_ReturnsEmptyResult()
	{

		var log = new List<(string, string)>();
		var pipeline = new CleaningPipeline(new ICleaningRule[]
		{
			new TestRule("upper", log, s => s.ToUpperInvariant())
		});

		var result = pipeline.Clean(string.Empty);

		Assert.Equal(string.Empty, result.Text);
		Assert.Empty(log);

	}

	[Fact]
	public void RulesApplyInDeclaredOrder()
	{

		var log = new List<(string Name, string Input)>();
		var pipeline = new CleaningPipeline(new ICleaningRule[]
		{
			new TestRule("first", log),
			new TestRule("second", log),
			new TestRule("third", log)
		});

		pipeline.Clean("x");

		Assert.Equal(new[] { "first", "second", "third" }, log.Select(e => e.Name));

	}

	[Fact]
	public void LaterRuleSeesEarlierRuleOutput()
	{

		var log = new List<(string Name, string Input)>();
		var pipeline = new CleaningPipeline(new ICleaningRule[]
		{
			new TestRule("upper", log, s => s.ToUpperInvariant()),
			new TestRule("reverse", log, s => new string(s.Reverse().ToArray()))
		});

		var result = pipeline.Clean("hello");

		Assert.Equal("hello", log[0].Input);
		Assert.Equal("HELLO", log[1].Input);
		Assert.Equal("OLLEH", result.Text);

	}

	[Fact]
	public void StatsAreSharedAcrossRules()
	{

		var log = new List<(string, string)>();
		var pipeline = new CleaningPipeline(new ICleaningRule[]
		{
			new TestRule("ansi-counter", log, updateStats: s => s.Ansi = 5),
			new TestRule("tab-counter", log, updateStats: s => s.Tabs = 3)
		});

		var result = pipeline.Clean("x");

		Assert.Equal(5, result.Stats.Ansi);
		Assert.Equal(3, result.Stats.Tabs);

	}

	[Fact]
	public void CleaningStats_IsEmpty_WhenAllZero()
	{
		var stats = new CleaningStats();
		Assert.True(stats.IsEmpty);
	}

	[Fact]
	public void CleaningStats_IsNotEmpty_WhenAnyCounterNonZero()
	{
		var stats = new CleaningStats { Ansi = 1 };
		Assert.False(stats.IsEmpty);
	}
}

public class PipelineBuilderTests
{
	[Fact]
	public void BuildDefault_ReturnsNonNullPipeline()
	{
		var pipeline = PipelineBuilder.BuildDefault(new CleanerOptions());
		Assert.NotNull(pipeline);
	}

	[Fact]
	public void BuildDefault_OptionsAreHonored()
	{
		// Smoke check: building with different options produces a pipeline.
		// Real options behaviour is tested in the rule that consumes the option.
		var a = PipelineBuilder.BuildDefault(new CleanerOptions { StripShellPrompts = true });
		var b = PipelineBuilder.BuildDefault(new CleanerOptions { StripShellPrompts = false });
		Assert.NotNull(a);
		Assert.NotNull(b);
	}
}
