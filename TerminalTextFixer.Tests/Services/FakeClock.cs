using TerminalTextFixer.Services;

namespace TerminalTextFixer.Tests.Services;

public sealed class FakeClock : IClock
{
	public DateTime UtcNow { get; set; } = new(2026, 5, 21, 12, 0, 0, DateTimeKind.Utc);

	public void Advance(TimeSpan span) => UtcNow = UtcNow.Add(span);
}
