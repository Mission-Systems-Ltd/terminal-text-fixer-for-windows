namespace TerminalTextFixer.Cleaning.Rules;

/// <summary>
/// Pipeline step 7.5: if the majority of non-blank lines share a common
/// leading indent of two or more spaces, remove that indent. Indent-0
/// lines (e.g. ● headers) and indent-1 lines (treated as copy artifacts
/// by the JS reference) are excluded from the "common" calculation but
/// have any leading whitespace stripped when the rule fires.
/// stats.Dedented carries the number of spaces removed.
/// </summary>
public sealed class StripCommonIndentRule : ICleaningRule
{
	public string Apply(string input, CleaningStats stats)
	{

		var lines = input.Split('\n');
		var indents = new List<int>();

		foreach (var line in lines)
		{
			if (line.Trim().Length == 0) continue;
			indents.Add(LeadingSpaceCount(line));
		}

		if (indents.Count == 0) return input;

		var nonZero = indents.Where(i => i >= 2).ToList();
		if (nonZero.Count == 0 || nonZero.Count <= indents.Count / 2.0) return input;

		var commonIndent = nonZero.Min();
		if (commonIndent <= 0) return input;

		stats.Dedented = commonIndent;

		for (var i = 0; i < lines.Length; i++)
		{

			var line = lines[i];
			if (line.Trim().Length == 0) continue;

			var indent = LeadingSpaceCount(line);
			lines[i] = indent >= commonIndent
				? line.Substring(commonIndent)
				: line.TrimStart(' ');

		}

		return string.Join("\n", lines);

	}

	private static int LeadingSpaceCount(string line)
	{
		var count = 0;
		while (count < line.Length && line[count] == ' ') count++;
		return count;
	}
}
