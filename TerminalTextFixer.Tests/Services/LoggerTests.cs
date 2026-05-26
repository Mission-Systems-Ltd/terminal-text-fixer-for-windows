using TerminalTextFixer.Services;

namespace TerminalTextFixer.Tests.Services;

public class LoggerTests : IDisposable
{
	private readonly string _logFolder;
	private readonly FakeClock _clock;
	private readonly Logger _logger;

	public LoggerTests()
	{

		_logFolder = Path.Combine(Path.GetTempPath(), "ttf-log-tests-" + Guid.NewGuid().ToString("N"));
		_clock = new FakeClock();
		_logger = new Logger(_logFolder, _clock);

	}

	public void Dispose()
	{
		try { Directory.Delete(_logFolder, recursive: true); } catch { /* best-effort */ }
	}

	[Fact]
	public void Info_WritesLevelAndMessageToDailyFile()
	{

		_logger.Info("hello");

		var expected = Path.Combine(_logFolder, $"app-{_clock.UtcNow:yyyy-MM-dd}.log");
		Assert.True(File.Exists(expected));

		var content = File.ReadAllText(expected);
		Assert.Contains("[INFO]", content);
		Assert.Contains("hello", content);

	}

	[Fact]
	public void Warn_IncludesExceptionDetails()
	{

		var ex = new InvalidOperationException("boom");

		_logger.Warn("something failed", ex);

		var path = Path.Combine(_logFolder, $"app-{_clock.UtcNow:yyyy-MM-dd}.log");
		var content = File.ReadAllText(path);
		Assert.Contains("[WARN]", content);
		Assert.Contains("something failed", content);
		Assert.Contains("InvalidOperationException", content);
		Assert.Contains("boom", content);

	}

	[Fact]
	public void Error_WritesErrorLevelWithExceptionDetails()
	{

		var ex = new ArgumentException("bad arg");

		_logger.Error("things went wrong", ex);

		var path = Path.Combine(_logFolder, $"app-{_clock.UtcNow:yyyy-MM-dd}.log");
		var content = File.ReadAllText(path);
		Assert.Contains("[ERROR]", content);
		Assert.Contains("things went wrong", content);
		Assert.Contains("ArgumentException", content);
		Assert.Contains("bad arg", content);

	}

	[Fact]
	public void Error_WithoutException_WritesLevelAndMessageOnly()
	{

		_logger.Error("fatal but standalone");

		var path = Path.Combine(_logFolder, $"app-{_clock.UtcNow:yyyy-MM-dd}.log");
		var content = File.ReadAllText(path);
		Assert.Contains("[ERROR]", content);
		Assert.Contains("fatal but standalone", content);

	}

	[Fact]
	public void WritesToDifferentFileWhenDateChanges()
	{

		_logger.Info("day one");

		_clock.Advance(TimeSpan.FromDays(1));
		_logger.Info("day two");

		var files = Directory.GetFiles(_logFolder, "app-*.log");
		Assert.Equal(2, files.Length);

	}

	[Fact]
	public void Constructor_DeletesLogsOlderThan14Days()
	{

		var oldFile = Path.Combine(_logFolder, "app-2026-04-01.log");
		File.WriteAllText(oldFile, "ancient");
		File.SetLastWriteTimeUtc(oldFile, new DateTime(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc));

		var recentFile = Path.Combine(_logFolder, "app-2026-05-20.log");
		File.WriteAllText(recentFile, "recent");
		File.SetLastWriteTimeUtc(recentFile, new DateTime(2026, 5, 20, 0, 0, 0, DateTimeKind.Utc));

		// Constructing a new logger runs the cleanup pass.
		_ = new Logger(_logFolder, _clock);

		Assert.False(File.Exists(oldFile));
		Assert.True(File.Exists(recentFile));

	}
}
