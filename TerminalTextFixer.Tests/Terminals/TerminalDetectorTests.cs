using TerminalTextFixer.Settings;
using TerminalTextFixer.Terminals;

namespace TerminalTextFixer.Tests.Terminals;

public class TerminalDetectorTests
{
	private static readonly IReadOnlyList<TerminalEntry> SampleAllowList = new TerminalEntry[]
	{
		new() { DisplayName = "Windows Terminal", ExeName = "WindowsTerminal.exe", Enabled = true },
		new() { DisplayName = "mintty", ExeName = "mintty.exe", Enabled = true },
		new() { DisplayName = "Disabled entry", ExeName = "Disabled.exe", Enabled = false }
	};

	[Fact]
	public void IsAllowed_KnownExe_ReturnsTrue()
	{
		Assert.True(TerminalDetector.IsAllowed("WindowsTerminal.exe", SampleAllowList));
	}

	[Fact]
	public void IsAllowed_UnknownExe_ReturnsFalse()
	{
		Assert.False(TerminalDetector.IsAllowed("notepad.exe", SampleAllowList));
	}

	[Fact]
	public void IsAllowed_CaseInsensitiveMatch()
	{
		Assert.True(TerminalDetector.IsAllowed("windowsterminal.exe", SampleAllowList));
		Assert.True(TerminalDetector.IsAllowed("MINTTY.EXE", SampleAllowList));
	}

	[Fact]
	public void IsAllowed_DisabledEntry_ReturnsFalse()
	{
		Assert.False(TerminalDetector.IsAllowed("Disabled.exe", SampleAllowList));
	}

	[Fact]
	public void IsAllowed_EmptyAllowList_ReturnsFalse()
	{
		Assert.False(TerminalDetector.IsAllowed("WindowsTerminal.exe", Array.Empty<TerminalEntry>()));
	}

	[Fact]
	public void IsAllowed_NullOrEmptyExeName_ReturnsFalse()
	{
		Assert.False(TerminalDetector.IsAllowed(null, SampleAllowList));
		Assert.False(TerminalDetector.IsAllowed(string.Empty, SampleAllowList));
	}

	// Windows 11 resolves a console copy to the shell process (cmd.exe /
	// powershell.exe), not conhost.exe, so the defaults must allow the shells
	// directly. Regression guard for the Sandbox "cmd didn't fire" report.
	[Theory]
	[InlineData("cmd.exe")]
	[InlineData("powershell.exe")]
	[InlineData("pwsh.exe")]
	[InlineData("conhost.exe")]
	[InlineData("WindowsTerminal.exe")]
	public void IsAllowed_DefaultList_MatchesCommonShells(string exeName)
	{
		Assert.True(TerminalDetector.IsAllowed(exeName, AppSettings.DefaultAllowList));
	}
}
