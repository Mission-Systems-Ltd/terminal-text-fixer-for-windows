namespace TerminalTextFixer.Services;

/// <summary>
/// Last of the seven OS-touching boundaries from spec section 9.3.
/// Wraps Velopack's UpdateManager so the wiring in TrayAppContext can
/// be exercised against a fake. The concrete implementation in
/// UpdateService is exempt from coverage targets (P/Invoke + network).
/// </summary>
public interface IUpdateService
{
	/// <summary>
	/// Checks the feed URL for a newer release and, if one exists,
	/// downloads it in the background. The download is staged for
	/// Velopack to apply on next launch (VelopackApp.Build().Run() in
	/// Program.cs). Surfaces a toast on successful download.
	/// Must never throw - all errors are logged and swallowed.
	/// </summary>
	Task CheckAndDownloadAsync(CancellationToken cancellationToken = default);
}
