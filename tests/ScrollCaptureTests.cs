using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using ZedSnap;

internal static class ScrollCaptureTests
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static Bitmap NoisePage(int width, int height)
    {
        var bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        var random = new Random(8472);
        var data = bitmap.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, bitmap.PixelFormat);
        try
        {
            var row = new byte[width * 4];
            for (int y = 0; y < height; y++)
            {
                random.NextBytes(row);
                for (int x = 0; x < width; x++) row[x * 4 + 3] = 255;
                Marshal.Copy(row, 0, IntPtr.Add(data.Scan0, y * data.Stride), row.Length);
            }
        }
        finally { bitmap.UnlockBits(data); }
        return bitmap;
    }

    private static Bitmap TextPage(int width, int height)
    {
        var image = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        using (var graphics = Graphics.FromImage(image))
        using (var font = new Font("Segoe UI", 14))
        {
            graphics.Clear(Color.White);
            for (int y = 0; y < height; y += 43)
            {
                int row = y / 43;
                using (var brush = new SolidBrush(Color.FromArgb(25 + row * 37 % 180, 60 + row * 19 % 150, 80 + row * 11 % 150)))
                {
                    graphics.FillRectangle(brush, 8, y + 6, 14 + row * 23 % 95, 24);
                    graphics.DrawString("ZedSnap scrolling capture — row " + row + " / " + (row * 731), font,
                        brush, 115, y + 4);
                }
            }
        }
        return image;
    }

    private static StitchResult Append(ScrollStitcher stitcher, Bitmap page, int y, int height)
    {
        using (var frame = new ScrollFrame(page.Clone(new Rectangle(0, y, page.Width, height), PixelFormat.Format32bppArgb)))
            return stitcher.Append(frame);
    }

    private static Bitmap FramedPage(Bitmap page, int y, int height)
    {
        var image = new Bitmap(page.Width + 24, height + 56);
        using (var graphics = Graphics.FromImage(image))
        {
            graphics.Clear(Color.LightGray);
            graphics.FillRectangle(Brushes.DarkBlue, 0, 0, image.Width, 32);
            graphics.FillRectangle(Brushes.DarkGreen, 0, height + 32, image.Width, 24);
            graphics.DrawImage(page, new Rectangle(12, 32, page.Width, height),
                new Rectangle(0, y, page.Width, height), GraphicsUnit.Pixel);
        }
        return image;
    }

    private static void EqualPixels(Bitmap expected, Bitmap actual, string label)
    {
        Check(expected.Size == actual.Size, label + " dimensions");
        var a = expected.LockBits(new Rectangle(Point.Empty, expected.Size), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var b = actual.LockBits(new Rectangle(Point.Empty, actual.Size), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            var rowA = new byte[expected.Width * 4];
            var rowB = new byte[expected.Width * 4];
            for (int y = 0; y < expected.Height; y++)
            {
                Marshal.Copy(IntPtr.Add(a.Scan0, y * a.Stride), rowA, 0, rowA.Length);
                Marshal.Copy(IntPtr.Add(b.Scan0, y * b.Stride), rowB, 0, rowB.Length);
                for (int x = 0; x < rowA.Length; x++) Check(rowA[x] == rowB[x], label + " pixel " + x + "," + y);
            }
        }
        finally { expected.UnlockBits(a); actual.UnlockBits(b); }
    }

    private static void PartialBottomCapture()
    {
        // An 800px viewport reaches page bottom at scrollY=1000. A selection
        // starting 90px below its top and only 300px tall misses the last 410px.
        using (var page = NoisePage(420, 1800))
        using (var stitcher = new ScrollStitcher())
        {
            foreach (int scroll in new[] { 0, 140, 280, 420, 560, 700, 840, 980, 1000 })
                using (var frame = new ScrollFrame(page.Clone(new Rectangle(50, scroll + 90, 240, 300), PixelFormat.Format32bppArgb)))
                    Check(stitcher.Append(frame) == StitchResult.Added, "partial viewport scroll " + scroll);
            Check(stitcher.Height == 1300, "reproducer: the original selection misses 410 bottom rows");
            using (var shifted = new ScrollFrame(page.Clone(new Rectangle(50, 1091, 240, 709), PixelFormat.Format32bppArgb)))
                Check(stitcher.AppendBottom(shifted) == StitchResult.NoOverlap, "reject movement during final pass");
            using (var wrongWidth = new ScrollFrame(page.Clone(new Rectangle(50, 1090, 241, 710), PixelFormat.Format32bppArgb)))
                Check(stitcher.AppendBottom(wrongWidth) == StitchResult.NoOverlap, "final pass cannot change selected width");
            Check(stitcher.Height == 1300 && !stitcher.HasBottomTail, "failed final pass preserves last good capture");
            using (var bottom = new ScrollFrame(page.Clone(new Rectangle(50, 1090, 240, 710), PixelFormat.Format32bppArgb)))
            {
                Check(stitcher.AppendBottom(bottom) == StitchResult.Added, "tail longer than selection is appended");
                Check(stitcher.AppendBottom(bottom) == StitchResult.Unchanged, "duplicate final pass ignored");
                using (var same = new ScrollFrame(page.Clone(new Rectangle(50, 1090, 240, 300), PixelFormat.Format32bppArgb)))
                {
                    Check(stitcher.Append(same) == StitchResult.NoOverlap, "resume requires removing the tail");
                    stitcher.RemoveBottomTail();
                    stitcher.RemoveBottomTail();
                    Check(stitcher.Height == 1300 && !stitcher.HasBottomTail, "tail rollback is idempotent");
                    Check(stitcher.Append(same) == StitchResult.Unchanged, "resume retains the accepted scroll position");
                }
                Check(stitcher.AppendBottom(bottom) == StitchResult.Added, "resumed capture includes tail exactly once");
            }
            using (var expected = page.Clone(new Rectangle(50, 90, 240, 1710), PixelFormat.Format32bppArgb))
            using (var output = stitcher.Render())
                EqualPixels(expected, output, "partial selection must reach page bottom");
        }

        using (var page = NoisePage(240, 900))
        using (var stitcher = new ScrollStitcher())
        {
            foreach (int scroll in new[] { 0, 120, 200 })
            {
                using (var framed = FramedPage(page, scroll, 300))
                using (var frame = new ScrollFrame(framed.Clone(new Rectangle(0, 0, 264, 332), PixelFormat.Format32bppArgb),
                    new Rectangle(12, 32, 240, 300)))
                    Check(stitcher.Append(frame) == StitchResult.Added, "partial selection with fixed top header");
            }
            using (var framed = FramedPage(page, 200, 700))
            using (var bottom = new ScrollFrame(framed.Clone(new Rectangle(0, 0, 264, 732), PixelFormat.Format32bppArgb),
                new Rectangle(12, 32, 240, 700)))
                Check(stitcher.AppendBottom(bottom) == StitchResult.Added, "tail matching excludes fixed header");
            using (var framed = FramedPage(page, 0, 900))
            using (var expected = framed.Clone(new Rectangle(0, 0, 264, 932), PixelFormat.Format32bppArgb))
            using (var output = stitcher.Render())
                EqualPixels(expected, output, "final pass preserves top header exactly once");
        }
        using (var stitcher = new ScrollStitcher())
        using (var first = new ScrollFrame(new Bitmap(10, ScrollStitcher.MaxHeight)))
        using (var bottom = new ScrollFrame(new Bitmap(10, ScrollStitcher.MaxHeight + 1)))
        {
            Check(stitcher.AppendBottom(bottom) == StitchResult.NoOverlap, "no final pass before baseline");
            Check(stitcher.Append(first) == StitchResult.Added, "height limit baseline");
            Check(stitcher.AppendBottom(bottom) == StitchResult.Limit, "tail respects height limit");
            Check(stitcher.Height == ScrollStitcher.MaxHeight && !stitcher.HasBottomTail, "limit preserves output");
        }
        var selection = new Rectangle(-1700, 180, 500, 300);
        var viewport = new Rectangle(-1800, 90, 900, 800);
        var expanded = ScrollTarget.BottomCaptureArea(selection, viewport);
        Check(expanded == new Rectangle(-1700, 180, 500, 710), "bottom pass preserves negative screen coordinates and width");
        Check(ScrollTarget.BottomCaptureArea(expanded, viewport) == expanded, "full viewport needs no tail");
        Check(ScrollTarget.BottomCaptureArea(new Rectangle(0, 0, 100, 100), viewport) == new Rectangle(0, 0, 100, 100),
            "unrelated viewport cannot expand selection");
        var target = new ScrollTarget { Area = selection, Viewport = viewport };
        Check(target.ContentArea(expanded) == new Rectangle(0, 0, 500, 710), "expanded matching rectangle");
        var toolbar = ScrollCaptureForm.ControllerBounds(selection, new Size(420, 76),
            new[] { new Rectangle(-1920, 0, 1920, 1040) }, new Rectangle(-1920, 0, 1920, 1080));
        Check(!toolbar.IntersectsWith(selection) && toolbar.IntersectsWith(expanded),
            "regression: the original toolbar must be hidden during the bottom pass");
    }

    private static void LinkHoverCapture()
    {
        var viewport = new Rectangle(-800, 100, 600, 700);
        var scrollbar = new ScrollNative.ScrollBarInfo {
            Bounds = new ScrollNative.NativeRect { Left = -200, Top = 100, Right = -183, Bottom = 800 }
        };
        Point scrollbarPoint;
        Check(ScrollPointerParking.TryScrollBarPoint(viewport, scrollbar, out scrollbarPoint),
            "native scrollbar offers parking even when no toolbar fits");
        Check(scrollbar.Bounds.Rectangle.Contains(scrollbarPoint) && !viewport.Contains(scrollbarPoint),
            "park on the actual scrollbar, outside scrolling content");
        scrollbar.State = 0x8000;
        Check(!ScrollPointerParking.TryScrollBarPoint(viewport, scrollbar, out scrollbarPoint), "ignore invisible scrollbar");
        scrollbar.State = 0x10000;
        Check(!ScrollPointerParking.TryScrollBarPoint(viewport, scrollbar, out scrollbarPoint), "ignore offscreen scrollbar");
        scrollbar.State = 0;
        scrollbar.Bounds = new ScrollNative.NativeRect { Left = -400, Top = 100, Right = -383, Bottom = 800 };
        Check(!ScrollPointerParking.TryScrollBarPoint(viewport, scrollbar, out scrollbarPoint), "do not park on a different inner pane");
        scrollbar.Bounds = new ScrollNative.NativeRect { Left = -800, Top = 800, Right = -200, Bottom = 817 };
        Check(!ScrollPointerParking.TryScrollBarPoint(viewport, scrollbar, out scrollbarPoint), "ignore horizontal scrollbar");
        scrollbar.Bounds = new ScrollNative.NativeRect { Left = -200, Top = 900, Right = -183, Bottom = 1600 };
        Check(!ScrollPointerParking.TryScrollBarPoint(viewport, scrollbar, out scrollbarPoint), "ignore unrelated lower pane");
        scrollbar.Bounds = new ScrollNative.NativeRect { Left = -817, Top = 100, Right = -800, Bottom = 800 };
        Check(ScrollPointerParking.TryScrollBarPoint(viewport, scrollbar, out scrollbarPoint), "support left-side scrollbar");

        var capture = new Rectangle(-800, 100, 600, 700);
        var toolbar = new Rectangle(-680, 20, 420, 76);
        var screens = new[] { new Rectangle(-1920, 0, 1920, 1080), new Rectangle(0, 0, 1920, 1080) };
        Point destination;
        Check(!ScrollPointerParking.TryPoint(capture, toolbar, screens, out destination), "parking keeps a margin from the image");
        toolbar.Y = 10;
        Check(ScrollPointerParking.TryPoint(capture, toolbar, screens, out destination), "park on visible toolbar on negative-coordinate monitor");
        Check(toolbar.Contains(destination) && !capture.Contains(destination), "parked point is outside captured pixels");
        Point ignored;
        Check(!ScrollPointerParking.TryPoint(capture, new Rectangle(-680, 600, 420, 76), screens, out ignored), "no parking over final bottom rows");
        Check(!ScrollPointerParking.TryPoint(capture, new Rectangle(4000, 0, 420, 76), screens, out ignored), "no offscreen parking");
        Check(!ScrollPointerParking.TryPoint(capture, new Rectangle(-100, 0, 420, 76), screens, out ignored), "toolbar must fit one monitor");
        var original = new Point(-500, 250);
        var current = original;
        int moves = 0;
        var parking = new ScrollPointerParking(delegate { return current; }, delegate(Point next) { current = next; moves++; return true; });
        var target = new ScrollTarget { Area = capture, Viewport = capture, WheelPoint = original };
        Check(parking.Park(destination) && current == destination, "selection click parks pointer away from links");
        Check(target.WheelPoint == original, "parking must not retarget the wheel messages");
        Check(!parking.Park(destination) && moves == 1, "do not continually warp the pointer");
        parking.Restore(true);
        Check(current == original && moves == 2, "pause/end restores original pointer");
        parking.Restore(true);
        Check(moves == 2, "close/dispose restoration is idempotent");
        parking.Park(destination);
        current = new Point(100, 100); // User moved the mouse while capturing.
        parking.Restore(true);
        Check(current == new Point(100, 100) && moves == 3, "never undo user pointer movement");
        parking.Park(destination);
        parking.Restore(false);
        Check(current == destination && moves == 4, "switching apps must not move the pointer back");
        var failure = new ScrollPointerParking(delegate { return current; }, delegate(Point next) { return false; });
        Check(!failure.Park(original), "failed native move is not owned");
        failure.Restore(true);
        var clipped = new ScrollPointerParking(delegate { return current; }, delegate(Point next)
        {
            current = next == original ? new Point(-300, 10) : next; return true;
        });
        Check(!clipped.Park(original) && current == destination, "a constrained cursor is restored instead of assumed safe");

        using (var page = NoisePage(240, 1000))
        using (var stitcher = new ScrollStitcher())
        {
            Check(Append(stitcher, page, 0, 360) == StitchResult.Added, "link-hover baseline");
            using (var hovered = page.Clone(new Rectangle(0, 120, 240, 360), PixelFormat.Format32bppArgb))
            {
                using (var graphics = Graphics.FromImage(hovered))
                {
                    graphics.FillRectangle(Brushes.Blue, 15, 35, 210, 4); // Hover underline.
                    graphics.FillRectangle(Brushes.White, 90, 110, 24, 32); // Captured pointer/hand overlay.
                    graphics.FillRectangle(Brushes.Gray, 0, 336, 180, 24); // Browser URL preview.
                }
                using (var frame = new ScrollFrame((Bitmap)hovered.Clone()))
                    Check(stitcher.Append(frame) == StitchResult.NoOverlap, "reproduce link-hover rejection without weakening matching");
            }
            current = original;
            Check(parking.Park(destination), "park before retrying link-hover frame");
            Check(!capture.Contains(current), "pointer cannot hover a link in the selected content");
            Check(Append(stitcher, page, 120, 360) == StitchResult.Added, "clean frame joins after hover is cleared");
            using (var expected = page.Clone(new Rectangle(0, 0, 240, 480), PixelFormat.Format32bppArgb))
            using (var output = stitcher.Render())
                EqualPixels(expected, output, "link-hover recovery preserves pixel-exact output");
            parking.Restore(true);
        }
    }

    private static void AdaptiveScrolling()
    {
        // Responsive applications: measure pixel displacement, not an assumed
        // Windows line height. Different capture heights/DPI need different deltas.
        foreach (int height in new[] { 100, 360, 720 })
        foreach (int pixelsPerUnit in new[] { 2, 4, 8 })
        {
            var step = new ScrollStepController();
            Check(step.Request() == 1, "start with the smallest wheel unit");
            Check(step.Observe(StitchResult.Added, true, pixelsPerUnit, height), "first visible scroll is progress");
            int delta = step.Request();
            int target = Math.Min(height / 4, ScrollStitcher.MaximumShift(height) / 2);
            Check(delta * pixelsPerUnit <= target, "adaptive step preserves overlap at height " + height);
            Check(delta <= 2, "one tiny match cannot accelerate directly to a full notch");
            Check(delta >= 1 && delta <= 120 && !step.Calibrating, "bounded calibrated wheel request");
            step.Reset();
            Check(step.Calibrating && step.Request() == 1, "resume retries gently, without stale calibration");
        }

        var gradual = new ScrollStepController();
        int last = 0;
        for (int i = 0; i < 40; i++)
        {
            int delta = gradual.Request();
            Check(last == 0 || delta <= last + Math.Max(1, last / 4),
                "speed increases at most 25 percent after verified overlap");
            gradual.Observe(StitchResult.Added, true, delta * 2, 360);
            last = delta;
        }
        Check(last >= 40 && last < 45, "half-speed acceleration approaches the reduced target with a rounding margin");
        // A taller next row increases displacement. Slow down immediately,
        // without waiting through the same ramp used for acceleration.
        int priorDelta = gradual.Request();
        gradual.Observe(StitchResult.Added, true, 225, 360);
        int reduced = gradual.Request();
        Check(reduced == (int)Math.Floor(90.0 * priorDelta / 226),
            "reduce immediately using the latest larger pixel displacement");
        gradual.Observe(StitchResult.Added, true, reduced, 360);
        Check(gradual.Request() <= reduced,
            "one slower row cannot erase the recent higher pixels-per-unit estimate");

        // Reproduce Excel's observed behavior: ignore fractional wheel input
        // until 120 units, then move 659 pixels irrespective of selection height.
        using (var page = NoisePage(240, 2500))
        foreach (int height in new[] { 503, 1058 })
        using (var stitcher = new ScrollStitcher())
        {
            var step = new ScrollStepController();
            var end = new ScrollEndDetector();
            Check(Append(stitcher, page, 0, height) == StitchResult.Added, "quantized baseline");
            int units = 0, requests = 0;
            while (units < 120)
            {
                units += step.Request();
                Check(units <= 120 && ++requests <= 16, "bounded fractional calibration");
                int y = units == 120 ? 659 : 0;
                int before = stitcher.Height;
                var result = Append(stitcher, page, y, height);
                bool complete = step.Observe(result, true, stitcher.Height - before, height);
                if (units < 120)
                {
                    Check(result == StitchResult.Unchanged && !complete, "accumulated fraction is not a complete probe");
                    Check(!end.Observe(result, complete, null) && end.UnchangedRequests == 0,
                        "fractional input cannot signal end or no movement");
                }
                else if (height == 503)
                {
                    Check(result == StitchResult.NoOverlap && stitcher.Height == height,
                        "observed wheel-path jump cannot be stitched across missing pixels");
                }
                else Check(result == StitchResult.Added && stitcher.Height == height + 659,
                    "same application jump works when the selected height has enough overlap");
            }
        }

        foreach (int firstShift in new[] { 0, 1, 200 })
        {
            bool progressed = firstShift != 0;
            var step = new ScrollStepController();
            var end = new ScrollEndDetector();
            if (progressed)
            {
                step.Request();
                step.Observe(StitchResult.Added, true, firstShift, 360);
                end.Observe(StitchResult.Added, true, null);
            }
            int units = 0, requests = 0;
            while (end.UnchangedRequests < 3)
            {
                units += step.Request();
                bool complete = step.Observe(StitchResult.Unchanged, true, 0, 360);
                bool ended = end.Observe(StitchResult.Unchanged, complete, null);
                Check(ended == (progressed && units == 360), "end requires progress and three complete notches");
                Check(++requests <= 24, "unresponsive and bottom probes remain bounded");
            }
            Check(units == 360, "three notches, not three fractional messages");
        }

        // Excel repaints a small fraction of antialiased glyph pixels after a
        // semantic line scroll. Model the measured live profile: 2.35% changed
        // samples overall, with a noisier 6.25% of the 48-row coarse sample.
        using (var page = NoisePage(240, 900))
        using (var firstImage = page.Clone(new Rectangle(0, 0, 240, 500), PixelFormat.Format32bppArgb))
        using (var nextImage = page.Clone(new Rectangle(0, 117, 240, 500), PixelFormat.Format32bppArgb))
        using (var stitcher = new ScrollStitcher())
        {
            foreach (int y in new[] { 25, 56, 75, 125, 187, 225, 275, 317, 350 })
                for (int column = 0; column < ScrollFrame.Columns; column++)
                {
                    int x = 4 + column * (nextImage.Width - 9) / (ScrollFrame.Columns - 1);
                    var color = nextImage.GetPixel(x, y);
                    Func<int, int> repaint = value => value <= 191 ? value + 64 : value - 64;
                    nextImage.SetPixel(x, y, Color.FromArgb(color.A, repaint(color.R), repaint(color.G), repaint(color.B)));
                }
            using (var first = new ScrollFrame((Bitmap)firstImage.Clone()))
            using (var next = new ScrollFrame((Bitmap)nextImage.Clone()))
            {
                Check(stitcher.Append(first) == StitchResult.Added, "Excel repaint baseline");
                Check(stitcher.Append(next) == StitchResult.Added && stitcher.Height == 617,
                    "unique Excel overlap tolerates measured antialias repaint noise");
            }
            using (var expected = page.Clone(new Rectangle(0, 0, 240, 617), PixelFormat.Format32bppArgb))
            using (var output = stitcher.Render())
                EqualPixels(expected, output, "Excel repaint joins only verified new rows");
        }

        // Repaint delay must not trigger another wheel request or an end probe.
        // Once changed content settles, however, the old fixed 550 ms pause is
        // unnecessary. Exercise both paths using the same response deadline.
        var sent = new DateTime(2026, 1, 1);
        var deadline = sent.AddMilliseconds(550);
        Check(ScrollCaptureForm.WaitForScrollResponse(StitchResult.Unchanged, true,
            sent.AddMilliseconds(240), deadline), "unchanged early frame must wait for a repaint");
        Check(!ScrollCaptureForm.WaitForScrollResponse(StitchResult.Added, true,
            sent.AddMilliseconds(240), deadline), "stable changed frame proceeds without fixed pause");
        Check(!ScrollCaptureForm.WaitForScrollResponse(StitchResult.Unchanged, true,
            deadline, deadline), "stationary response eventually completes its probe");
        Check(!ScrollCaptureForm.WaitForScrollResponse(StitchResult.Unchanged, false,
            sent, deadline), "baseline or manual resume does not wait for an unsent request");
    }

    private static void StatusMessageLayout(bool preview)
    {
        string[] keys = { "ScrollSelected", "ScrollArm", "ScrollTarget", "ScrollPaused", "ScrollRunning", "ScrollCalibrating",
            "ScrollLimit", "ScrollBottom", "ScrollWaiting", "ScrollMismatch", "ScrollEnd", "ScrollNoMovement",
            "ScrollStopped", "ScrollSendFailed", "ScrollHotkey" };
        foreach (var locale in new[] { "zh-CN", "zh-TW", "en", "ja-JP" })
        {
            Strings.SetLocale(locale);
            foreach (float scale in new[] { 1f, 1.25f, 1.5f, 2f })
            using (var font = new Font(locale == "zh-TW" ? "Microsoft JhengHei UI" : locale == "ja-JP" ? "Meiryo UI" : locale == "en" ? "Segoe UI" : "Microsoft YaHei UI", 9f * scale))
            using (var label = new Label { Width = (int)(400 * scale), Height = (int)(24 * scale),
                Font = font, UseMnemonic = false })
            using (var buttons = new Panel { Height = (int)(40 * scale) })
            {
                ScrollCaptureForm.LayoutStatus(label, buttons, (int)(8 * scale));
                foreach (var key in keys)
                {
                    label.Text = Strings.ScrollHint(key);
                    var singleLine = TextRenderer.MeasureText(label.Text, label.Font, Size.Empty,
                        TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                    Check(singleLine.Width <= label.Width, locale + " single-line width: " + key);
                    var needed = label.GetPreferredSize(new Size(label.Width, 0));
                    Check(needed.Height <= label.Height, locale + " " + scale + " full status fits: " + key +
                        " needed=" + needed.Height + " available=" + label.Height);
                    Check(label.Bottom < buttons.Top, "status cannot overlap action buttons");
                }
            }
            using (var form = new ScrollCaptureForm(new Rectangle(100, 100, 600, 400)))
            {
                Label label = null;
                FlowLayoutPanel buttons = null;
                foreach (Control control in form.Controls)
                {
                    if (control is Label) label = (Label)control;
                    if (control is FlowLayoutPanel) buttons = (FlowLayoutPanel)control;
                }
                Check(label != null && buttons != null && !label.AutoEllipsis && !label.UseMnemonic,
                    "real toolbar shows status without ellipsis or mnemonic processing");
                Check(label.Right <= form.ClientSize.Width, "hint inside toolbar");
                label.Text = Strings.ScrollHint("ScrollMismatch");
                Check(label.GetPreferredSize(new Size(label.Width, 0)).Height <= label.Height,
                    "real toolbar shows the entire mismatch message");
                Check(label.Bottom < buttons.Top && buttons.Bottom < form.ClientSize.Height,
                    "real toolbar reserves separate space for message and buttons");
                if (preview)
                {
                    // Host the real controls without starting a capture or registering hotkeys.
                    using (var host = new Form { FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false,
                        ClientSize = form.ClientSize, BackColor = form.BackColor, AutoScaleMode = AutoScaleMode.None })
                    using (var bitmap = new Bitmap(form.Width, form.Height))
                    {
                        host.Controls.AddRange(new Control[] { label, buttons });
                        host.Show();
                        Application.DoEvents();
                        host.DrawToBitmap(bitmap, host.ClientRectangle);
                        bitmap.Save(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                            "scroll-status-" + locale + ".png"), ImageFormat.Png);
                    }
                    form.Close();
                }
            }
        }
    }

    private static void PlaceNativeFixture(Form form, Panel pane)
    {
        var work = Screen.PrimaryScreen.WorkingArea;
        foreach (var location in new[] { new Point(work.Left + 40, work.Top + 40),
            new Point(Math.Max(work.Left, work.Right - form.Width - 40), Math.Max(work.Top, work.Bottom - form.Height - 40)) })
        {
            form.Location = location;
            form.Show();
            form.BringToFront();
            var timer = System.Diagnostics.Stopwatch.StartNew();
            do
            {
                Application.DoEvents();
                // Probe the fixture's right edge independently of scrollbar discovery.
                // Even a plain panel owns these pixels when nothing covers it.
                int inset = SystemInformation.VerticalScrollBarWidth / 2;
                var edge = form.PointToScreen(new Point(pane.Right - inset, pane.Top + inset));
                if (ScrollNative.WindowFromPoint(edge) == pane.Handle) return;
                System.Threading.Thread.Sleep(20);
            } while (timer.ElapsedMilliseconds < 1000);
        }
        throw new Exception("Native fixture setup failed: another window covers the panel edge at both test positions");
    }

    private static void NativeScrollBarParking()
    {
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        using (var form = new Form { StartPosition = FormStartPosition.Manual, Size = new Size(500, 420),
            ShowInTaskbar = false, TopMost = true })
        using (var pane = new Panel { Bounds = new Rectangle(20, 20, 360, 300),
            AutoScroll = true, AutoScrollMinSize = new Size(0, 1200) })
        {
            form.Controls.Add(pane);
            PlaceNativeFixture(form, pane);
            var viewport = ScrollNative.ClientArea(pane.Handle);
            var target = ScrollTarget.FromWindow(form.Handle, new Point(viewport.Left + 30, viewport.Top + 30));
            Point point;
            Check(target != null && target.Pane == pane.Handle, "native fixture selects scrolling panel");
            var before = ScrollNative.VerticalScroll(pane.Handle);
            Check(before.HasValue && target.NativeLineEnabled, "native fixture selects line-scroll driver");
            Check(ScrollNative.SendVerticalLine(pane.Handle), "native line request is delivered");
            Application.DoEvents();
            var after = ScrollNative.VerticalScroll(pane.Handle);
            Check(after.HasValue && after.Value.Position > before.Value.Position,
                "native line request changes actual scrollbar position");
            Check(ScrollTarget.ShouldDisableSemanticLine(true, StitchResult.Unchanged, false) &&
                !ScrollTarget.ShouldDisableSemanticLine(true, StitchResult.Unchanged, true),
                "ignored semantic movement falls back to wheel unless already at bottom");
            if (!target.TryScrollBarPoint(out point))
            {
                ScrollNative.ScrollBarInfo info;
                bool visible = ScrollNative.VerticalScrollBar(pane.Handle, out info);
                bool valid = ScrollPointerParking.TryScrollBarPoint(target.Viewport, info, out point);
                throw new Exception(String.Format("Scrollbar discovery failed: visible={0}, geometryValid={1}, point={2}, pane={3}, hit={4}, expectedRoot={5}, hitRoot={6}",
                    visible, valid, point, pane.Handle, ScrollNative.WindowFromPoint(point), form.Handle, ScrollNative.RootAt(point)));
            }
            Check(!viewport.Contains(point) && ScrollNative.WindowFromPoint(point) == pane.Handle,
                "reported parking point hits panel scrollbar, not its content");
            var originalWheel = target.WheelPoint;
            var fakePointer = originalWheel;
            var parking = new ScrollPointerParking(delegate { return fakePointer; }, delegate(Point next) { fakePointer = next; return true; });
            Check(parking.Park(point) && target.WheelPoint == originalWheel, "native parking preserves selected wheel coordinates");
            parking.Restore(true);
            Check(fakePointer == originalWheel, "native parking restores selection point");
            using (var cover = new ScrollFloatingForm { Bounds = new Rectangle(point.X - 10, point.Y - 10, 40, 60) })
            {
                cover.Show();
                Application.DoEvents();
                Check(!target.TryScrollBarPoint(out point), "do not park on an obscured scrollbar");
            }
            pane.AutoScroll = false;
            pane.AutoScrollMinSize = Size.Empty;
            Application.DoEvents();
            target.Viewport = ScrollNative.ClientArea(pane.Handle);
            using (var bar = new VScrollBar { Bounds = new Rectangle(pane.Right, pane.Top, 20, pane.Height) })
            {
                form.Controls.Add(bar);
                Application.DoEvents();
                Check(target.TryScrollBarPoint(out point) && ScrollNative.WindowFromPoint(point) == bar.Handle,
                    "discover separate native sibling scrollbar control");
                bar.Hide();
                Application.DoEvents();
                Check(!target.TryScrollBarPoint(out point), "hidden native scrollbar is not a parking destination");
            }
        }
        using (var form = new ScrollFloatingForm { Bounds = new Rectangle(
            Screen.PrimaryScreen.WorkingArea.Left + 80, Screen.PrimaryScreen.WorkingArea.Top + 80, 420, 320) })
        using (var child = new Panel { Bounds = new Rectangle(30, 30, 320, 220) })
        {
            form.Controls.Add(child);
            form.Show();
            Application.DoEvents();
            var childArea = ScrollNative.ClientArea(child.Handle);
            var target = ScrollTarget.FromWindow(form.Handle, new Point(childArea.Left + 40, childArea.Top + 40));
            Check(target != null && target.Pane == child.Handle && target.Viewport == childArea,
                "custom pane fallback targets the actual child under the click");
        }
        Console.WriteLine("PASS: real Windows panel/sibling scrollbars, native line delivery, child targeting, hit testing, occlusion, hidden bars and pointer ownership.");
    }

    [STAThread]
    internal static int Main(string[] args)
    {
        Application.SetCompatibleTextRenderingDefault(false);
        if (args.Length > 0 && args[0] == "--native-parking")
        {
            try
            {
                // Every copy exercises real topmost windows on this session's desktop.
                // Keep another fixture's window out of the intentional occlusion checks.
                using (var lease = new System.Threading.Mutex(false, @"Local\ZedSnap.NativeScrollbarFixture"))
                {
                    try
                    {
                        if (!lease.WaitOne(TimeSpan.FromSeconds(60)))
                            throw new TimeoutException("Waiting for the native scrollbar fixture");
                    }
                    catch (System.Threading.AbandonedMutexException) { } // Ownership transferred.
                    try { NativeScrollBarParking(); }
                    finally { lease.ReleaseMutex(); }
                }
                return 0;
            }
            catch (Exception error) { Console.Error.WriteLine(error); return 1; }
        }
        if (args.Length > 0 && args[0] == "--status-preview")
        {
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            try { StatusMessageLayout(true); return 0; }
            catch (Exception error) { Console.Error.WriteLine(error); return 1; }
        }
        if (args.Length > 0 && args[0] == "--fixture")
        {
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            using (var page = TextPage(720, 3600))
            using (var form = new Form { Text = "ZedSnap scrolling capture test page", StartPosition = FormStartPosition.Manual,
                Location = new Point(80, 80), ClientSize = new Size(760, 660) })
            {
                var viewport = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
                viewport.Controls.Add(new PictureBox { Image = page, Size = page.Size });
                var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40 };
                var start = new Button { Text = "Start scrolling capture", Width = 210, Height = 32 };
                start.Click += delegate
                {
                    var area = new Rectangle(viewport.PointToScreen(Point.Empty), viewport.ClientSize);
                    var capture = new ScrollCaptureForm(area);
                    capture.ShowInTaskbar = true; // Expose the test toolbar to desktop test runners.
                    capture.Show(); // Modeless so this same-thread fixture remains scrollable.
                };
                var select = new Button { Text = "Select and capture", Width = 180, Height = 32 };
                select.Click += delegate { using (var tool = new ScreenToolForm("watermark")) tool.ShowDialog(form); };
                var partial = new Button { Text = "Partial-area capture", Width = 180, Height = 32 };
                partial.Click += delegate
                {
                    var area = new Rectangle(viewport.PointToScreen(new Point(40, 60)),
                        new Size(viewport.ClientSize.Width - 100, viewport.ClientSize.Height / 2));
                    var capture = new ScrollCaptureForm(area) { ShowInTaskbar = true };
                    capture.Show();
                };
                bar.Controls.AddRange(new Control[] { start, select, partial });
                form.Controls.Add(viewport);
                form.Controls.Add(bar);
                Application.Run(form);
            }
            return 0;
        }
        try
        {
            StatusMessageLayout(false);
            using (var page = new Bitmap(640, 400))
            using (var g = Graphics.FromImage(page))
            using (var stitcher = new ScrollStitcher())
            {
                g.Clear(Color.White);
                for (int y = 0; y < 400; y += 20)
                {
                    g.DrawLine(Pens.Gray, 0, y, 639, y);
                    g.FillRectangle(Brushes.Black, 7, y + 2, 4, 1 + y / 20 % 15);
                }
                Check(Append(stitcher, page, 0, 240) == StitchResult.Added, "sparse sheet baseline");
                Check(Append(stitcher, page, 60, 240) == StitchResult.Added, "sparse sheet advances three rows");
                using (var expected = page.Clone(new Rectangle(0, 0, 640, 300), PixelFormat.Format32bppArgb))
                using (var actual = stitcher.Render()) EqualPixels(expected, actual, "sparse sheet");
            }
            AdaptiveScrolling();
            PartialBottomCapture();
            LinkHoverCapture();
            using (var page = NoisePage(240, 1800))
            using (var stitcher = new ScrollStitcher())
            {
                Check(Append(stitcher, page, 0, 360) == StitchResult.Added, "initial");
                Check(Append(stitcher, page, 0, 360) == StitchResult.Unchanged, "stationary");
                foreach (int offset in new[] { 1, 97, 242, 370, 550, 551 })
                    Check(Append(stitcher, page, offset, 360) == StitchResult.Added, "shift " + offset);
                int oldHeight = stitcher.Height;
                Check(Append(stitcher, page, 1200, 360) == StitchResult.NoOverlap, "non-overlap");
                Check(Append(stitcher, page, 370, 360) == StitchResult.NoOverlap, "upward");
                Check(stitcher.Height == oldHeight, "rejection must preserve output");
                Check(Append(stitcher, page, 551, 360) == StitchResult.Unchanged, "recover at accepted position");
                using (var wrongSize = new ScrollFrame(new Bitmap(100, 100)))
                    Check(stitcher.Append(wrongSize) == StitchResult.NoOverlap, "resized frame");
                using (var output = stitcher.Render())
                using (var expected = page.Clone(new Rectangle(0, 0, page.Width, 911), PixelFormat.Format32bppArgb))
                    EqualPixels(expected, output, "multi-frame stitching");
            }
            using (var page = TextPage(720, 2200))
            using (var stitcher = new ScrollStitcher())
            {
                foreach (int offset in new[] { 0, 143, 360, 491, 726, 940, 1200, 1400 })
                    Check(Append(stitcher, page, offset, 600) == StitchResult.Added, "text shift " + offset);
                using (var output = stitcher.Render())
                using (var expected = page.Clone(new Rectangle(0, 0, page.Width, 2000), PixelFormat.Format32bppArgb))
                    EqualPixels(expected, output, "text page stitching");
            }
            using (var page = NoisePage(240, 1800))
            using (var stitcher = new ScrollStitcher())
            {
                foreach (int offset in new[] { 0, 91, 240, 370, 550 })
                    using (var frame = new ScrollFrame(FramedPage(page, offset, 360), new Rectangle(12, 32, 240, 360)))
                        Check(stitcher.Append(frame) == StitchResult.Added, "framed selected-area shift " + offset);
                using (var expected = FramedPage(page, 0, 910))
                using (var output = stitcher.Render())
                    EqualPixels(expected, output, "selected bounds with fixed header and footer kept once");
                using (var changed = new ScrollFrame(FramedPage(page, 551, 360), new Rectangle(12, 33, 240, 359)))
                    Check(stitcher.Append(changed) == StitchResult.NoOverlap, "changed content bounds rejected");
            }
            using (var page = new Bitmap(240, 600))
            using (var graphics = Graphics.FromImage(page))
            using (var stitcher = new ScrollStitcher())
            {
                graphics.Clear(Color.White);
                Check(Append(stitcher, page, 0, 360) == StitchResult.Added, "blank initial");
                Check(Append(stitcher, page, 100, 360) == StitchResult.Unchanged, "blank duplicate");
                graphics.FillRectangle(Brushes.Black, 0, 450, 240, 50);
                Check(Append(stitcher, page, 150, 360) == StitchResult.NoOverlap, "ambiguous blank overlap");
            }
            using (var page = new Bitmap(240, 900))
            using (var graphics = Graphics.FromImage(page))
            using (var stitcher = new ScrollStitcher())
            {
                // A grid with a small distinguishing feature between the coarse
                // matcher's 48 sampled rows. Full-row verification resolves it.
                graphics.Clear(Color.White);
                for (int y = 0; y < 900; y += 24) graphics.FillRectangle(Brushes.DarkBlue, 0, y, 240, 6);
                graphics.FillRectangle(Brushes.Red, 0, 171, 240, 2);
                Check(Append(stitcher, page, 0, 360) == StitchResult.Added, "sparse grid initial");
                Check(Append(stitcher, page, 120, 360) == StitchResult.Added, "full rows resolve coarse grid ambiguity");
                using (var expected = page.Clone(new Rectangle(0, 0, 240, 480), PixelFormat.Format32bppArgb))
                using (var output = stitcher.Render()) EqualPixels(expected, output, "sparse grid joins without lost rows");
            }
            using (var page = new Bitmap(240, 900))
            using (var graphics = Graphics.FromImage(page))
            using (var stitcher = new ScrollStitcher())
            {
                graphics.Clear(Color.White);
                for (int y = 0; y < 900; y += 30) graphics.FillRectangle(Brushes.DarkBlue, 0, y, 240, 10);
                Check(Append(stitcher, page, 0, 360) == StitchResult.Added, "periodic initial");
                Check(Append(stitcher, page, 47, 360) == StitchResult.NoOverlap, "ambiguous periodic overlap");
            }
            Check(ScrollStitcher.FitsLimits(800, 30000, 511), "limit boundary");
            Check(!ScrollStitcher.FitsLimits(801, 30000, 0), "pixel limit");
            Check(!ScrollStitcher.FitsLimits(80, 30001, 0), "height limit");
            Check(!ScrollStitcher.FitsLimits(80, 100, 512), "frame limit");
            Check(!ScrollStitcher.FitsLimits(Int32.MaxValue, 30000, 0), "overflow safety");
            var gate = new ScrollStartGate();
            var selected = new Rectangle(-500, 80, 400, 300);
            Check(!gate.Accept(selected, new Point(-300, 150)), "area click before Start must not capture");
            gate.Arm();
            Check(!gate.Accept(selected, new Point(200, 150)) && gate.Armed, "outside click must not start or retarget");
            Check(gate.Accept(selected, new Point(-300, 150)) && !gate.Armed, "Start followed by inside click begins once");
            Check(!gate.Accept(selected, new Point(-300, 150)), "second click cannot start again");
            gate.Arm(); gate.Cancel();
            Check(!gate.Accept(selected, new Point(-300, 150)), "cancel disarms the click gate");
            var detector = new ScrollEndDetector();
            Check(!detector.Observe(StitchResult.Added, false, null), "baseline is not the end");
            for (int i = 0; i < 5; i++)
                Check(!detector.Observe(StitchResult.Unchanged, false, null), "inactivity is not the end");
            Check(detector.UnchangedRequests == 0, "only requested scrolls count");
            for (int i = 0; i < 3; i++)
                Check(!detector.Observe(StitchResult.Unchanged, true, null), "unresponsive pane is not the end");
            Check(!detector.Observe(StitchResult.Added, true, false), "progress resets attempts");
            Check(!detector.Observe(StitchResult.Unchanged, true, null), "first end probe");
            Check(!detector.Observe(StitchResult.Unchanged, true, null), "second end probe");
            Check(detector.Observe(StitchResult.Unchanged, true, null), "third end probe");
            detector.ResetAttempts();
            Check(detector.UnchangedRequests == 0, "resume resets probes");
            Check(detector.Observe(StitchResult.Added, true, true), "native scrollbar at end");
            using (var page = TextPage(720, 2200))
            using (var stitcher = new ScrollStitcher())
            {
                Append(stitcher, page, 0, 600);
                Append(stitcher, page, 240, 600);
                using (var thumbnail = stitcher.RenderThumbnail(new Size(240, 400)))
                {
                    Check(thumbnail.Width <= 240 && thumbnail.Height <= 400, "bounded thumbnail");
                    Check(Math.Abs(thumbnail.Width / (double)thumbnail.Height - 720.0 / 840) < 0.01, "thumbnail aspect ratio");
                }
            }
            var screens = new[] { new Rectangle(-1920, 0, 1920, 1040), new Rectangle(0, 0, 1920, 1040) };
            var desktop = new Rectangle(-1920, 0, 3840, 1080);
            foreach (var area in new[] { new Rectangle(-1800, 50, 900, 700), new Rectangle(300, 200, 1000, 600), desktop })
            {
                var controls = ScrollCaptureForm.ControllerBounds(area, new Size(620, 78), screens, desktop);
                controls.Inflate(6, 6);
                Check(!controls.IntersectsWith(area), "controls must not contaminate image");
                var thumbnail = ScrollCaptureForm.ThumbnailBounds(area, screens);
                Check(thumbnail.IsEmpty || !thumbnail.IntersectsWith(area), "thumbnail must not contaminate image");
            }
            Strings.SetLocale("zh-CN");
            Check(Strings.Get("Scroll") == "滚动截图", "Chinese locale");
            Check(Strings.Get("ScrollBottom") == "正在补全选区下方的页面底部…", "Chinese final-pass message");
            Strings.SetLocale("en");
            Check(Strings.Get("Scroll") == "Scrolling capture", "English locale");
            Check(Strings.Get("ScrollBottom") == "Capturing the final rows below your selection...", "English final-pass message");
            Console.WriteLine("PASS: complete status messages at 100/125/150/200% scaling, link-hover interference and pointer parking/restoration, partial-selection bottom completion and resume, start-then-click gating, selected-width preservation, fixed header/footer stitching, pixel-exact noise/text joins, duplicates, gaps, upward scroll, recovery, memory bounds, end detection, thumbnails, negative monitors and locales.");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }

    [DllImport("user32.dll")] private static extern bool SetProcessDPIAware();
}

