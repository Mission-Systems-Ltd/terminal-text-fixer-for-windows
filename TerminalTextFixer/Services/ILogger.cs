namespace TerminalTextFixer.Services;

/// <summary>
/// Spec section 4.3: Info / Warn / Error levels. Callers must not pass
/// clipboard contents or other PII - log only metadata (window class,
/// lengths, timestamps, exception types).
/// </summary>
public interface ILogger
{
	void Info(string message);
	void Warn(string message, Exception? exception = null);
	void Error(string message, Exception? exception = null);
}
