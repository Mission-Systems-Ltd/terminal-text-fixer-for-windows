using System.Text;

namespace TerminalTextFixer.Cleaning.Rules;

/// <summary>
/// Pipeline step 3: resolves backspace overprinting (e.g. man pages use
/// `x\bx` to render bold x). Per line: \b removes the previously
/// pushed character (no-op if empty); any other character is appended.
/// Stats counts once per line containing any backspace, matching the
/// JS reference's "lines affected" semantics.
/// </summary>
public sealed class ProcessBackspacesRule : ICleaningRule
{
	public string Apply(string input, CleaningStats stats)
	{

		if (input.IndexOf('\b') < 0) return input;

		var lines = input.Split('\n');

		for (var li = 0; li < lines.Length; li++)
		{
			var line = lines[li];
			if (line.IndexOf('\b') < 0) continue;

			stats.Backspaces++;

			var buffer = new StringBuilder();
			foreach (var ch in line)
			{
				if (ch == '\b')
				{
					if (buffer.Length > 0) buffer.Length--;
				}
				else
				{
					buffer.Append(ch);
				}
			}

			lines[li] = buffer.ToString();
		}

		return string.Join("\n", lines);

	}
}
