using System.Runtime.InteropServices;
using TerminalTextFixer.Cleaning;
using TerminalTextFixer.Services;
using TerminalTextFixer.Settings;
using TerminalTextFixer.Terminals;

namespace TerminalTextFixer.Clipboard;

/// <summary>
/// Orchestrates auto-clean (WM_CLIPBOARDUPDATE) and manual-hotkey
/// (WM_HOTKEY) flows. Holds the re-entrancy suppression state (spec
/// section 4.6) so our own clipboard writes don't trigger another
/// round of processing. Retry policy for clipboard read/write is
/// 3 attempts with a configurable delay (spec section 3.3).
///
/// Suppression is content-based rather than a one-shot flag because a
/// single copy does not produce a single WM_CLIPBOARDUPDATE:
///
///  - WinForms Clipboard.SetText raises two updates, since SetDataObject
///    with copy: true performs OleSetClipboard then OleFlushClipboard.
///  - Windows Terminal raises four per copy - one immediately, then three
///    ~235ms later, with the later ones re-writing the original text.
///    (A plain conhost window raises one, so this is source-specific.)
///
/// A one-shot flag ate exactly one of those, so every copy was cleaned
/// twice and toasted twice. Matching on content instead is robust
/// however many updates a given source or clipboard-history service
/// decides to raise.
///
/// All state here is touched only from the UI thread (WndProc dispatches
/// both messages), so no synchronisation is needed.
/// </summary>
public sealed class ClipboardProcessor
{
	private const int MaxAttempts = 3;
	private const string AppName = "Terminal Text Fixer";

	/// <summary>
	/// How long a piece of clipboard content stays "already handled".
	/// Comfortably clears the ~235ms burst observed from Windows Terminal
	/// while staying short enough that a deliberate re-copy of the same
	/// text still gets cleaned.
	/// </summary>
	private static readonly TimeSpan DuplicateWindow = TimeSpan.FromSeconds(1);

	private readonly IClipboardService _clipboard;
	private readonly IForegroundProcess _foreground;
	private readonly PauseManager _pause;
	private readonly IToastService _toast;
	private readonly ILogger _logger;
	private readonly IClock _clock;
	private readonly TimeSpan _retryDelay;

	private string? _lastWritten;
	private DateTime _lastWrittenAt;
	private string? _lastHandled;
	private DateTime _lastHandledAt;
	private string? _lastCleaned;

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
		IClock clock,
		TimeSpan? retryDelay = null)
	{

		_clipboard = clipboard;
		_foreground = foreground;
		_pause = pause;
		_toast = toast;
		_logger = logger;
		_clock = clock;
		_retryDelay = retryDelay ?? TimeSpan.FromMilliseconds(50);

	}

	public void HandleClipboardChange()
	{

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

		// Our own write coming back to us. Nothing to do.
		if (IsRecent(_lastWritten, _lastWrittenAt, original)) return;

		// The same copy arriving again. This is not a no-op: the source has
		// put its own uncleaned text back over ours, so the clean we already
		// reported has been undone. Re-assert the result rather than skipping,
		// but silently - it is one copy, so it earns one toast and one log
		// line, both of which have already been issued.
		if (IsRecent(_lastHandled, _lastHandledAt, original))
		{
			ReassertLastClean();
			return;
		}

		_lastHandled = original;
		_lastHandledAt = _clock.UtcNow;
		_lastCleaned = null;

		var (cleaned, stats) = CleanWithStats(original);
		if (cleaned == original)
		{
			_logger.Info($"Auto-clean from {exeName}: no changes needed ({original.Length} chars).");
			return;
		}

		try
		{

			WriteWithRetry(cleaned);
			RecordWrite(cleaned);
			_lastCleaned = cleaned;
			_logger.Info($"Auto-cleaned from {exeName}: {original.Length} -> {cleaned.Length} chars{FormatStatsSuffix(stats)}.");

			if (settings.ShowToastOnAutoClean)
			{
				_toast.Show("Cleaned", $"{original.Length} -> {cleaned.Length} chars", ToastIcon.Info);
			}

		}
		catch (ExternalException ex)
		{
			// The clean never landed, so forget we handled this text - the
			// source's repeat of it is a second chance, not a duplicate.
			_lastHandled = null;
			_lastCleaned = null;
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

			WriteWithRetry(cleaned);
			RecordWrite(cleaned);
			_logger.Info($"Manual cleaned: {original.Length} -> {cleaned.Length} chars{FormatStatsSuffix(stats)}.");

			if (Settings.ShowToastOnManualClean)
			{
				_toast.Show("Cleaned", $"{original.Length} -> {cleaned.Length} chars", ToastIcon.Info);
			}

		}
		catch (ExternalException ex)
		{
			_logger.Warn("Manual clean: clipboard write failed after retries.", ex);
			_toast.Show(AppName, "Clipboard write failed", ToastIcon.Warning);
		}

	}

	/// <summary>
	/// Puts our cleaned text back after the source restored its own. Silent by
	/// design: the clean was already announced, and the trailing burst can
	/// restore the original several times over. A write failure is worth a
	/// warning though - it means the user is left holding uncleaned text
	/// despite a success message.
	/// </summary>
	private void ReassertLastClean()
	{

		if (_lastCleaned is null) return;

		try
		{
			WriteWithRetry(_lastCleaned);
			RecordWrite(_lastCleaned);
			_lastHandledAt = _clock.UtcNow;
		}
		catch (ExternalException ex)
		{
			_logger.Warn("Auto-clean: failed to re-apply cleaned text after the source restored the clipboard.", ex);
		}

	}

	/// <summary>
	/// True when <paramref name="candidate"/> is the same content we recorded
	/// at <paramref name="stamp"/> and that record is still inside the
	/// duplicate window. Expiring the record matters: without it, deliberately
	/// re-copying the same text minutes later would be ignored forever.
	/// </summary>
	private bool IsRecent(string? recorded, DateTime stamp, string candidate)
	{
		if (recorded is null || !string.Equals(recorded, candidate, StringComparison.Ordinal)) return false;
		return _clock.UtcNow - stamp < DuplicateWindow;
	}

	private void RecordWrite(string text)
	{
		_lastWritten = text;
		_lastWrittenAt = _clock.UtcNow;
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
