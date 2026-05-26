using System.Text.Json;
using System.Windows.Forms;
using TerminalTextFixer.Hotkeys;

namespace TerminalTextFixer.Tests.Hotkeys;

public class HotkeyCombinationJsonConverterTests
{
	[Fact]
	public void Read_MalformedJson_ThrowsJsonException()
	{
		Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<HotkeyCombination>("[]"));
	}

	[Fact]
	public void Read_ModifiersNotAnArray_ThrowsJsonException()
	{
		var json = """{"modifiers":"Control","key":"C"}""";
		Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<HotkeyCombination>(json));
	}

	[Fact]
	public void Read_UnknownModifierName_IsSilentlyDropped()
	{

		var json = """{"modifiers":["Control","Bogus"],"key":"C"}""";
		var combo = JsonSerializer.Deserialize<HotkeyCombination>(json)!;

		Assert.Equal(new HotkeyCombination(HotkeyModifiers.Control, Keys.C), combo);

	}

	[Fact]
	public void Read_UnknownKeyName_LeavesKeyNone()
	{

		var json = """{"modifiers":["Control"],"key":"NotARealKey"}""";
		var combo = JsonSerializer.Deserialize<HotkeyCombination>(json)!;

		Assert.Equal(HotkeyModifiers.Control, combo.Modifiers);
		Assert.Equal(Keys.None, combo.Key);

	}

	[Fact]
	public void Read_EmptyKeyString_LeavesKeyNone()
	{

		var json = """{"modifiers":["Control"],"key":""}""";
		var combo = JsonSerializer.Deserialize<HotkeyCombination>(json)!;

		Assert.Equal(Keys.None, combo.Key);

	}

	[Fact]
	public void Read_UnknownProperty_IsSilentlySkipped()
	{

		var json = """{"modifiers":["Alt"],"key":"F1","futureFlag":true,"nestedJunk":{"x":1}}""";
		var combo = JsonSerializer.Deserialize<HotkeyCombination>(json)!;

		Assert.Equal(new HotkeyCombination(HotkeyModifiers.Alt, Keys.F1), combo);

	}

	[Fact]
	public void Read_PropertyNamesCaseInsensitive()
	{

		var json = """{"MODIFIERS":["control","alt"],"KEY":"c"}""";
		var combo = JsonSerializer.Deserialize<HotkeyCombination>(json)!;

		Assert.Equal(new HotkeyCombination(HotkeyModifiers.Control | HotkeyModifiers.Alt, Keys.C), combo);

	}

	[Fact]
	public void Write_AllFourModifiers_WritesEachInOrder()
	{

		var combo = new HotkeyCombination(
			HotkeyModifiers.Control | HotkeyModifiers.Alt | HotkeyModifiers.Shift | HotkeyModifiers.Win,
			Keys.F12);

		var json = JsonSerializer.Serialize(combo);

		Assert.Equal("""{"modifiers":["Control","Alt","Shift","Win"],"key":"F12"}""", json);

	}

	[Fact]
	public void Write_NoModifiers_WritesEmptyArray()
	{

		var combo = new HotkeyCombination(HotkeyModifiers.None, Keys.A);

		var json = JsonSerializer.Serialize(combo);

		Assert.Equal("""{"modifiers":[],"key":"A"}""", json);

	}
}
