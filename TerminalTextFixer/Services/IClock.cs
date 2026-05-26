namespace TerminalTextFixer.Services;

/// <summary>
/// Abstracts DateTime.UtcNow so time-dependent logic
/// (pause windows, log rotation, backup timestamps) is deterministic
/// under test.
/// </summary>
public interface IClock
{
	DateTime UtcNow { get; }
}
