using System.Text;
using System.Text.RegularExpressions;

namespace TerminalTextFixer.Cleaning.Rules;

/// <summary>
/// Pipeline steps 9 and 10: classifies each line, marks preformatted
/// blocks (tool headers, TUI box chars, Markdown tables, git diffs,
/// gutter line-numbers, deeply-indented content), joins gutter-line
/// continuations, then reflows runs of "normal" prose lines into
/// paragraphs - while respecting list structure and not collapsing
/// tabular or code content.
///
/// Direct port of the classifyLine / markPreformattedLines /
/// joinGutterContinuations / reflowParagraph chain from the JS source
/// at missionsystems.co.uk/tools/terminal-text-fixer.html.
/// </summary>
public sealed class ReflowParagraphsRule : ICleaningRule
{
	private const string MarkPre = "pre";
	private const string MarkNormal = "normal";

	private static readonly Regex ToolHeader = new(@"^●\s+\w+\(", RegexOptions.Compiled);
	// Includes the rounded corner glyphs (╭╮╰╯) alongside the square ones. Without
	// them a rounded box that ConvertBoxTablesRule did not convert reads as prose,
	// and its border lines get reflowed into whatever paragraph sits next to them.
	private static readonly Regex Tui = new(@"^\s*[⎿│├└┌┐┘┤┬┴┼╭╮╰╯]", RegexOptions.Compiled);
	private static readonly Regex MarkdownTableRow = new(@"^\|.*\|$", RegexOptions.Compiled);
	private static readonly Regex DiffGit = new(@"^diff --git\s", RegexOptions.Compiled);
	private static readonly Regex DiffFromTo = new(@"^(---|\+\+\+)\s", RegexOptions.Compiled);
	private static readonly Regex DiffHunk = new(@"^@@\s", RegexOptions.Compiled);
	private static readonly Regex DiffIndex = new(@"^index\s[0-9a-f]+\.\.[0-9a-f]+", RegexOptions.Compiled);
	private static readonly Regex DiffLineSpace = new(@"^[-+]\s", RegexOptions.Compiled);
	private static readonly Regex DiffLineTab = new(@"^[-+]\t", RegexOptions.Compiled);
	private static readonly Regex DiffContinuation = new(@"^\s+\+\s", RegexOptions.Compiled);
	private static readonly Regex GutterCandidate = new(@"^\s*\d+\s{1,4}\S", RegexOptions.Compiled);
	private static readonly Regex GutterPrefix = new(@"^(\s*)\d+\s", RegexOptions.Compiled);
	private static readonly Regex DeepIndent = new(@"^\s{4,}", RegexOptions.Compiled);
	// Bullet character set: standard ASCII (- * +), filled / open circles
	// (● ○), filled / open squares (◼ ◻ ▪ ▫ ■ □), check / cross marks
	// (✓ ✔ ✗ ✘), and the ellipsis (…) which Claude Code uses as a
	// "more items below" marker. Extends the JS reference's narrower set -
	// without this, terminals that paste with Unicode task-list shapes
	// (Claude Code, gh CLI, etc.) get all their list items reflowed into
	// one paragraph. ※ is deliberately NOT included - it's a heading sigil.
	private const string BulletChars = @"-*+●○◼◻▪▫■□✓✔✗✘…";

	private static readonly Regex ListItem = new($"^[{BulletChars}] |^\\d+[.)]\\s", RegexOptions.Compiled);
	private static readonly Regex BulletList = new($"^[{BulletChars}] ", RegexOptions.Compiled);
	private static readonly Regex CodeIndent = new(@"^(?:\t| {4,})", RegexOptions.Compiled);
	private static readonly Regex EndsWithTerminator = new(@"[.!?:;]$", RegexOptions.Compiled);

	// Wrap-column detection. A terminal wraps on the character grid, so every
	// row it split is exactly the pane width and no row can exceed it. Below
	// MinWrapWidth the "widest line" is more likely to be ordinary short prose
	// than a pane edge, and fewer than MinWrapRows lines of equal maximum
	// length is a coincidence rather than evidence of a wrap column - treating
	// it as one would glue two unrelated lines together.
	private const int MinWrapWidth = 40;
	private const int MinWrapRows = 3;

	private enum LineKind
	{
		Normal,
		ToolHeader,
		Tui,
		DiffHeader,
		DiffLine,
		DiffContinuation,
		GutterCandidate,
		Gutter
	}

