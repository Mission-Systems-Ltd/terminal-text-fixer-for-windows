using System.Runtime.InteropServices;
using System.Text;

namespace TerminalTextFixer.Terminals;

/// <summary>
/// Concrete IForegroundProcess via Win32 GetForegroundWindow ->
/// GetWindowThreadProcessId -> OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION)
/// -> QueryFullProcessImageName. The "limited information" access right
/// was specifically added so non-elevated callers can query basic info
/// about elevated processes, which is exactly the cross-elevation case
/// we need to support (an elevated Windows Terminal copy detected by a
/// non-elevated tray app).
///
/// Returns null on any failure - silent failure is the correct behaviour:
/// auto-clean simply doesn't fire, which is what we want when we can't
/// reliably identify the source app.
/// </summary>
public sealed class ForegroundProcess : IForegroundProcess
{
	private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

	[DllImport("user32.dll")]
	private static extern IntPtr GetForegroundWindow();

	[DllImport("user32.dll", SetLastError = true)]
	private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);

	[DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "QueryFullProcessImageNameW")]
	private static extern bool QueryFullProcessImageName(IntPtr hProcess, uint dwFlags, StringBuilder lpExeName, ref uint lpdwSize);

	[DllImport("kernel32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool CloseHandle(IntPtr hObject);

	public string? GetExeName()
	{

		var hwnd = GetForegroundWindow();
		if (hwnd == IntPtr.Zero) return null;

		GetWindowThreadProcessId(hwnd, out var pid);
		if (pid == 0) return null;

		var hProcess = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
		if (hProcess == IntPtr.Zero) return null;

		try
		{

			var sb = new StringBuilder(1024);
			uint capacity = (uint)sb.Capacity;
			if (!QueryFullProcessImageName(hProcess, 0, sb, ref capacity)) return null;

			return Path.GetFileName(sb.ToString());

		}
		finally
		{
			CloseHandle(hProcess);
		}

	}
}
