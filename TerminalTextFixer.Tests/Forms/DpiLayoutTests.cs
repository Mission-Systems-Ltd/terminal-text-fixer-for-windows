using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using TerminalTextFixer.Forms;
using TerminalTextFixer.Settings;
using TerminalTextFixer.Terminals;
using Xunit;

namespace TerminalTextFixer.Tests.Forms;

/// <summary>
/// DPI / layout regression guards. These replace the old hand-tuned
/// ClientSize literals with invariants that must hold at any scale:
///   - the OK / Cancel buttons stay fully visible (the historical 150%-DPI
///     failure mode was buttons falling off the bottom);
///   - the dialog is sized snugly to its content (no DPI-dependent whitespace).
///
/// Higher DPI is simulated by enlarging the form font: content-driven sizing
/// keys off measured content, and a larger font is exactly what a higher DPI
/// produces, so this exercises the same growth path a real scale change would.
/// Forms are realised off-screen so their layout and coordinates are committed
/// (an unshown form reports bogus child positions).
/// </summary>
public sealed class DpiLayoutTests
{
	[Fact]
	public void SettingsForm_buttons_stay_visible_and_layout_is_snug_across_dpi()
	{
		StaRunner.Run(() =>
		{

			using var form = new SettingsForm(new AppSettings(), Path.GetTempPath());
			Realise(form); // OnLoad runs PerformContentSizing

			AssertDialogButtonsVisible(form);
			AssertSizedToContent(form);

			foreach (var factor in new[] { 1.5f, 2.0f })
			{
				SetRelativeFontScale(form, factor);
				form.PerformContentSizing();
				AssertDialogButtonsVisible(form);
				AssertSizedToContent(form);
			}

		});
	}

	[Fact]
	public void EditTerminalDialog_buttons_stay_visible_across_dpi()
	{
		StaRunner.Run(() =>
		{

			using var form = new EditTerminalDialog(new TerminalEntry { DisplayName = "Example", ExeName = "example.exe", Enabled = true });
			Realise(form);

			AssertDialogButtonsVisible(form);
			AssertExeFieldAlignedWithBrowse(form);

			foreach (var factor in new[] { 1.5f, 2.0f })
			{
				SetRelativeFontScale(form, factor);
				form.PerformLayout();
				AssertDialogButtonsVisible(form);
				AssertExeFieldAlignedWithBrowse(form);
			}

		});
	}

	// ---------- harness ----------

	private static readonly Font BaseFont = new("Segoe UI", 9f);

	private static void Realise(Form form)
	{
		// Off-screen so layout / coordinates commit without a visible flash.
		form.StartPosition = FormStartPosition.Manual;
		form.Location = new Point(-3000, -3000);
		form.Show();
	}

	private static void SetRelativeFontScale(Form form, float factor)
	{
		form.Font = new Font(BaseFont.FontFamily, BaseFont.Size * factor, BaseFont.Style);
	}

	// ---------- invariants ----------

	/// <summary>
	/// The dialog's OK and Cancel buttons (identified by DialogResult, so we
	/// don't pick up the per-tab action buttons) must sit fully inside the
	/// form's client area at the current scale.
	/// </summary>
	private static void AssertDialogButtonsVisible(Form form)
	{

		var ok = FindButton(form, DialogResult.OK);
		var cancel = FindButton(form, DialogResult.Cancel);

		Assert.NotNull(ok);
		Assert.NotNull(cancel);
		AssertWithinClient(form, ok!);
		AssertWithinClient(form, cancel!);

	}

	/// <summary>
	/// The process-name field and its Browse button (same row) must stay
	/// vertically centre-aligned at every scale - they have different heights,
	/// so a fixed offset would drift as the font grows.
	/// </summary>
	private static void AssertExeFieldAlignedWithBrowse(Form form)
	{

		var browse = FindButtonByText(form, "Browse...");
		Assert.NotNull(browse);

		TextBox? field = null;
		foreach (Control sibling in browse!.Parent!.Controls)
		{
			if (sibling is TextBox tb) field = tb;
		}

		Assert.NotNull(field);

		// Both are children of the same row panel, so Top is comparable.
		var fieldCentre = field!.Top + field.Height / 2;
		var browseCentre = browse.Top + browse.Height / 2;

		Assert.True(System.Math.Abs(fieldCentre - browseCentre) <= 2,
			$"exe field centre {fieldCentre} vs Browse centre {browseCentre} - not aligned.");

	}

	private static void AssertWithinClient(Form form, Control control)
	{

		var screen = control.Parent!.RectangleToScreen(control.Bounds);
		var rect = form.RectangleToClient(screen);
		var client = form.ClientRectangle;

		// 1px tolerance for rounding when scaling factors don't divide evenly.
		Assert.True(rect.Left >= client.Left - 1, $"{control.Text} clipped left: {rect} vs {client}");
		Assert.True(rect.Top >= client.Top - 1, $"{control.Text} clipped top: {rect} vs {client}");
		Assert.True(rect.Right <= client.Right + 1, $"{control.Text} clipped right: {rect} vs {client}");
		Assert.True(rect.Bottom <= client.Bottom + 1, $"{control.Text} clipped bottom: {rect} vs {client}");

	}

	/// <summary>
	/// The client area should match the content's preferred size - i.e. the
	/// frame is derived from content, not a magic number larger than it.
	/// </summary>
	private static void AssertSizedToContent(Form form)
	{

		var content = form.Controls[0].GetPreferredSize(Size.Empty);

		Assert.True(System.Math.Abs(form.ClientSize.Height - content.Height) <= 2,
			$"Dialog height {form.ClientSize.Height} is not snug to content {content.Height} (stray whitespace).");
		Assert.True(System.Math.Abs(form.ClientSize.Width - content.Width) <= 2,
			$"Dialog width {form.ClientSize.Width} is not snug to content {content.Width}.");

	}

	private static Button? FindButton(Control root, DialogResult result)
	{

		foreach (var child in Descendants(root))
		{
			if (child is Button b && b.DialogResult == result) return b;
		}

		return null;

	}

	private static Button? FindButtonByText(Control root, string text)
	{

		foreach (var child in Descendants(root))
		{
			if (child is Button b && b.Text == text) return b;
		}

		return null;

	}

	private static IEnumerable<Control> Descendants(Control root)
	{

		foreach (Control child in root.Controls)
		{

			yield return child;

			foreach (var grandChild in Descendants(child))
			{
				yield return grandChild;
			}

		}

	}
}
