using TerminalTextFixer.Cleaning.Rules;

namespace TerminalTextFixer.Cleaning;

/// <summary>
/// Builds a CleaningPipeline configured with the default ordered set of
/// rules. Mirrors the step ordering from the JS source at
/// missionsystems.co.uk/tools/terminal-text-fixer.html so the C# port
/// produces equivalent output.
/// </summary>
public static class PipelineBuilder
{
	public static CleaningPipeline BuildDefault(CleanerOptions options)
	{

		var rules = new List<ICleaningRule>
		{
			new NormalizeLineEndingsRule(),         // step 0
			new StripAnsiCodesRule(),               // step 1
			new ProcessCarriageReturnsRule(),       // step 2
			new ProcessBackspacesRule(),            // step 3
			new TrimTrailingWhitespaceRule(),       // step 4
			new NormalizeTabsRule(),                // step 5
			new StripShellPromptsRule(options),     // step 6 (gated by options)
			new StripQuoteMarkersRule(),            // step 7
			new StripCommonIndentRule(),            // step 7.5
			new ConvertBoxTablesRule(),             // step 8
			new ReflowParagraphsRule(),             // steps 9-10
		};

		return new CleaningPipeline(rules);

	}
}
