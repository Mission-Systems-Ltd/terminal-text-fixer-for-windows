using System.Drawing;
using System.Windows.Forms;

namespace TerminalTextFixer.Forms;

/// <summary>
/// Small modal that asks the user how long to pause auto-clean for.
/// One button per duration option plus an Indefinitely option. Returns
/// the selection via ChoiceKind + TimedDuration; ChoiceKind = None means
/// the user cancelled.
/// </summary>
internal sealed class PauseDurationDialog : Form
{
	private const int ButtonHeight = 36;

	public PauseChoiceKind ChoiceKind { get; private set; } = PauseChoiceKind.None;
	public TimeSpan TimedDuration { get; private set; }

	public PauseDurationDialog()
	{

		Text = "Pause auto-clean";
		FormBorderStyle = FormBorderStyle.FixedDialog;
		MaximizeBox = false;
		MinimizeBox = false;
		StartPosition = FormStartPosition.CenterScreen;
		ShowInTaskbar = false;

		AutoScaleMode = AutoScaleMode.Dpi;
		AutoScaleDimensions = new SizeF(96F, 96F);

		ClientSize = new Size(280, 340);

		// TableLayoutPanel so each button can Dock=Fill its row and take
		// 100% of the column width without us hard-coding a pixel width.
		var stack = new TableLayoutPanel
		{
			Dock = DockStyle.Fill,
			ColumnCount = 1,
			Padding = new Padding(16),
			AutoSize = true
		};
		stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

		var label = new Label
		{
			Text = "Pause auto-clean for...",
			AutoSize = true,
			Margin = new Padding(0, 0, 0, 8)
		};

		AddRow(stack, label);
		AddRow(stack, BuildTimedButton("30 seconds", TimeSpan.FromSeconds(30)));
		AddRow(stack, BuildTimedButton("5 minutes", TimeSpan.FromMinutes(5)));
		AddRow(stack, BuildTimedButton("10 minutes", TimeSpan.FromMinutes(10)));
		AddRow(stack, BuildTimedButton("60 minutes", TimeSpan.FromMinutes(60)));
		AddRow(stack, BuildIndefiniteButton());

		var cancel = new Button
		{
			Text = "Cancel",
			Dock = DockStyle.Fill,
			Height = ButtonHeight,
			Margin = new Padding(0, 12, 0, 0),
			DialogResult = DialogResult.Cancel
		};
		AddRow(stack, cancel);

		Controls.Add(stack);
		CancelButton = cancel;

	}

	private static void AddRow(TableLayoutPanel stack, Control control)
	{
		stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		stack.Controls.Add(control, 0, stack.RowCount);
		stack.RowCount++;
	}

	private Button BuildTimedButton(string label, TimeSpan duration)
	{

		var b = new Button
		{
			Text = label,
			Dock = DockStyle.Fill,
			Height = ButtonHeight,
			Margin = new Padding(0, 2, 0, 2)
		};
		b.Click += (_, _) =>
		{
			ChoiceKind = PauseChoiceKind.Timed;
			TimedDuration = duration;
			DialogResult = DialogResult.OK;
			Close();
		};
		return b;

	}

	private Button BuildIndefiniteButton()
	{

		var b = new Button
		{
			Text = "Indefinitely",
			Dock = DockStyle.Fill,
			Height = ButtonHeight,
			Margin = new Padding(0, 2, 0, 2)
		};
		b.Click += (_, _) =>
		{
			ChoiceKind = PauseChoiceKind.Indefinite;
			DialogResult = DialogResult.OK;
			Close();
		};
		return b;

	}
}

internal enum PauseChoiceKind
{
	None,
	Timed,
	Indefinite
}
