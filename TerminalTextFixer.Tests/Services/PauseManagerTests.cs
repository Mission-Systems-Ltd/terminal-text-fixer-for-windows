using TerminalTextFixer.Services;

namespace TerminalTextFixer.Tests.Services;

public class PauseManagerTests
{
	private readonly FakeClock _clock = new();
	private readonly PauseManager _pause;

	public PauseManagerTests()
	{
		_pause = new PauseManager(_clock);
	}

	[Fact]
	public void NotPaused_ByDefault()
	{
		Assert.False(_pause.IsPaused);
		Assert.Null(_pause.Remaining);
	}

	[Fact]
	public void PauseFor_30s_IsPausedDuringWindow()
	{

		_pause.PauseFor(TimeSpan.FromSeconds(30));

		Assert.True(_pause.IsPaused);

		_clock.Advance(TimeSpan.FromSeconds(20));
		Assert.True(_pause.IsPaused);

	}

	[Fact]
	public void PauseFor_30s_AutoResumesAfterWindow()
	{

		_pause.PauseFor(TimeSpan.FromSeconds(30));

		_clock.Advance(TimeSpan.FromSeconds(30));

		Assert.False(_pause.IsPaused);
		Assert.Null(_pause.Remaining);

	}

	[Fact]
	public void Resume_EndsPauseImmediately()
	{

		_pause.PauseFor(TimeSpan.FromMinutes(5));
		Assert.True(_pause.IsPaused);

		_pause.Resume();

		Assert.False(_pause.IsPaused);
		Assert.Null(_pause.Remaining);

	}

	[Fact]
	public void Remaining_ReportsCorrectTimeLeft()
	{

		_pause.PauseFor(TimeSpan.FromSeconds(30));

		_clock.Advance(TimeSpan.FromSeconds(10));

		Assert.Equal(TimeSpan.FromSeconds(20), _pause.Remaining);

	}

	// ---------- Indefinite pause ----------

	[Fact]
	public void IsIndefinite_DefaultFalse()
	{
		Assert.False(_pause.IsIndefinite);
	}

	[Fact]
	public void PauseIndefinitely_IsPaused()
	{
		_pause.PauseIndefinitely();
		Assert.True(_pause.IsPaused);
	}

	[Fact]
	public void PauseIndefinitely_IsIndefinite()
	{
		_pause.PauseIndefinitely();
		Assert.True(_pause.IsIndefinite);
	}

	[Fact]
	public void PauseIndefinitely_RemainingIsNull()
	{
		_pause.PauseIndefinitely();
		Assert.Null(_pause.Remaining);
	}

	[Fact]
	public void PauseIndefinitely_DoesNotExpireWithTime()
	{

		_pause.PauseIndefinitely();

		_clock.Advance(TimeSpan.FromDays(1));

		Assert.True(_pause.IsPaused);
		Assert.True(_pause.IsIndefinite);

	}

	[Fact]
	public void PauseFor_AfterIndefinite_BecomesTimed()
	{

		_pause.PauseIndefinitely();
		_pause.PauseFor(TimeSpan.FromSeconds(30));

		Assert.True(_pause.IsPaused);
		Assert.False(_pause.IsIndefinite);
		Assert.Equal(TimeSpan.FromSeconds(30), _pause.Remaining);

	}

	[Fact]
	public void Resume_ClearsIndefinitePause()
	{

		_pause.PauseIndefinitely();
		_pause.Resume();

		Assert.False(_pause.IsPaused);
		Assert.False(_pause.IsIndefinite);

	}

	[Fact]
	public void PauseFor_IsNotIndefinite()
	{
		_pause.PauseFor(TimeSpan.FromMinutes(5));
		Assert.False(_pause.IsIndefinite);
	}
}
