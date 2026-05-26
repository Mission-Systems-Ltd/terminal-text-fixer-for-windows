namespace TerminalTextFixer.Services;

public sealed class Clock : IClock
{
	public DateTime UtcNow => DateTime.UtcNow;
}
