using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace ZedSnap
{
    internal enum Tool
    {
        Select,
        Rectangle,
        Arrow,
        Pen,
        Text,
        Mosaic,
        Step,
        Watermark
    }

    internal enum ShapeKind
    {
        StraightRectangle,
        RoundedRectangle,
        Circle,
        Oval
    }

    internal enum ToolbarIcon
    {
        Select,
        Rectangle,
        RoundedRectangle,
        Circle,
        Oval,
        Arrow,
        Pen,
        Text,
        Mosaic,
        Step,
        Watermark,
        Scroll,
        Preview,
        Pin,
        Ocr,
        Undo,
        Save,
        Forward,
        Done,
        Cancel
    }

    internal sealed class ToolbarButton : Button
    {
        internal ToolbarIcon Icon;
        internal bool Selected;
        private bool hovered;

        internal ToolbarButton(ToolbarIcon icon)
        {
            Icon = icon;
            Size = new Size(32, 32);
            Margin = new Padding(2, 0, 2, 0);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = Color.White;
            ForeColor = Color.FromArgb(17, 24, 39);
            TabStop = false;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            hovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hovered = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var iconColor = GetIconColor(Icon, Enabled);
            var fill = !Enabled ? Color.White :
                Selected ? BlendWithWhite(iconColor, 0.86f) :
                hovered ? BlendWithWhite(iconColor, 0.94f) : Color.White;
            using (var brush = new SolidBrush(fill))
            using (var path = RoundedRectangle(new Rectangle(1, 1, Width - 2, Height - 2), 6))
            {
                e.Graphics.FillPath(brush, path);
            }
            DrawIcon(e.Graphics, Icon, ClientRectangle, iconColor);
        }

        private static Color GetIconColor(ToolbarIcon icon, bool enabled)
        {
            if (!enabled) return Color.FromArgb(211, 216, 223);
            switch (icon)
            {
                case ToolbarIcon.Select: return Color.FromArgb(22, 129, 255);
                case ToolbarIcon.Rectangle: return Color.FromArgb(47, 128, 237);
                case ToolbarIcon.RoundedRectangle:
                case ToolbarIcon.Circle:
                case ToolbarIcon.Oval: return Color.FromArgb(0, 166, 166);
                case ToolbarIcon.Arrow: return Color.FromArgb(245, 158, 11);
                case ToolbarIcon.Pen: return Color.FromArgb(233, 75, 119);
                case ToolbarIcon.Mosaic: return Color.FromArgb(124, 92, 252);
                case ToolbarIcon.Text: return Color.FromArgb(37, 99, 235);
                case ToolbarIcon.Step: return Color.FromArgb(217, 70, 239);
                case ToolbarIcon.Watermark: return Color.FromArgb(8, 145, 178);
                case ToolbarIcon.Scroll: return Color.FromArgb(16, 160, 125);
                case ToolbarIcon.Preview: return Color.FromArgb(47, 128, 237);
                case ToolbarIcon.Undo: return Color.FromArgb(100, 116, 139);
                case ToolbarIcon.Save: return Color.FromArgb(14, 165, 233);
                case ToolbarIcon.Cancel: return Color.FromArgb(255, 77, 45);
                case ToolbarIcon.Done: return Color.FromArgb(0, 180, 42);
                default: return Color.FromArgb(17, 24, 39);
            }
        }

        private static Color BlendWithWhite(Color color, float whiteRatio)
        {
            return Color.FromArgb(
                (int)(color.R * (1 - whiteRatio) + 255 * whiteRatio),
                (int)(color.G * (1 - whiteRatio) + 255 * whiteRatio),
                (int)(color.B * (1 - whiteRatio) + 255 * whiteRatio));
        }

        private static void DrawIcon(Graphics graphics, ToolbarIcon icon, Rectangle bounds,
            Color color)
        {
            // Consistent 24 px outline geometry adapted from MIT-licensed Tabler Icons.
            var state = graphics.Save();
            float scale = Math.Min(bounds.Width, bounds.Height) / 32.0f;
            graphics.TranslateTransform((bounds.Width - 24 * scale) / 2.0f, (bounds.Height - 24 * scale) / 2.0f);
            graphics.ScaleTransform(scale, scale);
            using (var pen = new Pen(color, 2.0f))
            using (var brush = new SolidBrush(color))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                switch (icon)
                {
                    case ToolbarIcon.Select:
                        graphics.DrawLines(pen, new[]
                        {
                            new Point(3, 8), new Point(15, 8),
                            new Point(16, 9), new Point(16, 21)
                        });
                        graphics.DrawLines(pen, new[]
                        {
                            new Point(8, 3), new Point(8, 15),
                            new Point(9, 16), new Point(21, 16)
                        });
                        break;
                    case ToolbarIcon.Rectangle:
                        using (var path = RoundedRectangle(new Rectangle(4, 4, 16, 16), 2))
                            graphics.DrawPath(pen, path);
                        break;
                    case ToolbarIcon.RoundedRectangle:
                        using (var path = RoundedRectangle(new Rectangle(3, 5, 18, 14), 5))
                            graphics.DrawPath(pen, path);
                        break;
                    case ToolbarIcon.Circle:
                        graphics.DrawEllipse(pen, 3, 3, 18, 18);
                        break;
                    case ToolbarIcon.Oval:
                        graphics.DrawEllipse(pen, 2, 5, 20, 14);
                        break;
                    case ToolbarIcon.Arrow:
                        graphics.DrawLine(pen, 7, 17, 17, 7);
                        graphics.DrawLine(pen, 8, 7, 17, 7);
                        graphics.DrawLine(pen, 17, 7, 17, 16);
                        break;
                    case ToolbarIcon.Pen:
                        graphics.DrawLines(pen, new[]
                        {
                            new Point(4, 20), new Point(8, 19),
                            new Point(19, 8), new Point(16, 5),
                            new Point(5, 16), new Point(4, 20)
                        });
                        graphics.DrawLine(pen, 14, 7, 17, 10);
                        break;
                    case ToolbarIcon.Text:
                        graphics.DrawLine(pen, 5, 5, 19, 5);
                        graphics.DrawLine(pen, 12, 5, 12, 19);
                        graphics.DrawLine(pen, 9, 19, 15, 19);
                        break;
                    case ToolbarIcon.Mosaic:
                        graphics.DrawLine(pen, 5, 9, 9, 5);
                        graphics.DrawLine(pen, 5, 15, 15, 5);
                        graphics.DrawLine(pen, 9, 19, 19, 9);
                        graphics.DrawLine(pen, 15, 19, 19, 15);
                        break;
                    case ToolbarIcon.Step:
                        graphics.DrawEllipse(pen, 3, 3, 18, 18);
                        graphics.DrawLine(pen, 10, 10, 12, 8);
                        graphics.DrawLine(pen, 12, 8, 12, 16);
                        graphics.DrawLine(pen, 10, 16, 14, 16);
                        break;
                    case ToolbarIcon.Watermark:
                        graphics.RotateTransform(-12);
                        graphics.DrawLines(pen, new[]
                        {
                            new Point(4, 7), new Point(7, 18),
                            new Point(12, 11), new Point(17, 18),
                            new Point(20, 7)
                        });
                        graphics.DrawLine(pen, 5, 21, 19, 21);
                        break;
                    case ToolbarIcon.Undo:
                        graphics.DrawLine(pen, 9, 14, 5, 10);
                        graphics.DrawLine(pen, 5, 10, 9, 6);
                        graphics.DrawLine(pen, 5, 10, 16, 10);
                        graphics.DrawArc(pen, 12, 10, 8, 8, 270, 180);
                        break;
                    case ToolbarIcon.Scroll:
                        graphics.DrawRectangle(pen, 5, 3, 14, 18);
                        graphics.DrawLine(pen, 12, 6, 12, 18);
                        graphics.DrawLines(pen, new[] { new Point(9, 9), new Point(12, 6), new Point(15, 9) });
                        graphics.DrawLines(pen, new[] { new Point(9, 15), new Point(12, 18), new Point(15, 15) });
                        break;
                    case ToolbarIcon.Preview:
                        graphics.DrawLines(pen, new[] { new Point(10, 5), new Point(4, 5), new Point(4, 20), new Point(19, 20), new Point(19, 14) });
                        graphics.DrawLines(pen, new[] { new Point(14, 3), new Point(21, 3), new Point(21, 10) });
                        graphics.DrawLine(pen, 21, 3, 10, 14);
                        break;
                    case ToolbarIcon.Pin:
                        graphics.DrawLines(pen, new[] { new Point(8, 3), new Point(16, 3),
                            new Point(15, 11), new Point(19, 16), new Point(5, 16),
                            new Point(9, 11), new Point(8, 3) });
                        graphics.DrawLine(pen, 12, 16, 12, 23);
                        break;
                    case ToolbarIcon.Ocr:
                        graphics.DrawLines(pen, new[] { new Point(3,8), new Point(3,4), new Point(4,3), new Point(8,3) });
                        graphics.DrawLines(pen, new[] { new Point(16,3), new Point(20,3), new Point(21,4), new Point(21,8) });
                        graphics.DrawLines(pen, new[] { new Point(21,16), new Point(21,20), new Point(20,21), new Point(16,21) });
                        graphics.DrawLines(pen, new[] { new Point(8,21), new Point(4,21), new Point(3,20), new Point(3,16) });
                        graphics.DrawLines(pen, new[] { new Point(8,9), new Point(8,8), new Point(16,8), new Point(16,9) });
                        graphics.DrawLine(pen,12,8,12,17);
                        graphics.DrawLine(pen,10,17,14,17);
                        break;
                    case ToolbarIcon.Save:
                        graphics.DrawLine(pen, 12, 4, 12, 16);
                        graphics.DrawLine(pen, 7, 11, 12, 16);
                        graphics.DrawLine(pen, 12, 16, 17, 11);
                        graphics.DrawLines(pen, new[]
                        {
                            new Point(5, 17), new Point(5, 20),
                            new Point(19, 20), new Point(19, 17)
                        });
                        break;
                    case ToolbarIcon.Forward:
                        graphics.DrawLines(pen, new[] { new Point(13, 4), new Point(20, 4),
                            new Point(20, 11) });
                        graphics.DrawLine(pen, 20, 4, 10, 14);
                        graphics.DrawLines(pen, new[] { new Point(18, 15), new Point(18, 20),
                            new Point(4, 20), new Point(4, 6), new Point(9, 6) });
                        break;
                    case ToolbarIcon.Done:
                        graphics.DrawLine(pen, 5, 12, 10, 17);
                        graphics.DrawLine(pen, 10, 17, 20, 7);
                        break;
                    case ToolbarIcon.Cancel:
                        graphics.DrawLine(pen, 6, 6, 18, 18);
                        graphics.DrawLine(pen, 18, 6, 6, 18);
                        break;
                }
            }
            graphics.Restore(state);
        }

        internal static GraphicsPath RoundedRectangle(Rectangle bounds, int radius)
        {
            var diameter = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal sealed class ToolbarPanel : FlowLayoutPanel
    {
        internal ToolbarPanel()
        {
            // Do not inherit the capture form's edge-resize cursor.
            Cursor = Cursors.Default;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            FlowDirection = FlowDirection.LeftToRight;
            Padding = new Padding(5, 2, 5, 2);
            Visible = false;
            WrapContents = false;
            BackColor = Color.White;
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (Width > 0 && Height > 0)
            {
                using (var path = ToolbarButton.RoundedRectangle(ClientRectangle, 10))
                {
                    Region = new Region(path);
                }
            }
        }
    }

    internal sealed class ToolbarSeparator : Control
    {
        internal ToolbarSeparator()
        {
            Size = new Size(8, 32);
            Margin = new Padding(1, 0, 1, 0);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            using (var pen = new Pen(Color.FromArgb(221, 225, 230), 1))
            {
                e.Graphics.DrawLine(pen, Width / 2, 8, Width / 2, Height - 8);
            }
        }
    }

    internal sealed class ToolbarGrip : Control
    {
        internal ToolbarGrip()
        {
            Size = new Size(14, 32);
            Margin = new Padding(0, 0, 2, 0);
            Cursor = Cursors.SizeAll;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var brush = new SolidBrush(Color.FromArgb(100, 116, 139)))
            {
                for (var y = 8; y <= 22; y += 7)
                {
                    e.Graphics.FillEllipse(brush, 5, y, 3, 3);
                    e.Graphics.FillEllipse(brush, 10, y, 3, 3);
                }
            }
        }
    }

    internal sealed class ColorSwatch : Control
    {
        internal Color Value;
        internal bool Selected;

        internal ColorSwatch(Color value)
        {
            Value = value;
            Size = new Size(27, 28);
            Margin = new Padding(1, 0, 1, 0);
            Cursor = Cursors.Hand;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var bounds = new Rectangle(6, 6, 16, 16);
            if (Selected)
            {
                using (var selected = new Pen(Color.FromArgb(22, 129, 255), 2))
                    e.Graphics.DrawEllipse(selected, 3, 3, 22, 22);
            }
            using (var fill = new SolidBrush(Value))
            using (var outline = new Pen(Color.FromArgb(190, 198, 208), 1))
            {
                e.Graphics.FillEllipse(fill, bounds);
                e.Graphics.DrawEllipse(outline, bounds);
            }
        }
    }

    internal class SettingButton : Button
    {
        internal bool Selected;

        internal SettingButton(string text)
        {
            Text = text;
            Size = new Size(31, 28);
            Margin = new Padding(1, 0, 1, 0);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = Color.White;
            ForeColor = Color.FromArgb(51, 65, 85);
            Font = new Font("Segoe UI", 11, FontStyle.Regular, GraphicsUnit.Pixel);
            TabStop = false;
            Cursor = Cursors.Hand;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var fill = Selected ? Color.FromArgb(230, 241, 255) : BackColor;
            using (var brush = new SolidBrush(fill))
            using (var path = ToolbarButton.RoundedRectangle(
                new Rectangle(1, 2, Width - 2, Height - 4), 5))
            {
                e.Graphics.FillPath(brush, path);
            }
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle,
                Selected ? Color.FromArgb(22, 129, 255) : ForeColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding);
        }
    }

    internal sealed class MosaicModeButton : SettingButton
    {
        private readonly bool grayscale;
        private static readonly Color[] Tiles =
        {
            Color.FromArgb(239, 68, 68), Color.FromArgb(251, 191, 36), Color.FromArgb(34, 197, 94),
            Color.FromArgb(59, 130, 246), Color.FromArgb(168, 85, 247), Color.FromArgb(249, 115, 22),
            Color.FromArgb(6, 182, 212), Color.FromArgb(236, 72, 153), Color.FromArgb(132, 204, 22)
        };
        private static readonly int[] GrayTiles = { 32, 224, 96, 160, 64, 248, 208, 128, 16 };

        internal MosaicModeButton(bool grayscale) : base(String.Empty)
        {
            this.grayscale = grayscale;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var left = (Width - 18) / 2;
            var top = (Height - 18) / 2;
            for (var index = 0; index < Tiles.Length; index++)
            {
                var gray = GrayTiles[index];
                var color = grayscale ? Color.FromArgb(gray, gray, gray) : Tiles[index];
                using (var brush = new SolidBrush(color))
                    e.Graphics.FillRectangle(brush, left + index % 3 * 6,
                        top + index / 3 * 6, 5, 5);
            }
        }
    }

    internal abstract class Annotation
    {
        internal abstract void Draw(Graphics graphics, Bitmap desktop);
        internal abstract void Translate(int dx, int dy);
    }

    internal sealed class ShapeAnnotation : Annotation
    {
        internal Tool Tool;
        internal ShapeKind Shape = ShapeKind.StraightRectangle;
        internal Point Start;
        internal Point End;
        internal Color Color = Color.FromArgb(245, 255, 59, 48);
        internal float StrokeWidth = 3;

        internal override void Draw(Graphics graphics, Bitmap desktop)
        {
            using (var pen = new Pen(Color, StrokeWidth))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                if (Tool == Tool.Arrow)
                {
                    pen.CustomEndCap = new AdjustableArrowCap(5, 6, true);
                    graphics.DrawLine(pen, Start, End);
                    return;
                }

                var rect = ScreenToolForm.NormalizeRectangle(Start, End);
                if (Tool == Tool.Rectangle)
                {
                    if (Shape == ShapeKind.Circle)
                    {
                        rect = ScreenToolForm.SquareFromPoints(Start, End);
                    }
                    if (rect.Width < 1 || rect.Height < 1)
                    {
                        return;
                    }
                    if (Shape == ShapeKind.StraightRectangle)
                    {
                        graphics.DrawRectangle(pen, rect);
                    }
                    else if (Shape == ShapeKind.RoundedRectangle)
                    {
                        var radius = Math.Max(1, Math.Min(8,
                            Math.Min(rect.Width, rect.Height) / 2));
                        using (var path = ToolbarButton.RoundedRectangle(rect, radius))
                            graphics.DrawPath(pen, path);
                    }
                    else
                    {
                        graphics.DrawEllipse(pen, rect);
                    }
                }
            }
        }

        internal override void Translate(int dx, int dy)
        {
            Start.Offset(dx, dy);
            End.Offset(dx, dy);
        }
    }

    internal sealed class PenAnnotation : Annotation
    {
        internal readonly List<Point> Points = new List<Point>();
        internal Color Color = Color.FromArgb(245, 255, 59, 48);
        internal float StrokeWidth = 3;

        internal override void Draw(Graphics graphics, Bitmap desktop)
        {
            if (Points.Count < 2)
            {
                return;
            }
            using (var pen = new Pen(Color, StrokeWidth))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                graphics.DrawLines(pen, Points.ToArray());
            }
        }

        internal override void Translate(int dx, int dy)
        {
            for (var index = 0; index < Points.Count; index++)
            {
                var point = Points[index];
                point.Offset(dx, dy);
                Points[index] = point;
            }
        }
    }

    internal sealed class TextAnnotation : Annotation
    {
        internal Point Location;
        internal string Text;
        internal Color Color = Color.FromArgb(245, 255, 59, 48);
        internal int FontSize = 16;
        internal bool Bold = true;

        internal override void Draw(Graphics graphics, Bitmap desktop)
        {
            using (var font = new Font("Microsoft YaHei UI", FontSize,
                Bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
            using (var brush = new SolidBrush(Color))
            {
                graphics.DrawString(Text, font, brush, Location);
            }
        }

        internal override void Translate(int dx, int dy)
        {
            Location.Offset(dx, dy);
        }
    }

    internal sealed class MosaicAnnotation : Annotation
    {
        internal Rectangle Bounds;
        internal int BlockSize = 10;
        internal bool Grayscale;

        internal override void Draw(Graphics graphics, Bitmap desktop)
        {
            var block = BlockSize;
            var clipped = Rectangle.Intersect(Bounds, new Rectangle(Point.Empty, desktop.Size));
            for (var y = clipped.Top; y < clipped.Bottom; y += block)
            {
                for (var x = clipped.Left; x < clipped.Right; x += block)
                {
                    var sampleX = Math.Min(x + block / 2, desktop.Width - 1);
                    var sampleY = Math.Min(y + block / 2, desktop.Height - 1);
                    var color = desktop.GetPixel(sampleX, sampleY);
                    if (Grayscale)
                    {
                        var gray = (299 * color.R + 587 * color.G + 114 * color.B + 500) / 1000;
                        color = Color.FromArgb(color.A, gray, gray, gray);
                    }
                    using (var brush = new SolidBrush(color))
                    {
                        graphics.FillRectangle(brush, x, y,
                            Math.Min(block, clipped.Right - x),
                            Math.Min(block, clipped.Bottom - y));
                    }
                }
            }
        }

        internal override void Translate(int dx, int dy)
        {
            Bounds.Offset(dx, dy);
        }
    }

    internal sealed class StepAnnotation : Annotation
    {
        internal Point Location;
        internal int Number;
        internal Color Color = Color.FromArgb(245, 255, 59, 48);
        internal int Diameter = 30;

        internal override void Draw(Graphics graphics, Bitmap desktop)
        {
            var diameter = Diameter;
            var bounds = new Rectangle(Location.X - diameter / 2,
                Location.Y - diameter / 2, diameter, diameter);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var fill = new SolidBrush(Color))
            using (var outline = new Pen(Color.White, 2))
            using (var font = new Font("Segoe UI", Math.Max(11, diameter / 2),
                FontStyle.Bold, GraphicsUnit.Pixel))
            using (var textBrush = new SolidBrush(Color.White))
            using (var format = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center
            })
            {
                graphics.FillEllipse(fill, bounds);
                graphics.DrawEllipse(outline, bounds);
                graphics.DrawString(Number.ToString(), font, textBrush, bounds, format);
            }
        }

        internal override void Translate(int dx, int dy)
        {
            Location.Offset(dx, dy);
        }
    }

    internal sealed class ShapeChoiceButton : Button
    {
        internal ShapeKind Shape;
        internal bool Selected;

        internal ShapeChoiceButton(ShapeKind shape)
        {
            Shape = shape;
            Size = new Size(35, 28);
            Margin = new Padding(1, 0, 1, 0);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = Color.White;
            TabStop = false;
            Cursor = Cursors.Hand;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            if (Selected)
            {
                using (var fill = new SolidBrush(Color.FromArgb(230, 241, 255)))
                using (var background = ToolbarButton.RoundedRectangle(
                    new Rectangle(1, 2, Width - 2, Height - 4), 5))
                    e.Graphics.FillPath(fill, background);
            }

            var color = Selected ? Color.FromArgb(22, 129, 255) : Color.FromArgb(51, 65, 85);
            using (var pen = new Pen(color, 1.8f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                if (Shape == ShapeKind.StraightRectangle)
                {
                    e.Graphics.DrawRectangle(pen, 8, 7, 19, 14);
                }
                else if (Shape == ShapeKind.RoundedRectangle)
                {
                    using (var path = ToolbarButton.RoundedRectangle(
                        new Rectangle(7, 7, 21, 14), 4))
                        e.Graphics.DrawPath(pen, path);
                }
                else if (Shape == ShapeKind.Circle)
                {
                    e.Graphics.DrawEllipse(pen, 9, 6, 16, 16);
                }
                else
                {
                    e.Graphics.DrawEllipse(pen, 6, 8, 23, 12);
                }
            }
        }
    }

    internal sealed class WatermarkAnnotation : Annotation
    {
        internal Rectangle Bounds;
        internal string Text = "watermark";
        internal Color Color = Color.FromArgb(17, 24, 39);
        internal int FontSize = 18;
        internal int Opacity = 64;

        internal override void Draw(Graphics graphics, Bitmap desktop)
        {
            if (String.IsNullOrWhiteSpace(Text) || Bounds.IsEmpty)
            {
                return;
            }

            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var clipState = graphics.Save();
            graphics.SetClip(Bounds, CombineMode.Intersect);
            using (var font = new Font("Microsoft YaHei UI", FontSize,
                FontStyle.Regular, GraphicsUnit.Pixel))
            using (var brush = new SolidBrush(Color.FromArgb(Opacity, Color)))
            {
                var measured = graphics.MeasureString(Text, font);
                var columnStep = Math.Max(140, (int)measured.Width + 80);
                var rowStep = Math.Max(72, (int)measured.Height + 48);
                for (var y = Bounds.Top - rowStep; y < Bounds.Bottom + rowStep; y += rowStep)
                {
                    var row = (y - Bounds.Top) / rowStep;
                    var offset = Math.Abs(row % 2) * columnStep / 2;
                    for (var x = Bounds.Left - columnStep; x < Bounds.Right + columnStep;
                        x += columnStep)
                    {
                        var state = graphics.Save();
                        graphics.TranslateTransform(x + offset, y);
                        graphics.RotateTransform(-24);
                        graphics.DrawString(Text, font, brush, Point.Empty);
                        graphics.Restore(state);
                    }
                }
            }
            graphics.Restore(clipState);
        }

        internal override void Translate(int dx, int dy)
        {
            Bounds.Offset(dx, dy);
        }
    }

    internal enum SelectionDragMode
    {
        None,
        New,
        Move,
        Left,
        Right,
        Top,
        Bottom,
        TopLeft,
        TopRight,
        BottomLeft,
        BottomRight
    }

    internal sealed class AnnotationTextBox : TextBox
    {
        internal bool Composing { get; private set; }

        protected override void WndProc(ref Message message)
        {
            const int WM_IME_STARTCOMPOSITION = 0x010D;
            const int WM_IME_ENDCOMPOSITION = 0x010E;
            if (message.Msg == WM_IME_STARTCOMPOSITION) Composing = true;
            base.WndProc(ref message);
            if (message.Msg == WM_IME_ENDCOMPOSITION) Composing = false;
        }

        protected override void OnLostFocus(EventArgs e)
        {
            Composing = false;
            base.OnLostFocus(e);
        }
    }

    internal sealed class ScreenToolForm : Form
    {
        private readonly Bitmap desktop;
        private readonly ToolbarPanel toolbar;
        private readonly ToolbarPanel optionsToolbar;
        private readonly ToolTip toolTip = new ToolTip();
        private readonly Dictionary<Tool, ToolbarButton> toolButtons =
            new Dictionary<Tool, ToolbarButton>();
        private readonly AnnotationTextBox textEditor = new AnnotationTextBox();
        private readonly ToolbarButton undoButton;
        private readonly ToolbarButton shapeButton;
        private readonly List<Annotation> annotations = new List<Annotation>();
        private List<Annotation> dragOriginalAnnotations;
        private Rectangle selection = Rectangle.Empty;
        private Rectangle dragOriginalSelection = Rectangle.Empty;
        private Point dragStart;
        private Point cursorPoint;
        private Tool activeTool = Tool.Select;
        private Annotation drawing;
        private bool selecting;
        private SelectionDragMode selectionDragMode;
        private bool completed;
        private int nextStepNumber = 1;
        private bool draggingToolbar;
        private Point toolbarDragStart;
        private Point toolbarDragOrigin;
        private Point optionsToolbarDragOrigin;
        private Color annotationColor = Color.FromArgb(255, 59, 48);
        private int strokeWidth = 3;
        private ShapeKind currentShape = ShapeKind.StraightRectangle;
        private int textFontSize = 16;
        private bool textBold = true;
        private int mosaicBlockSize = 10;
        private bool mosaicGrayscale;
        private int stepDiameter = 30;
        private string watermarkText;
        private int watermarkFontSize = 18;
        private Color watermarkColor = Color.FromArgb(17, 24, 39);
        private WatermarkAnnotation activeWatermark;

        [DllImport("user32.dll")]
        internal static extern bool SetProcessDPIAware();

        internal static IntPtr PinOwner;
        internal static string OcrOutputPath;
        internal static bool EnableForward;
        internal static string InitialCaptureMode = "screenshot";

        internal ScreenToolForm(string defaultWatermark)
        {
            SetProcessDPIAware();
            watermarkText = String.IsNullOrEmpty(defaultWatermark) ? "watermark" : defaultWatermark;
            var virtualScreen = SystemInformation.VirtualScreen;
            desktop = new Bitmap(virtualScreen.Width, virtualScreen.Height);
            using (var graphics = Graphics.FromImage(desktop))
            {
                graphics.CopyFromScreen(virtualScreen.Left, virtualScreen.Top, 0, 0,
                    virtualScreen.Size, CopyPixelOperation.SourceCopy);
            }

            FormBorderStyle = FormBorderStyle.None;
            Text = Strings.Get("AppTitle");
            StartPosition = FormStartPosition.Manual;
            Bounds = virtualScreen;
            TopMost = true;
            ShowInTaskbar = false;
            KeyPreview = true;
            DoubleBuffered = true;
            Cursor = Cursors.Cross;

            toolbar = new ToolbarPanel();
            var toolbarGrip = new ToolbarGrip();
            toolbarGrip.MouseDown += ToolbarGripMouseDown;
            toolbarGrip.MouseMove += ToolbarGripMouseMove;
            toolbarGrip.MouseUp += ToolbarGripMouseUp;
            toolbar.Controls.Add(toolbarGrip);
            AddToolButton("Select", Tool.Select, ToolbarIcon.Select);
            toolbar.Controls.Add(new ToolbarSeparator());
            shapeButton = AddToolButton("Shape", Tool.Rectangle, ToolbarIcon.Rectangle);
            AddToolButton("Arrow", Tool.Arrow, ToolbarIcon.Arrow);
            AddToolButton("Pen", Tool.Pen, ToolbarIcon.Pen);
            AddToolButton("Mosaic", Tool.Mosaic, ToolbarIcon.Mosaic);
            AddToolButton("Text", Tool.Text, ToolbarIcon.Text);
            AddToolButton("Step", Tool.Step, ToolbarIcon.Step);
            AddToolButton("Watermark", Tool.Watermark, ToolbarIcon.Watermark);
            AddActionButton("Pin", ToolbarIcon.Pin, PinSelection);
            AddActionButton("Scroll", ToolbarIcon.Scroll, StartScrollingCapture);
            toolbar.Controls.Add(new ToolbarSeparator());
            undoButton = AddActionButton("Undo", ToolbarIcon.Undo, delegate
            {
                if (annotations.Count > 0)
                {
                    annotations.RemoveAt(annotations.Count - 1);
                    UpdateUndoState();
                    Invalidate();
                }
            });
            AddActionButton("Ocr", ToolbarIcon.Ocr, OcrSelection).Enabled = !String.IsNullOrEmpty(OcrOutputPath);
            AddActionButton("Save", ToolbarIcon.Save, SaveSelection);
            toolbar.Controls.Add(new ToolbarSeparator());
            if (EnableForward) AddActionButton("Forward", ToolbarIcon.Forward, ForwardSelection);
            AddActionButton("Cancel", ToolbarIcon.Cancel, CancelCapture);
            AddActionButton("Done", ToolbarIcon.Done, delegate { CompleteSelection(); });
            Controls.Add(toolbar);

            optionsToolbar = new ToolbarPanel();
            optionsToolbar.Padding = new Padding(5, 3, 5, 3);
            Controls.Add(optionsToolbar);
            UpdateUndoState();

            textEditor.Visible = false;
            textEditor.BorderStyle = BorderStyle.FixedSingle;
            textEditor.Font = new Font("Microsoft YaHei UI", 16, FontStyle.Bold, GraphicsUnit.Pixel);
            textEditor.ForeColor = Color.FromArgb(255, 59, 48);
            textEditor.BackColor = Color.White;
            textEditor.Width = 220;
            textEditor.KeyDown += TextEditorKeyDown;
            // Leave marks a change of active control inside the capture form.
            // LostFocus also fires for temporary trips to the Windows input UI.
            textEditor.Leave += delegate { CommitTextEditor(); };
            Controls.Add(textEditor);
            Controls.Add(new AnnotationInputIndicator(textEditor));
        }

        private ToolbarButton AddToolButton(string text, Tool tool, ToolbarIcon icon)
        {
            var button = new ToolbarButton(icon);
            button.Tag = tool;
            button.Click += delegate
            {
                activeTool = (Tool)button.Tag;
                Cursor = activeTool == Tool.Select ? Cursors.Cross : Cursors.Default;
                if (activeTool == Tool.Watermark)
                {
                    EnsureWatermarkAnnotation();
                }
                UpdateSelectedTool();
                ShowOptionsForTool();
            };
            toolButtons[tool] = button;
            toolTip.SetToolTip(button, Strings.Get(text));
            toolbar.Controls.Add(button);
            return button;
        }

        private ToolbarButton AddActionButton(string text, ToolbarIcon icon, Action action)
        {
            var button = new ToolbarButton(icon);
            button.AccessibleName = Strings.Get(text);
            button.Click += delegate { action(); };
            toolTip.SetToolTip(button, Strings.Get(text));
            toolbar.Controls.Add(button);
            return button;
        }

        private void UpdateSelectedTool()
        {
            foreach (var item in toolButtons)
            {
                item.Value.Selected = item.Key == activeTool;
                item.Value.Invalidate();
            }
        }

        private void ShowOptionsForTool()
        {
            ClearOptionsToolbar();
            if (activeTool == Tool.Select || selection.IsEmpty)
            {
                optionsToolbar.Visible = false;
                Invalidate();
                return;
            }

            if (activeTool == Tool.Rectangle)
            {
                AddShapeOptions();
                optionsToolbar.Controls.Add(new ToolbarSeparator());
            }

            if (activeTool != Tool.Mosaic)
            {
                AddColorOptions(activeTool == Tool.Watermark);
            }

            if (activeTool == Tool.Rectangle || activeTool == Tool.Arrow ||
                activeTool == Tool.Pen)
            {
                optionsToolbar.Controls.Add(new ToolbarSeparator());
                AddIntegerChoices(new[] { 1, 3, 5 }, strokeWidth, "Thickness",
                    delegate(int value) { strokeWidth = value; });
            }
            else if (activeTool == Tool.Text)
            {
                optionsToolbar.Controls.Add(new ToolbarSeparator());
                AddIntegerChoices(new[] { 14, 18, 24 }, textFontSize, "FontSize",
                    delegate(int value)
                    {
                        textFontSize = value;
                        UpdateTextEditorStyle();
                    });
                var bold = new SettingButton("B");
                bold.Selected = textBold;
                bold.Font = new Font("Segoe UI", 12, FontStyle.Bold, GraphicsUnit.Pixel);
                bold.Click += delegate
                {
                    textBold = !textBold;
                    UpdateTextEditorStyle();
                    ShowOptionsForTool();
                };
                toolTip.SetToolTip(bold, Strings.Get("Bold"));
                optionsToolbar.Controls.Add(bold);
            }
            else if (activeTool == Tool.Mosaic)
            {
                AddMosaicModeChoice("MosaicColor", false);
                AddMosaicModeChoice("MosaicBlackWhite", true);
                optionsToolbar.Controls.Add(new ToolbarSeparator());
                AddIntegerChoices(new[] { 6, 10, 16 }, mosaicBlockSize, "MosaicSize",
                    delegate(int value) { mosaicBlockSize = value; });
            }
            else if (activeTool == Tool.Step)
            {
                optionsToolbar.Controls.Add(new ToolbarSeparator());
                AddIntegerChoices(new[] { 24, 30, 38 }, stepDiameter, "StepSize",
                    delegate(int value) { stepDiameter = value; });
            }
            else if (activeTool == Tool.Watermark)
            {
                optionsToolbar.Controls.Add(new ToolbarSeparator());
                var editor = new TextBox();
                editor.Text = watermarkText;
                editor.Width = 150;
                editor.Margin = new Padding(4, 3, 4, 0);
                editor.BorderStyle = BorderStyle.FixedSingle;
                editor.Font = new Font("Microsoft YaHei UI", 13,
                    FontStyle.Regular, GraphicsUnit.Pixel);
                editor.TextChanged += delegate
                {
                    watermarkText = editor.Text;
                    UpdateWatermarkStyle();
                };
                toolTip.SetToolTip(editor, Strings.Get("WatermarkText"));
                optionsToolbar.Controls.Add(editor);
                optionsToolbar.Controls.Add(new ToolbarSeparator());
                AddIntegerChoices(new[] { 14, 18, 24 }, watermarkFontSize, "FontSize",
                    delegate(int value)
                    {
                        watermarkFontSize = value;
                        UpdateWatermarkStyle();
                    });
            }

            optionsToolbar.Visible = true;
            optionsToolbar.PerformLayout();
            PositionOptionsToolbar();
            optionsToolbar.BringToFront();
            Invalidate();
        }

        private void AddMosaicModeChoice(string key, bool grayscale)
        {
            var label = Strings.Get(key);
            var button = new MosaicModeButton(grayscale);
            button.AccessibleName = label;
            button.Selected = mosaicGrayscale == grayscale;
            button.Click += delegate
            {
                mosaicGrayscale = grayscale;
                ShowOptionsForTool();
            };
            toolTip.SetToolTip(button, label);
            optionsToolbar.Controls.Add(button);
        }

        private void AddShapeOptions()
        {
            var shapes = new[]
            {
                ShapeKind.StraightRectangle,
                ShapeKind.RoundedRectangle,
                ShapeKind.Circle,
                ShapeKind.Oval
            };
            var keys = new[]
            {
                "StraightRectangle",
                "RoundedRectangle",
                "Circle",
                "Oval"
            };
            for (var index = 0; index < shapes.Length; index++)
            {
                var shape = shapes[index];
                var key = keys[index];
                var button = new ShapeChoiceButton(shape);
                button.Selected = shape == currentShape;
                button.Click += delegate
                {
                    currentShape = shape;
                    shapeButton.Icon = ShapeIcon(shape);
                    shapeButton.Invalidate();
                    toolTip.SetToolTip(shapeButton,
                        Strings.Format("ShapeTooltip", Strings.Get("Shape"), Strings.Get(key)));
                    ShowOptionsForTool();
                };
                toolTip.SetToolTip(button, Strings.Get(key));
                optionsToolbar.Controls.Add(button);
            }
        }

        private static ToolbarIcon ShapeIcon(ShapeKind shape)
        {
            if (shape == ShapeKind.RoundedRectangle) return ToolbarIcon.RoundedRectangle;
            if (shape == ShapeKind.Circle) return ToolbarIcon.Circle;
            if (shape == ShapeKind.Oval) return ToolbarIcon.Oval;
            return ToolbarIcon.Rectangle;
        }

        private void ClearOptionsToolbar()
        {
            while (optionsToolbar.Controls.Count > 0)
            {
                var control = optionsToolbar.Controls[0];
                optionsToolbar.Controls.RemoveAt(0);
                control.Dispose();
            }
        }

        private void AddColorOptions(bool forWatermark)
        {
            var colors = new[]
            {
                Color.FromArgb(255, 59, 48),
                Color.FromArgb(22, 129, 255),
                Color.FromArgb(0, 180, 42),
                Color.FromArgb(245, 158, 11),
                Color.FromArgb(168, 85, 247),
                Color.FromArgb(17, 24, 39)
            };
            foreach (var color in colors)
            {
                var choice = color;
                var swatch = new ColorSwatch(choice);
                var selectedColor = forWatermark ? watermarkColor : annotationColor;
                swatch.Selected = choice.ToArgb() == selectedColor.ToArgb();
                swatch.Click += delegate
                {
                    if (forWatermark)
                    {
                        watermarkColor = choice;
                        UpdateWatermarkStyle();
                    }
                    else
                    {
                        annotationColor = choice;
                        UpdateTextEditorStyle();
                    }
                    ShowOptionsForTool();
                };
                toolTip.SetToolTip(swatch, Strings.Get("Color"));
                optionsToolbar.Controls.Add(swatch);
            }
        }

        private void AddIntegerChoices(int[] values, int selected, string tooltip,
            Action<int> select)
        {
            foreach (var number in values)
            {
                var value = number;
                var button = new SettingButton(value.ToString());
                button.Selected = value == selected;
                button.Click += delegate
                {
                    select(value);
                    ShowOptionsForTool();
                };
                toolTip.SetToolTip(button, Strings.Get(tooltip));
                optionsToolbar.Controls.Add(button);
            }
        }

        private void UpdateTextEditorStyle()
        {
            if (textEditor.Font != null)
            {
                textEditor.Font.Dispose();
            }
            textEditor.Font = new Font("Microsoft YaHei UI", textFontSize,
                textBold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
            textEditor.ForeColor = annotationColor;
        }

        private void UpdateUndoState()
        {
            if (activeWatermark == null || !annotations.Contains(activeWatermark))
            {
                activeWatermark = null;
                for (var index = annotations.Count - 1; index >= 0; index--)
                {
                    activeWatermark = annotations[index] as WatermarkAnnotation;
                    if (activeWatermark != null)
                    {
                        break;
                    }
                }
            }
            UpdateStepCounter();
            undoButton.Enabled = annotations.Count > 0;
            undoButton.Invalidate();
        }

        private void UpdateStepCounter()
        {
            var maximum = 0;
            foreach (var annotation in annotations)
            {
                var step = annotation as StepAnnotation;
                if (step != null)
                {
                    maximum = Math.Max(maximum, step.Number);
                }
            }
            nextStepNumber = maximum + 1;
        }

        private void EnsureWatermarkAnnotation()
        {
            if (selection.IsEmpty)
            {
                return;
            }
            if (activeWatermark == null || !annotations.Contains(activeWatermark))
            {
                activeWatermark = new WatermarkAnnotation();
                annotations.Add(activeWatermark);
            }
            activeWatermark.Bounds = selection;
            UpdateWatermarkStyle();
            UpdateUndoState();
        }

        private void UpdateWatermarkStyle()
        {
            if (activeWatermark == null)
            {
                return;
            }
            activeWatermark.Text = watermarkText;
            activeWatermark.Color = watermarkColor;
            activeWatermark.FontSize = watermarkFontSize;
            activeWatermark.Bounds = selection;
            Invalidate();
        }

        private void ToolbarGripMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left)
            {
                return;
            }
            draggingToolbar = true;
            toolbarDragStart = PointToClient(Control.MousePosition);
            toolbarDragOrigin = toolbar.Location;
            optionsToolbarDragOrigin = optionsToolbar.Location;
            ((Control)sender).Capture = true;
        }

        private void ToolbarGripMouseMove(object sender, MouseEventArgs e)
        {
            if (!draggingToolbar)
            {
                return;
            }
            var current = PointToClient(Control.MousePosition);
            var x = toolbarDragOrigin.X + current.X - toolbarDragStart.X;
            var y = toolbarDragOrigin.Y + current.Y - toolbarDragStart.Y;
            toolbar.Location = new Point(
                Math.Max(0, Math.Min(ClientSize.Width - toolbar.Width, x)),
                Math.Max(0, Math.Min(ClientSize.Height - toolbar.Height, y)));
            if (optionsToolbar.Visible)
            {
                var optionX = optionsToolbarDragOrigin.X + current.X - toolbarDragStart.X;
                var optionY = optionsToolbarDragOrigin.Y + current.Y - toolbarDragStart.Y;
                optionsToolbar.Location = new Point(
                    Math.Max(0, Math.Min(ClientSize.Width - optionsToolbar.Width, optionX)),
                    Math.Max(0, Math.Min(ClientSize.Height - optionsToolbar.Height, optionY)));
            }
            Invalidate();
        }

        private void ToolbarGripMouseUp(object sender, MouseEventArgs e)
        {
            draggingToolbar = false;
            ((Control)sender).Capture = false;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (textEditor.Visible)
            {
                return;
            }
            if (e.KeyCode == Keys.Escape)
            {
                CancelCapture();
            }
            else if (e.KeyCode == Keys.Enter && !selection.IsEmpty)
            {
                CompleteSelection();
            }
            else if (e.Control && e.KeyCode == Keys.Z && annotations.Count > 0)
            {
                annotations.RemoveAt(annotations.Count - 1);
                UpdateUndoState();
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left)
            {
                return;
            }
            cursorPoint = e.Location;

            if (selection.IsEmpty)
            {
                BeginSelectionDrag(e.Location, SelectionDragMode.New);
                return;
            }

            // Selection edges stay draggable while an annotation tool is active.
            var mode = HitTestSelection(e.Location);
            if (activeTool == Tool.Select ||
                (mode != SelectionDragMode.None && mode != SelectionDragMode.Move))
            {
                if (mode == SelectionDragMode.None)
                {
                    mode = SelectionDragMode.New;
                }
                BeginSelectionDrag(e.Location, mode);
                return;
            }

            if (!selection.Contains(e.Location))
            {
                return;
            }

            dragStart = e.Location;
            if (activeTool == Tool.Pen)
            {
                var pen = new PenAnnotation
                {
                    Color = annotationColor,
                    StrokeWidth = strokeWidth
                };
                pen.Points.Add(e.Location);
                drawing = pen;
            }
            else if (activeTool == Tool.Mosaic)
            {
                drawing = new MosaicAnnotation
                {
                    Bounds = new Rectangle(e.Location, Size.Empty),
                    BlockSize = mosaicBlockSize,
                    Grayscale = mosaicGrayscale
                };
            }
            else if (activeTool == Tool.Text)
            {
                BeginTextEditor(e.Location);
            }
            else if (activeTool == Tool.Watermark)
            {
                EnsureWatermarkAnnotation();
            }
            else if (activeTool == Tool.Step)
            {
                annotations.Add(new StepAnnotation
                {
                    Location = e.Location,
                    Number = nextStepNumber++,
                    Color = annotationColor,
                    Diameter = stepDiameter
                });
                UpdateUndoState();
                Invalidate();
            }
            else
            {
                drawing = new ShapeAnnotation
                {
                    Tool = activeTool,
                    Shape = currentShape,
                    Start = e.Location,
                    End = e.Location,
                    Color = annotationColor,
                    StrokeWidth = strokeWidth
                };
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            cursorPoint = e.Location;
            if (selecting)
            {
                UpdateSelectionDrag(e.Location);
                Invalidate();
                return;
            }
            if (drawing == null && !selection.IsEmpty)
            {
                var mode = HitTestSelection(e.Location);
                Cursor = activeTool == Tool.Select ||
                    (mode != SelectionDragMode.None && mode != SelectionDragMode.Move)
                    ? CursorForMode(mode) : Cursors.Default;
            }
            if (drawing is PenAnnotation)
            {
                ((PenAnnotation)drawing).Points.Add(e.Location);
            }
            else if (drawing is ShapeAnnotation)
            {
                ((ShapeAnnotation)drawing).End = ClampToSelection(e.Location);
            }
            else if (drawing is MosaicAnnotation)
            {
                ((MosaicAnnotation)drawing).Bounds = Rectangle.Intersect(
                    NormalizeRectangle(dragStart, e.Location), selection);
            }
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (selecting)
            {
                var completedMode = selectionDragMode;
                selecting = false;
                selectionDragMode = SelectionDragMode.None;
                Capture = false;
                if (selection.Width < 4 || selection.Height < 4)
                {
                    selection = dragOriginalSelection;
                    if (!selection.IsEmpty)
                    {
                        annotations.Clear();
                        if (dragOriginalAnnotations != null)
                        {
                            annotations.AddRange(dragOriginalAnnotations);
                        }
                        UpdateUndoState();
                        PositionToolbar();
                        toolbar.Visible = true;
                        ShowOptionsForTool();
                        Invalidate();
                    }
                    return;
                }
                if (completedMode == SelectionDragMode.New)
                {
                    dragOriginalAnnotations = null;
                    activeTool = Tool.Select;
                    Cursor = CursorForMode(HitTestSelection(e.Location));
                }
                UpdateWatermarkStyle();
                UpdateSelectedTool();
                PositionToolbar();
                toolbar.Visible = true;
                ShowOptionsForTool();
                Invalidate();
                if (completedMode == SelectionDragMode.New && InitialCaptureMode != "screenshot")
                    BeginInvoke(new MethodInvoker(StartInitialCaptureMode));
                return;
            }
            if (drawing != null)
            {
                annotations.Add(drawing);
                drawing = null;
                UpdateUndoState();
                Invalidate();
            }
        }

        private void BeginSelectionDrag(Point location, SelectionDragMode mode)
        {
            CommitTextEditor();
            selecting = true;
            selectionDragMode = mode;
            Cursor = CursorForMode(mode);
            dragStart = location;
            dragOriginalSelection = selection;
            if (mode == SelectionDragMode.New)
            {
                dragOriginalAnnotations = new List<Annotation>(annotations);
                selection = Rectangle.Empty;
                annotations.Clear();
                UpdateUndoState();
            }
            toolbar.Visible = false;
            optionsToolbar.Visible = false;
            Capture = true;
        }

        private void UpdateSelectionDrag(Point location)
        {
            if (selectionDragMode == SelectionDragMode.New)
            {
                selection = Rectangle.Intersect(
                    NormalizeRectangle(dragStart, location), ClientRectangle);
                return;
            }

            var dx = location.X - dragStart.X;
            var dy = location.Y - dragStart.Y;
            if (selectionDragMode == SelectionDragMode.Move)
            {
                var newLeft = Math.Max(0,
                    Math.Min(ClientSize.Width - dragOriginalSelection.Width,
                        dragOriginalSelection.Left + dx));
                var newTop = Math.Max(0,
                    Math.Min(ClientSize.Height - dragOriginalSelection.Height,
                        dragOriginalSelection.Top + dy));
                var oldLocation = selection.Location;
                selection.Location = new Point(newLeft, newTop);
                var moveX = selection.Left - oldLocation.X;
                var moveY = selection.Top - oldLocation.Y;
                if (moveX != 0 || moveY != 0)
                {
                    foreach (var annotation in annotations)
                    {
                        annotation.Translate(moveX, moveY);
                    }
                }
                return;
            }

            var left = dragOriginalSelection.Left;
            var top = dragOriginalSelection.Top;
            var right = dragOriginalSelection.Right;
            var bottom = dragOriginalSelection.Bottom;
            if (selectionDragMode == SelectionDragMode.Left ||
                selectionDragMode == SelectionDragMode.TopLeft ||
                selectionDragMode == SelectionDragMode.BottomLeft)
                left = Math.Max(0, Math.Min(right - 4, left + dx));
            if (selectionDragMode == SelectionDragMode.Right ||
                selectionDragMode == SelectionDragMode.TopRight ||
                selectionDragMode == SelectionDragMode.BottomRight)
                right = Math.Min(ClientSize.Width, Math.Max(left + 4, right + dx));
            if (selectionDragMode == SelectionDragMode.Top ||
                selectionDragMode == SelectionDragMode.TopLeft ||
                selectionDragMode == SelectionDragMode.TopRight)
                top = Math.Max(0, Math.Min(bottom - 4, top + dy));
            if (selectionDragMode == SelectionDragMode.Bottom ||
                selectionDragMode == SelectionDragMode.BottomLeft ||
                selectionDragMode == SelectionDragMode.BottomRight)
                bottom = Math.Min(ClientSize.Height, Math.Max(top + 4, bottom + dy));
            selection = Rectangle.FromLTRB(left, top, right, bottom);
        }

        private SelectionDragMode HitTestSelection(Point location)
        {
            const int radius = 8;
            // Choose the nearest edge when the hit areas overlap on a small region.
            var leftDistance = Math.Abs(location.X - selection.Left);
            var rightDistance = Math.Abs(location.X - selection.Right);
            var topDistance = Math.Abs(location.Y - selection.Top);
            var bottomDistance = Math.Abs(location.Y - selection.Bottom);
            var left = leftDistance <= radius && leftDistance <= rightDistance;
            var right = rightDistance <= radius && rightDistance < leftDistance;
            var top = topDistance <= radius && topDistance <= bottomDistance;
            var bottom = bottomDistance <= radius && bottomDistance < topDistance;
            var withinX = location.X >= selection.Left - radius &&
                location.X <= selection.Right + radius;
            var withinY = location.Y >= selection.Top - radius &&
                location.Y <= selection.Bottom + radius;

            if (left && top) return SelectionDragMode.TopLeft;
            if (right && top) return SelectionDragMode.TopRight;
            if (left && bottom) return SelectionDragMode.BottomLeft;
            if (right && bottom) return SelectionDragMode.BottomRight;
            if (left && withinY) return SelectionDragMode.Left;
            if (right && withinY) return SelectionDragMode.Right;
            if (top && withinX) return SelectionDragMode.Top;
            if (bottom && withinX) return SelectionDragMode.Bottom;
            if (selection.Contains(location)) return SelectionDragMode.Move;
            return SelectionDragMode.None;
        }

        private static Cursor CursorForMode(SelectionDragMode mode)
        {
            if (mode == SelectionDragMode.Left || mode == SelectionDragMode.Right)
                return Cursors.SizeWE;
            if (mode == SelectionDragMode.Top || mode == SelectionDragMode.Bottom)
                return Cursors.SizeNS;
            if (mode == SelectionDragMode.TopLeft || mode == SelectionDragMode.BottomRight)
                return Cursors.SizeNWSE;
            if (mode == SelectionDragMode.TopRight || mode == SelectionDragMode.BottomLeft)
                return Cursors.SizeNESW;
            if (mode == SelectionDragMode.Move)
                return Cursors.SizeAll;
            return Cursors.Cross;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.DrawImageUnscaled(desktop, Point.Empty);
            if (selection.IsEmpty)
            {
                using (var shade = new SolidBrush(Color.FromArgb(105, Color.Black)))
                {
                    e.Graphics.FillRectangle(shade, ClientRectangle);
                }
                DrawMagnifier(e.Graphics);
                return;
            }

            using (var outside = new Region(ClientRectangle))
            using (var shade = new SolidBrush(Color.FromArgb(105, Color.Black)))
            using (var border = new Pen(Color.FromArgb(44, 137, 255), 1))
            {
                outside.Exclude(selection);
                e.Graphics.FillRegion(shade, outside);
                e.Graphics.DrawRectangle(border, selection);
            }

            var state = e.Graphics.Save();
            e.Graphics.SetClip(selection);
            foreach (var annotation in annotations)
            {
                annotation.Draw(e.Graphics, desktop);
            }
            if (drawing != null)
            {
                drawing.Draw(e.Graphics, desktop);
            }
            e.Graphics.Restore(state);
            DrawSelectionChrome(e.Graphics);
            DrawToolbarShadow(e.Graphics);
        }

        private void DrawToolbarShadow(Graphics graphics)
        {
            if (!toolbar.Visible)
            {
                return;
            }
            var shadow = toolbar.Bounds;
            shadow.Inflate(5, 4);
            shadow.Offset(0, 3);
            using (var path = ToolbarButton.RoundedRectangle(shadow, 12))
            using (var brush = new SolidBrush(Color.FromArgb(48, Color.Black)))
            {
                graphics.FillPath(brush, path);
            }
            if (optionsToolbar.Visible)
            {
                shadow = optionsToolbar.Bounds;
                shadow.Inflate(4, 3);
                shadow.Offset(0, 3);
                using (var optionPath = ToolbarButton.RoundedRectangle(shadow, 11))
                using (var optionBrush = new SolidBrush(Color.FromArgb(42, Color.Black)))
                {
                    graphics.FillPath(optionBrush, optionPath);
                }
            }
        }

        private void DrawSelectionChrome(Graphics graphics)
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var points = new[]
            {
                new Point(selection.Left, selection.Top),
                new Point(selection.Left + selection.Width / 2, selection.Top),
                new Point(selection.Right, selection.Top),
                new Point(selection.Left, selection.Top + selection.Height / 2),
                new Point(selection.Right, selection.Top + selection.Height / 2),
                new Point(selection.Left, selection.Bottom),
                new Point(selection.Left + selection.Width / 2, selection.Bottom),
                new Point(selection.Right, selection.Bottom)
            };
            using (var fill = new SolidBrush(Color.White))
            using (var outline = new Pen(Color.FromArgb(44, 137, 255), 1))
            {
                foreach (var point in points)
                {
                    var handle = new Rectangle(point.X - 3, point.Y - 3, 6, 6);
                    graphics.FillEllipse(fill, handle);
                    graphics.DrawEllipse(outline, handle);
                }
            }

            var sizeText = Strings.Format("ImageDimensions", selection.Width, selection.Height);
            using (var font = new Font("Segoe UI", 14, FontStyle.Regular, GraphicsUnit.Pixel))
            {
                var textSize = TextRenderer.MeasureText(sizeText, font,
                    Size.Empty, TextFormatFlags.NoPadding);
                var x = selection.Left;
                var y = Math.Max(6, selection.Top - textSize.Height - 16);
                var box = new Rectangle(x, y, textSize.Width + 24, textSize.Height + 10);
                var shadow = box;
                shadow.Offset(0, 3);
                using (var shadowPath = ToolbarButton.RoundedRectangle(shadow, 8))
                using (var shadowBrush = new SolidBrush(Color.FromArgb(42, Color.Black)))
                {
                    graphics.FillPath(shadowBrush, shadowPath);
                }
                using (var path = ToolbarButton.RoundedRectangle(box, 8))
                using (var brush = new SolidBrush(Color.White))
                {
                    graphics.FillPath(brush, path);
                }
                TextRenderer.DrawText(graphics, sizeText, font,
                    new Rectangle(box.Left + 12, box.Top + 5, textSize.Width, textSize.Height),
                    Color.FromArgb(17, 24, 39), TextFormatFlags.NoPadding);
            }
        }

        private void BeginTextEditor(Point location)
        {
            CommitTextEditor();
            textEditor.Text = "";
            textEditor.Location = new Point(
                Math.Max(selection.Left, Math.Min(selection.Right - textEditor.Width, location.X)),
                Math.Max(selection.Top, Math.Min(selection.Bottom - textEditor.Height, location.Y)));
            textEditor.Visible = true;
            textEditor.BringToFront();
            textEditor.Focus();
        }

        private void CommitTextEditor()
        {
            if (!textEditor.Visible)
            {
                return;
            }
            var value = textEditor.Text.Trim();
            var location = textEditor.Location;
            textEditor.Visible = false;
            if (value.Length > 0)
            {
                annotations.Add(new TextAnnotation
                {
                    Location = location,
                    Text = value,
                    Color = annotationColor,
                    FontSize = textFontSize,
                    Bold = textBold
                });
                UpdateUndoState();
                Invalidate();
            }
        }

        private void TextEditorKeyDown(object sender, KeyEventArgs e)
        {
            if (textEditor.Composing) return;
            if (e.KeyCode == Keys.Enter)
            {
                CommitTextEditor();
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Escape)
            {
                textEditor.Text = "";
                textEditor.Visible = false;
                Focus();
                e.SuppressKeyPress = true;
            }
        }

        private void DrawMagnifier(Graphics graphics)
        {
            const int sourceSize = 15;
            const int targetSize = 120;
            var source = new Rectangle(
                Math.Max(0, Math.Min(desktop.Width - sourceSize, cursorPoint.X - sourceSize / 2)),
                Math.Max(0, Math.Min(desktop.Height - sourceSize, cursorPoint.Y - sourceSize / 2)),
                sourceSize, sourceSize);
            var x = Math.Min(ClientSize.Width - targetSize - 12, cursorPoint.X + 24);
            var y = Math.Min(ClientSize.Height - targetSize - 12, cursorPoint.Y + 24);
            var target = new Rectangle(Math.Max(8, x), Math.Max(8, y), targetSize, targetSize);
            graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            graphics.PixelOffsetMode = PixelOffsetMode.Half;
            graphics.DrawImage(desktop, target, source, GraphicsUnit.Pixel);
            graphics.DrawRectangle(Pens.White, target);
            graphics.DrawLine(Pens.Red, target.Left + targetSize / 2, target.Top,
                target.Left + targetSize / 2, target.Bottom);
            graphics.DrawLine(Pens.Red, target.Left, target.Top + targetSize / 2,
                target.Right, target.Top + targetSize / 2);
        }

        private Point ClampToSelection(Point point)
        {
            return new Point(
                Math.Max(selection.Left, Math.Min(selection.Right, point.X)),
                Math.Max(selection.Top, Math.Min(selection.Bottom, point.Y)));
        }

        private void PositionToolbar()
        {
            toolbar.PerformLayout();
            var x = Math.Max(0, Math.Min(ClientSize.Width - toolbar.Width, selection.Right - toolbar.Width));
            var y = selection.Bottom + 8;
            if (y + toolbar.Height > ClientSize.Height)
            {
                y = Math.Max(0, selection.Top - toolbar.Height - 8);
            }
            toolbar.Location = new Point(x, y);
            toolbar.BringToFront();
            if (optionsToolbar.Visible)
            {
                PositionOptionsToolbar();
            }
        }

        private void PositionOptionsToolbar()
        {
            optionsToolbar.PerformLayout();
            var x = Math.Max(0, Math.Min(ClientSize.Width - optionsToolbar.Width, toolbar.Left));
            var y = toolbar.Bottom + 4;
            if (y + optionsToolbar.Height > ClientSize.Height)
            {
                y = Math.Max(0, toolbar.Top - optionsToolbar.Height - 4);
            }
            optionsToolbar.Location = new Point(x, y);
            optionsToolbar.BringToFront();
        }

        private void StartInitialCaptureMode()
        {
            var mode = InitialCaptureMode;
            InitialCaptureMode = "screenshot";
            if (mode == "ocr") OcrSelection();
            else if (mode == "scroll") StartScrollingCapture();
        }

        private void StartScrollingCapture()
        {
            CommitTextEditor();
            if (selection.Width < 80 || selection.Height < 100)
            {
                MessageBox.Show(this, Strings.Get("ScrollSmall"), Strings.Get("Scroll"));
                return;
            }
            if (annotations.Count > 0 && MessageBox.Show(this, Strings.Get("ScrollAnnotations"), Strings.Get("Scroll"),
                MessageBoxButtons.OKCancel, MessageBoxIcon.Information) != DialogResult.OK) return;
            var area = new Rectangle(PointToScreen(selection.Location), selection.Size);
            Hide();
            try
            {
                Thread.Sleep(150);
                var center = new Point(area.Left + area.Width / 2, area.Top + area.Height / 2);
                var root = ScrollNative.RootAt(center);
                if (ScrollNative.ClassName(root) == "XLMAIN" &&
                    ScrollNative.ClassName(ScrollNative.WindowFromPoint(center)) == "EXCEL7")
                {
                    var choice = MessageBox.Show(Strings.Get("SheetCaptureChoice"), Strings.Get("Scroll"),
                        MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                    if (choice == DialogResult.Cancel) return;
                    if (choice == DialogResult.Yes)
                    {
                        using (var image = ExcelSheetCapture.Capture(root))
                        using (var preview = new ScrollPreviewForm(image, null))
                        {
                            if (preview.ShowDialog() == DialogResult.OK)
                            {
                                completed = true;
                                Environment.ExitCode = 0;
                                Close();
                            }
                        }
                        return;
                    }
                }
                using (var capture = new ScrollCaptureForm(area))
                {
                    capture.ShowInTaskbar = ShowInTaskbar; // Desktop test runner can expose the same UI.
                    var result = capture.ShowDialog();
                    if (result == DialogResult.OK || capture.SavedToFile)
                    {
                        completed = true;
                        Environment.ExitCode = result == DialogResult.OK ? 0 : 1;
                        Close();
                    }
                }
            }
            catch (Exception error)
            {
                MessageBox.Show(Strings.Error("CaptureFailed", error), Strings.Get("Scroll"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (!completed && !IsDisposed) { Show(); Activate(); }
            }
        }

        private Bitmap RenderSelection()
        {
            var result = new Bitmap(selection.Width, selection.Height);
            using (var graphics = Graphics.FromImage(result))
            {
                graphics.DrawImage(desktop, new Rectangle(Point.Empty, selection.Size),
                    selection, GraphicsUnit.Pixel);
                graphics.TranslateTransform(-selection.Left, -selection.Top);
                foreach (var annotation in annotations)
                {
                    annotation.Draw(graphics, desktop);
                }
            }
            return result;
        }

        private void OcrSelection()
        {
            CommitTextEditor();
            if (selection.IsEmpty || String.IsNullOrEmpty(OcrOutputPath)) return;
            try
            {
                using (var image = RenderSelection())
                using (var output = new FileStream(OcrOutputPath, FileMode.CreateNew, FileAccess.Write))
                    image.Save(output, System.Drawing.Imaging.ImageFormat.Png);
                completed = true;
                // OCR has its own handoff; never paste the previous clipboard image.
                Environment.ExitCode = 3;
                Close();
            }
            catch (Exception error) { MessageBox.Show(this, Strings.Error("SaveFailed", error), Strings.Get("AppTitle"), MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void PinSelection()
        {
            CommitTextEditor();
            if (selection.IsEmpty) return;
            var file = Path.Combine(Path.GetTempPath(), "ZedSnap-pin-" + Guid.NewGuid().ToString("N") + ".png");
            try
            {
                using (var image = RenderSelection()) image.Save(file, System.Drawing.Imaging.ImageFormat.Png);
                var location = PointToScreen(selection.Location);
                var start = new System.Diagnostics.ProcessStartInfo(Application.ExecutablePath);
                start.UseShellExecute = false;
                start.Arguments = "--locale=" + System.Threading.Thread.CurrentThread.CurrentUICulture.Name + " --pin-image=\"" + file + "\" --pin-x=" + location.X + " --pin-y=" + location.Y + " --pin-owner=" + PinOwner.ToInt64();
                using (var process = System.Diagnostics.Process.Start(start)) { }
                completed = true;
                Environment.ExitCode = 1;
                Close();
            }
            catch (Exception error)
            {
                if (File.Exists(file)) File.Delete(file);
                MessageBox.Show(this, Strings.Error("CaptureFailed", error), Strings.Get("Pin"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void SaveSelection()
        {
            CommitTextEditor();
            using (var dialog = new SaveFileDialog())
            {
                dialog.Filter = Strings.Get("ImageFilter");
                dialog.DefaultExt = "png";
                dialog.FileName = "ZedSnap_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png";
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }
                try
                {
                    using (var image = RenderSelection()) image.Save(dialog.FileName);
                    completed = true;
                    // Exit code 0 is reserved for a new clipboard image.
                    Environment.ExitCode = 1;
                    Close();
                }
                catch (Exception error) { MessageBox.Show(this, Strings.Error("SaveFailed", error), Strings.Get("AppTitle"), MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        private void ForwardSelection()
        {
            CompleteSelection(4);
        }

        private void CompleteSelection(int exitCode = 0)
        {
            CommitTextEditor();
            if (selection.IsEmpty)
            {
                return;
            }
            using (var image = RenderSelection())
            {
                Exception lastError = null;
                for (var attempt = 0; attempt < 5; attempt++)
                {
                    try
                    {
                        Clipboard.SetImage(image);
                        completed = true;
                        Environment.ExitCode = exitCode;
                        Close();
                        return;
                    }
                    catch (Exception error)
                    {
                        lastError = error;
                        Thread.Sleep(50);
                    }
                }
                MessageBox.Show(this, Strings.Error("ClipboardUnavailable", lastError),
                    Strings.Get("AppTitle"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void CancelCapture()
        {
            Environment.ExitCode = 1;
            Close();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (!completed && Environment.ExitCode == 0)
            {
                Environment.ExitCode = 1;
            }
            desktop.Dispose();
            base.OnFormClosed(e);
        }

        internal static Rectangle NormalizeRectangle(Point first, Point second)
        {
            return Rectangle.FromLTRB(
                Math.Min(first.X, second.X),
                Math.Min(first.Y, second.Y),
                Math.Max(first.X, second.X),
                Math.Max(first.Y, second.Y));
        }

        internal static Rectangle SquareFromPoints(Point first, Point second)
        {
            var size = Math.Min(Math.Abs(second.X - first.X),
                Math.Abs(second.Y - first.Y));
            var corner = new Point(
                first.X + (second.X >= first.X ? size : -size),
                first.Y + (second.Y >= first.Y ? size : -size));
            return NormalizeRectangle(first, corner);
        }
    }

    internal sealed class PinCloseButton : Button
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Color.White);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(Color.FromArgb(255, 77, 45), 2))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                e.Graphics.DrawLine(pen, 5, 5, Width - 6, Height - 6);
                e.Graphics.DrawLine(pen, Width - 6, 5, 5, Height - 6);
            }
        }
    }

    internal sealed class PinnedImageForm : Form
    {
        private readonly Bitmap image;
        private Size displaySize;
        private double displayScale;
        private readonly Button closeButton;
        private readonly System.Windows.Forms.Timer hoverTimer;
        private const string PinWindowProperty = "ZedSnap.PinnedImage.Window.v1";
        private delegate bool EnumWindowCallback(IntPtr window, IntPtr parameter);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowCallback callback, IntPtr parameter);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool SetProp(IntPtr window, string name, IntPtr value);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetProp(IntPtr window, string name);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr RemoveProp(IntPtr window, string name);
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
        private Point dragOrigin;
        private Point windowOrigin;

        internal PinnedImageForm(Bitmap source, Point location)
        {
            image = new Bitmap(source);
            Text = Strings.Get("Pin");
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            ShowInTaskbar = false;
            DoubleBuffered = true;
            var workArea = ScreenToolForm.PinOwner != IntPtr.Zero
                ? Screen.FromHandle(ScreenToolForm.PinOwner).WorkingArea
                : Screen.FromRectangle(new Rectangle(location, source.Size)).WorkingArea;
            var scale = Math.Min(1.0, Math.Min((workArea.Width * 0.6 - 2) / image.Width,
                (workArea.Height * 0.6 - 2) / image.Height));
            SetImageScale(scale);
            Location = new Point(workArea.Left + (workArea.Width - Width) / 2,
                workArea.Top + (workArea.Height - Height) / 2);
            closeButton = new PinCloseButton();
            closeButton.AccessibleName = Strings.Get("ClosePin");
            closeButton.Size = new Size(24, 24);
            closeButton.Location = new Point(ClientSize.Width - 28, 4);
            closeButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            closeButton.BackColor = Color.White;
            closeButton.ForeColor = Color.FromArgb(255, 77, 45);
            closeButton.FlatStyle = FlatStyle.Flat;
            closeButton.FlatAppearance.BorderSize = 0;
            closeButton.TabStop = false;
            using (var circle = new GraphicsPath())
            {
                circle.AddEllipse(0, 0, 24, 24);
                closeButton.Region = new Region(circle);
            }
            closeButton.Click += delegate { Close(); };
            closeButton.Visible = false;
            Controls.Add(closeButton);
            ContextMenuStrip = new ContextMenuStrip();
            ContextMenuStrip.Items.Add(Strings.Get("PinCopy"), null, delegate { CopyImage(); });
            ContextMenuStrip.Items.Add(Strings.Get("PinSaveAs"), null, delegate { SaveImage(); });
            ContextMenuStrip.Items.Add(Strings.Get("PinClose"), null, delegate { Close(); });
            ContextMenuStrip.Items.Add(Strings.Get("PinCloseAll"), null, delegate { CloseAllPins(); });
            ContextMenuStrip.Items.Add(Strings.Get("PinOriginalSize"), null, delegate { SetImageScale(1.0); });
            hoverTimer = new System.Windows.Forms.Timer();
            hoverTimer.Interval = 100;
            hoverTimer.Tick += delegate { UpdateHover(Cursor.Position); };
            hoverTimer.Start();
        }

        internal void UpdateHover(Point screenPoint)
        {
            closeButton.Visible = Visible && RectangleToScreen(ClientRectangle).Contains(screenPoint);
        }

        private void SetImageScale(double scale)
        {
            var center = new Point(Left + Width / 2, Top + Height / 2);
            displayScale = scale;
            displaySize = new Size(Math.Max(1, (int)Math.Round(image.Width * scale)),
                Math.Max(1, (int)Math.Round(image.Height * scale)));
            ClientSize = new Size(Math.Max(36, displaySize.Width + 2), Math.Max(36, displaySize.Height + 2));
            Location = new Point(center.X - Width / 2, center.Y - Height / 2);
            Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            SetImageScale(Math.Max(0.1, Math.Min(4.0, displayScale * Math.Pow(1.1, e.Delta / 120.0))));
            base.OnMouseWheel(e);
        }

        private void CopyImage()
        {
            Exception lastError = null;
            for (var attempt = 0; attempt < 5; attempt++)
            {
                try { Clipboard.SetImage(image); return; }
                catch (Exception error) { lastError = error; Thread.Sleep(50); }
            }
            MessageBox.Show(this, Strings.Error("ClipboardUnavailable", lastError), Strings.Get("Pin"));
        }

        private void SaveImage()
        {
            using (var dialog = new SaveFileDialog())
            {
                dialog.Filter = "PNG (*.png)|*.png";
                dialog.DefaultExt = "png";
                dialog.FileName = "ZedSnap_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png";
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try { image.Save(dialog.FileName, System.Drawing.Imaging.ImageFormat.Png); }
                catch (Exception error) { MessageBox.Show(this, Strings.Error("SaveFailed", error), Strings.Get("Pin")); }
            }
        }

        internal static void CloseAllPins()
        {
            // Pins run in separate processes. Target only marked pin windows on this desktop.
            EnumWindows(delegate(IntPtr window, IntPtr parameter)
            {
                if (GetProp(window, PinWindowProperty) != IntPtr.Zero)
                    PostMessage(window, 0x0010, IntPtr.Zero, IntPtr.Zero);
                return true;
            }, IntPtr.Zero);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            SetProp(Handle, PinWindowProperty, new IntPtr(1));
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            RemoveProp(Handle, PinWindowProperty);
            base.OnHandleDestroyed(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Color.White);
            e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            e.Graphics.DrawImage(image, new Rectangle(new Point(1, 1), displaySize),
                new Rectangle(Point.Empty, image.Size), GraphicsUnit.Pixel);
            using (var border = new Pen(Color.FromArgb(180, 175, 245)))
                e.Graphics.DrawRectangle(border, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
            base.OnPaint(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            dragOrigin = Cursor.Position;
            windowOrigin = Location;
            Capture = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (Capture && e.Button == MouseButtons.Left)
                Location = new Point(windowOrigin.X + Cursor.Position.X - dragOrigin.X,
                    windowOrigin.Y + Cursor.Position.Y - dragOrigin.Y);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            Capture = false;
            base.OnMouseUp(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (hoverTimer != null) hoverTimer.Dispose();
                if (ContextMenuStrip != null) ContextMenuStrip.Dispose();
                image.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            string systemLocale = Thread.CurrentThread.CurrentUICulture.Name;
            string requestedLocale = null;
            string pinImage = null;
            int pinX = 0, pinY = 0;
            var selfTest = false;
            var routeTargets = false;
            var excelExportOnly = false;
            var captureDelay = 1500;
            var defaultWatermark = "watermark";
            foreach (var arg in args)
            {
                if (arg.StartsWith("--pin-image=")) pinImage = arg.Substring(12);
                else if (arg.StartsWith("--pin-owner="))
                {
                    int owner;
                    if (Int32.TryParse(arg.Substring("--pin-owner=".Length), out owner))
                        ScreenToolForm.PinOwner = new IntPtr(owner);
                }
                else if (arg.StartsWith("--pin-x=")) Int32.TryParse(arg.Substring(8), out pinX);
                else if (arg.StartsWith("--pin-y=")) Int32.TryParse(arg.Substring(8), out pinY);
                else if (arg == "--self-test")
                {
                    selfTest = true;
                }
                else if (arg.StartsWith("--ocr-output=", StringComparison.OrdinalIgnoreCase))
                {
                    ScreenToolForm.OcrOutputPath = Path.GetFullPath(arg.Substring("--ocr-output=".Length));
                }
                else if (arg.StartsWith("--capture-mode=", StringComparison.OrdinalIgnoreCase))
                {
                    var mode = arg.Substring("--capture-mode=".Length);
                    if (mode == "screenshot" || mode == "ocr" || mode == "scroll")
                        ScreenToolForm.InitialCaptureMode = mode;
                }
                else if (arg == "--route-targets")
                {
                    routeTargets = true;
                }
                else if (arg == "--enable-forward") ScreenToolForm.EnableForward = true;
                else if (arg == "--excel-export-only")
                {
                    routeTargets = true;
                    excelExportOnly = true;
                }
                else if (arg.StartsWith("--locale=", StringComparison.OrdinalIgnoreCase))
                {
                    requestedLocale = arg.Substring("--locale=".Length);
                    Strings.SetLocale(requestedLocale);
                }
                else if (arg.StartsWith("--delay=", StringComparison.OrdinalIgnoreCase))
                {
                    int requestedDelay;
                    if (Int32.TryParse(arg.Substring("--delay=".Length), out requestedDelay))
                    {
                        captureDelay = Math.Max(0, Math.Min(10000, requestedDelay));
                    }
                }
                else if (arg.StartsWith("--watermark=", StringComparison.OrdinalIgnoreCase))
                {
                    defaultWatermark = arg.Substring("--watermark=".Length);
                }
            }

            if (selfTest)
            {
                Strings.SetLocale("zh-CN");
                if (Strings.Get("Save") != "保存" || Strings.Get("Step") != "序号" ||
                    Strings.Get("Watermark") != "水印" || Strings.Get("Shape") != "形状")
                {
                    return 2;
                }
                Strings.SetLocale("en");
                if (Strings.Get("Save") != "Save")
                {
                    return 3;
                }
                using (var bitmap = new Bitmap(64, 64))
                using (var graphics = Graphics.FromImage(bitmap))
                {
                    graphics.Clear(Color.White);
                    var shapes = new[]
                    {
                        ShapeKind.StraightRectangle,
                        ShapeKind.RoundedRectangle,
                        ShapeKind.Circle,
                        ShapeKind.Oval
                    };
                    foreach (var shape in shapes)
                    {
                        new ShapeAnnotation
                        {
                            Tool = Tool.Rectangle,
                            Shape = shape,
                            Start = new Point(4, 4),
                            End = new Point(60, 48)
                        }.Draw(graphics, bitmap);
                    }
                    var square = ScreenToolForm.SquareFromPoints(
                        new Point(4, 4), new Point(60, 48));
                    if (square.Width != square.Height)
                    {
                        return 4;
                    }
                    new StepAnnotation
                    {
                        Location = new Point(32, 32),
                        Number = 1
                    }.Draw(graphics, bitmap);
                    new WatermarkAnnotation
                    {
                        Bounds = new Rectangle(0, 0, 64, 64),
                        Text = "ZedSnap"
                    }.Draw(graphics, bitmap);
                }
                if (!ExcelRangeCapture.IsWithinLimits(1000, 1000) ||
                    ExcelRangeCapture.IsWithinLimits(100000, 100000))
                {
                    return 5;
                }
                return 0;
            }

            ScreenToolForm.SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args.Length == 0 || (Array.IndexOf(args, "--tray") >= 0 &&
                Array.TrueForAll(args, arg => arg == "--tray" || arg.StartsWith("--locale=", StringComparison.OrdinalIgnoreCase))))
            {
                TrayWindow.RunResident(systemLocale, requestedLocale);
                return 0;
            }
            if (pinImage != null)
            {
                using (var source = new Bitmap(pinImage))
                using (var pin = new PinnedImageForm(source, new Point(pinX, pinY)))
                {
                    source.Dispose();
                    // Only remove temporary handoff images created by this tool.
                    if (Path.GetDirectoryName(Path.GetFullPath(pinImage)) == Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar)
                        && Path.GetFileName(pinImage).StartsWith("ZedSnap-pin-")) File.Delete(pinImage);
                    Application.Run(pin);
                }
                return 1;
            }
            if (captureDelay > 0)
            {
                Thread.Sleep(captureDelay);
            }
            if (routeTargets && ExcelRangeCapture.TryCopySelectedOrUsedRange())
            {
                return 0;
            }
            if (excelExportOnly)
            {
                try
                {
                    var diagnosticDirectory = Path.Combine(Path.GetTempPath(), "ZedSnapCapture");
                    Directory.CreateDirectory(diagnosticDirectory);
                    File.WriteAllText(Path.Combine(diagnosticDirectory, "excel-export-diagnostic.txt"),
                        ExcelRangeCapture.LastFailureCode + ";" + ExcelRangeCapture.LastDetails);
                }
                catch { }
                return 10 + ExcelRangeCapture.LastFailureCode;
            }
            Environment.ExitCode = 1;
            Application.Run(new ScreenToolForm(defaultWatermark));
            return Environment.ExitCode;
        }
    }
}
