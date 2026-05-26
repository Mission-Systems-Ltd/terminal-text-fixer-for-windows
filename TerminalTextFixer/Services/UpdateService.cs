using System.Net.Http;
using System.Text.Json;
using Velopack;

namespace TerminalTextFixer.Services;

/// <summary>
/// Velopack-backed IUpdateService. Per spec section 3.7, on every launch
/// the app:
/// 1. Calls CheckForUpdatesAsync against the feed URL.
/// 2. If a newer version is available, downloads in the background.
/// 3. The download is staged for VelopackApp.Build().Run() (in Program.cs)
///    to apply on the *next* launch.
/// 4. A toast confirms the download.
///
/// IUpdateService doesn't expose any state - the apply-on-next-launch
/// behaviour is entirely handled by Velopack itself.
/// </summary>
public sealed class UpdateService : IUpdateService
{
	/// <summary>
	/// Spec section 3.7. If this URL ever changes, the corresponding
	/// HUMAN.md item must be updated and existing installs re-pointed.
	/// </summary>
	public const string FeedUrl = "https://www.missionsystems.co.uk/tools/terminal-text-fixer-for-windows/updates/";

	private readonly ILogger _logger;
	private readonly IToastService _toast;
	private readonly string _feedUrl;

	public UpdateService(ILogger logger, IToastService toast, string? feedUrlOverride = null)
	{
		_logger = logger;
		_toast = toast;
		_feedUrl = feedUrlOverride ?? FeedUrl;
	}

	public async Task CheckAndDownloadAsync(CancellationToken cancellationToken = default)
	{

		try
		{

			var manager = new UpdateManager(_feedUrl);

			if (!manager.IsInstalled)
			{
				// Running from a `dotnet run` / development build - Velopack
				// has nothing to apply against. Silent skip.
				_logger.Info("Update check skipped: app is not running from a Velopack-installed location.");
				return;
			}

			var info = await manager.CheckForUpdatesAsync().ConfigureAwait(false);
			if (info is null)
			{
				_logger.Info("Update check: no newer version available.");
				return;
			}

			await manager.DownloadUpdatesAsync(info).ConfigureAwait(false);

			var version = info.TargetFullRelease?.Version?.ToString() ?? "unknown";
			_logger.Info($"Update v{version} downloaded; will apply on next launch.");
			_toast.Show("Update downloaded", $"v{version} will install on next launch", ToastIcon.Info, durationMs: 3000);

		}
		catch (JsonException)
		{
			// Server returned non-JSON content (most likely a 404 HTML page
			// because the feed isn't published yet, or a misconfigured server).
			// Quiet INFO log so it doesn't dominate the log file on every
			// launch during pre-1.0 development.
			_logger.Info($"Update check: feed at {_feedUrl} returned non-JSON content. Feed may not be published yet.");
		}
		catch (Exception ex) when (IsTransientNetworkFailure(ex))
		{
			// Offline laptop, DNS hiccup, captive portal, TLS handshake
			// blip, etc. None of these are bugs - log briefly and move on.
			_logger.Info($"Update check: feed at {_feedUrl} is unreachable ({ex.GetType().Name}: {ex.Message}).");
		}
		catch (Exception ex)
		{
			// Something we didn't anticipate. Log loudly with stack trace
			// so it's visible in the manual test pass.
			_logger.Warn("Update check failed unexpectedly.", ex);
		}

	}

	private static bool IsTransientNetworkFailure(Exception ex) =>
		ex is HttpRequestException ||
		ex is TaskCanceledException ||
		ex is IOException ||
		(ex.InnerException is not null && IsTransientNetworkFailure(ex.InnerException));
}
