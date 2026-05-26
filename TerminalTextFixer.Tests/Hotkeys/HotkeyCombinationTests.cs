using System.Text.Json;
using System.Windows.Forms;
using TerminalTextFixer.Hotkeys;

namespace TerminalTextFixer.Tests.Hotkeys;

public class HotkeyCombinationTests
{
	[Fact]
	public void Equality_SameModifiersAndKey_AreEqual()
	{

		var a = new HotkeyCombination(HotkeyModifiers.Control | HotkeyModifiers.Alt, Keys.C);
		var b = new HotkeyCombination(HotkeyModifiers.Control | HotkeyModifiers.Alt, Keys.C);

		Assert.Equal(a, b);
		Assert.True(a == b);
		Assert.Equal(a.GetHashCode(), b.GetHashCode());

	}

	[Fact]
	public void Equality_DifferentModifiers_NotEqual()
	{
		var a = new HotkeyCombination(HotkeyModifiers.Control | HotkeyModifiers.Alt, Keys.C);
		var b = new HotkeyCombination(HotkeyModifiers.Control | HotkeyModifiers.Shift, Keys.C);
		Assert.NotEqual(a, b);
	}

	[Fact]
	public void ToString_FormatsAsCtrlAltC()
	{
		var combo = new HotkeyCombination(HotkeyModifiers.Control | HotkeyModifiers.Alt, Keys.C);
		Assert.Equal("Ctrl + Alt + C", combo.ToString());
	}

	[Fact]
	public void ToString_WithSingleModifier_IncludesOnlyThatModifier()
	{
		var combo = new HotkeyCombination(HotkeyModifiers.Win, Keys.F12);
		Assert.Equal("Win + F12", combo.ToString());
	}

	[Fact]
	public void JsonRoundTrip_PreservesValue()
	{

		var original = new HotkeyCombination(HotkeyModifiers.Control | HotkeyModifiers.Alt, Keys.C);

		var json = JsonSerializer.Serialize(original);
		var roundtripped = JsonSerializer.Deserialize<HotkeyCombination>(json);

		Assert.Equal(original, roundtripped);

	}

	[Fact]
	public void Json_MatchesSpecSchema()
	{

		var combo = new HotkeyCombination(HotkeyModifiers.Control | HotkeyModifiers.Alt, Keys.C);

		var json = JsonSerializer.Serialize(combo);

		Assert.Equal("""{"modifiers":["Control","Alt"],"key":"C"}""", json);

	}

	// ---------- IsValid ----------

	[Fact]
	public void IsValid_ModifierPlusLetter_IsTrue()
	{
		Assert.True(new HotkeyCombination(HotkeyModifiers.Control, Keys.C).IsValid);
	}

	[Fact]
	public void IsValid_TwoModifiersPlusFunctionKey_IsTrue()
	{
		Assert.True(new HotkeyCombination(HotkeyModifiers.Control | HotkeyModifiers.Alt, Keys.F12).IsValid);
	}

	[Fact]
	public void IsValid_NoModifier_IsFalse()
	{
		Assert.False(new HotkeyCombination(HotkeyModifiers.None, Keys.C).IsValid);
	}

	[Fact]
	public void IsValid_NoKey_IsFalse()
	{
		Assert.False(new HotkeyCombination(HotkeyModifiers.Control, Keys.None).IsValid);
	}

	[Theory]
	[InlineData(Keys.ControlKey)]
	[InlineData(Keys.ShiftKey)]
	[InlineData(Keys.Menu)]
	[InlineData(Keys.LWin)]
	[InlineData(Keys.RWin)]
	public void IsValid_KeyIsAModifierItself_IsFalse(Keys modifierKey)
	{
		Assert.False(new HotkeyCombination(HotkeyModifiers.Control, modifierKey).IsValid);
	}
}
