using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading;
using System.Diagnostics;
using Microsoft.Win32;

namespace ZedSnap
{
    internal sealed class TrayWindow : Form
    {
        [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
        [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr window, int id);
        private const string SettingsPath = @"HKEY_CURRENT_USER\Software\ZedSnap";
        private readonly Icon trayIcon;
        private readonly NotifyIcon tray = new NotifyIcon();
        private readonly ContextMenuStrip menu = new ContextMenuStrip();
        private readonly string[] actions = new string[2];
        private readonly Button settings = new Button();
        private readonly ToolStripMenuItem open = new ToolStripMenuItem();
        private readonly ToolStripMenuItem exit = new ToolStripMenuItem();
        private readonly ToolStripMenuItem language = new ToolStripMenuItem();
        private readonly string systemLocale;
        private string selectedLocale;
        private readonly Button[] buttons = new Button[2];
        private readonly Keys[] keys = { Keys.F1, Keys.F3 };
        private readonly Label status = new Label();
        private Process capture;
        private bool exiting, editing;

        internal static void RunResident(string systemLocale, string requestedLocale)
        {
            bool primary;
            using (var reopen = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\ZedSnap.Tray.Show.v1", out primary))
            {
                if (!primary) { reopen.Set(); return; }
                using (var window = new TrayWindow(systemLocale, requestedLocale))
                {
                    var handle = window.Handle;
                    var waiter = ThreadPool.RegisterWaitForSingleObject(reopen, delegate
                    {
                        try { window.BeginInvoke(new MethodInvoker(window.RestoreWindow)); }
                        catch (InvalidOperationException) { }
                    }, null, Timeout.Infinite, false);
                    try { Application.Run(window); }
                    finally { waiter.Unregister(null); }
                }
            }
        }

        private TrayWindow(string systemLocale, string requestedLocale)
        {
            this.systemLocale = systemLocale;
            selectedLocale = requestedLocale;
            if (selectedLocale == null)
            {
                try { selectedLocale = Registry.GetValue(SettingsPath, "Language", "") as string; }
                catch (System.Security.SecurityException) { }
            }
            ApplyCulture();
            Text = "ZedSnap";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Font = new Font("Segoe UI", 10);
            BackColor = Color.White;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(360, 195);
            for (int i = 0; i < actions.Length; i++)
            {
                int index = i;
                var button = new Button { Location = new Point(22, 16 + 48 * i), Size = new Size(316, 40),
                    FlatStyle = FlatStyle.Flat, BackColor = i == 0 ? Color.FromArgb(23, 99, 101) : Color.White,
                    ForeColor = i == 0 ? Color.White : Color.FromArgb(32, 57, 59) };
                button.FlatAppearance.BorderColor = Color.FromArgb(186, 202, 203);
                button.Click += delegate { Act(index); };
                buttons[i] = button;
                Controls.Add(button);
                menu.Items.Add(actions[i], null, delegate { Act(index); });
            }
            settings.FlatStyle = FlatStyle.Flat;
            settings.Location = new Point(22, 113);
            settings.AutoSize = true;
            settings.FlatAppearance.BorderSize = 0;
            settings.Click += delegate { EditKeys(); };
            Controls.Add(settings);
            status.SetBounds(22, 150, 316, 42);
            status.ForeColor = Color.FromArgb(143, 66, 25);
            Controls.Add(status);
            menu.Items.Add(new ToolStripSeparator());
            open.Click += delegate { RestoreWindow(); };
            exit.Click += delegate { exiting = true; Close(); };
            menu.Items.AddRange(new ToolStripItem[] { open, language, exit });
            AddLanguage("", "");
            AddLanguage("en", "English");
            AddLanguage("zh-CN", "简体中文");
            AddLanguage("zh-TW", "繁體中文");
            AddLanguage("ja-JP", "日本語");
            RefreshLanguage();
            using (var stream = typeof(TrayWindow).Assembly.GetManifestResourceStream("ZedSnap.Tray.ico"))
            using (var icon = new Icon(stream, SystemInformation.SmallIconSize))
                trayIcon = (Icon)icon.Clone();
            tray.Icon = trayIcon;
            tray.Text = Text;
            tray.ContextMenuStrip = menu;
            tray.DoubleClick += delegate { RestoreWindow(); };
            tray.Visible = true;
            try
            {
                string value = Registry.GetValue(SettingsPath, "Hotkeys", "") as string;
                string[] parts = (value ?? "").Split(',');
                int a, b;
                if (parts.Length == 2 && Int32.TryParse(parts[0], out a) && Int32.TryParse(parts[1], out b)
                    && a != b && Valid((Keys)a) && Valid((Keys)b)) { keys[0] = (Keys)a; keys[1] = (Keys)b; }
            }
            catch (System.Security.SecurityException) { }
            Shown += delegate { Bind(); };
            Resize += delegate { if (WindowState == FormWindowState.Minimized) Hide(); };
            FormClosing += delegate(object sender, FormClosingEventArgs e)
            {
                if (!exiting && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); }
            };
        }

        private void AddLanguage(string choice, string name)
        {
            var item = new ToolStripMenuItem(name) { Tag = choice };
            item.Click += delegate
            {
                try { Registry.SetValue(SettingsPath, "Language", choice); }
                catch (Exception ex) { MessageBox.Show(ex.Message, Text); return; }
                selectedLocale = choice;
                ApplyCulture();
                RefreshLanguage();
            };
            language.DropDownItems.Add(item);
        }

        private void ApplyCulture()
        {
            Strings.SetLocale(String.IsNullOrEmpty(selectedLocale) ? systemLocale : selectedLocale);
        }

        private void RefreshLanguage()
        {
            actions[0] = Strings.Get("TrayCapture");
            actions[1] = Strings.Get("TrayPaste");
            settings.Text = Strings.Get("TrayKeys");
            open.Text = Strings.Get("TrayOpen");
            exit.Text = Strings.Get("TrayExit");
            language.Text = Strings.Get("TrayLanguage");
            foreach (ToolStripMenuItem item in language.DropDownItems)
            {
                string locale = (string)item.Tag;
                if (locale == "") item.Text = Strings.Get("TraySystemLanguage");
                item.Checked = String.Equals(locale, selectedLocale ?? "", StringComparison.OrdinalIgnoreCase);
            }
            for (int i = 0; i < actions.Length; i++) menu.Items[i].Text = actions[i];
            UpdateShortcutLabels();
        }

        private void RestoreWindow()
        {
            if (editing) return;
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        private static bool Valid(Keys chord)
        {
            Keys key = chord & Keys.KeyCode;
            bool modified = (chord & Keys.Modifiers) != Keys.None;
            return (chord & ~(Keys.KeyCode | Keys.Control | Keys.Alt | Keys.Shift)) == 0 &&
                ((key >= Keys.F1 && key <= Keys.F24) || key == Keys.PrintScreen || (modified &&
                 ((key >= Keys.A && key <= Keys.Z) || (key >= Keys.D0 && key <= Keys.D9) ||
                  (key >= Keys.NumPad0 && key <= Keys.NumPad9))));
        }

        private static string NameOf(Keys value)
        {
            return new KeysConverter().ConvertToString(value);
        }

        private readonly bool[] registered = new bool[2];

        private string Bind()
        {
            for (int i = 0; i < keys.Length; i++)
            {
                Keys chord = keys[i];
                uint mods = 0x4000; // MOD_NOREPEAT
                if ((chord & Keys.Control) != 0) mods |= 2;
                if ((chord & Keys.Shift) != 0) mods |= 4;
                if ((chord & Keys.Alt) != 0) mods |= 1;
                registered[i] = RegisterHotKey(Handle, i + 1, mods, (uint)(chord & Keys.KeyCode));
            }
            return UpdateShortcutLabels();
        }

        private string UpdateShortcutLabels()
        {
            string missing = "";
            for (int i = 0; i < keys.Length; i++)
            {
                string label = NameOf(keys[i]);
                if (!registered[i]) missing += (missing.Length == 0 ? "" : ", ") + label;
                buttons[i].Text = actions[i] + "     " + label;
                ((ToolStripMenuItem)menu.Items[i]).ShortcutKeyDisplayString = label;
            }
            status.Text = missing.Length == 0 ? "" : Strings.Format("TrayUnavailable", missing);
            return status.Text;
        }

        private void Unbind()
        {
            for (int i = 0; i < keys.Length; i++) UnregisterHotKey(Handle, i + 1);
        }

        private void EditKeys()
        {
            if (editing) return;
            editing = true;
            Unbind();
            Keys[] draft = (Keys[])keys.Clone();
            Keys[] original = (Keys[])keys.Clone();
            try
            {
                using (var dialog = new Form { Text = Strings.Get("TrayKeys"), Font = Font,
                    FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent,
                    MinimizeBox = false, MaximizeBox = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink })
                {
                    var layout = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                        Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(16) };
                    dialog.Controls.Add(layout);
                    int width = TextRenderer.MeasureText(new string('0', 50), dialog.Font).Width;
                    var help = new Label { Text = Strings.Get("TrayRecord"), AutoSize = true,
                        MaximumSize = new Size(width, 0), Margin = new Padding(3, 0, 3, 12) };
                    layout.Controls.Add(help, 0, 0);
                    layout.SetColumnSpan(help, 2);
                    for (int i = 0; i < actions.Length; i++)
                    {
                        int index = i;
                        layout.Controls.Add(new Label { Text = actions[i], AutoSize = true, Anchor = AnchorStyles.Left }, 0, i + 1);
                        var input = new TextBox { ReadOnly = true, Text = NameOf(draft[i]), Dock = DockStyle.Fill, MinimumSize = new Size(width / 2, 0), AccessibleName = actions[i] };
                        input.KeyDown += delegate(object sender, KeyEventArgs e)
                        {
                            if (e.KeyCode == Keys.Tab || e.KeyCode == Keys.Escape) return;
                            e.SuppressKeyPress = true;
                            if (Valid(e.KeyData)) { draft[index] = e.KeyData; input.Text = NameOf(e.KeyData); }
                        };
                        layout.Controls.Add(input, 1, i + 1);
                    }
                    var commands = new FlowLayoutPanel { AutoSize = true, WrapContents = false,
                        Anchor = AnchorStyles.Right, Margin = new Padding(0, 12, 0, 0) };
                    layout.Controls.Add(commands, 0, 3);
                    layout.SetColumnSpan(commands, 2);
                    var cancel = new Button { Text = Strings.Get("Cancel"), AutoSize = true, DialogResult = DialogResult.Cancel };
                    commands.Controls.Add(cancel);
                    dialog.CancelButton = cancel;
                    var save = new Button { Text = Strings.Get("Save"), AutoSize = true, MinimumSize = new Size(80, 0) };
                    save.Click += delegate
                    {
                        if (draft[0] == draft[1]) { MessageBox.Show(dialog, Strings.Get("TrayDuplicate")); return; }
                        Array.Copy(draft, keys, 2);
                        string error = Bind();
                        if (error.Length == 0)
                        {
                            try { Registry.SetValue(SettingsPath, "Hotkeys", (int)keys[0] + "," + (int)keys[1]); }
                            catch (Exception ex) { error = ex.Message; }
                        }
                        if (error.Length != 0) { Unbind(); MessageBox.Show(dialog, error); return; }
                        dialog.DialogResult = DialogResult.OK;
                    };
                    commands.Controls.Add(save);
                    dialog.AcceptButton = save;
                    if (dialog.ShowDialog(this) == DialogResult.OK) return;
                }
            }
            finally
            {
                editing = false;
            }
            Array.Copy(original, keys, 2);
            Bind();
        }

        private void Act(int index)
        {
            if (editing || (capture != null && !capture.HasExited)) return;
            try
            {
                if (index == 0)
                {
                    Hide();
                    if (capture != null) capture.Dispose();
                    capture = Process.Start(Application.ExecutablePath, "--capture-mode=screenshot --delay=200 --locale=" + Thread.CurrentThread.CurrentUICulture.Name);
                }
                else
                {
                    using (var image = Clipboard.GetImage())
                    {
                        if (image == null) { tray.ShowBalloonTip(2500, Text, Strings.Get("TrayNoImage"), ToolTipIcon.Info); return; }
                        using (var bitmap = new Bitmap(image))
                            new PinnedImageForm(bitmap, Cursor.Position).Show();
                    }
                }
            }
            catch (Exception ex) { RestoreWindow(); status.Text = ex.Message; }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0312 && (m.WParam.ToInt32() == 1 || m.WParam.ToInt32() == 2))
                Act(m.WParam.ToInt32() - 1);
            else base.WndProc(ref m);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (IsHandleCreated) Unbind();
                tray.Dispose();
                if (trayIcon != null) trayIcon.Dispose();
                menu.Dispose();
                if (capture != null) capture.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
