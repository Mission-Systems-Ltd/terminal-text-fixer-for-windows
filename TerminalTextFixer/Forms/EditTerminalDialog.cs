using System.Drawing;
using System.Windows.Forms;
using TerminalTextFixer.Terminals;

namespace TerminalTextFixer.Forms;

/// <summary>
/// Modal for adding or editing a single TerminalEntry. Two fields
/// (display name, process name) plus OK/Cancel. The form auto-sizes to its
/// content - no hardcoded ClientSize or absolute control positions - so the
/// layout is correct at every DPI (buttons can't fall off the bottom because
/// they live in the flow, not at a fixed Y coordinate).
/// </summary>
internal sealed class EditTerminalDialog : Form
{
	// The one dimension a text field can't derive from content: its width.
	// A logical-unit literal that AutoScaleMode.Dpi scales with the DPI -
	// this is the content *driver*, not a frame guess decoupled from content.
	private const int FieldWidth = 420;

	private readonly TextBox _displayName;
	private readonly TextBox _exeName;

	public TerminalEntry? Result { get; private set; }

	public EditTerminalDialog(TerminalEntry? existing = null)
	{

		Text = existing is null ? "Add terminal" : "Edit terminal";
		FormBorderStyle = FormBorderStyle.FixedDialog;
		MaximizeBox = false;
		MinimizeBox = false;
		StartPosition = FormStartPosition.CenterParent;
		AutoScaleMode = AutoScaleMode.Dpi;
		AutoScaleDimensions = new SizeF(96F, 96F);
		AutoSize = true;
		AutoSizeMode = AutoSizeMode.GrowAndShrink;

		var nameLabel = new Label { Text = "Display name:", AutoSize = true, Margin = new Padding(0, 0, 0, 2) };

		_displayName = new TextBox
		{
			Width = FieldWidth,
			Margin = new Padding(0, 0, 0, 10),
			Text = existing?.DisplayName ?? string.Empty
		};

		var exeLabel = new Label { Text = "Process name (e.g. WindowsTerminal.exe):", AutoSize = true, Margin = new Padding(0, 0, 0, 2) };

		// Field + Browse share a row and together span FieldWidth: the field
		// takes the remainder after the (auto-sized) button and its gap.
		// A TableLayoutPanel row with Left-only anchors centres both controls
		// vertically against the taller one at every DPI - no fixed offsets
		// that would drift as the button / field heights scale apart.
		var browse = new Button { Text = "Browse...", AutoSize = true, MinimumSize = new Size(80, 0), Margin = new Padding(6, 0, 0, 0), Anchor = AnchorStyles.Left };
		browse.Click += (_, _) => OnBrowse();

		_exeName = new TextBox
		{
			Width = FieldWidth - browse.MinimumSize.Width - browse.Margin.Left,
			Text = existing?.ExeName ?? string.Empty,
			Margin = new Padding(0),
			Anchor = AnchorStyles.Left
		};

		var exeRow = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 0, 0, 12) };
		exeRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		exeRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		exeRow.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		exeRow.Controls.Add(_exeName, 0, 0);
		exeRow.Controls.Add(browse, 1, 0);

		var ok = new Button { Text = "OK", AutoSize = true, MinimumSize = new Size(80, 0), DialogResult = DialogResult.OK };
		ok.Click += (_, _) => OnOk();

		var cancel = new Button { Text = "Cancel", AutoSize = true, MinimumSize = new Size(80, 0), DialogResult = DialogResult.Cancel };

		var buttons = new FlowLayoutPanel
		{
			FlowDirection = FlowDirection.RightToLeft,
			AutoSize = true,
			Anchor = AnchorStyles.Right,
			Margin = new Padding(0)
		};
		buttons.Controls.Add(cancel);
		buttons.Controls.Add(ok);

		var layout = new TableLayoutPanel
		{
			Dock = DockStyle.Fill,
			AutoSize = true,
			AutoSizeMode = AutoSizeMode.GrowAndShrink,
			ColumnCount = 1,
			Padding = new Padding(12)
		};
		layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		layout.Controls.Add(nameLabel);
		layout.Controls.Add(_displayName);
		layout.Controls.Add(exeLabel);
		layout.Controls.Add(exeRow);
		layout.Controls.Add(buttons);

		Controls.Add(layout);
		AcceptButton = ok;
		CancelButton = cancel;

	}

	private void OnBrowse()
	{

		using var dialog = new OpenFileDialog
		{
			Title = "Select the terminal's exe",
			Filter = "Executable files (*.exe)|*.exe|All files (*.*)|*.*",
			CheckFileExists = true,
			Multiselect = false
		};

		if (dialog.ShowDialog(this) != DialogResult.OK) return;

		// Match by basename only - the underlying detector ignores the path
		// so the user's install location (Program Files, %LOCALAPPDATA%,
		// portable folder, etc.) doesn't matter.
		_exeName.Text = System.IO.Path.GetFileName(dialog.FileName);

		// If the user hasn't typed a display name yet, suggest one based on
		// the exe name with the extension stripped - they'll likely keep it.
		if (string.IsNullOrWhiteSpace(_displayName.Text))
		{
			_displayName.Text = System.IO.Path.GetFileNameWithoutExtension(dialog.FileName);
		}

	}

	private void OnOk()
	{

		var name = _displayName.Text.Trim();
		var exe = _exeName.Text.Trim();

		if (name.Length == 0 || exe.Length == 0)
		{
			MessageBox.Show(this, "Both display name and process name are required.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
			DialogResult = DialogResult.None;
			return;
		}

		Result = new TerminalEntry { DisplayName = name, ExeName = exe, Enabled = true };

	}
}
