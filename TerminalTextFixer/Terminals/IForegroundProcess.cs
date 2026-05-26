namespace TerminalTextFixer.Terminals;

/// <summary>
/// Abstraction over GetForegroundWindow + GetWindowThreadProcessId +
/// QueryFullProcessImageName. Returns the basename of the foreground
/// window's owning process exe (e.g. "WindowsTerminal.exe"), or null
/// when no window has focus or the lookup fails.
/// </summary>
public interface IForegroundProcess
{
	string? GetExeName();
}
