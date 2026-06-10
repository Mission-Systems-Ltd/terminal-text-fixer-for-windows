using System;
using System.Runtime.ExceptionServices;
using System.Threading;

namespace TerminalTextFixer.Tests.Forms;

/// <summary>
/// Runs a test body on a dedicated STA thread (WinForms control creation
/// requires single-threaded apartment; xUnit runs on MTA threads). Any
/// exception - including xUnit assertion failures - is captured and rethrown
/// on the calling thread with its stack trace preserved, so the test fails
/// normally.
/// </summary>
internal static class StaRunner
{
	public static void Run(Action body)
	{

		ExceptionDispatchInfo? captured = null;

		var thread = new Thread(() =>
		{
			try
			{
				body();
			}
			catch (Exception ex)
			{
				captured = ExceptionDispatchInfo.Capture(ex);
			}
		});

		thread.SetApartmentState(ApartmentState.STA);
		thread.Start();
		thread.Join();

		captured?.Throw();

	}
}
