namespace TerminalTextFixer.Cleaning.Rules;

/// <summary>
/// Pipeline step 5: tabs become four spaces. Counts each tab character.
/// </summary>
public sealed class NormalizeTabsRule : ICleaningRule
{
	private const string FourSpaces = "    ";

	public string Apply(string input, CleaningStats stats)
	{

		if (input.IndexOf('\t') < 0) return input;

		var count = 0;
		for (var i = 0; i < input.Length; i++) if (input[i] == '\t') count++;

		stats.Tabs += count;
		return input.Replace("\t", FourSpaces);

	}
}
