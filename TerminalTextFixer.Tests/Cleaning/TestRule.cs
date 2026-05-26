using TerminalTextFixer.Cleaning;

namespace TerminalTextFixer.Tests.Cleaning;

/// <summary>
/// Trivial rule used to verify pipeline plumbing. Records each invocation
/// in a shared CallLog so tests can assert the order rules ran in and
/// what input each one saw.
/// </summary>
public sealed class TestRule : ICleaningRule
{
	private readonly string _name;
	private readonly Func<string, string> _transform;
	private readonly Action<CleaningStats>? _updateStats;
	private readonly List<(string Name, string Input)> _log;

	public TestRule(string name, List<(string Name, string Input)> log, Func<string, string>? transform = null, Action<CleaningStats>? updateStats = null)
	{
		_name = name;
		_log = log;
		_transform = transform ?? (s => s);
		_updateStats = updateStats;
	}

	public string Apply(string input, CleaningStats stats)
	{
		_log.Add((_name, input));
		_updateStats?.Invoke(stats);
		return _transform(input);
	}
}