	public string Apply(string input, CleaningStats stats)
	{

		var lines = input.Split('\n');
		var wrapWidth = DetectWrapWidth(lines);
		var marks = MarkPreformattedLines(lines);
		var (joinedLines, joinedMarks) = JoinGutterContinuations(lines, marks);

		var result = new List<string>();
		var i = 0;

		while (i < joinedLines.Length)
		{

			if (joinedMarks[i] == MarkPre)
			{
				result.Add(joinedLines[i]);
				i++;
			}
			else if (joinedLines[i].Trim().Length == 0)
			{
				result.Add(joinedLines[i]);
				i++;
			}
			else
			{

				var normalLines = new List<string>();
				while (i < joinedLines.Length && joinedMarks[i] == MarkNormal && joinedLines[i].Trim().Length > 0)
				{
					normalLines.Add(joinedLines[i]);
					i++;
				}

				if (normalLines.Count > 0) result.Add(ReflowParagraph(normalLines, wrapWidth, stats));

			}

		}

		return string.Join("\n", result);

	}

	private static LineKind Classify(string line)
	{

		var trimmed = line.Trim();

		if (ToolHeader.IsMatch(trimmed)) return LineKind.ToolHeader;
		if (Tui.IsMatch(line)) return LineKind.Tui;
		if (MarkdownTableRow.IsMatch(trimmed)) return LineKind.Tui;
		if (DiffGit.IsMatch(trimmed)) return LineKind.DiffHeader;
		if (DiffFromTo.IsMatch(trimmed)) return LineKind.DiffHeader;
		if (DiffHunk.IsMatch(trimmed)) return LineKind.DiffHeader;
		if (DiffIndex.IsMatch(trimmed)) return LineKind.DiffHeader;
		if (DiffLineSpace.IsMatch(trimmed) || DiffLineTab.IsMatch(trimmed)) return LineKind.DiffLine;
		if (DiffContinuation.IsMatch(line)) return LineKind.DiffContinuation;
		if (GutterCandidate.IsMatch(line)) return LineKind.GutterCandidate;

		return LineKind.Normal;

	}

	private static string[] MarkPreformattedLines(string[] lines)
	{

		var lineTypes = new LineKind[lines.Length];
		for (var k = 0; k < lines.Length; k++) lineTypes[k] = Classify(lines[k]);

		// Confirm gutter candidates: need 3+ consecutive.
		for (var i = 0; i < lineTypes.Length;)
		{
			if (lineTypes[i] == LineKind.GutterCandidate)
			{
				var j = i;
				while (j < lineTypes.Length && lineTypes[j] == LineKind.GutterCandidate) j++;

				var confirmed = (j - i) >= 3;
				for (var k = i; k < j; k++) lineTypes[k] = confirmed ? LineKind.Gutter : LineKind.Normal;
				i = j;
			}
			else
			{
				i++;
			}
		}

		var marks = new string[lines.Length];
		for (var k = 0; k < marks.Length; k++) marks[k] = MarkNormal;

		var idx = 0;
		while (idx < lines.Length)
		{

			if (IsBlockStarter(lineTypes[idx]))
			{

				while (idx < lines.Length)
				{

					var type = lineTypes[idx];
					var isBlank = lines[idx].Trim().Length == 0;
					var isIndented = !isBlank && DeepIndent.IsMatch(lines[idx]);

					if (IsBlockContinuer(type))
					{
						marks[idx] = MarkPre;
						idx++;
					}
					else if (isIndented)
					{
						marks[idx] = MarkPre;
						idx++;
					}
					else if (isBlank)
					{

						var j = idx;
						while (j < lines.Length && lines[j].Trim().Length == 0) j++;

						if (j < lines.Length)
						{

							var nextType = lineTypes[j];
							var nextIndented = DeepIndent.IsMatch(lines[j]);

							if (IsBlockContinuer(nextType) || nextIndented)
							{
								while (idx < j) { marks[idx] = MarkPre; idx++; }
							}
							else
							{
								break;
							}

						}
						else
						{
							break;
						}

					}
					else
					{
						break;
					}

				}

			}
			else
			{
				idx++;
			}

		}

		return marks;

	}

	private static bool IsBlockStarter(LineKind kind) =>
		kind is LineKind.ToolHeader or LineKind.Tui or LineKind.Gutter or LineKind.DiffHeader;

	private static bool IsBlockContinuer(LineKind kind) =>
		kind is LineKind.ToolHeader or LineKind.Tui or LineKind.Gutter or
			LineKind.DiffContinuation or LineKind.DiffHeader or LineKind.DiffLine;

