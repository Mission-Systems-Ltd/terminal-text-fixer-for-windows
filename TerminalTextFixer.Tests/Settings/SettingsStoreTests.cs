using System.Text.Json;
using System.Windows.Forms;
using TerminalTextFixer.Hotkeys;
using TerminalTextFixer.Settings;
using TerminalTextFixer.Terminals;
using TerminalTextFixer.Tests.Services;

namespace TerminalTextFixer.Tests.Settings;

public class SettingsStoreTests : IDisposable
{
	private readonly string _tempDir;
	private readonly string _settingsPath;
	private readonly FakeClock _clock;
	private readonly TestLogger _logger;
	private readonly SettingsStore _store;

	public SettingsStoreTests()
	{

		_tempDir = Path.Combine(Path.GetTempPath(), "ttf-settings-tests-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(_tempDir);
		_settingsPath = Path.Combine(_tempDir, "settings.json");
		_clock = new FakeClock();
		_logger = new TestLogger();
		_store = new SettingsStore(_settingsPath, _logger, _clock);

	}

	public void Dispose()
	{
		try { Directory.Delete(_tempDir, recursive: true); } catch { /* best-effort */ }
	}

	[Fact]
	public void Load_NoFile_ReturnsDefaultsAndCreatesFile()
	{

		Assert.False(File.Exists(_settingsPath));

		var settings = _store.Load();

		Assert.True(File.Exists(_settingsPath));
		Assert.Equal(1, settings.SchemaVersion);
		Assert.True(settings.StartWithWindows);
		Assert.True(settings.AutoCleanEnabled);
		Assert.Equal(AppSettings.DefaultManualHotkey, settings.ManualHotkey);
		Assert.Equal(AppSettings.DefaultAllowList.Count, settings.TerminalAllowList.Count);

	}

	[Fact]
	public void RoundTrip_PreservesAllFields()
	{

		var original = new AppSettings
		{
			SchemaVersion = 1,
			StartWithWindows = false,
			AutoCleanEnabled = false,
			ShowToastOnManualClean = false,
			ShowToastOnAutoClean = true,
			CheckForUpdates = false,
			ManualHotkey = new HotkeyCombination(HotkeyModifiers.Win | HotkeyModifiers.Shift, Keys.F12),
			TerminalAllowList = new TerminalEntry[]
			{
				new() { DisplayName = "Sole entry", ExeName = "sole.exe", Enabled = true }
			}
		};

		_store.Save(original);
		var loaded = _store.Load();

		Assert.Equal(original.SchemaVersion, loaded.SchemaVersion);
		Assert.Equal(original.StartWithWindows, loaded.StartWithWindows);
		Assert.Equal(original.AutoCleanEnabled, loaded.AutoCleanEnabled);
		Assert.Equal(original.ShowToastOnManualClean, loaded.ShowToastOnManualClean);
		Assert.Equal(original.ShowToastOnAutoClean, loaded.ShowToastOnAutoClean);
		Assert.Equal(original.CheckForUpdates, loaded.CheckForUpdates);
		Assert.Equal(original.ManualHotkey, loaded.ManualHotkey);
		Assert.Single(loaded.TerminalAllowList);
		Assert.Equal("Sole entry", loaded.TerminalAllowList[0].DisplayName);

	}

	[Fact]
	public void Load_CorruptFile_BacksUpAndRecreatesDefaults()
	{

		File.WriteAllText(_settingsPath, "{{not valid json");

		var settings = _store.Load();

		var backups = Directory.GetFiles(_tempDir, "settings.json.bad-*");
		Assert.Single(backups);
		Assert.Equal("{{not valid json", File.ReadAllText(backups[0]));

		Assert.True(File.Exists(_settingsPath));
		Assert.True(settings.AutoCleanEnabled);
		Assert.NotEmpty(_logger.Warns);

	}

	[Fact]
	public void Load_NullManualHotkey_TriggersRecoveryToDefaults()
	{

		File.WriteAllText(_settingsPath, """{"schemaVersion":1,"manualHotkey":null,"terminalAllowList":[]}""");

		var settings = _store.Load();

		Assert.Single(Directory.GetFiles(_tempDir, "settings.json.bad-*"));
		Assert.Equal(AppSettings.DefaultManualHotkey, settings.ManualHotkey);
		Assert.NotEmpty(_logger.Warns);

	}

	[Fact]
	public void Load_NullTerminalAllowList_TriggersRecoveryToDefaults()
	{

		var json = $$"""{"schemaVersion":1,"manualHotkey":{"modifiers":["Control"],"key":"C"},"terminalAllowList":null}""";
		File.WriteAllText(_settingsPath, json);

		var settings = _store.Load();

		Assert.Single(Directory.GetFiles(_tempDir, "settings.json.bad-*"));
		Assert.Equal(AppSettings.DefaultAllowList.Count, settings.TerminalAllowList.Count);
		Assert.NotEmpty(_logger.Warns);

	}

	[Fact]
	public void Load_NullPayload_TriggersRecoveryToDefaults()
	{

		File.WriteAllText(_settingsPath, "null");

		var settings = _store.Load();

		Assert.Single(Directory.GetFiles(_tempDir, "settings.json.bad-*"));
		Assert.True(settings.AutoCleanEnabled);
		Assert.NotEmpty(_logger.Warns);

	}

	[Fact]
	public void Save_IsAtomic_LeavesNoTempFile()
	{

		_store.Save(AppSettings.CreateDefaults());

		var tmpFiles = Directory.GetFiles(_tempDir, "*.tmp");
		Assert.Empty(tmpFiles);

	}

	[Fact]
	public void Save_IsAtomic_RecoversFromStaleTempFile()
	{

		var stalePath = _settingsPath + ".tmp";
		File.WriteAllText(stalePath, "stale partial garbage");

		_store.Save(AppSettings.CreateDefaults());

		Assert.True(File.Exists(_settingsPath));
		Assert.False(File.Exists(stalePath));

	}

	[Fact]
	public void Load_IsAtomic_IgnoresPartialTempFile()
	{

		// Simulate a crash mid-Save: a valid destination plus a partial .tmp.
		var valid = new AppSettings { AutoCleanEnabled = true };
		_store.Save(valid);
		File.WriteAllText(_settingsPath + ".tmp", "{ partial garbage");

		var loaded = _store.Load();

		// Load reads the destination, not the .tmp.
		Assert.True(loaded.AutoCleanEnabled);

	}

	[Fact]
	public void AllowList_RoundTrip_PreservesOrderAndEnabledState()
	{

		var entries = new TerminalEntry[]
		{
			new() { DisplayName = "First", ExeName = "first.exe", Enabled = true },
			new() { DisplayName = "Second (disabled)", ExeName = "second.exe", Enabled = false },
			new() { DisplayName = "Third", ExeName = "third.exe", Enabled = true }
		};
		var original = new AppSettings { TerminalAllowList = entries };

		_store.Save(original);
		var loaded = _store.Load();

		Assert.Equal(3, loaded.TerminalAllowList.Count);

		Assert.Equal("First", loaded.TerminalAllowList[0].DisplayName);
		Assert.True(loaded.TerminalAllowList[0].Enabled);

		Assert.Equal("Second (disabled)", loaded.TerminalAllowList[1].DisplayName);
		Assert.False(loaded.TerminalAllowList[1].Enabled);

		Assert.Equal("Third", loaded.TerminalAllowList[2].DisplayName);
		Assert.True(loaded.TerminalAllowList[2].Enabled);

	}

	[Fact]
	public void Save_WritesSchemaInExpectedShape()
	{

		var settings = new AppSettings
		{
			ManualHotkey = new HotkeyCombination(HotkeyModifiers.Control | HotkeyModifiers.Alt, Keys.C)
		};

		_store.Save(settings);
		var json = File.ReadAllText(_settingsPath);

		using var doc = JsonDocument.Parse(json);
		var root = doc.RootElement;

		Assert.Equal(1, root.GetProperty("schemaVersion").GetInt32());
		Assert.True(root.GetProperty("autoCleanEnabled").GetBoolean());

		var hotkey = root.GetProperty("manualHotkey");
		var modifiers = hotkey.GetProperty("modifiers").EnumerateArray().Select(e => e.GetString()).ToArray();
		Assert.Contains("Control", modifiers);
		Assert.Contains("Alt", modifiers);
		Assert.Equal("C", hotkey.GetProperty("key").GetString());

	}
}
