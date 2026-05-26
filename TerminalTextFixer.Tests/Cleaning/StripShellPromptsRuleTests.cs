using TerminalTextFixer.Cleaning;
using TerminalTextFixer.Cleaning.Rules;

namespace TerminalTextFixer.Tests.Cleaning;

public class StripShellPromptsRuleTests
{
	private static StripShellPromptsRule Enabled() => new(new CleanerOptions { StripShellPrompts = true });

	private static StripShellPromptsRule Disabled() => new(new CleanerOptions { StripShellPrompts = false });

	[Fact]
	public void Disabled_PassesThroughUnchanged()
	{

		var stats = new CleaningStats();
		var rule = Disabled();

		var result = rule.Apply("user@host:~$ ls -la", stats);

		Assert.Equal("user@host:~$ ls -la", result);
		Assert.Equal(0, stats.Prompts);

	}

	[Fact]
	public void BashPrompt_StrippedWithCommand()
	{

		var stats = new CleaningStats();

		var result = Enabled().Apply("user@host:~$ ls -la", stats);

		Assert.Equal("ls -la", result);
		Assert.Equal(1, stats.Prompts);

	}

	[Fact]
	public void BashPromptInPath_StrippedWithCommand()
	{

		var stats = new CleaningStats();

		var result = Enabled().Apply("dan@laptop:~/src/proj$ git status", stats);

		Assert.Equal("git status", result);
		Assert.Equal(1, stats.Prompts);

	}

	[Fact]
	public void BashPromptWithVenv_Stripped()
	{

		var stats = new CleaningStats();

		var result = Enabled().Apply("(venv) user@host:~$ python", stats);

		Assert.Equal("python", result);
		Assert.Equal(1, stats.Prompts);

	}

	[Fact]
	public void PowerShellPrompt_Stripped()
	{

		var stats = new CleaningStats();

		var result = Enabled().Apply(@"PS C:\Users\dan> Get-ChildItem", stats);

		Assert.Equal("Get-ChildItem", result);
		Assert.Equal(1, stats.Prompts);

	}

	[Fact]
	public void WindowsCmdPrompt_NoSpaceAfterArrow_StrippedWithCommand()
	{

		var stats = new CleaningStats();

		var result = Enabled().Apply(@"C:\Users\danie>echo hello", stats);

		Assert.Equal("echo hello", result);
		Assert.Equal(1, stats.Prompts);

	}

	[Fact]
	public void WindowsCmdPrompt_WithSpaceAfterArrow_StrippedWithCommand()
	{

		var stats = new CleaningStats();

		var result = Enabled().Apply(@"C:\Users\danie> dir", stats);

		Assert.Equal("dir", result);
		Assert.Equal(1, stats.Prompts);

	}

	[Fact]
	public void WindowsCmdPrompt_BarePrompt_LineDropped()
	{

		var stats = new CleaningStats();

		var result = Enabled().Apply("C:\\Users\\danie>\nnext line", stats);

		Assert.Equal("next line", result);
		Assert.Equal(1, stats.Prompts);

	}

	[Fact]
	public void WindowsCmdSession_MultiLine_PromptsStrippedTranscriptReadable()
	{

		var stats = new CleaningStats();
		var input = "C:\\Users\\danie>echo hello\nhello\n\nC:\\Users\\danie>";

		var result = Enabled().Apply(input, stats);

		Assert.Equal("echo hello\nhello\n", result);
		Assert.Equal(2, stats.Prompts);

	}

	[Fact]
	public void PythonReplPrompt_Stripped()
	{

		var stats = new CleaningStats();

		var result = Enabled().Apply(">>> print('hi')", stats);

		Assert.Equal("print('hi')", result);
		Assert.Equal(1, stats.Prompts);

	}

	[Fact]
	public void IrbPrompt_Stripped()
	{

		var stats = new CleaningStats();

		var result = Enabled().Apply("irb(main):001:0> puts 'hi'", stats);

		Assert.Equal("puts 'hi'", result);
		Assert.Equal(1, stats.Prompts);

	}

	[Fact]
	public void MysqlPrompt_Stripped()
	{

		var stats = new CleaningStats();

		var result = Enabled().Apply("mysql> SELECT 1;", stats);

		Assert.Equal("SELECT 1;", result);
		Assert.Equal(1, stats.Prompts);

	}

	[Fact]
	public void GenericDollarPrompt_Stripped()
	{

		var stats = new CleaningStats();

		var result = Enabled().Apply("$ ls", stats);

		Assert.Equal("ls", result);
		Assert.Equal(1, stats.Prompts);

	}

	[Fact]
	public void PromptOnEmptyLine_LineDropped()
	{

		var stats = new CleaningStats();

		var result = Enabled().Apply("$ \nls -la", stats);

		Assert.Equal("ls -la", result);
		Assert.Equal(1, stats.Prompts);

	}

	[Fact]
	public void LineWithoutPrompt_Unchanged()
	{

		var stats = new CleaningStats();

		var result = Enabled().Apply("plain output", stats);

		Assert.Equal("plain output", result);
		Assert.Equal(0, stats.Prompts);

	}

	[Fact]
	public void MultiLineSession_AllPromptsStripped()
	{

		var stats = new CleaningStats();
		var input = "user@host:~$ ls\nfoo bar\nuser@host:~$ pwd\n/home/user";

		var result = Enabled().Apply(input, stats);

		Assert.Equal("ls\nfoo bar\npwd\n/home/user", result);
		Assert.Equal(2, stats.Prompts);

	}
}
