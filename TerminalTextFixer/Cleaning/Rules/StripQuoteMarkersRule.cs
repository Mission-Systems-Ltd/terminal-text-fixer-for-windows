using System.Text.RegularExpressions;

namespace TerminalTextFixer.Cleaning.Rules;

/// <summary>
/// Pipeline step 7: removes Claude's blockquote marker (U+258E, "▎")
/// from the start of each line, plus the optional single trailing space.
/// JS regex: /^ *▎ ?/m
/// </summary>
public sealed class StripQuoteMarkersRule : ICleaningRule
{
	private const char QuoteMarker = '▎';

	private static readonly Regex Pattern = new(@"^ *▎ ?", RegexOptions.Compiled | RegexOptions.Multiline);

	public string Apply(string input, CleaningStats stats)
	{

		if (input.IndexOf(QuoteMarker) < 0) return input;

		var count = 0;
		var result = Pattern.Replace(input, _ => { count++; return string.Empty; });

		stats.Quotes += count;
		return result;

	}
}
