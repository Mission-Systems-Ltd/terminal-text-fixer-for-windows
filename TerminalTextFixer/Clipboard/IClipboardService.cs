using System.Runtime.InteropServices;

namespace TerminalTextFixer.Clipboard;

/// <summary>
/// Thin abstraction over System.Windows.Forms.Clipboard so the
/// orchestration in ClipboardProcessor can be exercised without an
/// actual Windows clipboard. All methods may throw ExternalException
/// when another process is holding the clipboard lock - the processor
/// is responsible for the retry-and-recover policy (spec section 3.3).
/// </summary>
public interface IClipboardService
{
	bool ContainsText();

	/// <exception cref="ExternalException">Clipboard is locked.</exception>
	string GetText();

	/// <exception cref="ExternalException">Clipboard is locked.</exception>
	void SetText(string text);
}
