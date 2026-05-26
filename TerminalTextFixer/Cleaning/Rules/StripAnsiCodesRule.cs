using System.Text.RegularExpressions;

namespace TerminalTextFixer.Cleaning.Rules;

/// <summary>
/// Pipeline step 1: strips three categories of ANSI escape sequences:
/// SGR / cursor (CSI), OSC (terminal title etc.), and character-set
/// selection. Each pass increments stats.Ansi by the number of matches.
/// Direct port of the three JS regexes; do not collapse them into one
/// without re-validating against the JS reference output.
/// </summary>
public sealed class StripAnsiCodesRule : ICleaningRule
{
	private static readonly Regex SgrAndCursor = new(@"\x1b\[\??[0-9;]*[a-zA-Z~]", RegexOptions.Compiled);
	private static readonly Regex Osc = new(@"\x1b\].*?(?:\x07|\x1b\\)", RegexOptions.Compiled);
	private static readonly Regex CharsetSelect = new(@"\x1b[()][AB012]", RegexOptions.Compiled);

	public string Apply(string input, CleaningStats stats)
	{

		if (input.IndexOf('\x1b') < 0) return input;

		var result = SgrAndCursor.Replace(input, _ => { stats.Ansi++; return string.Empty; });
		result = Osc.Replace(result, _ => { stats.Ansi++; return string.Empty; });
		result = CharsetSelect.Replace(result, _ => { stats.Ansi++; return string.Empty; });

		return result;

	}
}
