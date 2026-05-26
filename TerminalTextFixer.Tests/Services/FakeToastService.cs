using TerminalTextFixer.Services;

namespace TerminalTextFixer.Tests.Services;

public sealed class FakeToastService : IToastService
{
	public List<ToastRecord> Toasts { get; } = new();

	public void Show(string title, string message, ToastIcon icon = ToastIcon.Info, int durationMs = 1500)
	{
		Toasts.Add(new ToastRecord(title, message, icon, durationMs));
	}

	public sealed record ToastRecord(string Title, string Message, ToastIcon Icon, int DurationMs);
}
