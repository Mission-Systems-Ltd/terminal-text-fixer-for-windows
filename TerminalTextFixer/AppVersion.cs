using System.Reflection;

namespace TerminalTextFixer;

/// <summary>
/// The version string shown to users. Reads AssemblyInformationalVersion so
/// the prerelease tag survives (e.g. "1.0.0-rc.2") - the numeric
/// AssemblyVersion strips it to "1.0.0.0", which can't distinguish one rc from
/// the next. Build metadata the SDK may append (+commit hash) is trimmed off.
/// </summary>
internal static class AppVersion
{
	public static string Display => Format(
		Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion,
		Assembly.GetExecutingAssembly().GetName().Version);

	internal static string Format(string? informational, Version? assemblyVersion)
	{

		if (string.IsNullOrEmpty(informational)) return assemblyVersion?.ToString() ?? "unknown";

		// Strip "+<commit>" build metadata the .NET SDK adds by default.
		var plus = informational.IndexOf('+');
		return plus >= 0 ? informational[..plus] : informational;

	}
}
