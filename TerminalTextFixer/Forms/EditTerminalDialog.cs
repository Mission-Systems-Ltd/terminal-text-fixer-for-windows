using System.Windows.Forms;
using TerminalTextFixer.Terminals;

namespace TerminalTextFixer.Forms;

/// <summary>
/// Modal for adding or editing a single TerminalEntry. Two fields
/// (display name, process name) plus OK/Cancel.
/// </summary>
internal sealed class EditTerminalDialog : Form
{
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
		AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi;
		AutoScaleDimensions = new System.Drawing.SizeF(96F, 96F);
		ClientSize = new System.Drawing.Size(480, 220);

		var nameLabel = new Label
		{
			Text = "Display name:",
			Location = new System.Drawing.Point(12, 15),
			AutoSize = true
		};

		_displayName = new TextBox
		{
			Location = new System.Drawing.Point(12, 38),
			Width = 456,
			Text = existing?.DisplayName ?? string.Empty
		};

		var exeLabel = new Label
		{
			Text = "Process name (e.g. WindowsTerminal.exe):",
			Location = new System.Drawing.Point(12, 82),
			AutoSize = true
		};

		_exeName = new TextBox
		{
			Location = new System.Drawing.Point(12, 105),
			Width = 366,
			Text = existing?.ExeName ?? string.Empty
		};

		var browse = new Button
		{
			Text = "Browse...",
			Location = new System.Drawing.Point(386, 104),
			AutoSize = true,
			MinimumSize = new System.Drawing.Size(80, 0)
		};
		browse.Click += (_, _) => OnBrowse();

		var ok = new Button { Text = "OK", AutoSize = true, MinimumSize = new System.Drawing.Size(80, 0), DialogResult = DialogResult.OK };
		ok.Click += (_, _) => OnOk();

		var cancel = new Button { Text = "Cancel", AutoSize = true, MinimumSize = new System.Drawing.Size(80, 0), DialogResult = DialogResult.Cancel };

		var buttons = new FlowLayoutPanel
		{
			Location = new System.Drawing.Point(12, 165),
			Size = new System.Drawing.Size(456, 40),
			FlowDirection = FlowDirection.RightToLeft,
			AutoSize = true,
			Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom
		};
		buttons.Controls.Add(cancel);
		buttons.Controls.Add(ok);

		Controls.AddRange(new Control[] { nameLabel, _displayName, exeLabel, _exeName, browse, buttons });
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
