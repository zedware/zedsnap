using System;
using System.Drawing;
using System.Reflection;

internal static class MosaicTests
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.NonPublic;

    private static int Main(string[] args)
    {
        var type = Assembly.LoadFrom(args[0]).GetType("ZedSnap.MosaicAnnotation", true);
        foreach (var block in new[] { 6, 10, 16 })
        foreach (var grayscale in new[] { false, true })
        {
            using (var source = new Bitmap(37, 29))
            using (var output = new Bitmap(37, 29))
            {
                for (var y = 0; y < source.Height; y++)
                for (var x = 0; x < source.Width; x++)
                    source.SetPixel(x, y, Color.FromArgb(x * 7 % 256, y * 9 % 256, (x + y) * 3 % 256));
                var annotation = Activator.CreateInstance(type, true);
                if ((bool)type.GetField("Grayscale", Members).GetValue(annotation))
                    throw new Exception("Color must remain the default.");
                type.GetField("Bounds", Members).SetValue(annotation, new Rectangle(1, 2, 34, 25));
                type.GetField("BlockSize", Members).SetValue(annotation, block);
                type.GetField("Grayscale", Members).SetValue(annotation, grayscale);
                type.GetMethod("Translate", Members).Invoke(annotation, new object[] { 2, 3 });
                var bounds = new Rectangle(3, 5, 34, 24);
                using (var graphics = Graphics.FromImage(output))
                {
                    graphics.Clear(Color.Magenta);
                    type.GetMethod("Draw", Members).Invoke(annotation, new object[] { graphics, source });
                }
                for (var y = 0; y < output.Height; y++)
                for (var x = 0; x < output.Width; x++)
                {
                    var expected = Color.Magenta;
                    if (bounds.Contains(x, y))
                    {
                        var bx = bounds.X + (x - bounds.X) / block * block;
                        var by = bounds.Y + (y - bounds.Y) / block * block;
                        expected = source.GetPixel(Math.Min(bx + block / 2, 36), Math.Min(by + block / 2, 28));
                        if (grayscale)
                        {
                            var luminance = (int)Math.Round(expected.R * 0.299 + expected.G * 0.587 + expected.B * 0.114,
                                MidpointRounding.AwayFromZero);
                            expected = Color.FromArgb(luminance, luminance, luminance);
                        }
                    }
                    if (output.GetPixel(x, y).ToArgb() != expected.ToArgb())
                        throw new Exception("Unexpected mosaic pixel at " + x + "," + y + "; block=" + block + "; grayscale=" + grayscale);
                }
            }
        }
        Console.WriteLine("PASS: color default, grayscale luminance, all block sizes, translated/clipped bounds and untouched pixels.");
        return 0;
    }
}