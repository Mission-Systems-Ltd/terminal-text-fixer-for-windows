namespace TerminalTextFixer.Services;

/// <summary>
/// In-memory pause state for the auto-clean listener. Pause does not affect
/// the manual hotkey path - that's the caller's responsibility (spec section 4.8).
/// Resets to "not paused" on app restart. Supports both timed pauses (resume
/// automatically when the window elapses) and indefinite pauses (resume only
/// when the user explicitly does so).
/// </summary>
public sealed class PauseManager
{
	private readonly IClock _clock;
	private DateTime _pausedUntilUtc = DateTime.MinValue;
	private bool _indefinite;

	public PauseManager(IClock clock)
	{
		_clock = clock;
	}

	public bool IsPaused => _indefinite || _clock.UtcNow < _pausedUntilUtc;

	public bool IsIndefinite => _indefinite;

	public TimeSpan? Remaining => (IsPaused && !_indefinite) ? _pausedUntilUtc - _clock.UtcNow : null;

	public void PauseFor(TimeSpan duration)
	{
		_indefinite = false;
		_pausedUntilUtc = _clock.UtcNow + duration;
	}

	public void PauseIndefinitely()
	{
		_indefinite = true;
		_pausedUntilUtc = DateTime.MinValue;
	}

	public void Resume()
	{
		_indefinite = false;
		_pausedUntilUtc = DateTime.MinValue;
	}
}
