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
        private readonly NotifyIcon tray = new NotifyIcon();
        private readonly ContextMenuStrip menu = new ContextMenuStrip();
        private readonly string[] actions = { Strings.Get("TrayCapture"), Strings.Get("TrayPaste") };
        private readonly Button[] buttons = new Button[2];
        private readonly Keys[] keys = { Keys.F1, Keys.F3 };
        private readonly Label status = new Label();
        private Process capture;
        private bool exiting, editing;

        internal static void RunResident()
        {
            bool primary;
            using (var reopen = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\ZedSnap.Tray.Show.v1", out primary))
            {
                if (!primary) { reopen.Set(); return; }
                using (var window = new TrayWindow())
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

        private TrayWindow()
        {
            Text = "ZedSnap";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Font = new Font("Segoe UI", 10);
            BackColor = Color.White;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(360, 235);
            var title = new Label { Text = Text, Font = new Font(Font.FontFamily, 21, FontStyle.Bold),
                AutoSize = true, Location = new Point(18, 9) };
            Controls.Add(title);
            for (int i = 0; i < actions.Length; i++)
            {
                int index = i;
                var button = new Button { Location = new Point(22, 56 + 48 * i), Size = new Size(316, 40),
                    FlatStyle = FlatStyle.Flat, BackColor = i == 0 ? Color.FromArgb(23, 99, 101) : Color.White,
                    ForeColor = i == 0 ? Color.White : Color.FromArgb(32, 57, 59) };
                button.FlatAppearance.BorderColor = Color.FromArgb(186, 202, 203);
                button.Click += delegate { Act(index); };
                buttons[i] = button;
                Controls.Add(button);
                menu.Items.Add(actions[i], null, delegate { Act(index); });
            }
            var settings = new Button { Text = Strings.Get("TrayKeys"), FlatStyle = FlatStyle.Flat,
                Location = new Point(22, 153), AutoSize = true };
            settings.FlatAppearance.BorderSize = 0;
            settings.Click += delegate { EditKeys(); };
            Controls.Add(settings);
            status.SetBounds(22, 190, 316, 42);
            status.ForeColor = Color.FromArgb(143, 66, 25);
            Controls.Add(status);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Strings.Get("TrayOpen"), null, delegate { RestoreWindow(); });
            menu.Items.Add(Strings.Get("TrayExit"), null, delegate { exiting = true; Close(); });
            tray.Icon = Icon;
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

        private string Bind()
        {
            string missing = "";
            for (int i = 0; i < keys.Length; i++)
            {
                Keys chord = keys[i];
                uint mods = 0x4000; // MOD_NOREPEAT
                if ((chord & Keys.Control) != 0) mods |= 2;
                if ((chord & Keys.Shift) != 0) mods |= 4;
                if ((chord & Keys.Alt) != 0) mods |= 1;
                string label = NameOf(chord);
                if (!RegisterHotKey(Handle, i + 1, mods, (uint)(chord & Keys.KeyCode)))
                    missing += (missing.Length == 0 ? "" : ", ") + label;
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
                    MinimizeBox = false, MaximizeBox = false, ClientSize = new Size(385, 185) })
                {
                    dialog.Controls.Add(new Label { Text = Strings.Get("TrayRecord"), Location = new Point(16, 12), Size = new Size(356, 40) });
                    for (int i = 0; i < actions.Length; i++)
                    {
                        int index = i;
                        dialog.Controls.Add(new Label { Text = actions[i], Location = new Point(16, 60 + 36*i), AutoSize = true });
                        var input = new TextBox { ReadOnly = true, Text = NameOf(draft[i]), Location = new Point(181, 56 + 36*i), Width = 184 };
                        input.KeyDown += delegate(object sender, KeyEventArgs e)
                        {
                            if (e.KeyCode == Keys.Tab || e.KeyCode == Keys.Escape) return;
                            e.SuppressKeyPress = true;
                            if (Valid(e.KeyData)) { draft[index] = e.KeyData; input.Text = NameOf(e.KeyData); }
                        };
                        dialog.Controls.Add(input);
                    }
                    var cancel = new Button { Text = Strings.Get("Cancel"), Location = new Point(153, 140),
                        Width = 112, DialogResult = DialogResult.Cancel };
                    dialog.Controls.Add(cancel);
                    dialog.CancelButton = cancel;
                    var save = new Button { Text = Strings.Get("Save"), Location = new Point(273, 140), Width = 92 };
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
                    dialog.Controls.Add(save);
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
                    capture = Process.Start(Application.ExecutablePath, "--capture-mode=screenshot --delay=200");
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
                menu.Dispose();
                if (capture != null) capture.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
