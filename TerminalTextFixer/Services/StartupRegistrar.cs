namespace TerminalTextFixer.Services;

/// <summary>
/// Per-user auto-start via HKCU\Software\Microsoft\Windows\CurrentVersion\Run.
/// Stores the full quoted exe path plus the --silent argument so the
/// next login launches straight to tray without the welcome toast
/// (spec section 3.6).
/// </summary>
public sealed class StartupRegistrar : IStartupRegistrar
{
	public const string EntryName = "TerminalTextFixerForWindows";
	public const string SilentArg = "--silent";

	private readonly IRegistryStore _registry;
	private readonly string _exePath;

	public StartupRegistrar(IRegistryStore registry, string exePath)
	{
		_registry = registry;
		_exePath = exePath;
	}

	public bool IsEnabled => _registry.GetValue(EntryName) is not null;

	public void Enable() => _registry.SetValue(EntryName, $"\"{_exePath}\" {SilentArg}");

	public void Disable() => _registry.DeleteValue(EntryName);
}
