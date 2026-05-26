namespace TerminalTextFixer.Services;

/// <summary>
/// Narrow registry abstraction over a single key (e.g. HKCU Run).
/// StartupRegistrar depends on this so tests never have to touch the
/// real HKCU.
/// </summary>
public interface IRegistryStore
{
	string? GetValue(string name);
	void SetValue(string name, string value);
	void DeleteValue(string name);
}