	private static (string[] Lines, string[] Marks) JoinGutterContinuations(string[] lines, string[] marks)
	{

		var resultLines = new List<string>();
		var resultMarks = new List<string>();

		for (var i = 0; i < lines.Length; i++)
		{

			if (marks[i] != MarkPre || !GutterPrefix.IsMatch(lines[i]))
			{
				resultLines.Add(lines[i]);
				resultMarks.Add(marks[i]);
				continue;
			}

			var gutterIndent = LeadingWhitespaceCount(lines[i]);
			var joined = lines[i];

			while (i + 1 < lines.Length && marks[i + 1] == MarkPre)
			{

				var nextLine = lines[i + 1];
				var nextIndent = LeadingWhitespaceCount(nextLine);
				var isBlank = nextLine.Trim().Length == 0;
				var isGutter = GutterPrefix.IsMatch(nextLine);

				if (!isBlank && !isGutter && nextIndent > gutterIndent)
				{
					joined += nextLine.TrimStart();
					i++;
				}
				else
				{
					break;
				}

			}

			resultLines.Add(joined);
			resultMarks.Add(MarkPre);

		}

		return (resultLines.ToArray(), resultMarks.ToArray());

	}

	private static int LeadingWhitespaceCount(string line)
	{
		var count = 0;
		while (count < line.Length && (line[count] == ' ' || line[count] == '\t')) count++;
		return count;
	}

	// ---------- Character-grid unwrapping ----------

	/// <summary>
	/// Recovers the terminal's wrap column, or 0 when the text shows no sign
	/// of having been wrapped by one. Rows the terminal split are exactly the
	/// pane width and nothing can be wider, so the wrap column - if there is
	/// one - is the longest line, and it has to occur several times over.
	/// </summary>
	private static int DetectWrapWidth(string[] lines)
	{

		var widest = 0;
		foreach (var line in lines)
		{
			if (line.Length > widest) widest = line.Length;
		}

		if (widest < MinWrapWidth) return 0;

		var atWidest = 0;
		foreach (var line in lines)
		{
			if (line.Length == widest) atWidest++;
		}

		return atWidest >= MinWrapRows ? widest : 0;

	}

	/// <summary>
	/// Decides what to put between two rows that are being rejoined. A row
	/// filled right to the wrap column was cut off by the pane edge rather
	/// than at a space, so if the next row resumes with a non-space the cut
	/// landed inside a word and the halves must be glued back together with
	/// nothing between them. Every other case is a real word gap: either the
	/// space rode over to the start of the next row, or it sat in the last
	/// cell of this one and TrimTrailingWhitespaceRule has already removed it
	/// (which is why such a row measures one short of the wrap column).
	/// </summary>
	private static string SeparatorBetween(string previous, string next, int wrapWidth)
	{

		if (wrapWidth <= 0) return " ";
		if (previous.Length != wrapWidth) return " ";
		if (next.Length == 0 || char.IsWhiteSpace(next[0])) return " ";

		return string.Empty;

	}

	// ---------- Reflow ----------

	private readonly record struct ProseEntry(string Original, string Trimmed);

	private static string ReflowParagraph(List<string> normalLines, int wrapWidth, CleaningStats stats)
	{

		var resultLines = new List<string>();
		var currentProse = new List<ProseEntry>();
		var inList = false;

		// The row most recently added to or appended onto resultLines, kept in
		// its original form so its length can be measured against the wrap
		// column when the next row is joined onto it.
		var previousRow = string.Empty;

		foreach (var line in normalLines)
		{

			var trimmed = StripLeadingHorizontalWhitespace(line);
			var isListItem = ListItem.IsMatch(trimmed);
			var separator = SeparatorBetween(previousRow, line, wrapWidth);

			if (inList)
			{
				if (line.Length > 0 && char.IsWhiteSpace(line[0]))
				{

					var indent = LeadingSpaceCount(line);

					if (indent <= 2 && !BulletList.IsMatch(trimmed))
					{
						AppendToLast(resultLines, trimmed, separator, stats);
					}
					else if (isListItem)
					{
						resultLines.Add(trimmed);
					}
					else
					{
						AppendToLast(resultLines, trimmed, separator, stats);
					}

				}
				else if (isListItem)
				{
					resultLines.Add(trimmed);
				}
				else
				{

					var lastResult = resultLines.Count > 0 ? resultLines[^1] : null;
					if (lastResult is not null && lastResult.Length >= 60)
					{
						AppendToLast(resultLines, trimmed, separator, stats);
					}
					else
					{
						inList = false;
						currentProse.Add(new ProseEntry(line, trimmed));
					}

				}
			}
			else if (isListItem)
			{

				var lastProse = currentProse.Count > 0 ? currentProse[^1] : (ProseEntry?)null;
				var isWrappedProseContinuation = lastProse is { } lp
					&& lp.Original.Length >= 60
					&& !EndsWithTerminator.IsMatch(lp.Trimmed.Trim());

				if (isWrappedProseContinuation)
				{
					currentProse.Add(new ProseEntry(line, trimmed));
				}
				else
				{

					if (currentProse.Count > 0)
					{
						FlushProse(currentProse, resultLines, wrapWidth, stats);
						currentProse = new List<ProseEntry>();
					}

					inList = true;
					resultLines.Add(trimmed);

				}

			}
			else
			{
				currentProse.Add(new ProseEntry(line, trimmed));
			}

			previousRow = line;

		}

		if (currentProse.Count > 0) FlushProse(currentProse, resultLines, wrapWidth, stats);

		return string.Join("\n", resultLines);

	}

