using System.Text.RegularExpressions;

namespace TerminalTextFixer.Cleaning.Rules;

/// <summary>
/// Pipeline step 8: detects Unicode box-drawing tables (┌─┬┐│├┼┤└┴┘)
/// and rewrites them as Markdown tables. Multi-line cells inside a row
/// group are joined with a single space. If a table can't be parsed
/// (e.g. only one column - no ┬ in the top border), the original lines
/// pass through unchanged.
/// </summary>
public sealed class ConvertBoxTablesRule : ICleaningRule
{
	private static readonly Regex TopBorderTrimmed = new(@"^┌", RegexOptions.Compiled);
	private static readonly Regex TableLineTrimmed = new(@"^[│├└]", RegexOptions.Compiled);
	private static readonly Regex BottomBorderTrimmed = new(@"^└", RegexOptions.Compiled);
	private static readonly Regex SeparatorTrimmed = new(@"^[┌├└]", RegexOptions.Compiled);
	private static readonly Regex DataRowTrimmed = new(@"^│", RegexOptions.Compiled);

	public string Apply(string input, CleaningStats stats)
	{

		if (input.IndexOf('┌') < 0) return input;

		var lines = input.Split('\n');
		var result = new List<string>(lines.Length);
		var i = 0;

		while (i < lines.Length)
		{

			if (TopBorderTrimmed.IsMatch(lines[i].TrimStart()))
			{
				var tableLines = new List<string> { lines[i] };
				var j = i + 1;

				while (j < lines.Length)
				{
					var trimmed = lines[j].Trim();
					if (!TableLineTrimmed.IsMatch(trimmed)) break;

					tableLines.Add(lines[j]);
					if (BottomBorderTrimmed.IsMatch(trimmed)) { j++; break; }
					j++;
				}

				var markdown = TryParseBoxTable(tableLines);
				if (markdown is not null)
				{
					stats.Tables++;
					result.Add(markdown);
				}
				else
				{
					result.AddRange(tableLines);
				}

				i = j;
			}
			else
			{
				result.Add(lines[i]);
				i++;
			}

		}

		return string.Join("\n", result);

	}

	private static string? TryParseBoxTable(IReadOnlyList<string> tableLines)
	{

		var topBorder = tableLines[0];
		var numCols = topBorder.Count(c => c == '┬') + 1;
		if (numCols < 2) return null;

		var dataGroups = new List<List<string>>();
		var currentGroup = new List<string>();

		foreach (var line in tableLines)
		{

			var trimmed = line.Trim();

			if (SeparatorTrimmed.IsMatch(trimmed))
			{
				if (currentGroup.Count > 0)
				{
					dataGroups.Add(currentGroup);
					currentGroup = new List<string>();
				}
			}
			else if (DataRowTrimmed.IsMatch(trimmed))
			{
				currentGroup.Add(line);
			}

		}

		if (currentGroup.Count > 0) dataGroups.Add(currentGroup);
		if (dataGroups.Count == 0) return null;

		var rows = new List<string[]>();

		foreach (var group in dataGroups)
		{

			var cells = new string[numCols];
			for (var c = 0; c < numCols; c++) cells[c] = string.Empty;

			foreach (var line in group)
			{

				var parts = line.Split('│');
				for (var col = 0; col < numCols; col++)
				{
					var partIndex = col + 1;
					if (partIndex >= parts.Length) continue;

					var content = parts[partIndex].Trim();
					if (content.Length == 0) continue;

					cells[col] = cells[col].Length == 0 ? content : $"{cells[col]} {content}";
				}

			}

			rows.Add(cells);

		}

		if (rows.Count == 0) return null;

		var output = new List<string>();
		output.Add(FormatRow(rows[0]));
		output.Add("| " + string.Join(" | ", Enumerable.Repeat("---", numCols)) + " |");
		for (var r = 1; r < rows.Count; r++) output.Add(FormatRow(rows[r]));

		return string.Join("\n", output);

	}

	private static string FormatRow(string[] cells) =>
		"| " + string.Join(" | ", cells.Select(c => c.Length == 0 ? " " : c)) + " |";
}
