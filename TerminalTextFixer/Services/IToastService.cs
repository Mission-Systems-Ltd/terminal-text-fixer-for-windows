namespace TerminalTextFixer.Services;

/// <summary>
/// Abstraction over NotifyIcon.ShowBalloonTip so the processor can surface
/// feedback (empty clipboard, no-changes, cleaned summary, errors) without
/// depending on a live tray icon. Mirrors the spec section 7.9 default
/// of using built-in WinForms balloon tips.
/// </summary>
public interface IToastService
{
	void Show(string title, string message, ToastIcon icon = ToastIcon.Info, int durationMs = 1500);
}

public enum ToastIcon
{
	None,
	Info,
	Warning,
	Error
}
