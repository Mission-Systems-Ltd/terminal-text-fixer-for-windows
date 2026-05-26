using System.Text.RegularExpressions;

namespace TerminalTextFixer.Cleaning.Rules;

/// <summary>
/// Pipeline step 4: removes trailing spaces and tabs from each line.
/// Counts once per line that had any trailing whitespace - the JS
/// reference counts the same way (per line, not per space).
/// </summary>
public sealed class TrimTrailingWhitespaceRule : ICleaningRule
{
	private static readonly Regex Pattern = new(@"[ \t]+$", RegexOptions.Compiled | RegexOptions.Multiline);

	public string Apply(string input, CleaningStats stats)
	{

		var count = 0;

		var result = Pattern.Replace(input, _ => { count++; return string.Empty; });

		stats.WhitespaceLines += count;
		return result;

	}
}
