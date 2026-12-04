using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace ZedSnap
{
    // Sample every row, at 64 horizontal positions. Keep matching independent of
    // screen capture so the stitcher can be tested with known, pixel-exact pages.
    internal sealed class ScrollFrame : IDisposable
    {
        internal const int Columns = 64;
        internal readonly Bitmap Image;
        internal readonly byte[] Samples;
        internal readonly uint[] RowHashes;
        internal readonly Rectangle Content;
        internal int Height { get { return Image.Height; } }

        internal ScrollFrame(Bitmap image) : this(image, new Rectangle(Point.Empty, image.Size)) { }

        internal ScrollFrame(Bitmap image, Rectangle content)
        {
            Image = image;
            Content = content;
            if (content.Width < 9 || content.Height < 1 || !new Rectangle(Point.Empty, image.Size).Contains(content))
                throw new ArgumentException(Strings.Get("InvalidScrollBounds"));
            Samples = new byte[content.Height * Columns * 3];
            RowHashes = new uint[content.Height];
            var data = image.LockBits(new Rectangle(Point.Empty, image.Size),
                ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                var row = new byte[image.Width * 4];
                for (int y = 0; y < content.Height; y++)
                {
                    Marshal.Copy(IntPtr.Add(data.Scan0, (y + content.Top) * data.Stride), row, 0, row.Length);
                    uint hash = 2166136261;
                    for (int i = content.Left * 4; i < content.Right * 4; i++)
                        hash = unchecked((hash ^ row[i]) * 16777619);
                    RowHashes[y] = hash;
                    for (int column = 0; column < Columns; column++)
                    {
                        int x = content.Left + 4 + column * (content.Width - 9) / (Columns - 1);
                        for (int channel = 0; channel < 3; channel++)
                            Samples[(y * Columns + column) * 3 + channel] = row[x * 4 + channel];
                    }
                }
            }
            finally { image.UnlockBits(data); }
        }

        // A little tolerance allows antialiasing and a blinking text caret, but
        // not a moving page. Match both error magnitude and changed-pixel count.
        internal static double Difference(byte[] previous, byte[] next, int height,
            int offset, bool thorough)
        {
            int overlap = height - offset;
            int count = thorough ? overlap : Math.Min(48, overlap);
            long total = 0;
            int changed = 0, samples = 0;
            for (int index = 0; index < count; index++)
            {
                int y = count == 1 ? 0 : index * (overlap - 1) / (count - 1);
                int a = (y + offset) * Columns * 3;
                int b = y * Columns * 3;
                for (int column = 0; column < Columns; column++)
                {
                    int difference = 0;
                    for (int channel = 0; channel < 3; channel++)
                        difference += Math.Abs(previous[a++] - next[b++]);
                    total += difference;
                    if (difference > 30) changed++;
                    samples++;
                }
            }
            // Excel can repaint antialiased text after a semantic line scroll:
            // live captures measured 2.35% changed samples at the unique,
            // pixel-aligned overlap, while wrong offsets exceeded 15% and the
            // existing average-error gate. Keep both gates so gaps, animations
            // and ambiguous grids are still rejected rather than guessed.
            // The 48-row coarse pass can land disproportionately on glyph rows;
            // keep it permissive and let the every-row pass enforce the 3% gate.
            if (changed > samples * (thorough ? 0.03 : 0.10)) return Double.MaxValue;
            return total / (double)(samples * 3);
        }

        internal bool SameAs(ScrollFrame other)
        {
            return Image.Size == other.Image.Size && Content == other.Content &&
                Difference(Samples, other.Samples, Content.Height, 0, true) < 0.5;
        }

        public void Dispose() { Image.Dispose(); }
    }

    // Stability detection only needs geometry and sampled pixels. Retaining a
    // second full bitmap can otherwise add almost another MaxPixels allocation
    // in the 32-bit helper before any stitched output is rendered.
    internal sealed class ScrollFrameSignature
    {
        private readonly Size imageSize;
        private readonly Rectangle content;
        private readonly byte[] samples;

        internal ScrollFrameSignature(ScrollFrame frame)
        {
            imageSize = frame.Image.Size;
            content = frame.Content;
            samples = frame.Samples;
        }

        internal bool SameAs(ScrollFrame frame)
        {
            return imageSize == frame.Image.Size && content == frame.Content &&
                ScrollFrame.Difference(samples, frame.Samples, content.Height, 0, true) < 0.5;
        }
    }

    internal enum StitchResult { Added, Unchanged, NoOverlap, Limit }

    internal sealed class ScrollStitcher : IDisposable
    {
        internal const long MaxPixels = 24000000;
        internal const int MaxHeight = 30000;
        private readonly List<Bitmap> strips = new List<Bitmap>();
        private byte[] previous;
        private uint[] previousRows;
        private int frameHeight;
        private Rectangle content;
        private Size frameSize;
        private Bitmap footer;
        private int bottomTailHeight;
        internal bool HasBottomTail { get { return bottomTailHeight != 0; } }
        internal int Width { get; private set; }
        internal int Height { get; private set; }
        internal int Count { get { return strips.Count; } }

        internal static bool FitsLimits(int width, int height, int count)
        {
            return width > 0 && height > 0 && height <= MaxHeight &&
                (long)width * height <= MaxPixels && count < 512;
        }

        internal StitchResult Append(ScrollFrame frame)
        {
            if (HasBottomTail) return StitchResult.NoOverlap; // Resume must discard the final pass first.
            bool first = previous == null;
            int shift = frame.Height;
            if (previous != null)
            {
                if (frameSize != frame.Image.Size || content != frame.Content)
                    return StitchResult.NoOverlap;
                shift = ExactShift(previousRows, frame.RowHashes);
                if (shift <= 0)
                {
                    if (shift == 0 || ScrollFrame.Difference(previous, frame.Samples, frameHeight, 0, true) < 0.5)
                        return StitchResult.Unchanged;
                    shift = FindShift(previous, frame.Samples, frameHeight);
                }
                if (shift < 1) return StitchResult.NoOverlap;
            }
            if (!FitsLimits(frame.Image.Width, Height + shift, strips.Count)) return StitchResult.Limit;

            // Store only new rows, rather than every full frame or repeatedly
            // reallocating the growing image. Rejected frames never mutate state.
            var strip = frame.Image.Clone(new Rectangle(0, first ? 0 : frame.Content.Bottom - shift,
                frame.Image.Width, first ? frame.Content.Bottom : shift), PixelFormat.Format32bppArgb);
            Bitmap nextFooter = null;
            try
            {
                if (frame.Content.Bottom < frame.Height)
                    nextFooter = frame.Image.Clone(new Rectangle(0, frame.Content.Bottom, frame.Image.Width,
                        frame.Height - frame.Content.Bottom), PixelFormat.Format32bppArgb);
                strips.Add(strip);
            }
            catch { strip.Dispose(); if (nextFooter != null) nextFooter.Dispose(); throw; }
            if (footer != null) footer.Dispose();
            footer = nextFooter;
            Width = frame.Image.Width;
            frameHeight = frame.Content.Height;
            frameSize = frame.Image.Size;
            content = frame.Content;
            Height += shift;
            previous = frame.Samples;
            previousRows = frame.RowHashes;
            return StitchResult.Added;
        }

        // At page end, a short selection cannot see the viewport's final rows.
        // This frame extends the SAME screen rectangle down to the pane bottom;
        // its unchanged overlap proves the tail can be copied by coordinates.
        internal StitchResult AppendBottom(ScrollFrame frame)
        {
            if (HasBottomTail) return StitchResult.Unchanged;
            if (previous == null || footer != null || content.Bottom != frameSize.Height ||
                frame.Image.Width != frameSize.Width || frame.Content.Location != content.Location ||
                frame.Content.Width != content.Width || frame.Content.Height <= content.Height ||
                frame.Content.Bottom != frame.Height ||
                ScrollFrame.Difference(previous, frame.Samples, frameHeight, 0, true) >= 0.5)
                return StitchResult.NoOverlap;
            int extra = frame.Height - frameSize.Height;
            if (!FitsLimits(Width, Height + extra, strips.Count)) return StitchResult.Limit;
            var strip = frame.Image.Clone(new Rectangle(0, frameSize.Height, Width, extra), PixelFormat.Format32bppArgb);
            try { strips.Add(strip); }
            catch { strip.Dispose(); throw; }
            bottomTailHeight = extra;
            Height += extra;
            return StitchResult.Added;
        }

        internal void RemoveBottomTail()
        {
            if (!HasBottomTail) return;
            int last = strips.Count - 1;
            strips[last].Dispose();
            strips.RemoveAt(last);
            Height -= bottomTailHeight;
            bottomTailHeight = 0;
        }

        private IEnumerable<Bitmap> Parts()
        {
            foreach (var strip in strips) yield return strip;
            if (footer != null) yield return footer;
        }

        internal static int MaximumShift(int height)
        {
            return Math.Max(0, height - Math.Max(64, height / 3));
        }

        // Find suffixes of the previous frame that match a prefix of the next.
        // Prefix links keep even mostly blank worksheets linear in frame height.
        private static int ExactShift(uint[] previous, uint[] next)
        {
            int height = next.Length;
            var prefix = new int[height];
            for (int i = 1, length = 0; i < height; i++)
            {
                while (length > 0 && next[i] != next[length]) length = prefix[length - 1];
                if (next[i] == next[length]) length++;
                prefix[i] = length;
            }
            int overlap = 0;
            foreach (uint row in previous)
            {
                while (overlap > 0 && row != next[overlap]) overlap = prefix[overlap - 1];
                if (row == next[overlap]) overlap++;
            }
            if (overlap == height) return 0;
            int minimum = height - MaximumShift(height);
            if (overlap < minimum || prefix[overlap - 1] >= minimum) return -1;
            // A blank strip alone cannot establish a join.
            for (int i = 1; i < overlap; i++)
                if (next[i] != next[0]) return height - overlap;
            return -1;
        }

        private static int FindShift(byte[] previous, byte[] next, int height)
        {
            int maximum = MaximumShift(height);
            var scores = new double[maximum + 1];
            int best = 0;
            double bestScore = 1.8;
            for (int shift = 1; shift <= maximum; shift++)
            {
                scores[shift] = Double.MaxValue;
                // Coarse rows are a rejection-only speed path. Excel glyph rows
                // can score more noisily than the complete overlap, so only the
                // every-row pass below applies the 1.8 acceptance threshold.
                if (ScrollFrame.Difference(previous, next, height, shift, false) >= 4.5) continue;
                // Coarse samples can miss distinguishing details in grids/text.
                // Rank and compare plausible joins using every sampled row.
                double score = ScrollFrame.Difference(previous, next, height, shift, true);
                scores[shift] = score;
                // Zero is the best possible score. Two separated exact matches
                // are already ambiguous; avoid scanning a whole periodic page.
                if (score == 0 && bestScore == 0 && Math.Abs(shift - best) > 2) return -1;
                if (score < bestScore) { best = shift; bestScore = score; }
            }
            if (best == 0) return -1;
            // Repeated rows/blank regions can produce multiple plausible joins.
            // Prefer declining them to silently dropping or duplicating content.
            for (int shift = 1; shift <= maximum; shift++)
                if (Math.Abs(shift - best) > 2 && scores[shift] <= bestScore + 0.25) return -1;
            int detail = 0;
            int rowBytes = ScrollFrame.Columns * 3;
            for (int i = rowBytes; i < (height - best) * rowBytes; i++)
                if (Math.Abs(next[i] - next[i - rowBytes]) > 12) detail++;
            return detail < 128 ? -1 : best;
        }

        internal Bitmap RenderThumbnail(Size maximum)
        {
            if (Height == 0) return null;
            double scale = Math.Min(1, Math.Min(maximum.Width / (double)Width, maximum.Height / (double)Height));
            var image = new Bitmap(Math.Max(1, (int)(Width * scale)), Math.Max(1, (int)(Height * scale)));
            using (var graphics = Graphics.FromImage(image))
            {
                graphics.Clear(Color.White);
                graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
                int y = 0;
                foreach (var strip in Parts())
                {
                    int bottom = (int)Math.Round((y + strip.Height) * image.Height / (double)Height);
                    int top = (int)Math.Round(y * image.Height / (double)Height);
                    if (bottom > top) graphics.DrawImage(strip, new Rectangle(0, top, image.Width, bottom - top));
                    y += strip.Height;
                }
            }
            return image;
        }

        internal Bitmap Render()
        {
            if (Height == 0) throw new InvalidOperationException(Strings.Get("NoCapturedFrames"));
            var image = new Bitmap(Width, Height, PixelFormat.Format32bppArgb);
            try
            {
                using (var graphics = Graphics.FromImage(image))
                {
                    int y = 0;
                    foreach (var strip in Parts()) { graphics.DrawImageUnscaled(strip, 0, y); y += strip.Height; }
                }
                return image;
            }
            catch { image.Dispose(); throw; }
        }

        public void Dispose()
        {
            foreach (var strip in strips) strip.Dispose();
            strips.Clear();
            if (footer != null) { footer.Dispose(); footer = null; }
            previous = null;
        }
    }


    internal sealed class ScrollPreviewForm : Form
    {
        private readonly Bitmap image; // Owned by the capture session, not the preview.

        internal ScrollPreviewForm(Bitmap captured, string warning)
        {
            image = captured;
            Text = Strings.Format("ScrollPreviewTitle", image.Width, image.Height);
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(900, 700);
            MinimumSize = new Size(540, 360);
            ShowInTaskbar = false;
            TopMost = true;
            var canvas = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.FromArgb(226, 235, 240) };
            canvas.Controls.Add(new PictureBox { Image = image, Size = image.Size, SizeMode = PictureBoxSizeMode.Normal });
            var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 44, Padding = new Padding(6), BackColor = CapturePalette.Surface };
            var save = new Button { Text = Strings.Get("Save"), Width = 120, Height = 30 };
            var copy = new Button { Text = Strings.Get("Done"), Width = 150, Height = 30 };
            var back = new Button { Text = Strings.Get("ScrollBack"), Width = 130, Height = 30, DialogResult = DialogResult.Cancel };
            save.Click += delegate { SaveImage(); };
            copy.Click += delegate { CopyImage(); };
            bar.Controls.AddRange(new Control[] { save, copy, back });
            Controls.Add(canvas);
            Controls.Add(bar);
            if (!String.IsNullOrEmpty(warning))
                Controls.Add(new Label { Dock = DockStyle.Top, Height = 60, Padding = new Padding(8),
                    BackColor = Color.LightYellow, Text = Strings.Get("ScrollPartial") + "\n" + warning });
            AcceptButton = copy;
            CancelButton = back;
        }

        private void SaveImage()
        {
            using (var dialog = new SaveFileDialog())
            {
                dialog.Filter = Strings.Get("ImageFilter");
                dialog.DefaultExt = "png";
                dialog.FileName = "ZedSnap_scroll_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png";
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    var extension = System.IO.Path.GetExtension(dialog.FileName);
                    image.Save(dialog.FileName, String.Equals(extension, ".jpg", StringComparison.OrdinalIgnoreCase) ||
                        String.Equals(extension, ".jpeg", StringComparison.OrdinalIgnoreCase) ? ImageFormat.Jpeg : ImageFormat.Png);
                }
                catch (Exception error) { MessageBox.Show(this, Strings.Error("SaveFailed", error), Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        private void CopyImage()
        {
            for (int attempt = 0; attempt < 5; attempt++)
            {
                try { Clipboard.SetImage(image); DialogResult = DialogResult.OK; Close(); return; }
                catch (ExternalException) { Thread.Sleep(50); }
            }
            MessageBox.Show(this, Strings.Get("ClipboardUnavailable"), Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
