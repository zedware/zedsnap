using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.InteropServices;

internal static class MosaicBridge
{
    [DllImport("zedsnap_core.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern int zed_mosaic(IntPtr source, UIntPtr sourceLength,
        IntPtr output, UIntPtr outputLength, uint width, uint height, UIntPtr stride,
        int x, int y, uint rectWidth, uint rectHeight, uint block, byte grayscale);

    private static void Main(string[] args)
    {
        const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
        var type = Assembly.LoadFrom(args[0]).GetType("ZedSnap.MosaicAnnotation", true);
        var image = new Rectangle(0, 0, 37, 29);
        using (var source = new Bitmap(image.Width, image.Height))
        using (var expected = new Bitmap(image.Width, image.Height))
        using (var actual = new Bitmap(image.Width, image.Height))
        {
            for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++)
                source.SetPixel(x, y, Color.FromArgb(x * 7, y * 9, (x + y) * 3));

            foreach (var bounds in new[] { new Rectangle(3, 5, 34, 25), new Rectangle(-2, -3, 19, 21) })
            foreach (var block in new[] { 6, 10, 16 })
            foreach (var gray in new[] { false, true })
            {
                var annotation = Activator.CreateInstance(type, true);
                type.GetField("Bounds", fields).SetValue(annotation, bounds);
                type.GetField("BlockSize", fields).SetValue(annotation, block);
                type.GetField("Grayscale", fields).SetValue(annotation, gray);
                using (var graphics = Graphics.FromImage(expected))
                {
                    graphics.Clear(Color.Magenta);
                    type.GetMethod("Draw", fields).Invoke(annotation, new object[] { graphics, source });
                }
                using (var graphics = Graphics.FromImage(actual)) graphics.Clear(Color.Magenta);
                var src = source.LockBits(image, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                var dst = actual.LockBits(image, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
                try
                {
                    if (src.Stride <= 0 || src.Stride != dst.Stride) throw new Exception("Unexpected stride");
                    var length = new UIntPtr((uint)(src.Stride * image.Height));
                    if (zed_mosaic(src.Scan0, length, dst.Scan0, length, (uint)image.Width,
                        (uint)image.Height, new UIntPtr((uint)src.Stride), bounds.X, bounds.Y,
                        (uint)bounds.Width, (uint)bounds.Height, (uint)block, (byte)(gray ? 1 : 0)) != 0)
                        throw new Exception("Rust rejected valid input");
                }
                finally
                {
                    source.UnlockBits(src);
                    actual.UnlockBits(dst);
                }
                for (int y = 0; y < image.Height; y++)
                for (int x = 0; x < image.Width; x++)
                    if (actual.GetPixel(x, y).ToArgb() != expected.GetPixel(x, y).ToArgb())
                        throw new Exception(String.Format("Mismatch at {0},{1}, bounds={2}, block={3}, gray={4}", x, y, bounds, block, gray));
            }
        }
        Console.WriteLine("PASS: Windows and Rust mosaic pixels match.");
    }
}
