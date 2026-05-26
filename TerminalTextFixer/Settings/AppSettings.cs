using System.Windows.Forms;
using TerminalTextFixer.Hotkeys;
using TerminalTextFixer.Terminals;

namespace TerminalTextFixer.Settings;

/// <summary>
/// Persisted user settings - matches the JSON schema in spec section 4.2.
/// All properties have safe defaults so a missing or partial settings.json
/// produces a usable configuration on first run.
/// </summary>
public sealed record AppSettings
{
	public int SchemaVersion { get; init; } = 1;
	public bool StartWithWindows { get; init; } = true;
	public bool AutoCleanEnabled { get; init; } = true;
	public bool ShowToastOnManualClean { get; init; } = true;
	public bool ShowToastOnAutoClean { get; init; } = false;
	public bool CheckForUpdates { get; init; } = true;
	public bool StripShellPrompts { get; init; } = false;
	public HotkeyCombination ManualHotkey { get; init; } = DefaultManualHotkey;
	public IReadOnlyList<TerminalEntry> TerminalAllowList { get; init; } = DefaultAllowList;

	public static HotkeyCombination DefaultManualHotkey { get; } =
		new(HotkeyModifiers.Control | HotkeyModifiers.Alt, Keys.C);

	public static IReadOnlyList<TerminalEntry> DefaultAllowList { get; } = new TerminalEntry[]
	{
		new() { DisplayName = "Windows Terminal", ExeName = "WindowsTerminal.exe" },
		new() { DisplayName = "Legacy Console (cmd, PowerShell)", ExeName = "conhost.exe" },
		new() { DisplayName = "mintty / Git Bash", ExeName = "mintty.exe" },
		new() { DisplayName = "WezTerm", ExeName = "wezterm-gui.exe" },
		new() { DisplayName = "Alacritty", ExeName = "alacritty.exe" },
		new() { DisplayName = "ConEmu (64-bit)", ExeName = "ConEmu64.exe" },
		new() { DisplayName = "ConEmu (32-bit)", ExeName = "ConEmu.exe", Enabled = false }
	};

	public static AppSettings CreateDefaults() => new();
}
