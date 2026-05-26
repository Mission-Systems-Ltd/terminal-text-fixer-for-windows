using System.Windows.Forms;

namespace TerminalTextFixer.Hotkeys;

/// <summary>
/// Hidden message-only NativeWindow that hosts the handle used by both
/// HotkeyManager (RegisterHotKey -> WM_HOTKEY) and ClipboardListener
/// (AddClipboardFormatListener -> WM_CLIPBOARDUPDATE). Spec section 7.1
/// puts these on the same window so a single WndProc dispatches both
/// messages. HWND_MESSAGE keeps it out of taskbar / alt-tab.
/// </summary>
public sealed class HotkeyMessageWindow : NativeWindow, IDisposable
{
	public const int WM_HOTKEY = 0x0312;
	public const int WM_CLIPBOARDUPDATE = 0x031D;

	private const int HWND_MESSAGE = -3;

	public event Action? HotkeyPressed;
	public event Action? ClipboardUpdated;

	public HotkeyMessageWindow()
	{
		var cp = new CreateParams { Parent = new IntPtr(HWND_MESSAGE) };
		CreateHandle(cp);
	}

	protected override void WndProc(ref Message m)
	{

		if (m.Msg == WM_CLIPBOARDUPDATE)
		{
			ClipboardUpdated?.Invoke();
		}
		else if (m.Msg == WM_HOTKEY)
		{
			HotkeyPressed?.Invoke();
		}

		base.WndProc(ref m);

	}

	public void Dispose()
	{
		if (Handle != IntPtr.Zero) DestroyHandle();
	}
}
