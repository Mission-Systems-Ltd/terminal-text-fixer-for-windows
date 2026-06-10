using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using TerminalTextFixer.Hotkeys;
using TerminalTextFixer.Settings;
using TerminalTextFixer.Terminals;

namespace TerminalTextFixer.Forms;

/// <summary>
/// Tabbed Settings dialog with General / Terminals / Hotkey / About tabs
/// (spec section 3.5). Reads the initial AppSettings, lets the user edit,
/// and surfaces the result via the Result property when DialogResult is OK.
/// The caller (TrayAppContext) handles persistence, hotkey re-registration,
/// and Run-key updates.
/// </summary>
internal sealed class SettingsForm : Form
{
	public const int GeneralTabIndex = 0;
	public const int TerminalsTabIndex = 1;
	public const int HotkeyTabIndex = 2;
	public const int AboutTabIndex = 3;

	private const string WebToolUrl = "https://www.missionsystems.co.uk/tools/terminal-text-fixer.html";
	private const string GitHubUrl = "https://github.com/Mission-Systems-Ltd/terminal-text-fixer-for-windows";

	private readonly AppSettings _initial;
	private readonly string _logFolderPath;

	private TabControl _tabs = null!;
	private TabPage _hotkeyTab = null!;
	private TableLayoutPanel _outer = null!;

	// General tab
	private CheckBox _startWithWindows = null!;
	private CheckBox _autoCleanEnabled = null!;
	private CheckBox _stripShellPrompts = null!;
	private CheckBox _showToastOnManualClean = null!;
	private CheckBox _showToastOnAutoClean = null!;
	private CheckBox _checkForUpdates = null!;

	// Terminals tab
	private ListView _terminalsList = null!;
	private Button _editTerminalButton = null!;
	private Button _removeTerminalButton = null!;

	// Hotkey tab
	private HotkeyCaptureBox _hotkeyBox = null!;
	private Label _hotkeyError = null!;

	// Working state
	private List<TerminalEntry> _workingTerminals;

	// Owned GDI resources - assigned to the form / a PictureBox, which never
	// dispose handed-in images themselves, so we dispose them in Dispose().
	private readonly Icon _titleIcon;
	private Bitmap? _aboutLogo;

	/// <summary>
	/// When DialogResult is OK, contains the new settings to be persisted.
	/// </summary>
	public AppSettings? Result { get; private set; }

	/// <summary>
	/// Caller-provided test: "would this hotkey register if we tried?".
	/// Implementation must not leave the global hotkey state changed.
	/// </summary>
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	[Browsable(false)]
	public Func<HotkeyCombination, bool> ValidateHotkey { get; init; } = _ => true;

	public SettingsForm(AppSettings initial, string logFolderPath)
	{

		_initial = initial;
		_logFolderPath = logFolderPath;
		_workingTerminals = initial.TerminalAllowList.Select(e => e with { }).ToList();

		Text = "Terminal Text Fixer for Windows - Settings";
		_titleIcon = Resources.AppIcons.Load();
		Icon = _titleIcon;
		ShowIcon = true;
		FormBorderStyle = FormBorderStyle.FixedDialog;
		MaximizeBox = false;
		MinimizeBox = false;
		StartPosition = FormStartPosition.CenterScreen;
		ShowInTaskbar = false;

		// Explicit DPI scaling so 125%/150%/200% layouts respect the
		// design coordinates (96 DPI baseline) and child controls + the
		// form itself grow together. Without this WinForms ships content
		// past the bottom of the dialog on high-DPI laptops.
		AutoScaleMode = AutoScaleMode.Dpi;
		AutoScaleDimensions = new SizeF(96F, 96F);

		// No hardcoded ClientSize. The dialog measures its own content in
		// OnLoad (PerformContentSizing) and sizes the frame to fit, so the
		// only empty space is the padding - identically at every DPI scale.

		BuildUi();
		LoadFromSettings();

	}

	public void SelectTab(int index)
	{
		if (index >= 0 && index < _tabs.TabPages.Count) _tabs.SelectedIndex = index;
	}

	protected override void Dispose(bool disposing)
	{

		if (disposing)
		{
			_titleIcon.Dispose();
			_aboutLogo?.Dispose();
		}
		base.Dispose(disposing);

	}

	// ---------- UI construction ----------

