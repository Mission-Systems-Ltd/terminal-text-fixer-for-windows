namespace TerminalTextFixer.Terminals;

/// <summary>
/// Decides whether a foreground window's owning process exe name matches
/// a terminal allow-list entry. Matching is case-insensitive on the
/// basename (e.g. "WindowsTerminal.exe") and disabled entries are ignored.
/// </summary>
public static class TerminalDetector
{
	public static bool IsAllowed(string? exeName, IReadOnlyList<TerminalEntry> allowList)
	{

		if (string.IsNullOrEmpty(exeName)) return false;

		foreach (var entry in allowList)
		{
			if (!entry.Enabled) continue;
			if (string.Equals(entry.ExeName, exeName, StringComparison.OrdinalIgnoreCase)) return true;
		}

		return false;

	}
}
