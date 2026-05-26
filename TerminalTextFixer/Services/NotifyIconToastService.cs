using System.Windows.Forms;

namespace TerminalTextFixer.Services;

/// <summary>
/// IToastService backed by NotifyIcon.ShowBalloonTip (spec section 7.9).
/// </summary>
public sealed class NotifyIconToastService : IToastService
{
	private readonly NotifyIcon _notifyIcon;

	public NotifyIconToastService(NotifyIcon notifyIcon)
	{
		_notifyIcon = notifyIcon;
	}

	public void Show(string title, string message, ToastIcon icon = ToastIcon.Info, int durationMs = 1500)
	{

		var tipIcon = icon switch
		{
			ToastIcon.Info => ToolTipIcon.Info,
			ToastIcon.Warning => ToolTipIcon.Warning,
			ToastIcon.Error => ToolTipIcon.Error,
			_ => ToolTipIcon.None
		};

		_notifyIcon.ShowBalloonTip(durationMs, title, message, tipIcon);

	}
}
