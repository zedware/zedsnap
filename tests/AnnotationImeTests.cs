using System;
using System.Collections;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class AnnotationImeTests
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    [STAThread]
    static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        var type = Assembly.LoadFrom(args[0]).GetType("ZedSnap.ScreenToolForm");
        var original = InputLanguage.CurrentInputLanguage;
        try
        {
            using (var form = (Form)Activator.CreateInstance(type, Private, null, new object[] { "" }, null))
            using (var picker = new Form { Text = "Focus transfer", ShowInTaskbar = false, TopMost = true })
            {
                form.Show();
                form.Activate();
                type.GetField("selection", Private).SetValue(form, new Rectangle(30, 30, 450, 220));
                type.GetMethod("BeginTextEditor", Private).Invoke(form, new object[] { new Point(50, 50) });
                var edit = (TextBox)type.GetField("textEditor", Private).GetValue(form);
                var annotations = (IList)type.GetField("annotations", Private).GetValue(form);
                Application.DoEvents();
                Check(edit.Focused, "Text editor did not acquire focus");
                Label indicator = null;
                foreach (Control control in form.Controls)
                    if (control.GetType().Name == "AnnotationInputIndicator") indicator = (Label)control;
                Check(indicator != null && indicator.Visible, "Missing input-method indicator");
                foreach (InputLanguage input in InputLanguage.InstalledInputLanguages)
                {
                    SendMessage(edit.Handle, 0x0050, IntPtr.Zero, input.Handle); // WM_INPUTLANGCHANGEREQUEST
                    Application.DoEvents();
                    Check(InputLanguage.CurrentInputLanguage.Handle == input.Handle, "Layout request failed: " + input.Culture.Name);
                    var wait = System.Diagnostics.Stopwatch.StartNew();
                    while (!indicator.Text.StartsWith(input.Culture.Name + " · ") && wait.ElapsedMilliseconds < 1500)
                    {
                        Application.DoEvents();
                        System.Threading.Thread.Sleep(10);
                    }
                    Check(indicator.Text.StartsWith(input.Culture.Name + " · "), "Stale input-method indicator: " + indicator.Text);
                    Check(form.ClientRectangle.Contains(indicator.Bounds) && !edit.Bounds.IntersectsWith(indicator.Bounds),
                        "Indicator must be visible beside the text editor");
                    Console.WriteLine(indicator.Text);
                    Console.WriteLine("Input language: " + input.Culture.Name + ", editor IME mode: " + edit.ImeMode);
                }
                edit.Text = "草稿";
                picker.Show();
                picker.Activate();
                Application.DoEvents();
                Check(!edit.Focused, "Test focus did not transfer");
                Check(edit.Visible && edit.Text == "草稿" && annotations.Count == 0, "Temporary focus loss committed or closed the annotation");
                picker.Close();
                form.Activate();
                Application.DoEvents();
                Check(edit.Focused, "Editor focus was not restored");
                foreach (Keys key in new[] { Keys.Enter, Keys.Escape })
                {
                    SendMessage(edit.Handle, 0x010D, IntPtr.Zero, IntPtr.Zero); // WM_IME_STARTCOMPOSITION
                    var e = new KeyEventArgs(key);
                    type.GetMethod("TextEditorKeyDown", Private).Invoke(form, new object[] { edit, e });
                    Check(!e.SuppressKeyPress && edit.Visible && edit.Text == "草稿", "Editor intercepted IME " + key);
                    SendMessage(edit.Handle, 0x010E, IntPtr.Zero, IntPtr.Zero); // WM_IME_ENDCOMPOSITION
                }
                edit.Text = "中文・日本語";
                type.GetMethod("TextEditorKeyDown", Private).Invoke(form, new object[] { edit, new KeyEventArgs(Keys.Enter) });
                Check(!indicator.Visible && !edit.Visible && annotations.Count == 1, "Enter should commit once");
                Check((string)annotations[0].GetType().GetField("Text", Private).GetValue(annotations[0]) == "中文・日本語", "Annotation text changed");
                Console.WriteLine("PASS: focus transfer, IME keys and multilingual annotation commit");
            }
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
        finally { InputLanguage.CurrentInputLanguage = original; }
    }
}
