using System.Runtime.InteropServices;
using TerminalTextFixer.Cleaning;
using TerminalTextFixer.Clipboard;
using TerminalTextFixer.Settings;
using TerminalTextFixer.Services;
using TerminalTextFixer.Terminals;
using TerminalTextFixer.Tests.Services;
using TerminalTextFixer.Tests.Terminals;

namespace TerminalTextFixer.Tests.Clipboard;

public class ClipboardProcessorTests
{
	private const string AllowedExe = "WindowsTerminal.exe";
	private const string DisallowedExe = "notepad.exe";

	private static readonly IReadOnlyList<TerminalEntry> AllowList = new TerminalEntry[]
	{
		new() { DisplayName = "Test Terminal", ExeName = AllowedExe, Enabled = true }
	};

	private static AppSettings BuildSettings(bool autoCleanEnabled = true, bool showToastOnAutoClean = false, bool showToastOnManualClean = true) => new()
	{
		AutoCleanEnabled = autoCleanEnabled,
		ShowToastOnAutoClean = showToastOnAutoClean,
		ShowToastOnManualClean = showToastOnManualClean,
		TerminalAllowList = AllowList
	};

	private readonly FakeClipboardService _clipboard = new();
	private readonly FakeForegroundProcess _foreground = new();
	private readonly FakeClock _clock = new();
	private readonly FakeToastService _toast = new();
	private readonly TestLogger _logger = new();
	private readonly PauseManager _pause;
	private readonly ClipboardProcessor _processor;

	public ClipboardProcessorTests()
	{

		_pause = new PauseManager(_clock);
		_processor = new ClipboardProcessor(_clipboard, _foreground, _pause, _toast, _logger, retryDelay: TimeSpan.Zero)
		{
			Settings = BuildSettings()
		};
		_foreground.ExeName = AllowedExe;

	}

	private static ExternalException ClipboardBusy() => new("Clipboard is locked.");

	// ---------- Auto-clean path ----------

	[Fact]
	public void AutoClean_AllowedSource_TextCleaned_WritesBack()
	{

		_processor.Cleaner = s => s.ToUpper();
		_clipboard.SetClipboardText("hello");

		_processor.HandleClipboardChange();

		Assert.Single(_clipboard.Writes);
		Assert.Equal("HELLO", _clipboard.Writes[0]);

	}

	[Fact]
	public void AutoClean_AllowedSource_TextUnchanged_DoesNotWriteBack()
	{

		_processor.Cleaner = s => s;
		_clipboard.SetClipboardText("already clean");

		_processor.HandleClipboardChange();

		Assert.Empty(_clipboard.Writes);

	}

	[Fact]
	public void AutoClean_DisallowedSource_DoesNothing()
	{

		_processor.Cleaner = s => s.ToUpper();
		_foreground.ExeName = DisallowedExe;
		_clipboard.SetClipboardText("hello");

		_processor.HandleClipboardChange();

		Assert.Empty(_clipboard.Writes);
		Assert.Equal(0, _clipboard.ReadAttempts);

	}

	[Fact]
	public void AutoClean_Paused_DoesNothing()
	{

		_processor.Cleaner = s => s.ToUpper();
		_pause.PauseFor(TimeSpan.FromSeconds(30));
		_clipboard.SetClipboardText("hello");

		_processor.HandleClipboardChange();

		Assert.Empty(_clipboard.Writes);
		Assert.Equal(0, _clipboard.ReadAttempts);
		Assert.Equal(0, _foreground.QueryCount);

	}

	[Fact]
	public void AutoClean_AutoCleanDisabled_DoesNothing()
	{

		_processor.Cleaner = s => s.ToUpper();
		_processor.Settings = BuildSettings(autoCleanEnabled: false);
		_clipboard.SetClipboardText("hello");

		_processor.HandleClipboardChange();

		Assert.Empty(_clipboard.Writes);
		Assert.Equal(0, _foreground.QueryCount);

	}

	[Fact]
	public void AutoClean_NoTextOnClipboard_DoesNothing()
	{

		_processor.Cleaner = s => s.ToUpper();
		_clipboard.ClearClipboard();

		_processor.HandleClipboardChange();

		Assert.Empty(_clipboard.Writes);
		Assert.Equal(0, _clipboard.ReadAttempts);

	}

