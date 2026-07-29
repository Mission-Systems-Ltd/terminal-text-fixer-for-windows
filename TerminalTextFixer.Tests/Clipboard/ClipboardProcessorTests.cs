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
		_processor = new ClipboardProcessor(_clipboard, _foreground, _pause, _toast, _logger, _clock, retryDelay: TimeSpan.Zero)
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
	public void AutoClean_OwnWriteEcho_IsIgnoredThenGenuineUpdateProcesses()
	{

		_processor.Cleaner = s => s.ToUpper();
		_clipboard.SetClipboardText("hello");
		_processor.HandleClipboardChange();
		Assert.Single(_clipboard.Writes);

		// Next clipboard change is the one our own SetText caused - the
		// clipboard still holds what we wrote, so it must not be re-cleaned.
		_processor.HandleClipboardChange();
		Assert.Single(_clipboard.Writes);

		// Third change carries genuinely new content, so it processes.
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
	public void AutoClean_ClipboardWriteThrows_AllowsNextUpdateThrough()
	{

		_processor.Cleaner = s => s.ToUpper();
		_clipboard.SetClipboardText("hello");
		_clipboard.WriteExceptions.Enqueue(ClipboardBusy());
		_clipboard.WriteExceptions.Enqueue(ClipboardBusy());
		_clipboard.WriteExceptions.Enqueue(ClipboardBusy());

		_processor.HandleClipboardChange();
		Assert.Equal(3, _clipboard.WriteAttempts);
		Assert.NotEmpty(_logger.Warns);

		// A failed write must not poison the dedupe state - the next clipboard
		// change should be treated as fresh and proceed all the way through.
		_clipboard.SetClipboardText("again");
		_processor.HandleClipboardChange();

		Assert.Single(_clipboard.Writes);
		Assert.Equal("AGAIN", _clipboard.Writes[0]);

	}

	// ---------- Duplicate clipboard update handling ----------
	//
	// Windows Terminal raises several WM_CLIPBOARDUPDATE messages for a single
	// copy (observed: one immediately, three more ~235ms later, the later ones
	// re-writing the original text), and WinForms Clipboard.SetText raises two
	// of its own because SetDataObject(copy: true) does OleSetClipboard plus
	// OleFlushClipboard. Without content-based dedupe that produced two cleans
	// and two toasts per copy.

	[Fact]
	public void AutoClean_SourceRewritesSameTextWithinWindow_CleansOnce()
	{

		_processor.Cleaner = s => s.ToUpper();
		_processor.Settings = BuildSettings(showToastOnAutoClean: true);
		_clipboard.SetClipboardText("hello");

		_processor.HandleClipboardChange();

		// Our own write echoes back first - and consumes any one-shot flag.
		_processor.HandleClipboardChange();
		_processor.HandleClipboardChange();

		// Only then does the source put the *original* text back. This is the
		// same copy arriving again, not a new one, so it must not clean or
		// toast a second time.
		_clock.Advance(TimeSpan.FromMilliseconds(235));
		_clipboard.SetClipboardText("hello");
		_processor.HandleClipboardChange();

		Assert.Single(_toast.Toasts);
		Assert.Single(_logger.Infos);

	}

	// The source does not merely re-announce the copy - Windows Terminal puts
	// the ORIGINAL text back on the clipboard a few hundred milliseconds after
	// we replaced it. Treating that as "already handled, nothing to do" leaves
	// the source's uncleaned text as the final clipboard state, so the app
	// reports a successful clean that the user never receives.
	[Fact]
	public void AutoClean_SourceRestoresOriginalAfterOurWrite_ReassertsTheCleanedText()
	{

		_processor.Cleaner = s => s.ToUpper();
		_processor.Settings = BuildSettings(showToastOnAutoClean: true);
		_clipboard.SetClipboardText("hello");

		_processor.HandleClipboardChange();
		Assert.Equal("HELLO", _clipboard.CurrentText);

		// Our write echoes back - the clipboard still holds our result.
		_processor.HandleClipboardChange();

		// Now the source overwrites us with the original again.
		_clock.Advance(TimeSpan.FromMilliseconds(235));
		_clipboard.SetClipboardText("hello");
		_processor.HandleClipboardChange();

		// We must write last, and do it silently - it is the same copy.
		Assert.Equal("HELLO", _clipboard.CurrentText);
		Assert.Single(_toast.Toasts);
		Assert.Single(_logger.Infos);

	}

	[Fact]
	public void AutoClean_SourceRestoresOriginalRepeatedly_KeepsReassertingSilently()
	{

		_processor.Cleaner = s => s.ToUpper();
		_processor.Settings = BuildSettings(showToastOnAutoClean: true);
		_clipboard.SetClipboardText("hello");

		_processor.HandleClipboardChange();

		// Windows Terminal writes three times in the trailing burst.
		for (var i = 0; i < 3; i++)
		{
			_clock.Advance(TimeSpan.FromMilliseconds(80));
			_clipboard.SetClipboardText("hello");
			_processor.HandleClipboardChange();
		}

		Assert.Equal("HELLO", _clipboard.CurrentText);
		Assert.Single(_toast.Toasts);
		Assert.Single(_logger.Infos);

	}

	[Fact]
	public void AutoClean_SourceRestoresOriginal_AfterNoChangeClean_WritesNothing()
	{

		_processor.Cleaner = s => s;
		_clipboard.SetClipboardText("already clean");

		_processor.HandleClipboardChange();

		// Nothing was replaced, so there is nothing to put back.
		_clock.Advance(TimeSpan.FromMilliseconds(235));
		_clipboard.SetClipboardText("already clean");
		_processor.HandleClipboardChange();

		Assert.Empty(_clipboard.Writes);
		Assert.Single(_logger.Infos);

	}

	[Fact]
	public void AutoClean_SourceRewritesSameTextAfterWindow_CleansAgain()
	{

		_processor.Cleaner = s => s.ToUpper();
		_clipboard.SetClipboardText("hello");

		_processor.HandleClipboardChange();

		// Far enough apart to be a deliberate second copy of the same text.
		_clock.Advance(TimeSpan.FromSeconds(5));
		_clipboard.SetClipboardText("hello");
		_processor.HandleClipboardChange();

		Assert.Equal(2, _clipboard.Writes.Count);

	}

	[Fact]
	public void AutoClean_RepeatedEchoesOfOwnWrite_AreAllIgnored()
	{

		_processor.Cleaner = s => s.ToUpper();
		_processor.Settings = BuildSettings(showToastOnAutoClean: true);
		_clipboard.SetClipboardText("hello");

		_processor.HandleClipboardChange();

		// SetText raises more than one update; a one-shot flag only ate the
		// first. Every echo of what we wrote must be ignored.
		_processor.HandleClipboardChange();
		_processor.HandleClipboardChange();
		_processor.HandleClipboardChange();

		Assert.Single(_clipboard.Writes);
		Assert.Single(_toast.Toasts);
		Assert.Single(_logger.Infos);

	}

	[Fact]
	public void AutoClean_UnchangedTextRepeatedWithinWindow_LogsOnce()
	{

		_processor.Cleaner = s => s;
		_clipboard.SetClipboardText("already clean");

		_processor.HandleClipboardChange();
		_clock.Advance(TimeSpan.FromMilliseconds(235));
		_processor.HandleClipboardChange();

		// A copy that needs no cleaning still arrives as a burst of updates -
		// one "no changes needed" line per copy, not four.
		Assert.Single(_logger.Infos);

	}

	[Fact]
	public void AutoClean_WriteFailed_SameTextIsRetriedWithinWindow()
	{

		_processor.Cleaner = s => s.ToUpper();
		_clipboard.SetClipboardText("hello");
		_clipboard.WriteExceptions.Enqueue(ClipboardBusy());
		_clipboard.WriteExceptions.Enqueue(ClipboardBusy());
		_clipboard.WriteExceptions.Enqueue(ClipboardBusy());

		_processor.HandleClipboardChange();
		Assert.Empty(_clipboard.Writes);

		// The clean never landed, so the duplicate guard must not swallow the
		// source's repeat of the same text - that repeat is a second chance.
		_clock.Advance(TimeSpan.FromMilliseconds(235));
		_processor.HandleClipboardChange();

		Assert.Single(_clipboard.Writes);
		Assert.Equal("HELLO", _clipboard.Writes[0]);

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

	[Fact]
	public void ManualClean_IgnoresDuplicateGuard()
	{

		_processor.Cleaner = s => s.ToUpper();
		_clipboard.SetClipboardText("hello");
		_processor.HandleClipboardChange();
		Assert.Single(_clipboard.Writes);

		// "Clean it again" is an explicit instruction - the auto-clean dedupe
		// window must never swallow it.
		_clipboard.SetClipboardText("hello");
		_processor.HandleManualHotkey();

		Assert.Equal(2, _clipboard.Writes.Count);
		Assert.Equal("HELLO", _clipboard.Writes[1]);

	}

	[Fact]
	public void ManualClean_OwnWriteEcho_DoesNotTriggerAutoClean()
	{

		_processor.Cleaner = s => s.ToUpper();
		_clipboard.SetClipboardText("hello");

		_processor.HandleManualHotkey();
		Assert.Single(_clipboard.Writes);

		// The manual write raises its own clipboard updates too.
		_processor.HandleClipboardChange();
		_processor.HandleClipboardChange();

		Assert.Single(_clipboard.Writes);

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
	public void ManualClean_WriteThrowsAfterAllRetries_TogglesToastAndAllowsNextUpdate()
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

		// The failed write must not block the next genuine update.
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
