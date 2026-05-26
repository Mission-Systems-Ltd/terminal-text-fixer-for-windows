namespace TerminalTextFixer.Cleaning;

/// <summary>
/// Toggles that gate specific rules. Snapshot at pipeline construction
/// time - if the user changes settings, the wiring layer builds a new
/// pipeline rather than mutating an existing one.
/// </summary>
public sealed record CleanerOptions
{
	public bool StripShellPrompts { get; init; } = false;
}
