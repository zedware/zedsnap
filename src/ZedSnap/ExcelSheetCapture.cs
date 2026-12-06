using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;

namespace ZedSnap
{
    internal static class ExcelSheetCapture
    {
        private static Exception InvalidView()
        {
            return new InvalidOperationException(Strings.Get("SheetViewUnavailable"));
        }

        private static Rectangle CellBounds(AutomationElement root, string address)
        {
            var element = root.FindFirst(TreeScope.Descendants, new PropertyCondition(
                AutomationElement.AutomationIdProperty, address));
            if (element == null || element.Current.IsOffscreen) throw InvalidView();
            var bounds = element.Current.BoundingRectangle;
            if (bounds.IsEmpty) throw InvalidView();
            return Rectangle.FromLTRB((int)bounds.Left, (int)bounds.Top, (int)bounds.Right, (int)bounds.Bottom);
        }

        private static int RowAt(dynamic window, int x, int y)
        {
            dynamic cell = window.RangeFromPoint(x, y);
            if (cell == null) throw InvalidView();
            return (int)cell.Row;
        }

        // Excel rounds each displayed row separately. Locate its actual screen boundary.
        private static int Boundary(dynamic window, int x, int top, int bottom, int row)
        {
            while (top < bottom)
            {
                int mid = top + (bottom - top) / 2;
                if (RowAt(window, x, mid) >= row) bottom = mid;
                else top = mid + 1;
            }
            return top;
        }

        internal static Bitmap Capture(IntPtr root)
        {
            dynamic excel = Marshal.GetActiveObject("Excel.Application");
            dynamic window = excel.ActiveWindow;
            if ((int)window.Hwnd != root.ToInt32() || (int)window.Panes.Count != 1) throw InvalidView();
            dynamic sheet = window.ActiveSheet;
            dynamic used = sheet.UsedRange;
            int firstRow = (int)used.Row, firstColumn = (int)used.Column;
            int lastRow = firstRow + (int)used.Rows.Count - 1;
            int lastColumn = firstColumn + (int)used.Columns.Count - 1;
            int oldZoom = (int)window.Zoom, oldRow = (int)window.ScrollRow, oldColumn = (int)window.ScrollColumn;
            var strips = new List<Bitmap>();
            try
            {
                ScrollNative.SetForegroundWindow(root);
                window.ScrollColumn = firstColumn;
                window.ScrollRow = firstRow;
                var client = ScrollNative.ClientArea(root);
                double scale;
                using (var graphics = Graphics.FromHwnd(root)) scale = graphics.DpiX / 72.0;
                double width = (double)used.Width * scale, height = (double)used.Height * scale;
                if (width <= 0 || height <= 0) throw InvalidView();
                int zoom = (int)Math.Floor(100 * Math.Min((client.Width - 100) / width,
                    Math.Min(Math.Sqrt(ScrollStitcher.MaxPixels * 0.94 / (width * height)), ScrollStitcher.MaxHeight / height)));
                if (zoom < 10) throw InvalidView();
                window.Zoom = Math.Min(oldZoom, zoom);
                window.ScrollColumn = firstColumn;
                window.ScrollRow = firstRow;
                Thread.Sleep(350);
                var element = AutomationElement.FromHandle(root);
                string start = sheet.Cells[firstRow, firstColumn].Address[false, false];
                string end = sheet.Cells[firstRow, lastColumn].Address[false, false];
                var first = CellBounds(element, start);
                var last = CellBounds(element, end);
                int x = first.Left + 2, top = first.Top, total = 0;
                int captureWidth = last.Right - first.Left;
                if (captureWidth <= 0 || !client.Contains(last.Right - 1, top + 2)) throw InvalidView();
                // Leave the final partially visible row as overlap for the next tile.
                for (int row = firstRow; row <= lastRow; )
                {
                    if (ScrollNative.GetForegroundWindow() != root) throw InvalidView();
                    window.ScrollRow = row;
                    Thread.Sleep(350);
                    if (RowAt(window, x, top + 1) != row) throw InvalidView();
                    dynamic visible = window.VisibleRange;
                    int next = Math.Min(lastRow + 1, (int)visible.Row + (int)visible.Rows.Count - 2);
                    if (next <= row) throw InvalidView();
                    int bottom = Boundary(window, x, top, Math.Min(client.Bottom - 1,
                        CellBounds(element, (string)sheet.Cells[next, firstColumn].Address[false, false]).Top + 3), next);
                    if (bottom <= top || RowAt(window, x, bottom) != next ||
                        RowAt(window, x, bottom - 1) >= next) throw InvalidView();
                    var area = Rectangle.FromLTRB(first.Left, top, last.Right, bottom);
                    if (!ScrollStitcher.FitsLimits(captureWidth, total + area.Height, strips.Count)) throw InvalidView();
                    for (int iy = 0; iy < 3; iy++)
                        for (int ix = 0; ix < 3; ix++)
                            if (ScrollNative.RootAt(new Point(area.Left + ix * (area.Width - 1) / 2,
                                area.Top + iy * (area.Height - 1) / 2)) != root) throw InvalidView();
                    strips.Add(ScrollNative.Grab(area));
                    total += area.Height;
                    row = next;
                }
                var image = new Bitmap(captureWidth, total);
                try
                {
                    using (var g = Graphics.FromImage(image))
                    {
                        int y = 0;
                        foreach (var strip in strips) { g.DrawImageUnscaled(strip, 0, y); y += strip.Height; }
                    }
                    return image;
                }
                catch { image.Dispose(); throw; }
            }
            finally
            {
                foreach (var strip in strips) strip.Dispose();
                window.Zoom = oldZoom;
                window.ScrollColumn = oldColumn;
                window.ScrollRow = oldRow;
            }
        }
    }
}
