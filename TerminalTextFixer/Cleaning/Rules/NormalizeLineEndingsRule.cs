namespace TerminalTextFixer.Cleaning.Rules;

/// <summary>
/// Pipeline step 0 (spec/JS): CRLF -> LF, then bare CR -> LF. Downstream
/// rules can rely on \n being the only line separator.
/// </summary>
public sealed class NormalizeLineEndingsRule : ICleaningRule
{
	public string Apply(string input, CleaningStats stats)
	{

		if (input.IndexOf('\r') < 0) return input;

		var result = input.Replace("\r\n", "\n");
		if (result.IndexOf('\r') >= 0) result = result.Replace('\r', '\n');

		return result;

	}
}
