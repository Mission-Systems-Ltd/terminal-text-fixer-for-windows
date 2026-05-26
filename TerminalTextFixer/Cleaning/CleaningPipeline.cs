namespace TerminalTextFixer.Cleaning;

/// <summary>
/// Runs an ordered list of ICleaningRule instances over an input string.
/// Each rule sees the output of the previous; all rules share a single
/// CleaningStats so they can attribute their changes.
/// </summary>
public sealed class CleaningPipeline
{
	private readonly IReadOnlyList<ICleaningRule> _rules;

	public CleaningPipeline(IReadOnlyList<ICleaningRule> rules)
	{
		_rules = rules;
	}

	public CleaningResult Clean(string input)
	{

		var stats = new CleaningStats();

		if (string.IsNullOrEmpty(input)) return new CleaningResult(input, stats);

		var current = input;
		foreach (var rule in _rules)
		{
			current = rule.Apply(current, stats);
		}

		return new CleaningResult(current, stats);

	}
}

public sealed record CleaningResult(string Text, CleaningStats Stats);
