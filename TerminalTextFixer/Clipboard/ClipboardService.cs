namespace TerminalTextFixer.Clipboard;

/// <summary>
/// Concrete IClipboardService backed by System.Windows.Forms.Clipboard.
/// Thin pass-through - the retry policy lives in ClipboardProcessor so
/// the same orchestration can be exercised against the fake.
/// </summary>
public sealed class ClipboardService : IClipboardService
{
	public bool ContainsText() => System.Windows.Forms.Clipboard.ContainsText();

	public string GetText() => System.Windows.Forms.Clipboard.GetText();

	public void SetText(string text) => System.Windows.Forms.Clipboard.SetText(text);
}
