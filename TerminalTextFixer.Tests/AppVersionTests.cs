using System;
using TerminalTextFixer;
using Xunit;

namespace TerminalTextFixer.Tests;

public class AppVersionTests
{
	[Fact]
	public void Format_StripsBuildMetadata()
	{
		Assert.Equal("1.0.0-rc.2", AppVersion.Format("1.0.0-rc.2+9e40600", null));
	}

	[Fact]
	public void Format_KeepsPrereleaseTag()
	{
		Assert.Equal("1.0.0-rc.2", AppVersion.Format("1.0.0-rc.2", new Version(1, 0, 0, 0)));
	}

	[Fact]
	public void Format_FallsBackToAssemblyVersion_WhenInformationalMissing()
	{
		Assert.Equal("1.0.0.0", AppVersion.Format(null, new Version(1, 0, 0, 0)));
		Assert.Equal("1.0.0.0", AppVersion.Format(string.Empty, new Version(1, 0, 0, 0)));
	}

	[Fact]
	public void Format_ReturnsUnknown_WhenNothingAvailable()
	{
		Assert.Equal("unknown", AppVersion.Format(null, null));
	}
}
