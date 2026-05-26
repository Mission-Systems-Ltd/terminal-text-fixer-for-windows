using System.Text;

namespace TerminalTextFixer.Cleaning.Rules;

/// <summary>
/// Pipeline step 2: simulates terminal carriage-return overwriting for
/// progress-bar style output. Per line, splits on \r and overlays each
/// segment's characters into a positional buffer - later segments
/// overwrite earlier ones at the same offset. Stats counts the number
/// of \r separators per line.
/// </summary>
public sealed class ProcessCarriageReturnsRule : ICleaningRule
{
	public string Apply(string input, CleaningStats stats)
	{

		if (input.IndexOf('\r') < 0) return input;

		var lines = input.Split('\n');

		for (var li = 0; li < lines.Length; li++)
		{
			var line = lines[li];
			if (line.IndexOf('\r') < 0) continue;

			var segments = line.Split('\r');
			stats.CarriageReturns += segments.Length - 1;

			var buffer = new StringBuilder();
			foreach (var seg in segments)
			{
				for (var i = 0; i < seg.Length; i++)
				{
					if (i < buffer.Length) buffer[i] = seg[i];
					else buffer.Append(seg[i]);
				}
			}

			lines[li] = buffer.ToString();
		}

		return string.Join("\n", lines);

	}
}
