using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using TerminalTextFixer.Cleaning;
using TerminalTextFixer.Clipboard;
using TerminalTextFixer.Forms;
using TerminalTextFixer.Hotkeys;
using TerminalTextFixer.Services;
using TerminalTextFixer.Settings;
using TerminalTextFixer.Terminals;

namespace TerminalTextFixer;

/// <summary>
/// Owns the lifecycle of every runtime piece: tray icon, message-only
/// window, clipboard listener, hotkey, processor, logger, settings store.
/// Wires the OS-touching implementations from Phase 4 into the orchestration
/// from Phase 3, and exposes the user-facing tray UI from spec section 3.2.
/// </summary>
internal sealed class TrayAppContext : ApplicationContext
{
	private const string AppName = "Terminal Text Fixer for Windows";
	private const string AppFolderName = "TerminalTextFixer";
	private const string SettingsFileName = "settings.json";
	private const string LogsFolderName = "logs";
	private const string TrayIconResource = "TerminalTextFixer.Resources.tray.ico";

	private readonly IClock _clock;
	private readonly ILogger _logger;
	private readonly ISettingsStore _settingsStore;
	private readonly IClipboardService _clipboardService;
	private readonly IForegroundProcess _foregroundProcess;
	private readonly IStartupRegistrar _startupRegistrar;
	private readonly IUpdateService _updateService;

	private readonly PauseManager _pauseManager;
	private readonly ClipboardProcessor _processor;
	private readonly HotkeyMessageWindow _messageWindow;
	private readonly ClipboardListener _clipboardListener;
	private readonly HotkeyManager _hotkeyManager;

	private readonly NotifyIcon _trayIcon;
	private readonly NotifyIconToastService _toast;
	private readonly System.Windows.Forms.Timer _tooltipTimer;

	private readonly ToolStripMenuItem _autoCleanItem;
	private readonly ToolStripMenuItem _pauseItem;

	private readonly EventWaitHandle _secondInstanceEvent;
	private readonly RegisteredWaitHandle _secondInstanceWait;
	private readonly SynchronizationContext _uiSync;

	private readonly string _settingsFolder;
	private readonly string _logsFolder;

	private AppSettings _settings;
	private SettingsForm? _openSettingsForm;
	private bool _wasPausedLastTick;

