namespace TerminalTextFixer.Hotkeys;

/// <summary>
/// Flags matching the Win32 MOD_* constants so an instance can be cast
/// directly to the uint expected by RegisterHotKey.
/// </summary>
[Flags]
public enum HotkeyModifiers : uint
{
	None = 0,
	Alt = 0x0001,
	Control = 0x0002,
	Shift = 0x0004,
	Win = 0x0008
}
