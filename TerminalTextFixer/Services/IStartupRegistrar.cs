namespace TerminalTextFixer.Services;

/// <summary>
/// Toggles the HKCU Run entry that launches the app at user login
/// (spec section 3.6). Implementations are expected to be idempotent:
/// Enable on an already-enabled state produces no duplicates, Disable
/// on an absent entry does not throw.
/// </summary>
public interface IStartupRegistrar
{
	bool IsEnabled { get; }
	void Enable();
	void Disable();
}