	public TrayAppContext(bool silent, string secondInstanceEventName)
	{

		_settingsFolder = Path.Combine(
			Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
			AppFolderName);
		_logsFolder = Path.Combine(_settingsFolder, LogsFolderName);

		_clock = new Clock();
		_logger = new Logger(_logsFolder, _clock);
		_settingsStore = new SettingsStore(Path.Combine(_settingsFolder, SettingsFileName), _logger, _clock);
		_settings = _settingsStore.Load();

		_clipboardService = new ClipboardService();
		_foregroundProcess = new ForegroundProcess();
		_startupRegistrar = new StartupRegistrar(new HkcuRunRegistry(), Application.ExecutablePath);
		// _updateService needs the toast service - constructed below after _toast.

		_pauseManager = new PauseManager(_clock);

		_trayIcon = new NotifyIcon
		{
			Icon = LoadTrayIcon(),
			Visible = true,
			Text = AppName
		};
		_toast = new NotifyIconToastService(_trayIcon);
		_updateService = new UpdateService(_logger, _toast);

		_processor = new ClipboardProcessor(_clipboardService, _foregroundProcess, _pauseManager, _toast, _logger)
		{
			Settings = _settings,
			Pipeline = BuildPipeline(_settings)
		};

		_messageWindow = new HotkeyMessageWindow();
		_messageWindow.HotkeyPressed += OnHotkeyPressed;
		_messageWindow.ClipboardUpdated += OnClipboardUpdated;

		_clipboardListener = new ClipboardListener(_messageWindow.Handle);
		if (!_clipboardListener.IsRegistered)
		{
			_logger.Warn("Failed to register clipboard listener - auto-clean disabled until restart.");
			_toast.Show(AppName, "Clipboard listener failed to register - auto-clean disabled.", ToastIcon.Warning, 3000);
		}

		_hotkeyManager = new HotkeyManager(_messageWindow.Handle);
		if (!_hotkeyManager.TryRegister(_settings.ManualHotkey))
		{
			_logger.Warn($"Failed to register manual hotkey {_settings.ManualHotkey} - it may be taken by another app.");
			_toast.Show(AppName, $"Hotkey {_settings.ManualHotkey} is unavailable - please choose another in Settings.", ToastIcon.Warning, 3000);
		}

		_tooltipTimer = new System.Windows.Forms.Timer { Interval = 1000 };
		_tooltipTimer.Tick += (_, _) => OnTooltipTick();

		_trayIcon.ContextMenuStrip = BuildContextMenu(out _autoCleanItem, out _pauseItem);
		_trayIcon.DoubleClick += (_, _) => OpenSettings();

		_uiSync = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
		_secondInstanceEvent = new EventWaitHandle(initialState: false, EventResetMode.AutoReset, secondInstanceEventName);
		_secondInstanceWait = ThreadPool.RegisterWaitForSingleObject(
			_secondInstanceEvent,
			(_, _) => _uiSync.Post(_ => OnSecondInstanceLaunched(), null),
			state: null,
			timeout: Timeout.InfiniteTimeSpan,
			executeOnlyOnce: false);

		Application.ThreadException += OnUiThreadException;
		AppDomain.CurrentDomain.UnhandledException += OnDomainException;

		UpdateTooltipAndMenuState();

		// Ensure the HKCU Run key matches the saved StartWithWindows
		// preference. The Velopack installer doesn't write the Run key
		// itself, so without this an install never auto-starts on next
		// login. Also self-heals if the key gets out of sync (settings.json
		// hand-edited, registry cleaned, etc.).
		SyncStartupRegistrar();

		_logger.Info($"App started (silent={silent}, autoClean={_settings.AutoCleanEnabled}, hotkey={_settings.ManualHotkey}).");

		if (!silent)
		{
			_toast.Show(
				AppName,
				"Running. Copies from terminal windows will be cleaned automatically. Right-click the tray icon for settings.",
				ToastIcon.Info,
				durationMs: 5000);
		}

		// Fire-and-forget update check. UpdateService swallows all
		// exceptions internally so failures here can't crash the app.
		if (_settings.CheckForUpdates)
		{
			_ = Task.Run(() => _updateService.CheckAndDownloadAsync());
		}

	}

	// ---------- Menu construction ----------

	private ContextMenuStrip BuildContextMenu(out ToolStripMenuItem autoCleanItem, out ToolStripMenuItem pauseItem)
	{

		var menu = new ContextMenuStrip();

		// Auto-clean and Pause behave as a mutually-exclusive radio pair.
		// CheckOnClick is off so we set the check state explicitly from
		// UpdateTooltipAndMenuState - the toggle logic decides whether a
		// click is meaningful (e.g. clicking Auto-clean while already
		// active is a no-op).
		autoCleanItem = new ToolStripMenuItem("Auto-clean") { CheckOnClick = false };
		autoCleanItem.Click += (_, _) => ActivateAutoClean();
		menu.Items.Add(autoCleanItem);

		pauseItem = new ToolStripMenuItem("Pause") { CheckOnClick = false };
		pauseItem.Click += (_, _) => TogglePause();
		menu.Items.Add(pauseItem);

		menu.Items.Add(new ToolStripSeparator());

		var cleanNow = new ToolStripMenuItem("Clean clipboard now");
		cleanNow.Click += (_, _) => OnHotkeyPressed();
		menu.Items.Add(cleanNow);

		menu.Items.Add(new ToolStripSeparator());

		var settings = new ToolStripMenuItem("Settings...");
		settings.Click += (_, _) => OpenSettings();
		menu.Items.Add(settings);

		var about = new ToolStripMenuItem("About...");
		about.Click += (_, _) => OpenAbout();
		menu.Items.Add(about);

		menu.Items.Add(new ToolStripSeparator());

		var quit = new ToolStripMenuItem("Quit");
		quit.Click += (_, _) => Quit();
		menu.Items.Add(quit);

		return menu;

	}

