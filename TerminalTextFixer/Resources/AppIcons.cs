using System.Drawing;
using System.Reflection;

namespace TerminalTextFixer.Resources;

/// <summary>
/// Single source for the application icon. The multi-resolution
/// <c>app.ico</c> (16-256px) is embedded so it loads from a single-file
/// deploy via the manifest stream rather than a file path. The exe icon
/// (<c>ApplicationIcon</c>), the tray icon, and the Settings title bar all
/// draw from this one resource.
/// </summary>
internal static class AppIcons
{
	private const string IconResource = "TerminalTextFixer.Resources.app.ico";

	/// <summary>Full multi-resolution icon; let the OS pick the frame it needs.</summary>
	public static Icon Load() {
		using var stream = OpenStream();
		return new Icon(stream);
	}

	/// <summary>The icon at a specific size - used for the tray, which wants the small frame.</summary>
	public static Icon Load(Size size) {
		using var stream = OpenStream();
		return new Icon(stream, size);
	}

	private static System.IO.Stream OpenStream() {
		return typeof(AppIcons).Assembly.GetManifestResourceStream(IconResource)
			?? throw new InvalidOperationException($"Embedded resource '{IconResource}' not found.");
	}
}