	private void BuildUi()
	{

		// Outer layout: a TableLayoutPanel with two rows. Tabs fill row 0,
		// the button strip is pinned to row 1 with auto-size height.
		// This guarantees buttons stay visible regardless of DPI / font
		// scaling - the failure mode we saw at 150% DPI was buttons
		// sitting at fixed Y coordinates falling off the bottom.
		_outer = new TableLayoutPanel
		{
			Dock = DockStyle.Fill,
			ColumnCount = 1,
			RowCount = 2,
			Padding = new Padding(8)
		};
		_outer.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
		_outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		_outer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

		_tabs = new TabControl { Dock = DockStyle.Fill };
		_tabs.TabPages.Add(BuildGeneralTab());
		_tabs.TabPages.Add(BuildTerminalsTab());
		_hotkeyTab = BuildHotkeyTab();
		_tabs.TabPages.Add(_hotkeyTab);
		_tabs.TabPages.Add(BuildAboutTab());

		var ok = new Button { Text = "OK", AutoSize = true, MinimumSize = new Size(80, 0), DialogResult = DialogResult.OK };
		ok.Click += (_, _) => OnOkClicked();

		var cancel = new Button { Text = "Cancel", AutoSize = true, MinimumSize = new Size(80, 0), DialogResult = DialogResult.Cancel };

		// Right-aligned strip: FlowDirection.RightToLeft lays Cancel out
		// first (rightmost), then OK to its left - the usual Windows order.
		var buttons = new FlowLayoutPanel
		{
			Dock = DockStyle.Fill,
			FlowDirection = FlowDirection.RightToLeft,
			AutoSize = true,
			Padding = new Padding(0, 8, 0, 0)
		};
		buttons.Controls.Add(cancel);
		buttons.Controls.Add(ok);

		_outer.Controls.Add(_tabs, 0, 0);
		_outer.Controls.Add(buttons, 0, 1);

		Controls.Add(_outer);
		AcceptButton = ok;
		CancelButton = cancel;

	}

	protected override void OnLoad(EventArgs e)
	{
		base.OnLoad(e);
		PerformContentSizing();
	}

	/// <summary>
	/// Sizes the dialog to its content at the current DPI - no hardcoded
	/// extents. Measures the largest tab page's natural footprint, grows the
	/// TabControl to fit it (adding the framework's DPI-scaled header/border
	/// chrome), then lets the outer TableLayoutPanel total the tab area, the
	/// button row and the padding. Because every measurement is taken live,
	/// the result is correct at 100%, 150%, 200% - anything - and the only
	/// empty space is the padding, identically at every scale.
	/// Internal so the DPI layout tests can drive it without showing the form.
	/// </summary>
	internal void PerformContentSizing()
	{

		var content = Size.Empty;

		foreach (TabPage page in _tabs.TabPages)
		{
			if (page.Controls.Count == 0) continue;
			var needed = page.Controls[0].GetPreferredSize(Size.Empty) + page.Padding.Size;
			content = new Size(Math.Max(content.Width, needed.Width), Math.Max(content.Height, needed.Height));
		}

		// Difference between the TabControl and its DisplayRectangle is the
		// header + border the framework draws at the current DPI.
		var chrome = new Size(_tabs.Width - _tabs.DisplayRectangle.Width, _tabs.Height - _tabs.DisplayRectangle.Height);
		_tabs.MinimumSize = content + chrome;

		ClientSize = _outer.GetPreferredSize(Size.Empty);

	}

	private TabPage BuildGeneralTab()
	{

		var page = new TabPage("General") { Padding = new Padding(16, 12, 16, 12) };

		_startWithWindows = new CheckBox { Text = "Start with Windows", AutoSize = true, Margin = new Padding(0, 4, 0, 4) };
		_autoCleanEnabled = new CheckBox { Text = "Enable auto-clean", AutoSize = true, Margin = new Padding(0, 4, 0, 4) };
		_stripShellPrompts = new CheckBox { Text = "Strip shell prompts (e.g. user@host:~$)", AutoSize = true, Margin = new Padding(0, 4, 0, 4) };
		_showToastOnManualClean = new CheckBox { Text = "Show notification on manual clean", AutoSize = true, Margin = new Padding(0, 4, 0, 4) };
		_showToastOnAutoClean = new CheckBox { Text = "Show notification on auto-clean", AutoSize = true, Margin = new Padding(0, 4, 0, 4) };
		_checkForUpdates = new CheckBox { Text = "Check for updates automatically", AutoSize = true, Margin = new Padding(0, 4, 0, 4) };

		var stack = new FlowLayoutPanel
		{
			Dock = DockStyle.Fill,
			FlowDirection = FlowDirection.TopDown,
			WrapContents = false
		};
		stack.Controls.Add(_startWithWindows);
		stack.Controls.Add(_autoCleanEnabled);
		stack.Controls.Add(_stripShellPrompts);
		stack.Controls.Add(_showToastOnManualClean);
		stack.Controls.Add(_showToastOnAutoClean);
		stack.Controls.Add(_checkForUpdates);

		page.Controls.Add(stack);
		return page;

	}

