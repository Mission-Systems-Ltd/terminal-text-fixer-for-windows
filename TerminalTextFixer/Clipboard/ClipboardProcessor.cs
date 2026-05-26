using System.Runtime.InteropServices;
using TerminalTextFixer.Cleaning;
using TerminalTextFixer.Services;
using TerminalTextFixer.Settings;
using TerminalTextFixer.Terminals;

namespace TerminalTextFixer.Clipboard;

/// <summary>
/// Orchestrates auto-clean (WM_CLIPBOARDUPDATE) and manual-hotkey
/// (WM_HOTKEY) flows. Holds the re-entrancy suppression flag (spec
/// section 4.6) so our own clipboard writes don't trigger another
/// round of processing. Retry policy for clipboard read/write is
/// 3 attempts with a configurable delay (spec section 3.3).
/// </summary>
public sealed class ClipboardProcessor
{
	private const int MaxAttempts = 3;
	private const string AppName = "Terminal Text Fixer";

	private readonly IClipboardService _clipboard;
	private readonly IForegroundProcess _foreground;
	private readonly PauseManager _pause;
	private readonly IToastService _toast;
	private readonly ILogger _logger;
	private readonly TimeSpan _retryDelay;

	private volatile bool _suppressNextUpdate;

	/// <summary>
	/// Current settings snapshot. Replaced by the wiring layer whenever the
	/// user saves the Settings dialog. Defaults are used if never set.
	/// </summary>
	public AppSettings Settings { get; set; } = AppSettings.CreateDefaults();

	/// <summary>
	/// Cleaning function. Defaults to the static TerminalTextCleaner.Clean.
	/// Tests override this to drive the "cleaned" vs "no changes" branches
	/// with a lightweight Func; the production wiring sets Pipeline instead
	/// so the cleaning stats are available for log decoration.
	/// </summary>
	public Func<string, string> Cleaner { get; set; } = TerminalTextCleaner.Clean;

	/// <summary>
	/// Optional richer cleaner. When set, takes precedence over Cleaner and
	/// produces a CleaningResult whose Stats are captured for the log line.
	/// </summary>
	public CleaningPipeline? Pipeline { get; set; }

	public ClipboardProcessor(
		IClipboardService clipboard,
		IForegroundProcess foreground,
		PauseManager pause,
		IToastService toast,
		ILogger logger,
		TimeSpan? retryDelay = null)
	{

		_clipboard = clipboard;
		_foreground = foreground;
		_pause = pause;
		_toast = toast;
		_logger = logger;
		_retryDelay = retryDelay ?? TimeSpan.FromMilliseconds(50);

	}

	public void HandleClipboardChange()
	{

		if (_suppressNextUpdate)
		{
			_suppressNextUpdate = false;
			return;
		}

		var settings = Settings;
		if (!settings.AutoCleanEnabled || _pause.IsPaused) return;

		var exeName = _foreground.GetExeName();
		if (!TerminalDetector.IsAllowed(exeName, settings.TerminalAllowList)) return;

		if (!_clipboard.ContainsText()) return;

		string original;
		try
		{
			original = ReadWithRetry();
		}
		catch (ExternalException ex)
		{
			_logger.Warn("Auto-clean: clipboard read failed after retries.", ex);
			return;
		}

		if (string.IsNullOrEmpty(original)) return;

		var (cleaned, stats) = CleanWithStats(original);
		if (cleaned == original)
		{
			_logger.Info($"Auto-clean from {exeName}: no changes needed ({original.Length} chars).");
			return;
		}

		try
		{

			_suppressNextUpdate = true;
			WriteWithRetry(cleaned);
			_logger.Info($"Auto-cleaned from {exeName}: {original.Length} -> {cleaned.Length} chars{FormatStatsSuffix(stats)}.");

			if (settings.ShowToastOnAutoClean)
			{
				_toast.Show("Cleaned", $"{original.Length} -> {cleaned.Length} chars", ToastIcon.Info);
			}

		}
		catch (ExternalException ex)
		{
			_suppressNextUpdate = false;
			_logger.Warn("Auto-clean: clipboard write failed after retries.", ex);
		}

	}

	public void HandleManualHotkey()
	{

		if (!_clipboard.ContainsText())
		{
			_toast.Show(AppName, "Clipboard is empty or not text", ToastIcon.Info);
			return;
		}

		string original;
		try
		{
			original = ReadWithRetry();
		}
		catch (ExternalException ex)
		{
			_logger.Warn("Manual clean: clipboard read failed after retries.", ex);
			_toast.Show(AppName, "Clipboard read failed", ToastIcon.Warning);
			return;
		}

		if (string.IsNullOrEmpty(original))
		{
			_toast.Show(AppName, "Clipboard is empty or not text", ToastIcon.Info);
			return;
		}

		var (cleaned, stats) = CleanWithStats(original);
		if (cleaned == original)
		{
			_toast.Show(AppName, "No changes needed", ToastIcon.Info);
			_logger.Info($"Manual clean: no changes needed ({original.Length} chars).");
			return;
		}

		try
		{

			_suppressNextUpdate = true;
			WriteWithRetry(cleaned);
			_logger.Info($"Manual cleaned: {original.Length} -> {cleaned.Length} chars{FormatStatsSuffix(stats)}.");

			if (Settings.ShowToastOnManualClean)
			{
				_toast.Show("Cleaned", $"{original.Length} -> {cleaned.Length} chars", ToastIcon.Info);
			}

		}
		catch (ExternalException ex)
		{
			_suppressNextUpdate = false;
			_logger.Warn("Manual clean: clipboard write failed after retries.", ex);
			_toast.Show(AppName, "Clipboard write failed", ToastIcon.Warning);
		}

	}

	private string ReadWithRetry()
	{

		ExternalException? last = null;

		for (int i = 0; i < MaxAttempts; i++)
		{
			try
			{
				return _clipboard.GetText();
			}
			catch (ExternalException ex)
			{
				last = ex;
				if (i < MaxAttempts - 1 && _retryDelay > TimeSpan.Zero) Thread.Sleep(_retryDelay);
			}
		}

		throw last!;

	}

	private (string Text, CleaningStats? Stats) CleanWithStats(string input)
	{

		if (Pipeline is not null)
		{
			var result = Pipeline.Clean(input);
			return (result.Text, result.Stats);
		}

		return (Cleaner(input), null);

	}

	private static string FormatStatsSuffix(CleaningStats? stats)
	{
		if (stats is null || stats.IsEmpty) return string.Empty;
		return $" ({stats.ToSummary()})";
	}

	private void WriteWithRetry(string text)
	{

		ExternalException? last = null;

		for (int i = 0; i < MaxAttempts; i++)
		{
			try
			{
				_clipboard.SetText(text);
				return;
			}
			catch (ExternalException ex)
			{
				last = ex;
				if (i < MaxAttempts - 1 && _retryDelay > TimeSpan.Zero) Thread.Sleep(_retryDelay);
			}
		}

		throw last!;

	}
}
