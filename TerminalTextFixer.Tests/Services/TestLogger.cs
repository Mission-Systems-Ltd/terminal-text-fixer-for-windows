using TerminalTextFixer.Services;

namespace TerminalTextFixer.Tests.Services;

/// <summary>
/// In-memory ILogger fake for tests. Captures messages by level so
/// tests can assert that the right calls happened.
/// </summary>
public sealed class TestLogger : ILogger
{
	public List<string> Infos { get; } = new();
	public List<(string Message, Exception? Exception)> Warns { get; } = new();
	public List<(string Message, Exception? Exception)> Errors { get; } = new();

	public void Info(string message) => Infos.Add(message);

	public void Warn(string message, Exception? exception = null) => Warns.Add((message, exception));

	public void Error(string message, Exception? exception = null) => Errors.Add((message, exception));
}
