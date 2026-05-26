using System.Text;
using System.Text.RegularExpressions;

namespace TerminalTextFixer.Cleaning.Rules;

/// <summary>
/// Pipeline step 6 (conditional on CleanerOptions.StripShellPrompts):
/// removes the leading shell / REPL prompt from each line. Six patterns
/// checked in order, mirroring the JS reference. If a line consists of
/// nothing but a prompt the line is dropped entirely (matches the JS
/// filter(line =&gt; line !== null) behaviour).
/// </summary>
public sealed class StripShellPromptsRule : ICleaningRule
{
	private static readonly Regex[] Patterns =
	{
		// bash / zsh: optional (venv) prefix, user@host:path with $/#/% terminator.
		new(@"^(?:\([^)]+\)\s*)?[\w.-]+@[\w.-]+:[~/][\w/._-]*[$#%](\s+|$)", RegexOptions.Compiled),
		// PowerShell: PS C:\path>
		new(@"^PS [A-Z]:\\[^>]*>(\s+|$)", RegexOptions.Compiled),
		// Windows path: C:\path>  (cmd.exe default, and PowerShell when its
		// prompt function is customised to drop the "PS " prefix). cmd
		// doesn't put a space between > and the command, so \s* (not \s+)
		// is correct here. Listed AFTER the PS pattern so "PS C:\..." is
		// eaten by the more specific match first.
		new(@"^[A-Z]:\\[^>]*>\s*", RegexOptions.Compiled),
		// Python REPL: >>>
		new(@"^>>>(\s+|$)", RegexOptions.Compiled),
		// Ruby IRB: irb(main):001:0>
		new(@"^irb[^>]*>(\s+|$)", RegexOptions.Compiled),
		// MySQL: mysql>
		new(@"^mysql>(\s+|$)", RegexOptions.Compiled),
		// Generic: optional (venv) prefix, single $/#/%/> terminator.
		new(@"^(?:\([^)]+\)\s*)?[$#%>](\s+|$)", RegexOptions.Compiled)
	};

	private readonly CleanerOptions _options;

	public StripShellPromptsRule(CleanerOptions options)
	{
		_options = options;
	}

	public string Apply(string input, CleaningStats stats)
	{

		if (!_options.StripShellPrompts) return input;

		var lines = input.Split('\n');
		var output = new StringBuilder(input.Length);
		var first = true;

		foreach (var line in lines)
		{

			var stripped = TryStripPrompt(line, out var matched);

			if (matched)
			{
				stats.Prompts++;
				if (string.IsNullOrWhiteSpace(stripped)) continue;
			}
			else
			{
				stripped = line;
			}

			if (!first) output.Append('\n');
			output.Append(stripped);
			first = false;

		}

		return output.ToString();

	}

	private static string TryStripPrompt(string line, out bool matched)
	{

		foreach (var pattern in Patterns)
		{
			var match = pattern.Match(line);
			if (match.Success)
			{
				matched = true;
				return line.Substring(match.Length);
			}
		}

		matched = false;
		return line;

	}
}
