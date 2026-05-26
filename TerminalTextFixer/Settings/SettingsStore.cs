using System.Text.Json;
using TerminalTextFixer.Services;

namespace TerminalTextFixer.Settings;

/// <summary>
/// JSON-backed settings store. Implements the persistence rules in spec
/// section 4.2: defaults created on first run, atomic write via a .tmp
/// rename so an interrupted write can't corrupt the destination, and
/// corrupt-file recovery via a timestamped backup plus regenerated defaults.
/// </summary>
public sealed class SettingsStore : ISettingsStore
{
	private static readonly JsonSerializerOptions JsonOpts = new()
	{
		WriteIndented = true,
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
		PropertyNameCaseInsensitive = true
	};

	private readonly string _filePath;
	private readonly ILogger _logger;
	private readonly IClock _clock;

	public SettingsStore(string filePath, ILogger logger, IClock clock)
	{

		_filePath = filePath;
		_logger = logger;
		_clock = clock;

		var dir = Path.GetDirectoryName(_filePath);
		if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

	}

	public AppSettings Load()
	{

		if (!File.Exists(_filePath))
		{
			var defaults = AppSettings.CreateDefaults();
			Save(defaults);
			return defaults;
		}

		try
		{

			var json = File.ReadAllText(_filePath);
			var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOpts);

			if (loaded is null || loaded.ManualHotkey is null || loaded.TerminalAllowList is null)
			{
				throw new JsonException("Settings file is missing required fields.");
			}

			return loaded;

		}
		catch (JsonException ex)
		{

			_logger.Warn("Settings file is corrupt - backing up and recreating defaults.", ex);
			BackupCorrupt();

			var defaults = AppSettings.CreateDefaults();
			Save(defaults);
			return defaults;

		}

	}

	public void Save(AppSettings settings)
	{

		var tmp = _filePath + ".tmp";
		var json = JsonSerializer.Serialize(settings, JsonOpts);

		File.WriteAllText(tmp, json);

		if (File.Exists(_filePath))
		{
			File.Replace(tmp, _filePath, destinationBackupFileName: null);
		}
		else
		{
			File.Move(tmp, _filePath);
		}

	}

	private void BackupCorrupt()
	{
		var timestamp = _clock.UtcNow.ToString("yyyyMMdd-HHmmss");
		var backupPath = $"{_filePath}.bad-{timestamp}";
		File.Move(_filePath, backupPath);
	}
}
