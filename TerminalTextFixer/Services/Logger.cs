namespace TerminalTextFixer.Services;

/// <summary>
/// Simple synchronous file logger per spec section 4.3. Daily rotated files
/// in the configured folder (app-YYYY-MM-DD.log), with files older than 14
/// days deleted on construction. Thread-safe via a single lock around the
/// write - throughput is not a concern at the volumes this app generates.
/// </summary>
public sealed class Logger : ILogger
{
	private const int RetentionDays = 14;

	private readonly string _logFolder;
	private readonly IClock _clock;
	private readonly object _gate = new();

	public Logger(string logFolder, IClock clock)
	{

		_logFolder = logFolder;
		_clock = clock;

		Directory.CreateDirectory(_logFolder);
		DeleteOldLogs();

	}

	public void Info(string message) => Write("INFO", message, exception: null);

	public void Warn(string message, Exception? exception = null) => Write("WARN", message, exception);

	public void Error(string message, Exception? exception = null) => Write("ERROR", message, exception);

	private void Write(string level, string message, Exception? exception)
	{

		var now = _clock.UtcNow;
		var path = Path.Combine(_logFolder, $"app-{now:yyyy-MM-dd}.log");

		var line = exception is null
			? $"{now:O} [{level}] {message}"
			: $"{now:O} [{level}] {message}{Environment.NewLine}{exception}";

		lock (_gate)
		{
			File.AppendAllText(path, line + Environment.NewLine);
		}

	}

	private void DeleteOldLogs()
	{

		var cutoff = _clock.UtcNow.AddDays(-RetentionDays);

		foreach (var file in Directory.EnumerateFiles(_logFolder, "app-*.log"))
		{
			try
			{
				if (File.GetLastWriteTimeUtc(file) < cutoff) File.Delete(file);
			}
			catch
			{
				// Best-effort cleanup - a locked or missing file shouldn't break startup.
			}
		}

	}
}