	// ---------- State updates ----------

	private void UpdateTooltipAndMenuState()
	{

		var paused = _pauseManager.IsPaused;
		var indefinite = _pauseManager.IsIndefinite;
		var remaining = _pauseManager.Remaining ?? TimeSpan.Zero;

		string state;
		if (!_settings.AutoCleanEnabled)
		{
			state = "Disabled";
		}
		else if (paused)
		{
			state = indefinite
				? "Paused"
				: $"Paused ({remaining.Minutes}m {remaining.Seconds}s remaining)";
		}
		else
		{
			state = "Active";
		}

		_trayIcon.Text = $"{AppName} - {state}";

		// Only tick while a timed pause is active - an indefinite pause has
		// nothing to count down.
		_tooltipTimer.Enabled = paused && !indefinite;

		_pauseItem.Checked = paused;
		_pauseItem.Text = paused
			? (indefinite ? "Pause" : $"Pause ({remaining.Minutes}m {remaining.Seconds}s remaining)")
			: "Pause";

		// Mutually exclusive with Pause: Auto-clean is "checked" only when
		// auto-clean is enabled in settings AND we're not currently paused.
		// When the pause timer expires this method runs again from the
		// tick handler and the check flips back automatically.
		_autoCleanItem.Checked = _settings.AutoCleanEnabled && !paused;

	}

	private void OnTooltipTick()
	{

		var paused = _pauseManager.IsPaused;

		// Detect a natural pause expiry (was paused last tick, no longer is)
		// and surface a toast so the user knows auto-clean is live again.
		if (_wasPausedLastTick && !paused)
		{
			_toast.Show(AppName, "Auto-clean resumed", ToastIcon.Info, durationMs: 1500);
			_logger.Info("Auto-clean resumed automatically (pause expired).");
		}

		_wasPausedLastTick = paused;
		UpdateTooltipAndMenuState();

	}

	// ---------- Menu handlers ----------

	private void ActivateAutoClean()
	{

		// Radio-style click on the already-active state: no-op so the
		// item can't be "deselected" from the tray. (Disabling auto-clean
		// entirely is reachable via the Settings dialog, or via Pause
		// Indefinitely - which is now the canonical way.)
		if (!_pauseManager.IsPaused && _settings.AutoCleanEnabled) return;

		var wasPaused = _pauseManager.IsPaused;
		if (wasPaused)
		{
			_pauseManager.Resume();
			_wasPausedLastTick = false;
		}

		var wasDisabled = !_settings.AutoCleanEnabled;
		if (wasDisabled)
		{
			_settings = _settings with { AutoCleanEnabled = true };
			_processor.Settings = _settings;
			_settingsStore.Save(_settings);
		}

		UpdateTooltipAndMenuState();

		_toast.Show(AppName, "Auto-clean active", ToastIcon.Info, durationMs: 1500);
		_logger.Info(wasPaused ? "Auto-clean activated (resumed from pause)." : "Auto-clean activated (re-enabled from disabled).");

	}

	private void TogglePause()
	{

		if (_pauseManager.IsPaused)
		{
			ResumeNow();
			return;
		}

		using var dialog = new PauseDurationDialog();
		if (dialog.ShowDialog() != DialogResult.OK || dialog.ChoiceKind == PauseChoiceKind.None) return;

		if (dialog.ChoiceKind == PauseChoiceKind.Indefinite)
		{
			_pauseManager.PauseIndefinitely();
			_wasPausedLastTick = true;
			UpdateTooltipAndMenuState();
			_toast.Show(AppName, "Auto-clean paused indefinitely", ToastIcon.Info, durationMs: 2000);
			_logger.Info("Paused indefinitely.");
		}
		else
		{
			_pauseManager.PauseFor(dialog.TimedDuration);
			_wasPausedLastTick = true;
			UpdateTooltipAndMenuState();
			_toast.Show(AppName, $"Auto-clean paused for {FormatDuration(dialog.TimedDuration)}", ToastIcon.Info, durationMs: 2000);
			_logger.Info($"Paused for {dialog.TimedDuration}.");
		}

	}

