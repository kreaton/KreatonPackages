using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// The Kreaton Packages icon: a walnut bookcase, its shelves holding books and app boxes in the store page's card
// colours, one of them a gold box with the install arrow.
// Usage, from the repository root: dotnet run --project tools/IconMaker -- KreatonPackages
internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var root = args.Length > 0 ? args[0] : Directory.GetCurrentDirectory();
        var assets = Path.Combine(root, "Assets");
        Directory.CreateDirectory(assets);

        int[] sizes = [16, 20, 24, 32, 40, 48, 64, 96, 128, 256];
        var frames = sizes.Select(s => (Size: s, Bitmap: Render(s))).ToList();
        WriteIco(Path.Combine(assets, "app.ico"), frames);
        WritePng(Path.Combine(assets, "kreatonpackages.png"), Render(176));   // the store page's icon size
        WritePng(Path.Combine(assets, "icon-512.png"), Render(512));
        Console.WriteLine($"Wrote app.ico ({string.Join(", ", sizes)}) and the PNGs in {assets}");
        return 0;
    }

    private static BitmapSource Render(int size)
    {
        bool detailed = size >= 40;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.PushTransform(new ScaleTransform(size / 256.0, size / 256.0));
            Draw(dc, detailed);
            dc.Pop();
        }
        var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    private static Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);
    private static Brush Solid(string hex) => new SolidColorBrush(C(hex));
    private static LinearGradientBrush Vertical(params (string Color, double At)[] stops)
    {
        var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        foreach (var (color, at) in stops) brush.GradientStops.Add(new GradientStop(C(color), at));
        return brush;
    }
    private static LinearGradientBrush Horizontal(params (string Color, double At)[] stops)
    {
        var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
        foreach (var (color, at) in stops) brush.GradientStops.Add(new GradientStop(C(color), at));
        return brush;
    }

    const string Ink = "#24160C";       // outlines
    const string Navy = "#1D3050";   // the install arrow
    const string Gold = "#D9B23A";

    private static void Draw(DrawingContext dc, bool detailed)
    {
        // The bookcase spans x 30..226, y 72..248 in its own drawing: enlarge it to fill the icon, centred
        dc.PushTransform(new TranslateTransform(128, 130));
        dc.PushTransform(new ScaleTransform(1.22, 1.22));
        dc.PushTransform(new TranslateTransform(-128, -160));
        DrawBookcase(dc, detailed);
        dc.Pop();
        dc.Pop();
        dc.Pop();
    }

    private static void DrawBookcase(DrawingContext dc, bool detailed)
    {
        double line = detailed ? 4.2 : 7.5;   // outlines get relatively heavier when small, so they still show
        var outline = new Pen(Solid(Ink), line) { LineJoin = PenLineJoin.Round };

        // ---- the bookcase ----
        var wood = Horizontal(("#9A6239", 0), ("#B57A4A", 0.45), ("#8A5530", 1));
        dc.DrawRoundedRectangle(wood, outline, new Rect(38, 84, 180, 160), 12, 12);
        var cavity = Vertical(("#3A2414", 0), ("#4E321D", 1));
        dc.DrawRoundedRectangle(cavity, new Pen(Solid(Ink), line * 0.6), new Rect(54, 98, 148, 128), 4, 4);
        // The shelf between the two rows
        dc.DrawRectangle(Vertical(("#C68B57", 0), ("#9A6239", 1)), new Pen(Solid(Ink), line * 0.6), new Rect(50, 158, 156, 12));
        // Feet
        dc.DrawRoundedRectangle(Solid("#6E4223"), outline, new Rect(52, 238, 26, 10), 3, 3);
        dc.DrawRoundedRectangle(Solid("#6E4223"), outline, new Rect(178, 238, 26, 10), 3, 3);
        dc.DrawRoundedRectangle(wood, outline, new Rect(38, 84, 180, 156), 12, 12);   // body over the feet' tops
        dc.DrawRoundedRectangle(cavity, new Pen(Solid(Ink), line * 0.6), new Rect(54, 98, 148, 128), 4, 4);
        dc.DrawRectangle(Vertical(("#C68B57", 0), ("#9A6239", 1)), new Pen(Solid(Ink), line * 0.6), new Rect(50, 158, 156, 12));

        // ---- top shelf: books in the store's colours ----
        var top = detailed
            ? new (double X, double W, double H, string Color)[]
            {
                (60, 18, 52, "#1C7ED6"), (79, 14, 44, "#E67700"), (94, 20, 56, "#2F9E44"),
                (115, 13, 40, "#E03131"), (129, 18, 50, "#7950F2"), (148, 15, 46, "#0C8599"),
            }
            : new (double, double, double, string)[]
            {
                (60, 26, 52, "#1C7ED6"), (88, 22, 44, "#E67700"), (112, 26, 56, "#2F9E44"), (140, 20, 46, "#E03131"),
            };
        foreach (var (x, w, h, color) in top) Book(dc, x, 158 - h, w, h, color, detailed, line);
        if (detailed)
        {
            // One book leaning against the side
            dc.PushTransform(new RotateTransform(16, 185, 158));
            Book(dc, 170, 112, 15, 46, "#E64980", detailed, line);
            dc.Pop();
        }
        else Book(dc, 166, 116, 26, 42, "#7950F2", detailed, line);

        // ---- bottom shelf: app boxes, one with the install arrow ----
        Box(dc, new Rect(62, 184, 46, 42), Gold, arrow: true, detailed, line);
        Box(dc, new Rect(112, 194, 36, 32), "#4DABF7", arrow: false, detailed, line);
        if (detailed)
        {
            Book(dc, 154, 180, 14, 46, "#1D7A4B", detailed, line);
            Book(dc, 170, 186, 14, 40, "#C8102E", detailed, line);
            Book(dc, 186, 182, 11, 44, "#3B5BDB", detailed, line);
        }
        else Box(dc, new Rect(152, 188, 42, 38), "#2F9E44", arrow: false, detailed, line);

        // ---- the top board, a little wider than the bookcase ----
        dc.DrawRoundedRectangle(Vertical(("#C68B57", 0), ("#9A6239", 1)), outline, new Rect(30, 72, 196, 18), 6, 6);
        if (detailed)
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(70, 255, 240, 210)), null, new Rect(38, 75, 180, 4), 2, 2);
    }

    private static void Book(DrawingContext dc, double x, double y, double w, double h, string color, bool detailed, double line)
    {
        var c = C(color);
        var light = Color.FromRgb((byte)Math.Min(255, c.R + 40), (byte)Math.Min(255, c.G + 40), (byte)Math.Min(255, c.B + 40));
        var brush = new LinearGradientBrush(light, c, new Point(0, 0), new Point(1, 0));
        dc.DrawRoundedRectangle(brush, new Pen(Solid(Ink), line * 0.6), new Rect(x, y, w, h), 2, 2);
        if (detailed)
        {
            // Two bands on the spine
            var band = new SolidColorBrush(Color.FromArgb(150, 255, 244, 214));
            dc.DrawRectangle(band, null, new Rect(x + 2, y + 7, w - 4, 3));
            dc.DrawRectangle(band, null, new Rect(x + 2, y + h - 11, w - 4, 3));
        }
    }

    private static void Box(DrawingContext dc, Rect r, string color, bool arrow, bool detailed, double line)
    {
        var c = C(color);
        var light = Color.FromRgb((byte)Math.Min(255, c.R + 35), (byte)Math.Min(255, c.G + 35), (byte)Math.Min(255, c.B + 35));
        dc.DrawRoundedRectangle(new LinearGradientBrush(light, c, 90), new Pen(Solid(Ink), line * 0.6), r, 4, 4);
        if (detailed && !arrow)
            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(120, 255, 255, 255)), null, new Rect(r.X + r.Width / 2 - 3, r.Y + 2, 6, r.Height - 4));
        if (arrow)
        {
            // The install arrow, pointing down into the box
            double cx = r.X + r.Width / 2, t = r.Y + r.Height * 0.2, b = r.Y + r.Height * 0.82;
            var g = new StreamGeometry();
            using (var s = g.Open())
            {
                double sw = r.Width * 0.13, hw = r.Width * 0.3, hy = r.Y + r.Height * 0.5;
                s.BeginFigure(new Point(cx - sw, t), true, true);
                s.LineTo(new Point(cx + sw, t), true, false);
                s.LineTo(new Point(cx + sw, hy), true, false);
                s.LineTo(new Point(cx + hw, hy), true, false);
                s.LineTo(new Point(cx, b), true, false);
                s.LineTo(new Point(cx - hw, hy), true, false);
                s.LineTo(new Point(cx - sw, hy), true, false);
            }
            g.Freeze();
            dc.DrawGeometry(Solid(Navy), null, g);
        }
    }

    private static void WritePng(string path, BitmapSource bitmap)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    private static byte[] Png(BitmapSource bitmap)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    private static void WriteIco(string path, List<(int Size, BitmapSource Bitmap)> frames)
    {
        var images = frames.Select(f => f.Size >= 256 ? Png(f.Bitmap) : Dib(f.Bitmap)).ToList();
        using var writer = new BinaryWriter(File.Create(path));
        writer.Write((short)0);
        writer.Write((short)1);
        writer.Write((short)frames.Count);
        int offset = 6 + 16 * frames.Count;
        for (int i = 0; i < frames.Count; i++)
        {
            var size = frames[i].Size;
            writer.Write((byte)(size >= 256 ? 0 : size));
            writer.Write((byte)(size >= 256 ? 0 : size));
            writer.Write((byte)0);
            writer.Write((byte)0);
            writer.Write((short)1);
            writer.Write((short)32);
            writer.Write(images[i].Length);
            writer.Write(offset);
            offset += images[i].Length;
        }
        foreach (var image in images) writer.Write(image);
    }

    private static byte[] Dib(BitmapSource bitmap)
    {
        int size = bitmap.PixelWidth;
        // Straight (not premultiplied) alpha, as icons expect.
        var straight = new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0);
        var pixels = new byte[size * size * 4];
        straight.CopyPixels(pixels, size * 4, 0);
        int maskStride = ((size + 31) / 32) * 4;

        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(40);
        writer.Write(size);
        writer.Write(size * 2); // colour rows plus mask rows
        writer.Write((short)1);
        writer.Write((short)32);
        writer.Write(0);
        writer.Write(size * size * 4 + maskStride * size);
        writer.Write(0);
        writer.Write(0);
        writer.Write(0);
        writer.Write(0);
        for (int y = size - 1; y >= 0; y--) writer.Write(pixels, y * size * 4, size * 4);
        writer.Write(new byte[maskStride * size]);
        return stream.ToArray();
    }
}