internal static class ScrollCaptureFixture
{
    [STAThread]
    private static int Main() { return ScrollCaptureTests.Main(new[] { "--fixture" }); }
}

internal static class ChromeScrollFixture
{
    [DllImport("user32.dll")] private static extern bool SetProcessDPIAware();
    [STAThread]
    private static void Main()
    {
        SetProcessDPIAware();
        Strings.SetLocale("en");
        // Computer-use click feedback is a separate on-screen overlay. Keep it
        // out of the baseline used for live Excel/Chrome verification.
        ScrollCaptureForm.InitialSettleMilliseconds = 20000;
        Application.EnableVisualStyles();
        string directory = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Application.ExecutablePath),
            "chrome-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
        System.IO.Directory.CreateDirectory(directory);
        int frameNumber = 0;
        ScrollCaptureForm.StateObserved = delegate(string state)
        {
            System.IO.File.AppendAllText(System.IO.Path.Combine(directory, "state.txt"),
                DateTime.Now.ToString("HH:mm:ss.fff") + " " + state + Environment.NewLine);
        };
        ScrollCaptureForm.FrameObserved = delegate(ScrollFrame frame, StitchResult result)
        {
            string name = (++frameNumber).ToString("D3") + "-" + result;
            frame.Image.Save(System.IO.Path.Combine(directory, name + ".png"), ImageFormat.Png);
            ScrollCaptureForm.StateObserved(name + " content=" + frame.Content);
        };
        Application.Run(new ScreenToolForm("watermark") { ShowInTaskbar = true });
    }
}
