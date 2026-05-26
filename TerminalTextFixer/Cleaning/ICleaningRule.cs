namespace TerminalTextFixer.Cleaning;

/// <summary>
/// One step in the cleaning pipeline. Pure transformation from input
/// string to output string, with optional stats side effects via the
/// shared CleaningStats. Rules must not throw - the pipeline trusts
/// each rule to handle its own edge cases gracefully (return input
/// unchanged on failure).
/// </summary>
public interface ICleaningRule
{
	string Apply(string input, CleaningStats stats);
}
