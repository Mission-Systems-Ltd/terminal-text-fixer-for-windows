using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Forms;

namespace TerminalTextFixer.Hotkeys;

/// <summary>
/// Reads / writes HotkeyCombination as { "modifiers": [...], "key": "..." }
/// so the settings file matches the schema in spec section 4.2.
/// Unknown modifier or key names are silently dropped on read - validation
/// of the resulting combination is the caller's responsibility.
/// </summary>
public sealed class HotkeyCombinationJsonConverter : JsonConverter<HotkeyCombination>
{
	private const string ModifiersProperty = "modifiers";
	private const string KeyProperty = "key";

	public override HotkeyCombination Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
	{

		if (reader.TokenType != JsonTokenType.StartObject) throw new JsonException("Expected start of object for HotkeyCombination");

		var modifiers = HotkeyModifiers.None;
		var key = Keys.None;

		while (reader.Read())
		{

			if (reader.TokenType == JsonTokenType.EndObject) return new HotkeyCombination(modifiers, key);
			if (reader.TokenType != JsonTokenType.PropertyName) throw new JsonException("Expected property name in HotkeyCombination");

			var propName = reader.GetString();
			reader.Read();

			if (string.Equals(propName, ModifiersProperty, StringComparison.OrdinalIgnoreCase))
			{

				if (reader.TokenType != JsonTokenType.StartArray) throw new JsonException("Expected array for 'modifiers'");
				while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
				{
					var name = reader.GetString();
					if (Enum.TryParse<HotkeyModifiers>(name, ignoreCase: true, out var m)) modifiers |= m;
				}

			}
			else if (string.Equals(propName, KeyProperty, StringComparison.OrdinalIgnoreCase))
			{
				var name = reader.GetString();
				if (!string.IsNullOrEmpty(name) && Enum.TryParse<Keys>(name, ignoreCase: true, out var k)) key = k;
			}
			else
			{
				reader.Skip();
			}

		}

		throw new JsonException("Unexpected end of JSON while reading HotkeyCombination");

	}

	public override void Write(Utf8JsonWriter writer, HotkeyCombination value, JsonSerializerOptions options)
	{

		writer.WriteStartObject();

		writer.WriteStartArray(ModifiersProperty);
		if ((value.Modifiers & HotkeyModifiers.Control) != 0) writer.WriteStringValue("Control");
		if ((value.Modifiers & HotkeyModifiers.Alt) != 0) writer.WriteStringValue("Alt");
		if ((value.Modifiers & HotkeyModifiers.Shift) != 0) writer.WriteStringValue("Shift");
		if ((value.Modifiers & HotkeyModifiers.Win) != 0) writer.WriteStringValue("Win");
		writer.WriteEndArray();

		writer.WriteString(KeyProperty, value.Key.ToString());

		writer.WriteEndObject();

	}
}