	private static void FlushProse(List<ProseEntry> entries, List<string> resultLines, int wrapWidth, CleaningStats stats)
	{

		if (entries.Count <= 1)
		{
			foreach (var e in entries) resultLines.Add(e.Trimmed);
			return;
		}

		if (ShouldReflow(entries))
		{
			stats.Reflowed++;
			resultLines.Add(JoinRows(entries, wrapWidth, stats));
			return;
		}

		var maxIndent = 0;
		foreach (var e in entries)
		{
			var indent = LeadingSpaceCount(e.Original);
			if (indent > maxIndent) maxIndent = indent;
		}

		var useOriginal = maxIndent >= 4;
		foreach (var e in entries) resultLines.Add(useOriginal ? e.Original : e.Trimmed);

	}

	private static bool ShouldReflow(List<ProseEntry> entries)
	{

		var lengths = entries.Select(e => e.Trimmed.Length).ToArray();
		var maxLen = lengths.Max();
		if (maxLen < 30) return false;

		var tabularCount = entries.Count(e => HasInternalMultipleSpaces(e.Original));
		if (tabularCount > entries.Count / 2.0) return false;

		var indentedCount = entries.Count(e => CodeIndent.IsMatch(e.Original));
		if (indentedCount > entries.Count / 2.0) return false;

		if (entries.Count == 2) return lengths[0] >= 30;

		var wrapThreshold = Math.Max(maxLen * 0.7, 25);
		var middleLengths = lengths.Skip(1).Take(lengths.Length - 2).ToArray();
		var longMiddleCount = middleLengths.Count(l => l >= wrapThreshold);
		return longMiddleCount > middleLengths.Length / 2.0;

	}

	private static bool HasInternalMultipleSpaces(string line)
	{
		var afterLeading = line.TrimStart();
		for (var i = 0; i < afterLeading.Length - 1; i++)
		{
			if (afterLeading[i] == ' ' && afterLeading[i + 1] == ' ') return true;
		}
		return false;
	}

	private static int LeadingSpaceCount(string line)
	{
		var count = 0;
		while (count < line.Length && line[count] == ' ') count++;
		return count;
	}

	private static string StripLeadingHorizontalWhitespace(string line)
	{
		var i = 0;
		while (i < line.Length && (line[i] == ' ' || line[i] == '\t')) i++;
		return i == 0 ? line : line.Substring(i);
	}

	/// <summary>
	/// Concatenates rows that belong to one logical line, choosing per pair
	/// whether the terminal's wrap cut a word in half or fell on a space.
	/// </summary>
	private static string JoinRows(List<ProseEntry> entries, int wrapWidth, CleaningStats stats)
	{

		var builder = new StringBuilder(entries[0].Trimmed);

		for (var i = 1; i < entries.Count; i++)
		{

			var separator = SeparatorBetween(entries[i - 1].Original, entries[i].Original, wrapWidth);
			if (separator.Length == 0) stats.SplitWords++;

			builder.Append(separator).Append(entries[i].Trimmed);

		}

		return builder.ToString();

	}

	private static void AppendToLast(List<string> resultLines, string addition, string separator, CleaningStats stats)
	{

		if (resultLines.Count == 0) { resultLines.Add(addition); return; }

		if (separator.Length == 0) stats.SplitWords++;
		resultLines[^1] = resultLines[^1] + separator + addition;

	}
}
