namespace TerminalTextFixer;

/// <summary>
/// Shared filesystem locations for the app's user data. Kept in one place so
/// the runtime (TrayAppContext) and the uninstall hook (Program) agree on the
/// exact path - the uninstaller must delete precisely what the app created.
/// </summary>
internal static class AppPaths
{
	public const string DataFolderName = "TerminalTextFixer";

	/// <summary>
	/// %APPDATA%\TerminalTextFixer - settings.json and the logs folder live
	/// here. This is Roaming AppData, outside Velopack's managed install
	/// folder, so Velopack never touches it; we manage its lifetime ourselves.
	/// </summary>
	public static string DataFolder => Path.Combine(
		Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
		DataFolderName);
}
