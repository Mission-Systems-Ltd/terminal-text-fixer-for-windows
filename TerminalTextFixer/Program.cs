using System.Threading;
using System.Windows.Forms;
using TerminalTextFixer.Services;
using Velopack;

namespace TerminalTextFixer;

internal static class Program
{
	private const string MutexName = @"Local\TerminalTextFixerForWindows_SingleInstance";
	private const string SecondInstanceEventName = @"Local\TerminalTextFixerForWindows_BringForward";
	private const string SilentArg = "--silent";

	[STAThread]
	private static void Main(string[] args)
	{

		// MUST be the first statement in Main. Velopack uses this hook to
		// run its install / update / uninstall handlers - if an update
		// was downloaded last time, this is where it gets applied before
		// any UI starts. See spec section 7.5.
		//
		// The uninstall callback removes our HKCU Run key (so the user's
		// machine isn't left trying to launch a non-existent exe at next
		// login - spec section 3.6) and deletes our Roaming AppData folder
		// (settings + logs), which lives outside Velopack's managed install
		// folder and would otherwise be orphaned. The install case is handled
		// at first app launch via TrayAppContext.SyncStartupRegistrar().
		VelopackApp.Build()
			.OnBeforeUninstallFastCallback(_ => OnBeforeUninstall())
			.Run();

		var silent = args.Contains(SilentArg, StringComparer.OrdinalIgnoreCase);

		// Single-instance: take a named mutex. If another instance is
		// already running, signal it (so the existing instance can bring
		// Settings to the foreground - Phase 6 wires that response) and
		// exit cleanly.
		using var mutex = new Mutex(initiallyOwned: true, MutexName, out var weOwnTheMutex);

		if (!weOwnTheMutex)
		{

			try
			{
				using var bringForward = EventWaitHandle.OpenExisting(SecondInstanceEventName);
				bringForward.Set();
			}
			catch (WaitHandleCannotBeOpenedException)
			{
				// Existing instance hasn't created the event yet (race during startup);
				// nothing more we can do - just exit.
			}

			return;

		}

		ApplicationConfiguration.Initialize();
		Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);

		using var context = new TrayAppContext(silent, SecondInstanceEventName);
		Application.Run(context);

	}

	private static void OnBeforeUninstall()
	{
		// Velopack uninstall hooks should be defensive - any throw here can
		// interrupt the uninstall, and there's no logger at this point in the
		// lifecycle, so each step swallows its own failures.
		TryRemoveStartupRunKey();
		TryRemoveUserDataFolder();
	}

	private static void TryRemoveStartupRunKey()
	{
		try
		{
			new HkcuRunRegistry().DeleteValue(StartupRegistrar.EntryName);
		}
		catch
		{
			// best-effort
		}
	}

	private static void TryRemoveUserDataFolder()
	{
		// Velopack only removes its managed install folder; our settings + logs
		// live in Roaming AppData, so we delete them here for a clean uninstall.
		// Best-effort: a locked file just leaves the folder behind (the same
		// state as before this cleanup existed), so it can't break uninstall.
		try
		{
			if (Directory.Exists(AppPaths.DataFolder))
			{
				Directory.Delete(AppPaths.DataFolder, recursive: true);
			}
		}
		catch
		{
			// best-effort
		}
	}
}
