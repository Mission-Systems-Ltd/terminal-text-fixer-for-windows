using System.Text;
using System.Text.Json.Serialization;
using System.Windows.Forms;

namespace TerminalTextFixer.Hotkeys;

/// <summary>
/// Value-type representation of a global hotkey: a set of modifier flags
/// plus a single non-modifier key. Serialises to/from the JSON shape
/// defined in the spec ({ "modifiers": ["Control","Alt"], "key": "C" }).
/// </summary>
[JsonConverter(typeof(HotkeyCombinationJsonConverter))]
public sealed record HotkeyCombination(HotkeyModifiers Modifiers, Keys Key)
{
	/// <summary>
	/// True when the combination has at least one modifier flag and the key
	/// is a real (non-modifier) virtual key. The HotkeyCaptureBox uses this
	/// to gate the OK button in the Settings dialog (spec section 3.5).
	/// </summary>
	public bool IsValid => Modifiers != HotkeyModifiers.None && Key != Keys.None && !IsModifierKey(Key);

	private static bool IsModifierKey(Keys key) => key is
		Keys.ControlKey or Keys.LControlKey or Keys.RControlKey or
		Keys.ShiftKey or Keys.LShiftKey or Keys.RShiftKey or
		Keys.Menu or Keys.LMenu or Keys.RMenu or
		Keys.LWin or Keys.RWin;

	public override string ToString()
	{

		var sb = new StringBuilder();
		AppendIfSet(sb, HotkeyModifiers.Control, "Ctrl");
		AppendIfSet(sb, HotkeyModifiers.Alt, "Alt");
		AppendIfSet(sb, HotkeyModifiers.Shift, "Shift");
		AppendIfSet(sb, HotkeyModifiers.Win, "Win");

		if (sb.Length > 0) sb.Append(" + ");
		sb.Append(Key.ToString());
		return sb.ToString();

	}

	private void AppendIfSet(StringBuilder sb, HotkeyModifiers flag, string label)
	{

		if ((Modifiers & flag) == 0) return;
		if (sb.Length > 0) sb.Append(" + ");
		sb.Append(label);

	}
}
