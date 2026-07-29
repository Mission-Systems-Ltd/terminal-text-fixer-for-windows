namespace TerminalTextFixer.Cleaning;

/// <summary>
/// Mutable counters populated by rules as the pipeline runs. The
/// TrayAppContext decorates the auto-clean log line with a summary of
/// non-zero counts so we can tell at a glance which rules fired.
/// </summary>
public sealed class CleaningStats
{
	public int Ansi { get; set; }
	public int CarriageReturns { get; set; }
	public int Backspaces { get; set; }
	public int WhitespaceLines { get; set; }
	public int Tabs { get; set; }
	public int Prompts { get; set; }
	public int Quotes { get; set; }
	public int Dedented { get; set; }
	public int Tables { get; set; }
	public int Reflowed { get; set; }
	public int SplitWords { get; set; }

	public bool IsEmpty =>
		Ansi == 0 &&
		CarriageReturns == 0 &&
		Backspaces == 0 &&
		WhitespaceLines == 0 &&
		Tabs == 0 &&
		Prompts == 0 &&
		Quotes == 0 &&
		Dedented == 0 &&
		Tables == 0 &&
		Reflowed == 0 &&
		SplitWords == 0;

	/// <summary>
	/// Human-readable summary of non-zero counters for inclusion in the
	/// auto-clean log line. Returns an empty string when nothing fired.
	/// </summary>
	public string ToSummary()
	{

		var parts = new List<string>();

		Add(parts, Ansi, "ANSI code", "ANSI codes", "stripped");
		Add(parts, CarriageReturns, "carriage return", "carriage returns", "merged");
		Add(parts, Backspaces, "backspace line", "backspace lines", "resolved");
		Add(parts, WhitespaceLines, "trailing space", "trailing spaces", "trimmed");
		Add(parts, Tabs, "tab", "tabs", "converted");
		Add(parts, Prompts, "prompt", "prompts", "stripped");
		Add(parts, Quotes, "quote marker", "quote markers", "stripped");
		if (Dedented > 0) parts.Add($"dedented {Dedented} {(Dedented == 1 ? "space" : "spaces")}");
		Add(parts, Tables, "table", "tables", "converted");
		Add(parts, Reflowed, "paragraph", "paragraphs", "reflowed");
		Add(parts, SplitWords, "split word", "split words", "rejoined");

		return string.Join(", ", parts);

	}

	private static void Add(List<string> parts, int count, string singular, string plural, string verb)
	{
		if (count <= 0) return;
		parts.Add($"{verb} {count} {(count == 1 ? singular : plural)}");
	}
}