	private void ResumeNow()
	{

		_pauseManager.Resume();
		_wasPausedLastTick = false;
		UpdateTooltipAndMenuState();

		_toast.Show(AppName, "Auto-clean resumed", ToastIcon.Info, durationMs: 1500);
		_logger.Info("Resumed from pause.");

	}

	private static string FormatDuration(TimeSpan duration)
	{

		if (duration.TotalMinutes >= 1)
		{
			var mins = (int)duration.TotalMinutes;
			return $"{mins} minute{(mins == 1 ? string.Empty : "s")}";
		}

		var secs = (int)duration.TotalSeconds;
		return $"{secs} second{(secs == 1 ? string.Empty : "s")}";

	}

	private void OpenSettings(int? selectTabIndex = null)
	{

		if (_openSettingsForm is { IsDisposed: false })
		{
			if (selectTabIndex is int idx) _openSettingsForm.SelectTab(idx);
			_openSettingsForm.Activate();
			return;
		}

		// Suspend the global hotkey for the lifetime of the dialog. If we
		// leave it registered, pressing the combo inside HotkeyCaptureBox
		// also fires WM_HOTKEY -> manual clean -> a misleading toast.
		// Unregistering here also lets TestHotkeyAvailability probe a
		// candidate without colliding with the live registration.
		_hotkeyManager.Unregister();

		var form = new SettingsForm(_settings, _logsFolder)
		{
			ValidateHotkey = TestHotkeyAvailability
		};
		if (selectTabIndex is int wantedTab) form.SelectTab(wantedTab);

		_openSettingsForm = form;

		var applied = false;
		try
		{
			if (form.ShowDialog() == DialogResult.OK && form.Result is { } newSettings)
			{
				ApplySettings(newSettings);
				applied = true;
			}
		}
		finally
		{
			_openSettingsForm = null;
			form.Dispose();

			// Restore the previous hotkey if the user cancelled or didn't
			// touch the hotkey. ApplySettings handles re-registration when
			// it ran (always re-registers, even for an unchanged combo).
			if (!applied) RegisterHotkeyOrWarn(_settings.ManualHotkey);
		}

	}

	private void OpenAbout() => OpenSettings(selectTabIndex: SettingsForm.AboutTabIndex);

	/// <summary>
	/// Probes whether a hotkey combination can be registered. OpenSettings
	/// already unregistered the live hotkey before showing the dialog, so
	/// we just try the candidate and immediately release it - the dialog's
	/// close path is responsible for the eventual real registration.
	/// </summary>
	private bool TestHotkeyAvailability(HotkeyCombination combo)
	{

		if (!_hotkeyManager.TryRegister(combo)) return false;
		_hotkeyManager.Unregister();
		return true;

	}

	private void RegisterHotkeyOrWarn(HotkeyCombination combo)
	{

		_hotkeyManager.Unregister();
		if (_hotkeyManager.TryRegister(combo)) return;

		_logger.Warn($"Failed to register hotkey {combo} - it may be taken by another app.");
		_toast.Show(AppName, $"Hotkey {combo} could not be registered.", ToastIcon.Warning, durationMs: 3000);

	}

	private void ApplySettings(AppSettings newSettings)
	{

		var startupChanged = newSettings.StartWithWindows != _settings.StartWithWindows;
		var stripPromptsChanged = newSettings.StripShellPrompts != _settings.StripShellPrompts;

		_settings = newSettings;
		_processor.Settings = _settings;
		if (stripPromptsChanged) _processor.Pipeline = BuildPipeline(_settings);
		_settingsStore.Save(_settings);

		// OpenSettings unregistered the hotkey on entry, so we always re-
		// register here regardless of whether the combo changed.
		RegisterHotkeyOrWarn(_settings.ManualHotkey);

		if (startupChanged)
		{
			if (_settings.StartWithWindows) _startupRegistrar.Enable();
			else _startupRegistrar.Disable();
		}

		UpdateTooltipAndMenuState();
		_logger.Info("Settings saved and applied.");

	}

