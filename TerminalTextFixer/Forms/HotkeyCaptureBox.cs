using System.ComponentModel;
using System.Windows.Forms;
using TerminalTextFixer.Hotkeys;

namespace TerminalTextFixer.Forms;

/// <summary>
/// TextBox subclass that captures a global hotkey combination when focused
/// (spec section 7.7). Suppresses all key presses so Ctrl+C etc. are
/// captured rather than triggering copy. Win modifier is not captured -
/// Windows intercepts most Win+key combinations before we see them, and
/// the spec defaults to Ctrl+Alt+C anyway.
/// </summary>
public sealed class HotkeyCaptureBox : TextBox
{
	private HotkeyCombination? _value;

	public event Action<HotkeyCombination?>? ValueChanged;

	public HotkeyCaptureBox()
	{
		ShortcutsEnabled = false;
		ReadOnly = false;
		Cursor = Cursors.IBeam;
	}

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	[Browsable(false)]
	public HotkeyCombination? Value
	{
		get => _value;
		set
		{
			_value = value;
			Text = value?.ToString() ?? string.Empty;
		}
	}

	public new void Clear()
	{
		Value = null;
		ValueChanged?.Invoke(null);
	}

	protected override void OnKeyDown(KeyEventArgs e)
	{

		e.SuppressKeyPress = true;
		e.Handled = true;

		var key = e.KeyCode & Keys.KeyCode;

		if (IsModifierKey(key))
		{
			base.OnKeyDown(e);
			return;
		}

		var mods = HotkeyModifiers.None;
		if ((e.Modifiers & Keys.Control) != 0) mods |= HotkeyModifiers.Control;
		if ((e.Modifiers & Keys.Alt) != 0) mods |= HotkeyModifiers.Alt;
		if ((e.Modifiers & Keys.Shift) != 0) mods |= HotkeyModifiers.Shift;

		Value = new HotkeyCombination(mods, key);
		ValueChanged?.Invoke(_value);

		base.OnKeyDown(e);

	}

	protected override void OnKeyPress(KeyPressEventArgs e)
	{
		e.Handled = true;
	}

	private static bool IsModifierKey(Keys key) => key is
		Keys.ControlKey or Keys.LControlKey or Keys.RControlKey or
		Keys.ShiftKey or Keys.LShiftKey or Keys.RShiftKey or
		Keys.Menu or Keys.LMenu or Keys.RMenu or
		Keys.LWin or Keys.RWin;
}
