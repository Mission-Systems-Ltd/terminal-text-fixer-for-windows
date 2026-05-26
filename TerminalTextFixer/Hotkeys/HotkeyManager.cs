using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace TerminalTextFixer.Hotkeys;

/// <summary>
/// RegisterHotKey / UnregisterHotKey wrapper (spec section 7.1). One slot,
/// re-registered when the user changes the combo in Settings. MOD_NOREPEAT
/// is ORed in so holding the hotkey doesn't fire it repeatedly.
/// </summary>
public sealed class HotkeyManager : IDisposable
{
	[DllImport("user32.dll")]
	private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

	[DllImport("user32.dll")]
	private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

	private const uint MOD_NOREPEAT = 0x4000;
	private const int HotkeyId = 1;

	private readonly IntPtr _hwnd;
	private bool _registered;

	public HotkeyManager(IntPtr hwnd)
	{
		_hwnd = hwnd;
	}

	public bool IsRegistered => _registered;

	public bool TryRegister(HotkeyCombination combo)
	{

		Unregister();

		var modifiers = (uint)combo.Modifiers | MOD_NOREPEAT;
		var key = ExtractVirtualKey(combo.Key);

		_registered = RegisterHotKey(_hwnd, HotkeyId, modifiers, key);
		return _registered;

	}

	public void Unregister()
	{

		if (_registered)
		{
			UnregisterHotKey(_hwnd, HotkeyId);
			_registered = false;
		}

	}

	public void Dispose() => Unregister();

	private static uint ExtractVirtualKey(Keys key)
	{
		// Strip modifier bits (Keys carries them in the high bits) so we
		// pass RegisterHotKey just the virtual-key portion.
		return (uint)(key & Keys.KeyCode);
	}
}