	private void Quit()
	{
		_logger.Info("Quit requested via tray menu.");
		ExitThread();
	}

	// ---------- Message-window callbacks ----------

	private void OnHotkeyPressed()
	{
		try
		{
			_processor.HandleManualHotkey();
		}
		catch (Exception ex)
		{
			_logger.Error("Unhandled exception in manual hotkey handler.", ex);
			_toast.Show(AppName, "Something went wrong - see log folder.", ToastIcon.Warning, 3000);
		}
	}

	private void OnClipboardUpdated()
	{
		try
		{
			_processor.HandleClipboardChange();
		}
		catch (Exception ex)
		{
			_logger.Error("Unhandled exception in clipboard update handler.", ex);
			_toast.Show(AppName, "Something went wrong - see log folder.", ToastIcon.Warning, 3000);
		}
	}

	// ---------- Second-instance handling ----------

	private void OnSecondInstanceLaunched()
	{
		_logger.Info("Second instance launched - bringing this instance forward.");
		OpenSettings();
	}

	// ---------- Top-level exception handlers ----------

	private void OnUiThreadException(object sender, ThreadExceptionEventArgs e)
	{

		_logger.Error("Unhandled UI thread exception.", e.Exception);

		try
		{
			_toast.Show(AppName, "Something went wrong - see log folder.", ToastIcon.Warning, 3000);
		}
		catch
		{
			// Toast itself can fail (e.g. NotifyIcon disposed). Swallow - we've already logged.
		}

	}

	private void OnDomainException(object sender, UnhandledExceptionEventArgs e)
	{
		if (e.ExceptionObject is Exception ex) _logger.Error("Unhandled domain exception.", ex);
	}

	// ---------- Resource loading ----------

	private static CleaningPipeline BuildPipeline(AppSettings settings) =>
		PipelineBuilder.BuildDefault(new CleanerOptions { StripShellPrompts = settings.StripShellPrompts });

	private void SyncStartupRegistrar()
	{

		try
		{
			var shouldBeEnabled = _settings.StartWithWindows;
			var isEnabled = _startupRegistrar.IsEnabled;

			if (shouldBeEnabled && !isEnabled)
			{
				_startupRegistrar.Enable();
				_logger.Info("Startup registrar enabled to match settings (StartWithWindows=true).");
			}
			else if (!shouldBeEnabled && isEnabled)
			{
				_startupRegistrar.Disable();
				_logger.Info("Startup registrar disabled to match settings (StartWithWindows=false).");
			}
		}
		catch (Exception ex)
		{
			_logger.Warn("Failed to sync startup registrar.", ex);
		}

	}

	private static Icon LoadTrayIcon()
	{
		using var stream = typeof(TrayAppContext).Assembly.GetManifestResourceStream(TrayIconResource)
			?? throw new InvalidOperationException($"Embedded resource '{TrayIconResource}' not found.");
		return new Icon(stream);
	}

	// ---------- Dispose ----------

	protected override void Dispose(bool disposing)
	{

		if (disposing)
		{

			try { _secondInstanceWait.Unregister(null); } catch { }
			try { _secondInstanceEvent.Dispose(); } catch { }

			Application.ThreadException -= OnUiThreadException;
			AppDomain.CurrentDomain.UnhandledException -= OnDomainException;

			_tooltipTimer.Stop();
			_tooltipTimer.Dispose();

			_hotkeyManager.Dispose();
			_clipboardListener.Dispose();
			_messageWindow.Dispose();

			_trayIcon.Visible = false;
			_trayIcon.Dispose();

		}

		base.Dispose(disposing);

	}
}
