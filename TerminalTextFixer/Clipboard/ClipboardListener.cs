using System.Runtime.InteropServices;

namespace TerminalTextFixer.Clipboard;

/// <summary>
/// AddClipboardFormatListener wrapper (spec section 7.2). Registers the
/// provided window handle on construction so it receives WM_CLIPBOARDUPDATE,
/// and unregisters on dispose. The processor's HandleClipboardChange is
/// wired in by Phase 5 via HotkeyMessageWindow.ClipboardUpdated.
/// </summary>
public sealed class ClipboardListener : IDisposable
{
	[DllImport("user32.dll")]
	private static extern bool AddClipboardFormatListener(IntPtr hwnd);

	[DllImport("user32.dll")]
	private static extern bool RemoveClipboardFormatListener(IntPtr hwnd);

	private readonly IntPtr _hwnd;
	private bool _registered;

	public ClipboardListener(IntPtr hwnd)
	{
		_hwnd = hwnd;
		_registered = AddClipboardFormatListener(hwnd);
	}

	public bool IsRegistered => _registered;

	public void Dispose()
	{

		if (_registered)
		{
			RemoveClipboardFormatListener(_hwnd);
			_registered = false;
		}

	}
}
