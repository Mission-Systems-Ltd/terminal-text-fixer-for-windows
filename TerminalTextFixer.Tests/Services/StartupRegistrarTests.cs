using TerminalTextFixer.Services;

namespace TerminalTextFixer.Tests.Services;

public class StartupRegistrarTests
{
	private const string ExePath = @"C:\Program Files\Test\TerminalTextFixerForWindows.exe";

	private readonly FakeRegistryStore _registry = new();
	private readonly StartupRegistrar _startup;

	public StartupRegistrarTests()
	{
		_startup = new StartupRegistrar(_registry, ExePath);
	}

	[Fact]
	public void NotEnabled_ByDefault()
	{
		Assert.False(_startup.IsEnabled);
	}

	[Fact]
	public void Enable_WritesExpectedValueWithSilentArg()
	{

		_startup.Enable();

		Assert.True(_startup.IsEnabled);

		var value = _registry.Values[StartupRegistrar.EntryName];
		Assert.Equal($"\"{ExePath}\" --silent", value);

	}

	[Fact]
	public void Disable_RemovesEntry()
	{

		_startup.Enable();
		_startup.Disable();

		Assert.False(_startup.IsEnabled);
		Assert.Empty(_registry.Values);

	}

	[Fact]
	public void Disable_WhenAbsent_DoesNotThrow()
	{
		var ex = Record.Exception(() => _startup.Disable());
		Assert.Null(ex);
	}

	[Fact]
	public void Enable_Idempotent_NoDuplicates()
	{

		_startup.Enable();
		_startup.Enable();
		_startup.Enable();

		Assert.Single(_registry.Values);

	}
}
