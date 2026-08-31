using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.CSharp.RuntimeBinder;

namespace ZedSnap
{
    internal static class ExcelRangeCapture
    {
        private const long MaxPixels = 24000000;
        private const int MaxHeight = 30000;
        internal static int LastFailureCode { get; private set; }
        internal static string LastDetails { get; private set; }

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr window);

        private static double GetForegroundDpiScale()
        {
            try
            {
                var dpi = GetDpiForWindow(GetForegroundWindow());
                return dpi >= 96 ? dpi / 96.0 : 1.0;
            }
            catch (EntryPointNotFoundException) { return 1.0; }
        }

        internal static bool IsForegroundExcel()
        {
            var foreground = GetForegroundWindow();
            uint processId;
            if (foreground == IntPtr.Zero || GetWindowThreadProcessId(foreground, out processId) == 0)
            {
                LastDetails = "foreground-window-unavailable";
                return false;
            }
            try
            {
                var processName = Process.GetProcessById((int)processId).ProcessName;
                var isExcel = String.Equals(processName, "EXCEL",
                    StringComparison.OrdinalIgnoreCase);
                if (!isExcel) LastDetails = "foreground-process=" + processName;
                return isExcel;
            }
            catch
            {
                LastDetails = "foreground-process-unavailable";
                return false;
            }
        }

        internal static bool IsWithinLimits(double widthPoints, double heightPoints,
            double scale = 1.0)
        {
            if (widthPoints <= 0 || heightPoints <= 0 || scale <= 0 || scale > 4) return false;
            var width = (long)Math.Ceiling(widthPoints * 96.0 / 72.0 * scale);
            var height = (long)Math.Ceiling(heightPoints * 96.0 / 72.0 * scale);
            return height <= MaxHeight && width * height <= MaxPixels;
        }

        internal static bool TryCopySelectedOrUsedRange()
        {
            LastFailureCode = 1;
            LastDetails = "foreground-not-excel";
            if (!IsForegroundExcel()) return false;
            object applicationObject = null;
            object rangeObject = null;
            IDataObject previousClipboard = null;
            var clipboardChanged = false;
            var copied = false;
            try
            {
                LastFailureCode = 2;
                applicationObject = Marshal.GetActiveObject("Excel.Application");
                LastFailureCode = 3;
                dynamic application = applicationObject;
                dynamic selection = application.Selection;
                long selectedCells = 0;
                try { selectedCells = Convert.ToInt64(selection.CountLarge); }
                catch { }
                if (selectedCells > 1)
                {
                    rangeObject = selection;
                }
                else
                {
                    dynamic sheet = application.ActiveSheet;
                    dynamic cells = sheet.Cells;
                    dynamic firstRowCell = cells.Find("*", Type.Missing, Type.Missing,
                        Type.Missing, 1, 1, false, Type.Missing, Type.Missing);
                    dynamic firstColumnCell = cells.Find("*", Type.Missing, Type.Missing,
                        Type.Missing, 2, 1, false, Type.Missing, Type.Missing);
                    dynamic lastRowCell = cells.Find("*", Type.Missing, Type.Missing,
                        Type.Missing, 1, 2, false, Type.Missing, Type.Missing);
                    dynamic lastColumnCell = cells.Find("*", Type.Missing, Type.Missing,
                        Type.Missing, 2, 2, false, Type.Missing, Type.Missing);
                    if (firstRowCell == null || firstColumnCell == null ||
                        lastRowCell == null || lastColumnCell == null)
                        return false;
                    dynamic firstCell = sheet.Cells[firstRowCell.Row, firstColumnCell.Column];
                    dynamic lastCell = sheet.Cells[lastRowCell.Row, lastColumnCell.Column];
                    rangeObject = sheet.Range[firstCell, lastCell];
                }
                dynamic range = rangeObject;
                var widthPoints = Convert.ToDouble(range.Width);
                var heightPoints = Convert.ToDouble(range.Height);
                var zoom = Convert.ToDouble(application.ActiveWindow.Zoom);
                var scale = GetForegroundDpiScale();
                LastDetails = String.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "cells={0};widthPoints={1:F2};heightPoints={2:F2};zoom={3:F0};dpiScale={4:F2}",
                    selectedCells, widthPoints, heightPoints, zoom, scale);
                if (!IsWithinLimits(widthPoints, heightPoints, scale))
                {
                    LastFailureCode = 4;
                    return false;
                }

                LastFailureCode = 5;
                try { previousClipboard = Clipboard.GetDataObject(); }
                catch (ExternalException) { }
                range.CopyPicture(1, 2); // xlScreen, xlBitmap
                clipboardChanged = true;
                for (var attempt = 0; attempt < 20; attempt++)
                {
                    try
                    {
                        if (Clipboard.ContainsImage())
                        {
                            using (var clipboardImage = Clipboard.GetImage())
                            {
                                if (clipboardImage == null || clipboardImage.Height > MaxHeight ||
                                    (long)clipboardImage.Width * clipboardImage.Height > MaxPixels)
                                {
                                    LastFailureCode = 7;
                                    return false;
                                }
                                using (var bitmap = new Bitmap(clipboardImage))
                                {
                                    Clipboard.SetImage(bitmap);
                                    LastFailureCode = 0;
                                    copied = true;
                                    return true;
                                }
                            }
                        }
                    }
                    catch (ExternalException) { }
                    Thread.Sleep(50);
                }
                LastFailureCode = 6;
            }
            catch (COMException) { if (LastFailureCode < 2) LastFailureCode = 2; }
            catch (RuntimeBinderException) { LastFailureCode = 3; }
            catch (InvalidCastException) { LastFailureCode = 3; }
            finally
            {
                if (clipboardChanged && !copied)
                {
                    try
                    {
                        if (previousClipboard == null) Clipboard.Clear();
                        else Clipboard.SetDataObject(previousClipboard, true);
                    }
                    catch (ExternalException) { }
                }
                if (rangeObject != null && Marshal.IsComObject(rangeObject))
                    Marshal.FinalReleaseComObject(rangeObject);
                if (applicationObject != null && Marshal.IsComObject(applicationObject))
                    Marshal.FinalReleaseComObject(applicationObject);
            }
            return false;
        }
    }
}
