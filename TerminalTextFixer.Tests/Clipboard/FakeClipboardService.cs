using TerminalTextFixer.Clipboard;

namespace TerminalTextFixer.Tests.Clipboard;

/// <summary>
/// In-memory IClipboardService. Tests configure clipboard state directly
/// via SetClipboardText / ClearClipboard. Exception queues let tests drive
/// the retry-and-recover paths by failing GetText or SetText N times
/// before falling through to a successful call.
/// </summary>
public sealed class FakeClipboardService : IClipboardService
{
	private string? _text;
	private bool _hasText;

	public Queue<Exception> ReadExceptions { get; } = new();
	public Queue<Exception> WriteExceptions { get; } = new();

	public List<string> Writes { get; } = new();
	public int ReadAttempts { get; private set; }
	public int WriteAttempts { get; private set; }

	/// <summary>
	/// What the clipboard holds right now, without going through GetText and
	/// disturbing ReadAttempts. Lets a test assert who wrote last when both
	/// the processor and a simulated source are competing for the clipboard.
	/// </summary>
	public string? CurrentText => _text;

	public void SetClipboardText(string text)
	{
		_text = text;
		_hasText = true;
	}

	public void ClearClipboard()
	{
		_text = null;
		_hasText = false;
	}

	public bool ContainsText() => _hasText;

	public string GetText()
	{

		ReadAttempts++;

		if (ReadExceptions.TryDequeue(out var ex)) throw ex;

		return _text ?? string.Empty;

	}

	public void SetText(string text)
	{

		WriteAttempts++;

		if (WriteExceptions.TryDequeue(out var ex)) throw ex;

		Writes.Add(text);
		_text = text;
		_hasText = true;

	}
}