	[Fact]
	public void AutoClean_SuppressionFlagSet_ClearsFlagAndReturns()
	{

		// Trigger a successful auto-clean to set the suppression flag.
		_processor.Cleaner = s => s.ToUpper();
		_clipboard.SetClipboardText("hello");
		_processor.HandleClipboardChange();
		Assert.Single(_clipboard.Writes);

		// Next clipboard change is the one our own SetText caused -
		// it must short-circuit before querying the foreground window.
		var foregroundQueriesBefore = _foreground.QueryCount;
		_processor.HandleClipboardChange();

		Assert.Equal(foregroundQueriesBefore, _foreground.QueryCount);
		Assert.Single(_clipboard.Writes);

		// Third change is a genuine update - flag was cleared, so it processes.
		_clipboard.SetClipboardText("again");
		_processor.HandleClipboardChange();
		Assert.Equal(2, _clipboard.Writes.Count);
		Assert.Equal("AGAIN", _clipboard.Writes[1]);

	}

	[Fact]
	public void AutoClean_AfterWriteBack_NextUpdateIsSuppressed()
	{

		_processor.Cleaner = s => s.ToUpper();
		_clipboard.SetClipboardText("hello");

		_processor.HandleClipboardChange();
		Assert.Single(_clipboard.Writes);

		// Second invocation models the WM_CLIPBOARDUPDATE caused by our own write.
		_processor.HandleClipboardChange();

		Assert.Single(_clipboard.Writes);

	}

	[Fact]
	public void AutoClean_ClipboardReadThrows_RetriesAndRecovers()
	{

		_processor.Cleaner = s => s.ToUpper();
		_clipboard.SetClipboardText("hello");
		_clipboard.ReadExceptions.Enqueue(ClipboardBusy());
		_clipboard.ReadExceptions.Enqueue(ClipboardBusy());
		// Third read succeeds.

		_processor.HandleClipboardChange();

		Assert.Equal(3, _clipboard.ReadAttempts);
		Assert.Single(_clipboard.Writes);
		Assert.Equal("HELLO", _clipboard.Writes[0]);

	}

	[Fact]
	public void AutoClean_ClipboardReadThrowsAfterAllRetries_LogsAndContinues()
	{

		_processor.Cleaner = s => s.ToUpper();
		_clipboard.SetClipboardText("hello");
		_clipboard.ReadExceptions.Enqueue(ClipboardBusy());
		_clipboard.ReadExceptions.Enqueue(ClipboardBusy());
		_clipboard.ReadExceptions.Enqueue(ClipboardBusy());

		_processor.HandleClipboardChange();

		Assert.Equal(3, _clipboard.ReadAttempts);
		Assert.Empty(_clipboard.Writes);
		Assert.NotEmpty(_logger.Warns);

	}

	[Fact]
	public void AutoClean_ClipboardWriteThrows_ResetsSuppressionFlag()
	{

		_processor.Cleaner = s => s.ToUpper();
		_clipboard.SetClipboardText("hello");
		_clipboard.WriteExceptions.Enqueue(ClipboardBusy());
		_clipboard.WriteExceptions.Enqueue(ClipboardBusy());
		_clipboard.WriteExceptions.Enqueue(ClipboardBusy());

		_processor.HandleClipboardChange();
		Assert.Equal(3, _clipboard.WriteAttempts);
		Assert.NotEmpty(_logger.Warns);

		// Suppression flag must be cleared - the next clipboard change should
		// be treated as a fresh update and proceed all the way through.
		_clipboard.SetClipboardText("again");
		_processor.HandleClipboardChange();

		Assert.Single(_clipboard.Writes);
		Assert.Equal("AGAIN", _clipboard.Writes[0]);

	}

	// ---------- Manual hotkey path ----------

	[Fact]
	public void ManualClean_TextCleaned_WritesBack()
	{

		_processor.Cleaner = s => s.ToUpper();
		_clipboard.SetClipboardText("hello");

		_processor.HandleManualHotkey();

		Assert.Single(_clipboard.Writes);
		Assert.Equal("HELLO", _clipboard.Writes[0]);

	}

	[Fact]
	public void ManualClean_NoText_ShowsEmptyToast()
	{

		_clipboard.ClearClipboard();

		_processor.HandleManualHotkey();

		Assert.Single(_toast.Toasts);
		Assert.Contains("empty", _toast.Toasts[0].Message, StringComparison.OrdinalIgnoreCase);
		Assert.Empty(_clipboard.Writes);

	}

	[Fact]
	public void ManualClean_WhilePaused_StillWorks()
	{

		_processor.Cleaner = s => s.ToUpper();
		_pause.PauseFor(TimeSpan.FromMinutes(5));
		_clipboard.SetClipboardText("hello");

		_processor.HandleManualHotkey();

		Assert.Single(_clipboard.Writes);
		Assert.Equal("HELLO", _clipboard.Writes[0]);

	}

