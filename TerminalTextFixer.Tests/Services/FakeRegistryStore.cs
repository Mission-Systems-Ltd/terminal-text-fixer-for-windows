using TerminalTextFixer.Services;

namespace TerminalTextFixer.Tests.Services;

/// <summary>
/// In-memory IRegistryStore. Used by StartupRegistrar tests so we never
/// touch the real HKCU during testing.
/// </summary>
public sealed class FakeRegistryStore : IRegistryStore
{
	public Dictionary<string, string> Values { get; } = new();

	public string? GetValue(string name) => Values.TryGetValue(name, out var v) ? v : null;

	public void SetValue(string name, string value) => Values[name] = value;

	public void DeleteValue(string name) => Values.Remove(name);
}
