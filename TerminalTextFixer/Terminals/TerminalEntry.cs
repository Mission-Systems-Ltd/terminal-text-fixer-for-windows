namespace TerminalTextFixer.Terminals;

/// <summary>
/// One entry in the terminal allow-list. Auto-clean fires when the
/// foreground window's owning process exe basename matches ExeName
/// (case-insensitive) and Enabled is true.
/// </summary>
public sealed record TerminalEntry
{
	public string DisplayName { get; init; } = string.Empty;
	public string ExeName { get; init; } = string.Empty;
	public bool Enabled { get; init; } = true;
}
