using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ZedSnap
{
    internal sealed class AnnotationInputIndicator : Label
    {
        // msctf.h: retain the IUnknown vtable slots preceding the read-only methods.
        [ComImport, Guid("71C6E74C-0F28-11D8-A82A-00065B84435C"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IProfileManager
        {
            void ActivateProfile(); void DeactivateProfile(); void GetProfile(); void EnumProfiles();
            void ReleaseInputProcessor(); void RegisterProfile(); void UnregisterProfile();
            [PreserveSig] int GetActiveProfile(ref Guid category, out Profile profile);
        }

        [ComImport, Guid("1F02B6C5-7842-4EE6-8A0B-9A24183A95CA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IProfiles
        {
            void Register(); void Unregister(); void AddLanguageProfile(); void RemoveLanguageProfile();
            void EnumInputProcessorInfo(); void GetDefaultLanguageProfile(); void SetDefaultLanguageProfile();
            void ActivateLanguageProfile(); void GetActiveLanguageProfile();
            [PreserveSig] int GetLanguageProfileDescription(ref Guid service, ushort language, ref Guid profile,
                [MarshalAs(UnmanagedType.BStr)] out string description);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Profile
        {
            public uint Type;
            public ushort Language;
            public Guid Service, Id, Category;
            public IntPtr Substitute;
            public uint Capabilities;
            public IntPtr Layout;
            public uint Flags;
        }

        [DllImport("msctf.dll")] private static extern int TF_CreateInputProcessorProfiles(out IProfiles profiles);
        [DllImport("imm32.dll")] private static extern IntPtr ImmGetContext(IntPtr window);
        [DllImport("imm32.dll")] private static extern bool ImmReleaseContext(IntPtr window, IntPtr context);
        [DllImport("imm32.dll")] private static extern bool ImmGetOpenStatus(IntPtr context);
        [DllImport("imm32.dll")] private static extern bool ImmGetConversionStatus(IntPtr context, out int mode, out int sentence);

        private static Guid keyboardCategory = new Guid("34745C63-B2F0-4784-8B67-5E12C8701A31");
        private readonly TextBox editor;
        private readonly Timer timer = new Timer { Interval = 250 };
        private IProfiles profiles;
        private IProfileManager manager;

        internal AnnotationInputIndicator(TextBox editor)
        {
            this.editor = editor;
            Visible = false;
            UseMnemonic = false;
            AutoEllipsis = true;
            Padding = new Padding(6, 2, 6, 2);
            BackColor = CapturePalette.Ink;
            ForeColor = CapturePalette.HintText;
            Font = SystemFonts.MessageBoxFont;
            timer.Tick += delegate { UpdateIndicator(); };
            editor.VisibleChanged += delegate
            {
                if (!editor.Visible)
                {
                    timer.Stop();
                    Visible = false;
                    return;
                }
                if (profiles == null && TF_CreateInputProcessorProfiles(out profiles) == 0)
                    manager = profiles as IProfileManager;
                UpdateIndicator();
                Visible = true;
                BringToFront();
                timer.Start();
            };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            ControlPaint.DrawBorder(e.Graphics, ClientRectangle, CapturePalette.Outline, ButtonBorderStyle.Solid);
        }

        private string Mode(string language)
        {
            if (language != "ja" && language != "zh" && language != "ko") return "";
            IntPtr window = editor.Handle;
            IntPtr context = ImmGetContext(window);
            if (context == IntPtr.Zero) return "";
            try
            {
                if (!ImmGetOpenStatus(context)) return "A";
                int mode, sentence;
                if (!ImmGetConversionStatus(context, out mode, out sentence)) return "";
                if ((mode & 1) == 0) return (mode & 8) != 0 ? "Ａ" : "A";
                if (language == "ja") return (mode & 2) == 0 ? "あ" : (mode & 8) != 0 ? "ア" : "ｶ";
                return language == "zh" ? "中" : "한";
            }
            finally { ImmReleaseContext(window, context); }
        }

        private void UpdateIndicator()
        {
            var input = InputLanguage.CurrentInputLanguage;
            string name = input.LayoutName;
            Profile active;
            if (manager != null && manager.GetActiveProfile(ref keyboardCategory, out active) == 0 &&
                active.Type == 1 && active.Language == (ushort)input.Culture.LCID)
            {
                string description;
                if (profiles.GetLanguageProfileDescription(ref active.Service, active.Language, ref active.Id,
                    out description) == 0 && !String.IsNullOrWhiteSpace(description)) name = description;
            }
            string mode = Mode(input.Culture.TwoLetterISOLanguageName);
            string text = input.Culture.Name + " · " + name + (mode.Length == 0 ? "" : " · " + mode);
            if (Text != text) Text = text;

            var screen = editor.RectangleToScreen(editor.ClientRectangle);
            var work = Parent.RectangleToClient(Screen.FromRectangle(screen).Bounds);
            var size = TextRenderer.MeasureText(text, Font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            int width = Math.Min(work.Width, size.Width + Padding.Horizontal);
            int height = size.Height + Padding.Vertical;
            int left = Math.Max(work.Left, Math.Min(editor.Left, work.Right - width));
            int top = editor.Top - height - 3;
            if (top < work.Top) top = editor.Bottom + 3;
            Bounds = new Rectangle(left, Math.Min(top, work.Bottom - height), width, height);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                timer.Dispose();
                manager = null;
                if (profiles != null) { Marshal.ReleaseComObject(profiles); profiles = null; }
            }
            base.Dispose(disposing);
        }
    }
}
