namespace TerminalTextFixer.Settings;

/// <summary>
/// Persistence boundary for AppSettings. Load is allowed to recover from
/// corruption (back up the bad file, return defaults). Save is atomic -
/// callers can assume that after Save returns, either the new content
/// is fully on disk or the previous content is preserved.
/// </summary>
public interface ISettingsStore
{
	AppSettings Load();
	void Save(AppSettings settings);
}
