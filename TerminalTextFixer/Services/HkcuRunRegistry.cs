using Microsoft.Win32;

namespace TerminalTextFixer.Services;

/// <summary>
/// IRegistryStore backed by HKCU\Software\Microsoft\Windows\CurrentVersion\Run.
/// Production wiring uses this directly; tests use FakeRegistryStore so
/// they never modify the real registry.
/// </summary>
public sealed class HkcuRunRegistry : IRegistryStore
{
	private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

	public string? GetValue(string name)
	{
		using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
		return key?.GetValue(name) as string;
	}

	public void SetValue(string name, string value)
	{
		using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true)
			?? throw new InvalidOperationException("Failed to open or create the HKCU Run key.");
		key.SetValue(name, value, RegistryValueKind.String);
	}

	public void DeleteValue(string name)
	{
		using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
		key?.DeleteValue(name, throwOnMissingValue: false);
	}
}
