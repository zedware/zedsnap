using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;
using System.Windows.Forms;

namespace ZedSnap
{
    internal static class ScrollNative
    {
        internal delegate bool EnumWindow(IntPtr window, IntPtr parameter);
        [StructLayout(LayoutKind.Sequential)]
        internal struct NativeRect
        {
            internal int Left, Top, Right, Bottom;
            internal Rectangle Rectangle { get { return Rectangle.FromLTRB(Left, Top, Right, Bottom); } }
        }
        [StructLayout(LayoutKind.Sequential)]
        internal struct ScrollInfo
        {
            internal uint Size, Mask;
            internal int Min, Max;
            internal uint Page;
            internal int Position, TrackPosition;
        }
        [StructLayout(LayoutKind.Sequential)]
        internal struct ScrollBarInfo
        {
            internal uint Size;
            internal NativeRect Bounds;
            internal int LineButton, ThumbTop, ThumbBottom, Reserved;
            internal uint State, TopState, PageUpState, ThumbState, PageDownState, BottomState;
        }
        [DllImport("user32.dll")] internal static extern bool EnumWindows(EnumWindow callback, IntPtr parameter);
        [DllImport("user32.dll")] internal static extern bool EnumChildWindows(IntPtr parent, EnumWindow callback, IntPtr parameter);
        [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] internal static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        [DllImport("user32.dll")] internal static extern bool GetWindowRect(IntPtr window, out NativeRect rect);
        [DllImport("user32.dll")] internal static extern bool GetClientRect(IntPtr window, out NativeRect rect);
        [DllImport("user32.dll")] internal static extern bool ClientToScreen(IntPtr window, ref Point point);
        [DllImport("user32.dll")] internal static extern IntPtr WindowFromPoint(Point point);
        [DllImport("user32.dll")] internal static extern IntPtr GetAncestor(IntPtr window, uint flags);
        [DllImport("user32.dll")] internal static extern IntPtr GetParent(IntPtr window);
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] internal static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] internal static extern bool GetScrollInfo(IntPtr window, int bar, ref ScrollInfo info);
        [DllImport("user32.dll")] internal static extern bool GetScrollBarInfo(IntPtr window, int objectId, ref ScrollBarInfo info);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        internal static extern int GetClassName(IntPtr window, StringBuilder name, int count);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        internal static extern IntPtr SendMessageTimeout(IntPtr window, uint message, IntPtr wParam,
            IntPtr lParam, uint flags, uint timeout, out UIntPtr result);
        [DllImport("user32.dll")] internal static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
        [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr window, int id);

        internal static Rectangle ClientArea(IntPtr window)
        {
            NativeRect rect;
            var origin = Point.Empty;
            if (!GetClientRect(window, out rect) || !ClientToScreen(window, ref origin)) return Rectangle.Empty;
            return new Rectangle(origin, rect.Rectangle.Size);
        }

        internal static string ClassName(IntPtr window)
        {
            var name = new StringBuilder(256);
            return GetClassName(window, name, name.Capacity) > 0 ? name.ToString() : String.Empty;
        }

        internal static ScrollInfo? VerticalScroll(IntPtr window)
        {
            var info = new ScrollInfo { Size = (uint)Marshal.SizeOf(typeof(ScrollInfo)), Mask = 7 };
            return GetScrollInfo(window, 1, ref info) && (long)info.Max - info.Min + 1 > info.Page
                ? (ScrollInfo?)info : null;
        }

        internal static bool SendVerticalLine(IntPtr window)
        {
            UIntPtr result;
            return SendMessageTimeout(window, 0x115, new IntPtr(1), IntPtr.Zero,
                0x23, 200, out result) != IntPtr.Zero;
        }

        internal static IntPtr RootAt(Point point) { return GetAncestor(WindowFromPoint(point), 2); }

        internal static bool VerticalScrollBar(IntPtr window, out ScrollBarInfo info)
        {
            info = new ScrollBarInfo { Size = (uint)Marshal.SizeOf(typeof(ScrollBarInfo)) };
            if (!IsWindowVisible(window)) return false;
            if (GetScrollBarInfo(window, -5, ref info) && (info.State & 0x18000) == 0) return true;
            // OBJID_CLIENT can synchronously message custom controls. Only ask
            // known system scrollbar classes, never arbitrary browser/Office UI.
            var className = ClassName(window);
            if (!className.Equals("ScrollBar", StringComparison.OrdinalIgnoreCase) &&
                !className.StartsWith("WindowsForms10.SCROLLBAR.", StringComparison.OrdinalIgnoreCase)) return false;
            info = new ScrollBarInfo { Size = (uint)Marshal.SizeOf(typeof(ScrollBarInfo)) };
            return GetScrollBarInfo(window, -4, ref info) && (info.State & 0x18000) == 0;
        }

        internal static Bitmap Grab(Rectangle area)
        {
            var image = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppArgb);
            try
            {
                using (var graphics = Graphics.FromImage(image))
                    graphics.CopyFromScreen(area.Location, Point.Empty, area.Size, CopyPixelOperation.SourceCopy);
                return image;
            }
            catch { image.Dispose(); throw; }
        }
    }

    // Excel exposes its sheet scrollbar as a windowless UI Automation tree.
    // The bottommost invokable button of a vertical ScrollBar is the line-down
    // action in every locale; choosing by role and geometry avoids translated
    // names such as "Down one row" / "下移行".
    internal sealed class ExcelAutomationScroller
    {
        private readonly IntPtr root;
        private readonly Rectangle viewport;
        private AutomationElement lineDown;
        internal string LastDetails { get; private set; }

        internal ExcelAutomationScroller(IntPtr rootWindow, Rectangle targetViewport)
        {
            root = rootWindow;
            viewport = targetViewport;
        }

        internal bool ScrollDown()
        {
            try
            {
                if (lineDown == null) lineDown = FindLineDown();
                object pattern;
                if (lineDown == null || !lineDown.Current.IsEnabled ||
                    lineDown.Current.IsOffscreen ||
                    !lineDown.TryGetCurrentPattern(InvokePattern.Pattern, out pattern)) return false;
                LastDetails = "bounds=" + lineDown.Current.BoundingRectangle;
                ((InvokePattern)pattern).Invoke();
                return true;
            }
            catch (ElementNotAvailableException) { lineDown = null; return false; }
            catch (InvalidOperationException) { lineDown = null; return false; }
            catch (COMException) { lineDown = null; return false; }
        }

        private AutomationElement FindLineDown()
        {
            var rootElement = AutomationElement.FromHandle(root);
            var bars = rootElement.FindAll(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ScrollBar));
            AutomationElement best = null;
            double bestOverlap = -1, bestDistance = Double.MaxValue, bestBottom = Double.MinValue;
            for (int index = 0; index < bars.Count; index++)
            {
                var bar = bars[index];
                var bounds = bar.Current.BoundingRectangle;
                if (bar.Current.IsOffscreen || bounds.IsEmpty || bounds.Height < 40 ||
                    bounds.Height < bounds.Width * 2 ||
                    bar.Current.Orientation != OrientationType.Vertical) continue;
                var buttons = bar.FindAll(TreeScope.Descendants,
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button));
                AutomationElement bottomButton = null;
                double bottom = Double.MinValue;
                for (int buttonIndex = 0; buttonIndex < buttons.Count; buttonIndex++)
                {
                    object invoke;
                    var button = buttons[buttonIndex];
                    var buttonBounds = button.Current.BoundingRectangle;
                    if (button.Current.IsOffscreen || buttonBounds.IsEmpty ||
                        buttonBounds.Top < bounds.Top + bounds.Height / 2 ||
                        buttonBounds.Left < bounds.Left - 1 || buttonBounds.Right > bounds.Right + 1 ||
                        buttonBounds.Bottom > bounds.Bottom + 1 ||
                        !button.TryGetCurrentPattern(InvokePattern.Pattern, out invoke) ||
                        buttonBounds.Bottom <= bottom) continue;
                    bottom = buttonBounds.Bottom;
                    bottomButton = button;
                }
                if (bottomButton == null) continue;
                double overlap = Math.Max(0, Math.Min(bounds.Bottom, viewport.Bottom) -
                    Math.Max(bounds.Top, viewport.Top));
                double distance = Math.Abs((bounds.Left + bounds.Right) / 2.0 - viewport.Right);
                if (overlap < Math.Min(bounds.Height, viewport.Height) / 2 ||
                    distance > Math.Max(80, viewport.Width / 10.0)) continue;
                if (overlap > bestOverlap || overlap == bestOverlap &&
                    (distance < bestDistance || distance == bestDistance && bottom > bestBottom))
                {
                    best = bottomButton;
                    bestOverlap = overlap;
                    bestDistance = distance;
                    bestBottom = bottom;
                }
            }
            return best;
        }
    }

    internal sealed class ScrollTarget
    {
        internal IntPtr Root, Pane;
        internal Rectangle WindowBounds, Area, Viewport;
        internal Rectangle MatchArea { get { return ContentArea(Area); } }
        internal Point WheelPoint;
        private bool excelAutomationEnabled, nativeLineEnabled;
        private string lastScrollMethod = "wheel";
        private ExcelAutomationScroller excelScroller;
        internal bool NativeLineEnabled { get { return nativeLineEnabled; } }
        internal bool ExcelAutomationEnabled { get { return excelAutomationEnabled; } }
        internal string LastScrollMethod { get { return lastScrollMethod; } }
        internal string LastScrollDetails { get { return excelScroller == null ? String.Empty : excelScroller.LastDetails; } }

        internal Rectangle ContentArea(Rectangle sampleArea)
        {
            var part = Rectangle.Intersect(sampleArea, Viewport);
            part.Offset(-sampleArea.Left, -sampleArea.Top);
            return part;
        }

        internal static Rectangle BottomCaptureArea(Rectangle selection, Rectangle viewport)
        {
            if (selection.Bottom >= viewport.Bottom || !selection.IntersectsWith(viewport)) return selection;
            return Rectangle.FromLTRB(selection.Left, selection.Top, selection.Right, viewport.Bottom);
        }

        internal static ScrollTarget FromWindow(IntPtr window, Point point)
        {
            ScrollNative.NativeRect bounds;
            if (!ScrollNative.GetWindowRect(window, out bounds)) return null;
            var rootClient = ScrollNative.ClientArea(window);
            if (!rootClient.Contains(point)) point = new Point(rootClient.Left + rootClient.Width / 2, rootClient.Top + rootClient.Height / 2);
            IntPtr pane = window;
            Rectangle area = rootClient;
            bool hasScroll = ScrollNative.VerticalScroll(window).HasValue;
            ScrollNative.EnumChildWindows(window, delegate(IntPtr child, IntPtr unused)
            {
                if (!ScrollNative.IsWindowVisible(child)) return true;
                var client = ClippedClient(child, window);
                if (client.Width < 80 || client.Height < 100 || !client.Contains(point)) return true;
                bool childScroll = ScrollNative.VerticalScroll(child).HasValue;
                if ((!hasScroll || childScroll) && (childScroll && !hasScroll ||
                    (long)client.Width * client.Height < (long)area.Width * area.Height))
                {
                    pane = child; area = client; hasScroll = childScroll;
                }
                return true;
            }, IntPtr.Zero);
            if (!hasScroll)
            {
                // Custom/windowless panes often expose no Win32 scroll range.
                // WM_MOUSEWHEEL travels from the addressed child up its parent
                // chain, not from the top-level window down to the clicked pane.
                // Preserve native-scroll discovery when it exists, otherwise
                // address the actual visible child under the deliberate click.
                var hit = ScrollNative.WindowFromPoint(point);
                if (hit != IntPtr.Zero && hit != window && ScrollNative.GetAncestor(hit, 2) == window)
                {
                    var hitArea = ClippedClient(hit, window);
                    if (hitArea.Width >= 80 && hitArea.Height >= 100 && hitArea.Contains(point))
                    {
                        pane = hit;
                        area = hitArea;
                    }
                }
            }
            area = Rectangle.Intersect(area, SystemInformation.VirtualScreen);
            if (area.Width < 80 || area.Height < 100 || !ScrollStitcher.FitsLimits(area.Width, area.Height, 0)) return null;
            var className = ScrollNative.ClassName(pane);
            bool excel = className.StartsWith("EXCEL", StringComparison.OrdinalIgnoreCase);
            return new ScrollTarget { Root = window, Pane = pane, Area = area, Viewport = area, WindowBounds = bounds.Rectangle,
                WheelPoint = new Point(area.Left + area.Width / 2, area.Top + area.Height / 2),
                excelAutomationEnabled = excel,
                excelScroller = excel ? new ExcelAutomationScroller(window, area) : null,
                nativeLineEnabled = ScrollNative.VerticalScroll(pane).HasValue };
        }

        internal static ScrollTarget FromSelection(Rectangle selection, Point clicked)
        {
            if (!selection.Contains(clicked)) return null;
            IntPtr root = ScrollNative.RootAt(clicked);
            if (root == IntPtr.Zero) return null;
            var result = FromWindow(root, clicked);
            if (result == null || !result.WindowBounds.Contains(selection) || !result.Viewport.Contains(clicked)) return null;
            var content = Rectangle.Intersect(selection, result.Viewport);
            if (content.Width < 80 || content.Height < 100) return null;
            result.Area = selection; // The user's rectangle is never replaced by the window bounds.
            result.WheelPoint = clicked;
            return result;
        }

        private static Rectangle ClippedClient(IntPtr child, IntPtr root)
        {
            var area = ScrollNative.ClientArea(child);
            IntPtr parent = ScrollNative.GetParent(child);
            for (int depth = 0; depth < 64 && parent != IntPtr.Zero; depth++)
            {
                area = Rectangle.Intersect(area, ScrollNative.ClientArea(parent));
                if (parent == root) break;
                parent = ScrollNative.GetParent(parent);
            }
            return area;
        }

        internal bool IsVisible()
        {
            return IsVisible(Area);
        }

        internal bool IsVisible(Rectangle sampleArea)
        {
            ScrollNative.NativeRect current;
            if (ScrollNative.GetForegroundWindow() != Root || ScrollNative.IsIconic(Root) ||
                !ScrollNative.GetWindowRect(Root, out current) || current.Rectangle != WindowBounds ||
                Rectangle.Intersect(Pane == Root ? ScrollNative.ClientArea(Root) : ClippedClient(Pane, Root),
                    SystemInformation.VirtualScreen) != Viewport || !WindowBounds.Contains(sampleArea) ||
                !SystemInformation.VirtualScreen.Contains(sampleArea)) return false;
            for (int row = 0; row < 3; row++)
                for (int column = 0; column < 3; column++)
                    if (ScrollNative.RootAt(new Point(sampleArea.Left + 2 + column * (sampleArea.Width - 5) / 2,
                        sampleArea.Top + 2 + row * (sampleArea.Height - 5) / 2)) != Root) return false;
            return true;
        }

        internal bool? AtBottom()
        {
            var info = ScrollNative.VerticalScroll(Pane);
            if (!info.HasValue) return null;
            return info.Value.Position >= (long)info.Value.Max - Math.Max(0, (long)info.Value.Page - 1);
        }

        internal bool TryScrollBarPoint(out Point point)
        {
            Point candidate = Point.Empty;
            bool found = false;
            ScrollNative.EnumWindow inspect = delegate(IntPtr window, IntPtr unused)
            {
                ScrollNative.ScrollBarInfo info;
                if (!ScrollNative.VerticalScrollBar(window, out info) ||
                    !ScrollPointerParking.TryScrollBarPoint(Viewport, info, out candidate)) return true;
                // A toolbar, overlay, another app, or a clipped parent may cover
                // reported geometry. Check the actual window under this point.
                var hit = ScrollNative.WindowFromPoint(candidate);
                if (hit != window || ScrollNative.RootAt(candidate) != Root ||
                    !Screen.FromPoint(candidate).Bounds.Contains(candidate)) return true;
                found = true;
                return false;
            };
            inspect(Pane, IntPtr.Zero);
            if (!found && Pane != Root) inspect(Root, IntPtr.Zero);
            if (!found)
            {
                // Office and other native panes can use sibling scrollbar controls.
                int remaining = 256;
                ScrollNative.EnumChildWindows(Root, delegate(IntPtr child, IntPtr unused)
                {
                    return --remaining >= 0 && inspect(child, unused);
                }, IntPtr.Zero);
            }
            point = candidate;
            return found;
        }

        internal bool ScrollDown(int wheelDelta)
        {
            if (wheelDelta < 1 || wheelDelta > ScrollStepController.WheelNotch)
                throw new ArgumentOutOfRangeException("wheelDelta");
            if (!IsVisible()) return false;
            UIntPtr result;
            if (excelAutomationEnabled)
            {
                lastScrollMethod = "excel-uia-line";
                if (excelScroller.ScrollDown()) return true;
                excelAutomationEnabled = false;
            }
            if (nativeLineEnabled)
            {
                lastScrollMethod = "native-line";
                // Standard/native spreadsheet panes can quantize wheel input
                // into a jump larger than the selected overlap. Ask for one
                // logical line first, but verify movement from the next frame.
                if (ScrollNative.SendVerticalLine(Pane)) return true;
                nativeLineEnabled = false;
            }
            lastScrollMethod = "wheel";
            // Address only the chosen pane, using the original selection click
            // even while the pointer is parked over a scrollbar/toolbar. Never inject
            // global wheel input. DefWindowProc handles parent propagation.
            int coordinates = (WheelPoint.X & 0xffff) | ((WheelPoint.Y & 0xffff) << 16);
            return ScrollNative.SendMessageTimeout(Pane, 0x20a, new IntPtr(-wheelDelta << 16),
                new IntPtr(coordinates), 0x23, 200, out result) != IntPtr.Zero;
        }

        internal void ObserveScrollResult(StitchResult result)
        {
            // SendMessage success proves delivery, not movement. An ignored
            // native request must fall back to the measured wheel path rather
            // than loop forever or be misreported as document end.
            if (ShouldDisableSemanticLine(lastScrollMethod != "wheel", result, AtBottom()))
            {
                if (lastScrollMethod == "excel-uia-line") excelAutomationEnabled = false;
                nativeLineEnabled = false;
            }
        }

        internal static bool ShouldDisableSemanticLine(bool lastSemanticLine, StitchResult result, bool? atBottom)
        {
            return lastSemanticLine && result == StitchResult.Unchanged && atBottom != true;
        }
    }


    // Keep link hover effects out of the captured page without weakening image
    // matching. Never keep repositioning the pointer or undo a user's movement.
    internal sealed class ScrollPointerParking
    {
        private readonly Func<Point> read;
        private readonly Func<Point, bool> move;
        private Point original, parked;
        private bool ownsPosition;

        internal ScrollPointerParking(Func<Point> readPosition, Func<Point, bool> movePosition)
        {
            read = readPosition; move = movePosition;
        }

        internal static bool TryScrollBarPoint(Rectangle viewport, ScrollNative.ScrollBarInfo info, out Point point)
        {
            point = Point.Empty;
            var bar = info.Bounds.Rectangle;
            if ((info.State & 0x18000) != 0 || bar.Width < 4 || bar.Height <= bar.Width || viewport.IsEmpty) return false;
            int overlap = Math.Min(bar.Bottom, viewport.Bottom) - Math.Max(bar.Top, viewport.Top);
            if (overlap < Math.Min(bar.Height, viewport.Height) / 2 || overlap <= 0) return false;
            int x = bar.Left + bar.Width / 2;
            // Do not park on a different pane's interior scrollbar or guess that
            // the rightmost content pixels must be a scrollbar (web overlays).
            int distance = Math.Min(Math.Abs(x - viewport.Left), Math.Abs(x - viewport.Right));
            if (distance > bar.Width * 2 + 8) return false;
            int inset = Math.Max(1, Math.Min(bar.Width / 2, bar.Height / 2));
            point = new Point(x, bar.Top + inset);
            return !viewport.Contains(point);
        }

        internal static bool TryPoint(Rectangle capture, Rectangle toolbar, Rectangle[] screens, out Point point)
        {
            point = Point.Empty;
            if (toolbar.Width < 20 || toolbar.Height < 40 || toolbar.IntersectsWith(Rectangle.Inflate(capture, 8, 8)))
                return false;
            foreach (var screen in screens)
                if (screen.Contains(toolbar))
                {
                    // Non-action grip area, away from buttons and tooltip text.
                    point = new Point(toolbar.Left + 10, toolbar.Top + toolbar.Height / 2);
                    return true;
                }
            return false;
        }

        internal bool Park(Point destination)
        {
            if (ownsPosition) return false;
            original = read();
            if (!move(destination)) return false;
            parked = read(); // ClipCursor may constrain the requested position.
            ownsPosition = parked != original;
            if (parked == destination) return true;
            Restore(true);
            return false;
        }

        internal void Restore(bool sameForeground)
        {
            bool restore = ownsPosition && sameForeground && read() == parked;
            ownsPosition = false;
            if (restore) move(original);
        }
    }


    internal class ScrollFloatingForm : Form
    {
        internal ScrollFloatingForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Color.White;
            DoubleBuffered = true;
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get { var value = base.CreateParams; value.ExStyle |= 0x08000000; if (!ShowInTaskbar) value.ExStyle |= 0x80; return value; }
        }
        protected override void WndProc(ref Message message)
        {
            if (message.Msg == 0x21) { message.Result = new IntPtr(3); return; }
            base.WndProc(ref message);
        }
    }

    internal sealed class ScrollOutline : ScrollFloatingForm
    {
        internal ScrollOutline(Rectangle area)
        {
            Bounds = Rectangle.Inflate(area, 3, 3);
            var border = new Region(ClientRectangle);
            border.Exclude(new Rectangle(3, 3, area.Width, area.Height));
            Region = border;
            BackColor = Color.FromArgb(22, 129, 255);
        }
    }

    // Intercept one deliberate click without opening a link/button underneath.
    // The shield is removed after mouse-up, before resolving the real window.
    internal sealed class ScrollClickShield : ScrollFloatingForm
    {
        internal event Action<Point> AreaClicked;
        private bool pressed;
        internal ScrollClickShield(Rectangle area)
        {
            Bounds = area;
            Text = Strings.Get("ScrollArm");
            BackColor = Color.Black;
            Opacity = 0.01;
            Cursor = Cursors.Hand;
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left) { pressed = true; Capture = true; }
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            bool accept = pressed && e.Button == MouseButtons.Left && ClientRectangle.Contains(e.Location);
            pressed = false; Capture = false;
            if (!accept) return;
            var clicked = PointToScreen(e.Location);
            Hide();
            if (AreaClicked != null) AreaClicked(clicked);
        }
    }

    internal sealed class ScrollStartGate
    {
        internal bool Armed { get; private set; }
        internal void Arm() { Armed = true; }
        internal void Cancel() { Armed = false; }
        internal bool Accept(Rectangle selection, Point clicked)
        {
            if (!Armed || !selection.Contains(clicked)) return false;
            Armed = false;
            return true;
        }
    }

    // Wheel units are not pixels. Start with a fine probe, then use accepted
    // image displacement to aim for half the matching height. Some apps retain
    // fractional wheel input until a full notch; an unchanged fraction must not
    // be mistaken for an unresponsive pane or the bottom of a document.
    internal sealed class ScrollStepController
    {
        internal const int WheelNotch = 120;
        private int nextDelta = 1, unitsSinceMovement, unitsSinceProbe, lastDelta;
        private readonly Queue<double> recentRates = new Queue<double>();
        private int measuredPixels;
        internal bool Calibrating { get; private set; }
        internal double PixelsPerWheelUnit { get; private set; }

        internal ScrollStepController() { Reset(); }

        internal void Reset()
        {
            nextDelta = 1;
            unitsSinceMovement = unitsSinceProbe = lastDelta = 0;
            recentRates.Clear();
            measuredPixels = 0;
            PixelsPerWheelUnit = 0;
            Calibrating = true;
        }

        internal int Request()
        {
            lastDelta = Math.Min(nextDelta, WheelNotch - unitsSinceProbe);
            unitsSinceMovement += lastDelta;
            unitsSinceProbe += lastDelta;
            return lastDelta;
        }

        // Return whether this observation counts as a complete end probe.
        internal bool Observe(StitchResult result, bool requested, int pixels, int height)
        {
            if (!requested) return false;
            if (result == StitchResult.Added && pixels > 0)
            {
                // Deliberately use half of the previous calculated target. This
                // trades throughput for a larger overlap on variable-height rows.
                int target = Math.Max(1, Math.Min(height / 4, ScrollStitcher.MaximumShift(height) / 2));
                // Use the highest of four recent measured rates, allowing one
                // pixel for rounding. Averaging can underestimate a tall next row.
                // Include ALL accumulated input, not only the last wheel event.
                recentRates.Enqueue((pixels + 1.0) / unitsSinceMovement);
                if (recentRates.Count > 4) recentRates.Dequeue();
                PixelsPerWheelUnit = 0;
                foreach (double rate in recentRates)
                    PixelsPerWheelUnit = Math.Max(PixelsPerWheelUnit, rate);
                measuredPixels += pixels;
                int estimate = (int)Math.Min(WheelNotch, Math.Floor(target / PixelsPerWheelUnit));
                // Tiny matches do not justify acceleration. Gather several
                // measurements first, then limit increases to 25% per movement.
                // A shrinking overlap reduces the request immediately.
                int increase = recentRates.Count >= 3 && measuredPixels >= 24
                    ? Math.Max(1, unitsSinceMovement / 4) : 1;
                int growthLimit = Math.Min(WheelNotch, unitsSinceMovement + increase);
                nextDelta = Math.Max(1, Math.Min(growthLimit, estimate));
                unitsSinceMovement = unitsSinceProbe = 0;
                Calibrating = false;
                return true;
            }
            if (result != StitchResult.Unchanged) return false;
            // No movement is not a speed measurement. Probe gradually; never
            // switch straight to 120 just because a whole notch was ignored.
            nextDelta = Math.Min(WheelNotch, nextDelta + Math.Max(1, nextDelta / 4));
            if (unitsSinceProbe < WheelNotch) return false;
            unitsSinceProbe = 0;
            return true;
        }
    }

    // End detection is based on actual requested scrolls, never on user inactivity.
    internal sealed class ScrollEndDetector
    {
        internal int UnchangedRequests { get; private set; }
        internal bool HasAdvanced { get; private set; }
        internal void ResetAttempts() { UnchangedRequests = 0; }
        internal bool Observe(StitchResult result, bool requested, bool? atBottom)
        {
            if (result == StitchResult.Added && requested) HasAdvanced = true;
            if (result == StitchResult.Added) UnchangedRequests = 0;
            else if (result == StitchResult.Unchanged && requested) UnchangedRequests++;
            return atBottom == true || (atBottom == null && HasAdvanced && UnchangedRequests >= 3);
        }
    }

    internal sealed class ScrollCaptureForm : ScrollFloatingForm
    {
        internal bool SavedToFile { get; private set; }

        internal static Action<ScrollFrame, StitchResult> FrameObserved { get; set; }
        internal static Action<string> StateObserved { get; set; }
        private ScrollTarget target;
        private readonly Rectangle area;
        private ScrollClickShield clickShield;
        private readonly ScrollStartGate startGate = new ScrollStartGate();
        private readonly Rectangle desktopBounds = SystemInformation.VirtualScreen;
        private readonly ScrollStitcher stitcher = new ScrollStitcher();
        private readonly ScrollEndDetector endDetector = new ScrollEndDetector();
        private readonly ScrollStepController scrollStep = new ScrollStepController();
        private readonly ScrollPointerParking pointer = new ScrollPointerParking(
            delegate { return Control.MousePosition; }, delegate(Point point) { return ScrollNative.SetCursorPos(point.X, point.Y); });
        private readonly Timer timer = new Timer();
        private readonly ToolTip tips = new ToolTip();
        private readonly Label status = new Label();
        private readonly Font hintFont;
        private readonly Button start = new Button();
        private readonly ToolbarButton save, preview, done;
        private readonly ScrollFloatingForm thumbnail = new ScrollFloatingForm();
        private readonly PictureBox thumbnailImage = new PictureBox();
        private readonly Label dimensions = new Label();
        private readonly ScrollOutline outline;
        private readonly Rectangle outsideBounds;
        private readonly bool outsideAvailable;
        private readonly Rectangle maximumThumbnailBounds;
        private ScrollFrameSignature pending;
        private int stableTicks;
        private bool running, settling, wheelPending, started, limited, closing;
        private bool capturingBottom, restoreOutline, restoreThumbnail;
        private Rectangle bottomArea, bottomControllerBounds;
        private DateTime notBefore, settleDeadline, unchangedNotBefore;
        private int outputRequest;
        private readonly List<int> hotkeys = new List<int>();
        private Point dragStart, dragOrigin;
        internal string Warning { get; private set; }
        internal static int InitialSettleMilliseconds = 320;

        internal ScrollCaptureForm(Rectangle selectedArea)
        {
            area = selectedArea;
            Text = Strings.Get("Scroll");
            Size = new Size(420, 76);
            status.SetBounds(10, 4, Width - 20, 24);
            status.AutoEllipsis = false;
            status.UseMnemonic = false;
            string language = System.Threading.Thread.CurrentThread.CurrentUICulture.TwoLetterISOLanguageName;
            string family = language == "ja" ? "Meiryo UI" : "Segoe UI";
            if (language == "zh")
                family = System.Threading.Thread.CurrentThread.CurrentUICulture.TextInfo.ANSICodePage == 950
                    ? "Microsoft JhengHei UI" : "Microsoft YaHei UI";
            hintFont = new Font(family, 9f, FontStyle.Regular, GraphicsUnit.Point);
            status.Font = hintFont;
            status.Text = Strings.ScrollHint("ScrollSelected");
            tips.SetToolTip(status, Strings.Get("ScrollSelected"));
            var bar = new FlowLayoutPanel { Location = new Point(4, 32), Size = new Size(412, 40),
                WrapContents = false, Padding = new Padding(4, 2, 4, 2), BackColor = Color.White };
            var grip = new ToolbarGrip();
            grip.MouseDown += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                dragStart = Control.MousePosition; dragOrigin = Location; grip.Capture = true;
            };
            grip.MouseMove += delegate
            {
                if (!grip.Capture) return;
                var point = Control.MousePosition;
                var proposed = new Rectangle(dragOrigin.X + point.X - dragStart.X,
                    dragOrigin.Y + point.Y - dragStart.Y, Width, Height);
                bool onScreen = false;
                foreach (var screen in Screen.AllScreens)
                    if (screen.WorkingArea.Contains(proposed)) onScreen = true;
                if (onScreen && !proposed.IntersectsWith(Rectangle.Inflate(area, 6, 6)) &&
                    !proposed.IntersectsWith(thumbnail.Bounds)) Bounds = proposed;
            };
            grip.MouseUp += delegate { grip.Capture = false; };
            start.Size = new Size(190, 32);
            start.FlatStyle = FlatStyle.Flat;
            start.FlatAppearance.BorderSize = 0;
            start.BackColor = Color.FromArgb(232, 242, 250);
            start.ForeColor = Color.FromArgb(16, 120, 99);
            start.Text = "▶  " + Strings.Get("ScrollStart");
            start.Click += delegate { ToggleRunning(); };
            bar.Controls.Add(grip);
            bar.Controls.Add(start);
            bar.Controls.Add(new ToolbarSeparator());
            save = AddButton(bar, ToolbarIcon.Save, "Save", delegate { RequestOutput(1); });
            preview = AddButton(bar, ToolbarIcon.Preview, "ScrollPreviewAction", delegate { RequestOutput(2); });
            AddButton(bar, ToolbarIcon.Cancel, "Cancel", delegate { DialogResult = DialogResult.Cancel; Close(); });
            done = AddButton(bar, ToolbarIcon.Done, "Done", delegate { RequestOutput(3); });
            save.Enabled = preview.Enabled = done.Enabled = false;
            Controls.AddRange(new Control[] { status, bar });
            float uiScale;
            using (var graphics = CreateGraphics()) uiScale = Math.Max(1, graphics.DpiX / 96f);
            if (uiScale > 1) Scale(new SizeF(uiScale, uiScale));
            LayoutStatus(status, bar, Math.Max(4, (int)(8 * uiScale)));
            Width = Math.Max(Width, status.Right + status.Left);
            Height = bar.Bottom + Math.Max(4, (int)(4 * uiScale));
            using (var path = ToolbarButton.RoundedRectangle(ClientRectangle, 10)) Region = new Region(path);
            var areas = new List<Rectangle>();
            areas.Add(Screen.FromRectangle(area).WorkingArea);
            foreach (var screen in Screen.AllScreens)
                if (!areas.Contains(screen.WorkingArea)) areas.Add(screen.WorkingArea);
            outsideBounds = ControllerBounds(area, Size, areas.ToArray(), desktopBounds);
            outsideAvailable = desktopBounds.Contains(outsideBounds);
            Bounds = outsideAvailable ? outsideBounds : InsideControllerBounds();
            outline = new ScrollOutline(area);
            thumbnail.Text = Strings.Get("ScrollPreview");
            thumbnailImage.Dock = DockStyle.Fill;
            thumbnailImage.SizeMode = PictureBoxSizeMode.CenterImage;
            dimensions.Dock = DockStyle.Top;
            dimensions.Height = 22;
            dimensions.TextAlign = ContentAlignment.MiddleCenter;
            thumbnail.Controls.Add(thumbnailImage);
            thumbnail.Controls.Add(dimensions);
            thumbnail.Bounds = ThumbnailBounds(area, areas.ToArray(), (int)(240 * uiScale));
            if (thumbnail.Bounds.IntersectsWith(Bounds)) thumbnail.Bounds = Rectangle.Empty;
            maximumThumbnailBounds = thumbnail.Bounds;
            timer.Interval = 80;
            timer.Tick += Tick;
        }

        internal static void LayoutStatus(Label label, Control buttons, int gap)
        {
            // Measure after DPI scaling and reserve space once, before placement.
            // Status changes must not resize/move the toolbar over captured pixels.
            int width = label.Width;
            int height = label.Height;
            foreach (var key in new[] { "ScrollSelected", "ScrollArm", "ScrollTarget", "ScrollPaused",
                "ScrollRunning", "ScrollCalibrating", "ScrollLimit", "ScrollBottom", "ScrollWaiting", "ScrollMismatch",
                "ScrollEnd", "ScrollNoMovement", "ScrollStopped", "ScrollSendFailed", "ScrollHotkey" })
            {
                var measured = TextRenderer.MeasureText(Strings.ScrollHint(key), label.Font, Size.Empty,
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                width = Math.Max(width, measured.Width + gap);
                height = Math.Max(height, measured.Height + 4);
            }
            label.Size = new Size(width, height);
            buttons.Top = label.Bottom + gap;
        }

        private ToolbarButton AddButton(FlowLayoutPanel bar, ToolbarIcon icon, string key, Action action)
        {
            var button = new ToolbarButton(icon) { AccessibleName = Strings.Get(key) };
            tips.SetToolTip(button, Strings.Get(key));
            button.Click += delegate { action(); };
            bar.Controls.Add(button);
            return button;
        }

        internal static Rectangle ControllerBounds(Rectangle capture, Size size, Rectangle[] workAreas, Rectangle virtualScreen)
        {
            foreach (var work in workAreas)
            {
                int x = Math.Max(work.Left, Math.Min(work.Right - size.Width, capture.Right - size.Width));
                var candidates = new[] {
                    new Rectangle(x, capture.Bottom + 10, size.Width, size.Height),
                    new Rectangle(x, capture.Top - size.Height - 10, size.Width, size.Height),
                    new Rectangle(capture.Right + 10, work.Bottom - size.Height, size.Width, size.Height),
                    new Rectangle(capture.Left - size.Width - 10, work.Bottom - size.Height, size.Width, size.Height),
                    new Rectangle(work.Location, size)
                };
                foreach (var candidate in candidates)
                {
                    var padded = candidate; padded.Inflate(6, 6);
                    if (work.Contains(candidate) && !padded.IntersectsWith(capture)) return candidate;
                }
            }
            return new Rectangle(virtualScreen.Right + 20, 0, size.Width, size.Height);
        }

        internal static Rectangle ThumbnailBounds(Rectangle capture, Rectangle[] workAreas, int preferredWidth = 240)
        {
            foreach (var work in workAreas)
            {
                int rightSpace = work.Right - Math.Max(work.Left, capture.Right + 12);
                if (rightSpace >= 120) return new Rectangle(Math.Max(work.Left, capture.Right + 12), work.Top + 8,
                    Math.Min(preferredWidth, rightSpace - 8), Math.Max(100, work.Height - 16));
            }
            foreach (var work in workAreas)
            {
                int leftSpace = Math.Min(work.Right, capture.Left - 12) - work.Left;
                if (leftSpace >= 120) return new Rectangle(Math.Max(work.Left + 8, capture.Left - preferredWidth - 12), work.Top + 8,
                    Math.Min(preferredWidth, leftSpace - 8), Math.Max(100, work.Height - 16));
            }
            return Rectangle.Empty;
        }

        private Rectangle InsideControllerBounds()
        {
            var work = Screen.FromRectangle(area).WorkingArea;
            return new Rectangle(work.Left + Math.Max(0, (work.Width - Width) / 2), work.Bottom - Height - 8, Width, Height);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            int id = 1;
            foreach (var key in new[] { Keys.Enter, Keys.Escape, Keys.Space })
            {
                if (!ScrollNative.RegisterHotKey(Handle, id, 0x4000, (uint)key))
                {
                    MessageBox.Show(Strings.Get("ScrollHotkey"), Text);
                    DialogResult = DialogResult.Cancel; Close(); return;
                }
                hotkeys.Add(id++);
            }
            outline.Show(this);
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == 0x312)
            {
                int id = message.WParam.ToInt32();
                if (id == 1) RequestOutput(3);
                else if (id == 2) { DialogResult = DialogResult.Cancel; Close(); }
                else ToggleRunning();
                return;
            }
            base.WndProc(ref message);
        }

        private void ToggleRunning()
        {
            if (limited || outputRequest != 0) return;
            if (startGate.Armed) { StopWith("ScrollStopped", false); return; }
            if (running)
            {
                running = false;
                settling = true;
                start.Text = "▶  " + Strings.Get("ScrollContinue");
                return;
            }
            if (settling) return;
            startGate.Arm();
            start.Text = "▶  " + Strings.Get("ScrollArmed");
            SetStatus("ScrollArm");
            if (!outsideAvailable) Bounds = outsideBounds;
            clickShield = new ScrollClickShield(area);
            clickShield.ShowInTaskbar = ShowInTaskbar; // Test fixture can expose this one-click surface.
            clickShield.AreaClicked += BeginFromClick;
            clickShield.Show(this);
        }

        private void BeginFromClick(Point clicked)
        {
            if (closing || !startGate.Accept(area, clicked)) return;
            var selected = ScrollTarget.FromSelection(area, clicked);
            Disarm();
            if (selected == null || selected.Root == Handle ||
                (target != null && (target.Root != selected.Root || target.Pane != selected.Pane ||
                    target.MatchArea != selected.MatchArea || target.WindowBounds != selected.WindowBounds)))
            {
                StopWith("ScrollTarget", true);
                return;
            }
            target = selected;
            if (StateObserved != null) StateObserved("Target area=" + area + " viewport=" + target.Viewport + " content=" + target.MatchArea + " wheel=" + target.WheelPoint);
            ScrollNative.SetForegroundWindow(target.Root);
            // If controls must overlap a maximized pane, move them outside the
            // desktop while sampling; Space pauses and restores the toolbar.
            if (!outsideAvailable) Bounds = outsideBounds;
            if (!target.IsVisible()) { StopWith("ScrollPaused", true); return; }
            ParkPointer();
            if (stitcher.HasBottomTail)
            {
                stitcher.RemoveBottomTail();
                RefreshThumbnail();
            }
            started = running = true;
            Warning = null;
            wheelPending = false;
            endDetector.ResetAttempts();
            scrollStep.Reset();
            ResetPending();
            notBefore = DateTime.UtcNow.AddMilliseconds(Math.Max(0, InitialSettleMilliseconds));
            settleDeadline = notBefore.AddSeconds(5);
            start.Text = "Ⅱ  " + Strings.Get("ScrollPause");
            SetStatus("ScrollCalibrating");
            timer.Start();
        }

        private void ParkPointer()
        {
            // The captured click permits one move, never retrieving the pointer
            // after the user has moved it outside the selection.
            if (!area.Contains(Control.MousePosition)) return;
            Point parkingPoint;
            if (target.TryScrollBarPoint(out parkingPoint) && area.Contains(Control.MousePosition) &&
                ScrollNative.GetForegroundWindow() == target.Root && pointer.Park(parkingPoint))
            {
                if (StateObserved != null) StateObserved("Pointer parked on scrollbar: " + parkingPoint);
                return;
            }
            // Reserve space outside the eventual bottom pass as well. Otherwise
            // hiding a toolbar below a short selection would expose a link under
            // the parked pointer just as we capture the final rows.
            var completeArea = ScrollTarget.BottomCaptureArea(area, target.Viewport);
            var workAreas = new List<Rectangle>();
            workAreas.Add(Screen.FromRectangle(area).WorkingArea);
            foreach (var screen in Screen.AllScreens)
                if (!workAreas.Contains(screen.WorkingArea)) workAreas.Add(screen.WorkingArea);
            if (!ScrollPointerParking.TryPoint(completeArea, Bounds, workAreas.ToArray(), out parkingPoint))
            {
                var proposed = ControllerBounds(Rectangle.Inflate(completeArea, 8, 8), Size, workAreas.ToArray(), desktopBounds);
                if (!ScrollPointerParking.TryPoint(completeArea, proposed, workAreas.ToArray(), out parkingPoint) ||
                    (thumbnail.Visible && proposed.IntersectsWith(thumbnail.Bounds))) return;
                Bounds = proposed;
            }
            // Do not retrieve a newly moved pointer from another app/part of the
            // desktop. The captured click is the only permission to park it.
            if (area.Contains(Control.MousePosition) && pointer.Park(parkingPoint) && StateObserved != null)
                StateObserved("Pointer parked on toolbar: " + parkingPoint);
        }

        private void RestorePointer()
        {
            pointer.Restore(target != null && ScrollNative.GetForegroundWindow() == target.Root);
        }

        private void Disarm()
        {
            startGate.Cancel();
            if (clickShield != null)
            {
                clickShield.AreaClicked -= BeginFromClick;
                clickShield.Close(); clickShield.Dispose(); clickShield = null;
            }
        }

        private void SetStatus(string key)
        {
            if (StateObserved != null) StateObserved(key);
            status.Text = Strings.ScrollHint(key);
            tips.SetToolTip(status, Strings.Get(key));
        }

        private void StopWith(string key, bool warning)
        {
            running = settling = false;
            RestoreBottomControls();
            RestorePointer();
            Disarm();
            timer.Stop();
            ResetPending();
            wheelPending = false;
            Warning = warning ? Strings.Get(key) : null;
            SetStatus(key);
            start.Text = "▶  " + Strings.Get(started ? "ScrollContinue" : "ScrollStart");
            start.Enabled = !limited;
            if (!outsideAvailable) Bounds = InsideControllerBounds();
        }

        private bool BeginBottomPass()
        {
            bottomArea = ScrollTarget.BottomCaptureArea(area, target.Viewport);
            if (bottomArea == area || stitcher.HasBottomTail) return false;
            if (!ScrollStitcher.FitsLimits(stitcher.Width, stitcher.Height + bottomArea.Height - area.Height, stitcher.Count))
            {
                limited = true;
                StopWith("ScrollLimit", true);
                CompleteRequestedOutput();
                return true;
            }
            capturingBottom = settling = true;
            running = false;
            ResetPending();
            SetStatus("ScrollBottom");
            start.Enabled = false;
            bottomControllerBounds = Bounds;
            restoreOutline = outline.Visible;
            restoreThumbnail = thumbnail.Visible;
            // The original bottom border and toolbar lie INSIDE the expanded
            // frame. Move the owner instead of hiding it (which hides its owned
            // windows too), and restore everything after the final stable frame.
            outline.Hide();
            thumbnail.Hide();
            if (Bounds.IntersectsWith(bottomArea))
                Bounds = new Rectangle(desktopBounds.Right + 20, desktopBounds.Top, Width, Height);
            notBefore = DateTime.UtcNow.AddMilliseconds(320);
            settleDeadline = DateTime.UtcNow.AddSeconds(5);
            return true;
        }

        private void RestoreBottomControls()
        {
            if (!capturingBottom) return;
            capturingBottom = false;
            var foreground = ScrollNative.GetForegroundWindow();
            Bounds = bottomControllerBounds;
            if (restoreOutline) outline.Show(this);
            if (restoreThumbnail) thumbnail.Show(this);
            var active = ScrollNative.GetForegroundWindow();
            if (active == Handle || active == outline.Handle || active == thumbnail.Handle)
                ScrollNative.SetForegroundWindow(foreground);
        }

        private void ResetPending()
        {
            pending = null;
            stableTicks = 0;
        }

        internal static bool WaitForScrollResponse(StitchResult result, bool requested,
            DateTime now, DateTime unchangedDeadline)
        {
            // A new stable frame proves that a repaint occurred. An unchanged
            // one might just precede a delayed repaint: don't send another wheel
            // event or count an end probe until the response grace period ends.
            return requested && result == StitchResult.Unchanged && now < unchangedDeadline;
        }

        private void Tick(object sender, EventArgs e)
        {
            if (closing || (!running && !settling)) return;
            try
            {
                var sampleArea = capturingBottom ? bottomArea : area;
                if (!target.IsVisible(sampleArea) || desktopBounds != SystemInformation.VirtualScreen)
                { StopWith("ScrollPaused", true); CompleteRequestedOutput(); return; }
                if (DateTime.UtcNow < notBefore) return;
                if (DateTime.UtcNow > settleDeadline)
                { StopWith("ScrollWaiting", true); CompleteRequestedOutput(); return; }
                using (var frame = new ScrollFrame(ScrollNative.Grab(sampleArea), target.ContentArea(sampleArea)))
                {
                    if (pending == null || !pending.SameAs(frame))
                    {
                        ResetPending();
                        pending = new ScrollFrameSignature(frame);
                        return;
                    }
                    if (++stableTicks < 2) return;
                    int previousHeight = stitcher.Height;
                    var result = capturingBottom ? stitcher.AppendBottom(frame) : stitcher.Append(frame);
                    // Excel may hold an intermediate repaint for several timer ticks.
                    // Retry this frame without scrolling again before reporting a failed join.
                    if (result == StitchResult.NoOverlap && wheelPending &&
                        DateTime.UtcNow < unchangedNotBefore.AddMilliseconds(650)) return;
                    if (WaitForScrollResponse(result, wheelPending, DateTime.UtcNow, unchangedNotBefore)) return;
                    if (FrameObserved != null) FrameObserved(frame, result);
                    ResetPending();
                    if (result == StitchResult.NoOverlap)
                    { StopWith("ScrollMismatch", true); CompleteRequestedOutput(); return; }
                    if (result == StitchResult.Limit)
                    { limited = true; StopWith("ScrollLimit", true); CompleteRequestedOutput(); return; }
                    if (capturingBottom)
                    {
                        StopWith("ScrollEnd", false);
                        RefreshThumbnail();
                        CompleteRequestedOutput();
                        return;
                    }
                    if (result == StitchResult.Added) RefreshThumbnail();
                    target.ObserveScrollResult(result);
                    bool semanticLine = target.LastScrollMethod != "wheel";
                    bool calibrating = scrollStep.Calibrating;
                    // A semantic/native request is exactly one logical line;
                    // it is neither a fractional wheel unit nor a wheel-speed
                    // measurement. Keeping the wheel controller untouched also
                    // guarantees that any later fallback starts with its safe
                    // one-unit probe.
                    bool completeProbe = semanticLine ? wheelPending :
                        scrollStep.Observe(result, wheelPending,
                            stitcher.Height - previousHeight, frame.Content.Height);
                    if ((semanticLine && result == StitchResult.Added) ||
                        (calibrating && !scrollStep.Calibrating)) SetStatus("ScrollRunning");
                    bool ended = endDetector.Observe(result, completeProbe, target.AtBottom());
                    wheelPending = false;
                    if (ended)
                    {
                        if (BeginBottomPass()) return;
                        StopWith("ScrollEnd", false); CompleteRequestedOutput(); return;
                    }
                    if (endDetector.UnchangedRequests >= 3)
                    { StopWith("ScrollNoMovement", true); CompleteRequestedOutput(); return; }
                    if (!running)
                    { StopWith("ScrollStopped", false); CompleteRequestedOutput(); return; }
                    if (!target.IsVisible()) { StopWith("ScrollPaused", true); return; }
                    int delta = scrollStep.Request();
                    if (!target.ScrollDown(delta)) { StopWith("ScrollSendFailed", true); return; }
                    if (StateObserved != null) StateObserved("Scroll method=" + target.LastScrollMethod + " units=" + delta +
                        " matchHeight=" + frame.Content.Height + " pane=" + ScrollNative.ClassName(target.Pane) +
                        (target.LastScrollDetails.Length == 0 ? String.Empty : " detail=" + target.LastScrollDetails) +
                        " pixelsPerUnit=" + scrollStep.PixelsPerWheelUnit.ToString("F3", System.Globalization.CultureInfo.InvariantCulture));
                    wheelPending = true;
                    var sentAt = DateTime.UtcNow;
                    notBefore = sentAt.AddMilliseconds(80);
                    unchangedNotBefore = sentAt.AddMilliseconds(550);
                    settleDeadline = sentAt.AddSeconds(5);
                }
            }
            catch (Exception error)
            {
                StopWith("ScrollStopped", true);
                Warning = Strings.Error("CaptureFailed", error);
                status.Text = Warning;
                tips.SetToolTip(status, Warning);
            }
        }

        private void RefreshThumbnail()
        {
            save.Enabled = preview.Enabled = done.Enabled = true;
            if (maximumThumbnailBounds.IsEmpty || maximumThumbnailBounds.Width < 10 || maximumThumbnailBounds.Height < 30) return;
            // Pointer parking may have relocated the toolbar into this side.
            // Keep its controls reachable; Open preview remains available.
            if (maximumThumbnailBounds.IntersectsWith(Bounds)) { thumbnail.Hide(); return; }
            var image = stitcher.RenderThumbnail(new Size(maximumThumbnailBounds.Width - 8, maximumThumbnailBounds.Height - 30));
            var old = thumbnailImage.Image;
            thumbnailImage.Image = image;
            if (old != null) old.Dispose();
            thumbnail.Bounds = new Rectangle(maximumThumbnailBounds.Location, new Size(image.Width + 8, image.Height + 30));
            dimensions.Text = Strings.Format("ImageDimensions", stitcher.Width, stitcher.Height);
            if (!thumbnail.Visible)
            {
                var foreground = ScrollNative.GetForegroundWindow();
                thumbnail.Show(this);
                // WinForms may activate a newly shown owned form even with
                // WS_EX_NOACTIVATE. Restore only focus stolen by our own preview.
                if (ScrollNative.GetForegroundWindow() == thumbnail.Handle)
                    ScrollNative.SetForegroundWindow(foreground);
            }
        }

        private void RequestOutput(int request)
        {
            if (outputRequest != 0 || stitcher.Count == 0) return;
            if (startGate.Armed) StopWith("ScrollStopped", false);
            outputRequest = request;
            if (running || settling)
            {
                running = false; settling = true;
                start.Text = "▶  " + Strings.Get("ScrollContinue");
            }
            else CompleteRequestedOutput();
        }

        private void CompleteRequestedOutput()
        {
            int request = outputRequest;
            outputRequest = 0;
            if (request == 0 || stitcher.Count == 0) return;
            timer.Stop();
            ReleaseHotkeys();
            try
            {
                using (var image = stitcher.Render())
                {
                    if (request == 1)
                    {
                        if (ScrollImageOutput.Save(this, image))
                        {
                            SavedToFile = true;
                            DialogResult = DialogResult.Cancel;
                            Close();
                        }
                    }
                    else if (request == 2)
                    {
                        using (var dialog = new ScrollPreviewForm(image, Warning))
                            if (dialog.ShowDialog(this) == DialogResult.OK) { DialogResult = DialogResult.OK; Close(); }
                    }
                    else if (ScrollImageOutput.Copy(this, image)) { DialogResult = DialogResult.OK; Close(); }
                }
            }
            catch (Exception error)
            {
                Warning = Strings.Error("CaptureFailed", error);
                MessageBox.Show(this, Warning, Strings.Get("Scroll"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally { if (!closing) RestoreHotkeys(); }
        }

        private void ReleaseHotkeys()
        {
            foreach (int id in hotkeys) ScrollNative.UnregisterHotKey(Handle, id);
            hotkeys.Clear();
        }
        private void RestoreHotkeys()
        {
            int id = 1;
            foreach (var key in new[] { Keys.Enter, Keys.Escape, Keys.Space })
            {
                if (ScrollNative.RegisterHotKey(Handle, id, 0x4000, (uint)key)) hotkeys.Add(id);
                id++;
            }
            if (hotkeys.Count != 3) { Warning = Strings.Get("ScrollHotkey"); SetStatus("ScrollHotkey"); }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            closing = true;
            RestorePointer();
            Disarm();
            timer.Stop();
            ReleaseHotkeys();
            outline.Close();
            thumbnail.Close();
            base.OnFormClosed(e);
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                RestorePointer();
                Disarm();
                timer.Dispose(); tips.Dispose(); ResetPending(); stitcher.Dispose();
                if (thumbnailImage.Image != null) { thumbnailImage.Image.Dispose(); thumbnailImage.Image = null; }
                outline.Dispose(); thumbnail.Dispose();
                hintFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal static class ScrollImageOutput
    {
        internal static bool Save(Form owner, Bitmap image)
        {
            using (var dialog = new SaveFileDialog())
            {
                dialog.Filter = Strings.Get("ImageFilter");
                dialog.DefaultExt = "png";
                dialog.FileName = "ZedSnap_scroll_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png";
                if (dialog.ShowDialog(owner) != DialogResult.OK) return false;
                try
                {
                    string extension = System.IO.Path.GetExtension(dialog.FileName);
                    image.Save(dialog.FileName, String.Equals(extension, ".jpg", StringComparison.OrdinalIgnoreCase) ||
                        String.Equals(extension, ".jpeg", StringComparison.OrdinalIgnoreCase) ? ImageFormat.Jpeg : ImageFormat.Png);
                    return true;
                }
                catch (Exception error) { MessageBox.Show(owner, Strings.Error("SaveFailed", error), Strings.Get("Scroll")); }
                return false;
            }
        }

        internal static bool Copy(Form owner, Bitmap image)
        {
            for (int attempt = 0; attempt < 5; attempt++)
            {
                try { Clipboard.SetImage(image); return true; }
                catch (ExternalException) { System.Threading.Thread.Sleep(50); }
            }
            MessageBox.Show(owner, Strings.Get("ClipboardUnavailable"), Strings.Get("Scroll"));
            return false;
        }
    }
}
