using TerminalTextFixer.Cleaning;
using TerminalTextFixer.Cleaning.Rules;

namespace TerminalTextFixer.Tests.Cleaning;

public class NormalizeLineEndingsRuleTests
{
	private readonly NormalizeLineEndingsRule _rule = new();
	private readonly CleaningStats _stats = new();

	[Fact]
	public void Crlf_ConvertedToLf()
	{
		Assert.Equal("a\nb\nc", _rule.Apply("a\r\nb\r\nc", _stats));
	}

	[Fact]
	public void BareCr_ConvertedToLf()
	{
		Assert.Equal("a\nb\nc", _rule.Apply("a\rb\rc", _stats));
	}

	[Fact]
	public void Lf_Unchanged()
	{
		Assert.Equal("a\nb\nc", _rule.Apply("a\nb\nc", _stats));
	}

	[Fact]
	public void MixedEndings_AllBecomeLf()
	{
		Assert.Equal("a\nb\nc\nd", _rule.Apply("a\r\nb\rc\nd", _stats));
	}

	[Fact]
	public void NoLineEnding_Unchanged()
	{
		Assert.Equal("hello", _rule.Apply("hello", _stats));
	}

	[Fact]
	public void Empty_Empty()
	{
		Assert.Equal("", _rule.Apply("", _stats));
	}
}