	private TabPage BuildTerminalsTab()
	{

		var page = new TabPage("Terminals") { Padding = new Padding(8) };

		var layout = new TableLayoutPanel
		{
			Dock = DockStyle.Fill,
			ColumnCount = 1,
			RowCount = 3
		};
		layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));    // help
		layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F)); // list (grows)
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));    // button row

		var help = new Label
		{
			Text = "Auto-clean activates when you copy from a window whose owning process matches an entry below. Add a terminal via Browse... in the Add dialog to pick its exe.",
			AutoSize = true,
			MaximumSize = new Size(680, 0),
			Dock = DockStyle.Top,
			Padding = new Padding(0, 0, 0, 8)
		};

		_terminalsList = new ListView
		{
			Dock = DockStyle.Fill,
			View = View.Details,
			CheckBoxes = true,
			FullRowSelect = true,
			GridLines = false,
			HideSelection = false
		};
		_terminalsList.Columns.Add("Display name", 260);
		_terminalsList.Columns.Add("Process name", 360);
		_terminalsList.ItemChecked += OnTerminalChecked;
		_terminalsList.DoubleClick += (_, _) => EditSelectedTerminal();

		// The list is the one region with no intrinsic height - it's meant to
		// grow. Give it a minimum of ~10 visible rows + header so the dialog
		// gets a usable list area, expressed in rows (which scale with font /
		// DPI) rather than a pixel literal. AutoScaleMode.Dpi scales this
		// MinimumSize with the rest of the layout.
		var rowHeight = _terminalsList.Font.Height + 4;
		_terminalsList.MinimumSize = new Size(0, rowHeight * 10 + _terminalsList.Font.Height + 4);

		var buttons = new FlowLayoutPanel
		{
			Dock = DockStyle.Fill,
			FlowDirection = FlowDirection.LeftToRight,
			AutoSize = true,
			Padding = new Padding(0, 8, 0, 0),
			WrapContents = true
		};

		Button mk(string text, Action onClick)
		{
			var b = new Button { Text = text, AutoSize = true, MinimumSize = new Size(90, 0) };
			b.Click += (_, _) => onClick();
			return b;
		}

		_editTerminalButton = mk("Edit...", EditSelectedTerminal);
		_removeTerminalButton = mk("Remove", RemoveSelectedTerminal);

		buttons.Controls.Add(mk("Add...", AddTerminal));
		buttons.Controls.Add(_editTerminalButton);
		buttons.Controls.Add(_removeTerminalButton);
		buttons.Controls.Add(mk("Reset to defaults", ResetTerminalsToDefaults));

		// Edit / Remove act on the selected row, so they're meaningless with
		// no selection - disable them until a row is picked.
		_terminalsList.SelectedIndexChanged += (_, _) => UpdateTerminalButtonState();
		UpdateTerminalButtonState();

		layout.Controls.Add(help, 0, 0);
		layout.Controls.Add(_terminalsList, 0, 1);
		layout.Controls.Add(buttons, 0, 2);

		page.Controls.Add(layout);
		return page;

	}

	private TabPage BuildHotkeyTab()
	{

		var page = new TabPage("Hotkey") { Padding = new Padding(8) };

		var label = new Label
		{
			Text = "Manual clean hotkey - click the box, then press the combination you want:",
			AutoSize = true,
			MaximumSize = new Size(680, 0),
			Padding = new Padding(0, 0, 0, 8)
		};

		_hotkeyBox = new HotkeyCaptureBox { Width = 320 };
		var clear = new Button { Text = "Clear", AutoSize = true, MinimumSize = new Size(80, 0) };
		clear.Click += (_, _) =>
		{
			_hotkeyBox.Clear();
			// After Clear, the next thing the user wants to do is press a
			// new combo, so put focus straight back on the capture box.
			_hotkeyBox.Focus();
		};

		var row = new FlowLayoutPanel
		{
			AutoSize = true,
			FlowDirection = FlowDirection.LeftToRight,
			Padding = new Padding(0, 0, 0, 8)
		};
		row.Controls.Add(_hotkeyBox);
		row.Controls.Add(clear);

		_hotkeyError = new Label
		{
			ForeColor = Color.Firebrick,
			AutoSize = true,
			MaximumSize = new Size(680, 0),
			Visible = false
		};

		var stack = new FlowLayoutPanel
		{
			Dock = DockStyle.Fill,
			FlowDirection = FlowDirection.TopDown,
			WrapContents = false
		};
		stack.Controls.Add(label);
		stack.Controls.Add(row);
		stack.Controls.Add(_hotkeyError);

		page.Controls.Add(stack);
		return page;

	}

	private TabPage BuildAboutTab()
	{

		var page = new TabPage("About") { Padding = new Padding(16) };

		var name = new Label
		{
			Text = "Terminal Text Fixer for Windows",
			Font = new Font(Font.FontFamily, 11, FontStyle.Bold),
			AutoSize = true,
			Margin = new Padding(0)
		};

		var version = new Label
		{
			Text = $"Version {AppVersion.Display}",
			AutoSize = true,
			Margin = new Padding(0, 2, 0, 0)
		};

		// Logo + title block. Render a high-res frame (128px) into a fixed
		// box with Zoom so it stays crisp at any DPI. The title/version stack
		// sits to its right, vertically centred against the logo.
		_aboutLogo = Resources.AppIcons.Load(new Size(128, 128)).ToBitmap();
		var logo = new PictureBox
		{
			Image = _aboutLogo,
			SizeMode = PictureBoxSizeMode.Zoom,
			Size = new Size(48, 48),
			Margin = new Padding(0, 0, 12, 0)
		};

		var titleBlock = new FlowLayoutPanel
		{
			FlowDirection = FlowDirection.TopDown,
			WrapContents = false,
			AutoSize = true,
			AutoSizeMode = AutoSizeMode.GrowAndShrink,
			Anchor = AnchorStyles.Left,
			Margin = new Padding(0)
		};
		titleBlock.Controls.Add(name);
		titleBlock.Controls.Add(version);

		var header = new TableLayoutPanel
		{
			AutoSize = true,
			AutoSizeMode = AutoSizeMode.GrowAndShrink,
			ColumnCount = 2,
			RowCount = 1,
			Margin = new Padding(0, 4, 0, 8)
		};
		header.Controls.Add(logo, 0, 0);
		header.Controls.Add(titleBlock, 1, 0);

		var webLink = new LinkLabel
		{
			Text = WebToolUrl,
			AutoSize = true,
			MaximumSize = new Size(680, 0),
			Margin = new Padding(0, 0, 0, 4)
		};
		webLink.LinkClicked += (_, _) => Process.Start(new ProcessStartInfo(WebToolUrl) { UseShellExecute = true });

		var githubLink = new LinkLabel
		{
			Text = GitHubUrl,
			AutoSize = true,
			MaximumSize = new Size(680, 0),
			Margin = new Padding(0, 0, 0, 4)
		};
		githubLink.LinkClicked += (_, _) => Process.Start(new ProcessStartInfo(GitHubUrl) { UseShellExecute = true });

		var license = new Label
		{
			Text = "Licensed under the MIT License.",
			AutoSize = true,
			Margin = new Padding(0, 0, 0, 12)
		};

		var openLogs = new Button
		{
			Text = "Open log folder",
			AutoSize = true,
			MinimumSize = new Size(140, 0)
		};
		openLogs.Click += (_, _) => OpenLogFolder();

		var stack = new FlowLayoutPanel
		{
			Dock = DockStyle.Fill,
			FlowDirection = FlowDirection.TopDown,
			WrapContents = false
		};
		stack.Controls.Add(header);
		stack.Controls.Add(webLink);
		stack.Controls.Add(githubLink);
		stack.Controls.Add(license);
		stack.Controls.Add(openLogs);

		page.Controls.Add(stack);
		return page;

	}

	// ---------- Loading initial values ----------

	private void LoadFromSettings()
	{

		_startWithWindows.Checked = _initial.StartWithWindows;
		_autoCleanEnabled.Checked = _initial.AutoCleanEnabled;
		_stripShellPrompts.Checked = _initial.StripShellPrompts;
		_showToastOnManualClean.Checked = _initial.ShowToastOnManualClean;
		_showToastOnAutoClean.Checked = _initial.ShowToastOnAutoClean;
		_checkForUpdates.Checked = _initial.CheckForUpdates;

		_hotkeyBox.Value = _initial.ManualHotkey;

		RefreshTerminalsList();

	}

	private void RefreshTerminalsList()
	{

		// Detach the ItemChecked handler while we repopulate. Adding a
		// ListViewItem with Checked=true fires ItemChecked, which calls
		// OnTerminalChecked, which mutates _workingTerminals - that
		// mutation during the foreach below throws
		// InvalidOperationException ("Collection was modified").
		_terminalsList.ItemChecked -= OnTerminalChecked;
		try
		{

			_terminalsList.BeginUpdate();
			_terminalsList.Items.Clear();

			foreach (var entry in _workingTerminals)
			{
				var item = new ListViewItem(entry.DisplayName) { Checked = entry.Enabled, Tag = entry };
				item.SubItems.Add(entry.ExeName);
				_terminalsList.Items.Add(item);
			}

			_terminalsList.EndUpdate();

		}
		finally
		{
			_terminalsList.ItemChecked += OnTerminalChecked;
		}

		UpdateTerminalButtonState();

	}

	private void UpdateTerminalButtonState()
	{
		var hasSelection = _terminalsList.SelectedItems.Count > 0;
		_editTerminalButton.Enabled = hasSelection;
		_removeTerminalButton.Enabled = hasSelection;
	}

	// ---------- Terminal list handlers ----------

	private void OnTerminalChecked(object? sender, ItemCheckedEventArgs e)
	{

		if (e.Item.Tag is not TerminalEntry entry) return;

		var index = _workingTerminals.IndexOf(entry);
		if (index < 0) return;

		var updated = entry with { Enabled = e.Item.Checked };
		_workingTerminals[index] = updated;
		e.Item.Tag = updated;

	}

	private void AddTerminal()
	{

		using var dialog = new EditTerminalDialog();
		if (dialog.ShowDialog(this) != DialogResult.OK || dialog.Result is null) return;

		_workingTerminals.Add(dialog.Result);
		RefreshTerminalsList();

	}

	private void EditSelectedTerminal()
	{

		if (_terminalsList.SelectedItems.Count == 0) return;
		var item = _terminalsList.SelectedItems[0];
		if (item.Tag is not TerminalEntry entry) return;

		using var dialog = new EditTerminalDialog(entry);
		if (dialog.ShowDialog(this) != DialogResult.OK || dialog.Result is null) return;

		var index = _workingTerminals.IndexOf(entry);
		if (index >= 0)
		{
			_workingTerminals[index] = dialog.Result with { Enabled = entry.Enabled };
			RefreshTerminalsList();
		}

	}

	private void RemoveSelectedTerminal()
	{

		if (_terminalsList.SelectedItems.Count == 0) return;
		var item = _terminalsList.SelectedItems[0];
		if (item.Tag is not TerminalEntry entry) return;

		_workingTerminals.Remove(entry);
		RefreshTerminalsList();

	}

	private void ResetTerminalsToDefaults()
	{

		var confirm = MessageBox.Show(this,
			"Replace the current allow-list with the default entries?",
			Text,
			MessageBoxButtons.OKCancel,
			MessageBoxIcon.Question);
		if (confirm != DialogResult.OK) return;

		_workingTerminals = AppSettings.DefaultAllowList.Select(e => e with { }).ToList();
		RefreshTerminalsList();

	}

	// ---------- About tab handlers ----------

	private void OpenLogFolder()
	{

		try
		{
			Directory.CreateDirectory(_logFolderPath);
			Process.Start(new ProcessStartInfo(_logFolderPath) { UseShellExecute = true });
		}
		catch (Exception ex)
		{
			MessageBox.Show(this, $"Could not open log folder: {ex.Message}", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
		}

	}

	// ---------- OK ----------

	private void OnOkClicked()
	{

		_hotkeyError.Visible = false;

		var newHotkey = _hotkeyBox.Value;

		if (newHotkey is null || !newHotkey.IsValid)
		{
			ShowHotkeyError("Please choose a hotkey: at least one modifier (Ctrl/Alt/Shift) and a non-modifier key.");
			return;
		}

		if (newHotkey != _initial.ManualHotkey && !ValidateHotkey(newHotkey))
		{
			ShowHotkeyError($"Hotkey {newHotkey} is unavailable - it may be taken by another app. Please choose another.");
			return;
		}

		Result = new AppSettings
		{
			SchemaVersion = _initial.SchemaVersion,
			StartWithWindows = _startWithWindows.Checked,
			AutoCleanEnabled = _autoCleanEnabled.Checked,
			StripShellPrompts = _stripShellPrompts.Checked,
			ShowToastOnManualClean = _showToastOnManualClean.Checked,
			ShowToastOnAutoClean = _showToastOnAutoClean.Checked,
			CheckForUpdates = _checkForUpdates.Checked,
			ManualHotkey = newHotkey,
			TerminalAllowList = _workingTerminals.ToList()
		};

		DialogResult = DialogResult.OK;
		Close();

	}

	private void ShowHotkeyError(string message)
	{
		_hotkeyError.Text = message;
		_hotkeyError.Visible = true;
		_tabs.SelectedTab = _hotkeyTab;
		DialogResult = DialogResult.None;
	}
}
