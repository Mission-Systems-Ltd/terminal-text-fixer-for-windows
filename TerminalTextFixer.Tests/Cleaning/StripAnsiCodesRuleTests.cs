using TerminalTextFixer.Cleaning;
using TerminalTextFixer.Cleaning.Rules;

namespace TerminalTextFixer.Tests.Cleaning;

public class StripAnsiCodesRuleTests
{
	private const char Esc = '\x1B';

	private readonly StripAnsiCodesRule _rule = new();

	[Fact]
	public void SgrColorCode_Stripped()
	{

		var stats = new CleaningStats();
		var input = $"{Esc}[31mred{Esc}[0m";

		var result = _rule.Apply(input, stats);

		Assert.Equal("red", result);
		Assert.Equal(2, stats.Ansi);

	}

	[Fact]
	public void CursorMovementSequence_Stripped()
	{

		var stats = new CleaningStats();
		var input = $"hello{Esc}[2Aworld";

		var result = _rule.Apply(input, stats);

		Assert.Equal("helloworld", result);
		Assert.Equal(1, stats.Ansi);

	}

	[Fact]
	public void OscSequence_Stripped_WithBell()
	{

		var stats = new CleaningStats();
		var input = $"prefix{Esc}]0;Window Title\x07suffix";

		var result = _rule.Apply(input, stats);

		Assert.Equal("prefixsuffix", result);
		Assert.Equal(1, stats.Ansi);

	}

	[Fact]
	public void OscSequence_Stripped_WithStringTerminator()
	{

		var stats = new CleaningStats();
		var input = $"prefix{Esc}]0;Title{Esc}\\suffix";

		var result = _rule.Apply(input, stats);

		Assert.Equal("prefixsuffix", result);
		Assert.Equal(1, stats.Ansi);

	}

	[Fact]
	public void CharsetSelection_Stripped()
	{

		var stats = new CleaningStats();
		var input = $"text{Esc}(Bmore";

		var result = _rule.Apply(input, stats);

		Assert.Equal("textmore", result);
		Assert.Equal(1, stats.Ansi);

	}

	[Fact]
	public void NoAnsiCodes_Unchanged()
	{

		var stats = new CleaningStats();

		var result = _rule.Apply("plain text\nmore plain", stats);

		Assert.Equal("plain text\nmore plain", result);
		Assert.Equal(0, stats.Ansi);

	}

	[Fact]
	public void MixedAnsiTypes_AllStripped()
	{

		var stats = new CleaningStats();
		// red SGR + reset + " " + OSC title + " " + charset + " end"
		// After stripping the four escapes, three literal spaces remain
		// between "red" and "end".
		var input = $"{Esc}[31mred{Esc}[0m {Esc}]0;Title\x07 {Esc}(B end";

		var result = _rule.Apply(input, stats);

		Assert.Equal("red   end", result);
		Assert.Equal(4, stats.Ansi);

	}

	[Fact]
	public void PrivateModeSequence_Stripped()
	{

		var stats = new CleaningStats();
		var input = $"{Esc}[?25hcursor on";

		var result = _rule.Apply(input, stats);

		Assert.Equal("cursor on", result);
		Assert.Equal(1, stats.Ansi);

	}
}