	[Fact]
	public void ManualClean_WhileAutoCleanDisabled_StillWorks()
	{

		_processor.Cleaner = s => s.ToUpper();
		_processor.Settings = BuildSettings(autoCleanEnabled: false);
		_clipboard.SetClipboardText("hello");

		_processor.HandleManualHotkey();

		Assert.Single(_clipboard.Writes);
		Assert.Equal("HELLO", _clipboard.Writes[0]);

	}

	[Fact]
	public void ManualClean_TextUnchanged_ShowsNoChangesToast()
	{

		_processor.Cleaner = s => s;
		_clipboard.SetClipboardText("already clean");

		_processor.HandleManualHotkey();

		Assert.Empty(_clipboard.Writes);
		Assert.Single(_toast.Toasts);
		Assert.Contains("no changes", _toast.Toasts[0].Message, StringComparison.OrdinalIgnoreCase);

	}

	// ---------- Cross-cutting expectations ----------

	[Fact]
	public void AutoClean_ShowsToast_WhenShowToastOnAutoCleanEnabled()
	{

		_processor.Cleaner = s => s.ToUpper();
		_processor.Settings = BuildSettings(showToastOnAutoClean: true);
		_clipboard.SetClipboardText("hello");

		_processor.HandleClipboardChange();

		Assert.Single(_toast.Toasts);

	}

	[Fact]
	public void AutoClean_DoesNotShowToast_WhenShowToastOnAutoCleanDisabled()
	{

		_processor.Cleaner = s => s.ToUpper();
		_clipboard.SetClipboardText("hello");

		_processor.HandleClipboardChange();

		Assert.Empty(_toast.Toasts);

	}

	// ---------- Manual hotkey error paths ----------

	[Fact]
	public void ManualClean_ReadThrowsAfterAllRetries_TogglesToastAndLogs()
	{

		_clipboard.SetClipboardText("hello");
		_clipboard.ReadExceptions.Enqueue(ClipboardBusy());
		_clipboard.ReadExceptions.Enqueue(ClipboardBusy());
		_clipboard.ReadExceptions.Enqueue(ClipboardBusy());

		_processor.HandleManualHotkey();

		Assert.Equal(3, _clipboard.ReadAttempts);
		Assert.Empty(_clipboard.Writes);
		Assert.NotEmpty(_logger.Warns);
		Assert.Single(_toast.Toasts);
		Assert.Contains("read failed", _toast.Toasts[0].Message, StringComparison.OrdinalIgnoreCase);

	}

	[Fact]
	public void ManualClean_WriteThrowsAfterAllRetries_TogglesToastAndResetsFlag()
	{

		_processor.Cleaner = s => s.ToUpper();
		_clipboard.SetClipboardText("hello");
		_clipboard.WriteExceptions.Enqueue(ClipboardBusy());
		_clipboard.WriteExceptions.Enqueue(ClipboardBusy());
		_clipboard.WriteExceptions.Enqueue(ClipboardBusy());

		_processor.HandleManualHotkey();

		Assert.Equal(3, _clipboard.WriteAttempts);
		Assert.NotEmpty(_logger.Warns);
		Assert.Contains(_toast.Toasts, t => t.Message.Contains("write failed", StringComparison.OrdinalIgnoreCase));

		// Suppression flag must be cleared so the next genuine update is processed.
		_clipboard.SetClipboardText("again");
		_processor.HandleClipboardChange();
		Assert.Single(_clipboard.Writes);
		Assert.Equal("AGAIN", _clipboard.Writes[0]);

	}

	// ---------- Pipeline path (stats-aware) ----------

	[Fact]
	public void AutoClean_PipelineSet_UsesPipelineAndLogsStatsSummary()
	{

		_processor.Pipeline = new CleaningPipeline(new ICleaningRule[]
		{
			new BumpAnsiCounterRule(),
			new UppercaseRule()
		});
		_clipboard.SetClipboardText("hello");

		_processor.HandleClipboardChange();

		Assert.Single(_clipboard.Writes);
		Assert.Equal("HELLO", _clipboard.Writes[0]);
		// Stats summary from the pipeline should appear in the auto-clean log line.
		Assert.Contains(_logger.Infos, msg => msg.Contains("ANSI code", StringComparison.Ordinal));

	}

	private sealed class BumpAnsiCounterRule : ICleaningRule
	{
		public string Apply(string input, CleaningStats stats)
		{
			stats.Ansi = 1;
			return input;
		}
	}

	private sealed class UppercaseRule : ICleaningRule
	{
		public string Apply(string input, CleaningStats stats) => input.ToUpperInvariant();
	}
}
