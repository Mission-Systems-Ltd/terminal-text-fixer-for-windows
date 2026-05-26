using TerminalTextFixer.Cleaning;

namespace TerminalTextFixer.Clipboard;

/// <summary>
/// Public façade required by spec section 6 - thin wrapper around a
/// CleaningPipeline configured with default options (StripShellPrompts
/// off). TrayAppContext bypasses this and drives the pipeline directly
/// so it can pick up the user's settings and capture stats; this static
/// API is what the rest of the system targets when it just needs
/// "clean some text".
/// </summary>
public static class TerminalTextCleaner
{
	private static readonly CleaningPipeline Default = PipelineBuilder.BuildDefault(new CleanerOptions());

	public static string Clean(string input)
	{

		if (string.IsNullOrEmpty(input)) return input;

		// Don't collapse whitespace-only input to empty - the JS reference
		// does that, but auto-clean must not silently empty the user's
		// clipboard. Spec section 9.5 documents this contract.
		if (string.IsNullOrWhiteSpace(input)) return input;

		try
		{
			return Default.Clean(input).Text;
		}
		catch
		{
			// Spec section 6: must not throw for any input.
			return input;
		}

	}
}
