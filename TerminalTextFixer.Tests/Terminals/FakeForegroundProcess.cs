using TerminalTextFixer.Terminals;

namespace TerminalTextFixer.Tests.Terminals;

public sealed class FakeForegroundProcess : IForegroundProcess
{
	public string? ExeName { get; set; }
	public int QueryCount { get; private set; }

	public string? GetExeName()
	{
		QueryCount++;
		return ExeName;
	}
}
