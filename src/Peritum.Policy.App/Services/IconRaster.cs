using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Peritum.Policy.App.Services;

/// <summary>
/// Draws the policy-pack icon offline from the shapes in docs/design/icon.svg and icon-small.svg.
/// No network and no extra package.
/// </summary>
public static class IconRaster
{
    private static readonly Color Cyan = Color.FromRgb(0x22, 0xD3, 0xEE);
    private static readonly Color Purple = Color.FromRgb(0x8B, 0x5C, 0xF6);
    private static readonly Color Fold = Color.FromRgb(0xDC, 0xE1, 0xEC);
    private static readonly Color Line = Color.FromRgb(0x9F, 0xB3, 0xD1);
    private static readonly Color Navy = Color.FromRgb(0x07, 0x13, 0x29);

    public static byte[] Png(int size, bool small)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.PushTransform(new ScaleTransform(size / 64d, size / 64d));
            if (small)
                DrawSmall(dc);
            else
                DrawFull(dc);
            dc.Pop();
        }

        var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    public static BitmapSource Bitmap(int size, bool small)
    {
        using var stream = new MemoryStream(Png(size, small));
        var image = new BitmapImage();
        image.BeginInit();
        image.StreamSource = stream;
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.EndInit();
        image.Freeze();
        return image;
    }

    public static byte[] Ico(IReadOnlyList<(int Size, bool Small)> images)
    {
        var pngs = images.Select(image => Png(image.Size, image.Small)).ToList();
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write((ushort)0);
        writer.Write((ushort)1);
        writer.Write((ushort)pngs.Count);
        var offset = 6 + (16 * pngs.Count);
        for (var i = 0; i < pngs.Count; i++)
        {
            var size = images[i].Size >= 256 ? (byte)0 : (byte)images[i].Size;
            writer.Write(size);
            writer.Write(size);
            writer.Write((byte)0);
            writer.Write((byte)0);
            writer.Write((ushort)1);
            writer.Write((ushort)32);
            writer.Write(pngs[i].Length);
            writer.Write(offset);
            offset += pngs[i].Length;
        }

        foreach (var png in pngs)
            writer.Write(png);
        return stream.ToArray();
    }

    public static byte[] AppIco() => Ico(
    [
        (16, true),
        (20, true),
        (24, true),
        (32, false),
        (40, false),
        (48, false),
        (64, false),
        (256, false)
    ]);

    public static void WriteRepo(string repoRoot)
    {
        var design = Path.Combine(repoRoot, "docs", "design");
        Directory.CreateDirectory(design);
        File.WriteAllBytes(Path.Combine(design, "PeritumAIPolicy-512.png"), Png(512, small: false));
        var ico = AppIco();
        File.WriteAllBytes(Path.Combine(design, "PeritumAIPolicy.ico"), ico);
        var project = Path.Combine(repoRoot, "src", "Peritum.Policy.App");
        Directory.CreateDirectory(project);
        File.WriteAllBytes(Path.Combine(project, "PeritumAIPolicy.ico"), ico);
    }

    private static void DrawFull(DrawingContext dc)
    {
        var tile = new Rect(4, 4, 56, 56);
        var body = new LinearGradientBrush(Cyan, Purple, new Point(0, 0), new Point(1, 1));
        body.Freeze();
        dc.DrawRoundedRectangle(body, null, tile, 14, 14);
        dc.PushOpacity(0.28);
        dc.PushClip(new RectangleGeometry(new Rect(4, 4, 56, 28)));
        dc.DrawRoundedRectangle(Brushes.White, null, tile, 14, 14);
        dc.Pop();
        dc.Pop();
        dc.PushOpacity(0.5);
        dc.DrawRoundedRectangle(Brushes.White, null, new Rect(23, 11, 26, 33), 3, 3);
        dc.Pop();
        dc.DrawGeometry(Brushes.White, null, FrontPage());
        dc.DrawGeometry(Brush(Fold), null, FoldCorner());
        dc.DrawRoundedRectangle(Brush(Line), null, new Rect(20, 28, 12, 3), 1.5, 1.5);
        dc.DrawRoundedRectangle(Brush(Line), null, new Rect(20, 34, 18, 3), 1.5, 1.5);
        dc.DrawRoundedRectangle(Brush(Navy), null, new Rect(20, 41, 18, 6), 2, 2);
    }

    private static void DrawSmall(DrawingContext dc)
    {
        var body = new LinearGradientBrush(Cyan, Purple, new Point(0, 0), new Point(1, 1));
        body.Freeze();
        dc.DrawRoundedRectangle(body, null, new Rect(2, 2, 60, 60), 13, 13);
        dc.PushOpacity(0.55);
        dc.DrawRoundedRectangle(Brushes.White, null, new Rect(25, 8, 28, 36), 4, 4);
        dc.Pop();
        dc.DrawGeometry(Brushes.White, null, SmallPage());
        dc.DrawRoundedRectangle(Brush(Navy), null, new Rect(18, 40, 20, 9), 2.5, 2.5);
    }

    private static Geometry FrontPage()
    {
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(new Point(19, 18), true, true);
            ctx.LineTo(new Point(35, 18), true, false);
            ctx.LineTo(new Point(42, 25), true, false);
            ctx.LineTo(new Point(42, 49), true, false);
            ctx.ArcTo(new Point(39, 52), new Size(3, 3), 0, false, SweepDirection.Clockwise, true, false);
            ctx.LineTo(new Point(19, 52), true, false);
            ctx.ArcTo(new Point(16, 49), new Size(3, 3), 0, false, SweepDirection.Clockwise, true, false);
            ctx.LineTo(new Point(16, 21), true, false);
            ctx.ArcTo(new Point(19, 18), new Size(3, 3), 0, false, SweepDirection.Clockwise, true, false);
        }

        geometry.Freeze();
        return geometry;
    }

    private static Geometry FoldCorner()
    {
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(new Point(35, 18), true, true);
            ctx.LineTo(new Point(35, 23), true, false);
            ctx.ArcTo(new Point(37, 25), new Size(2, 2), 0, false, SweepDirection.Counterclockwise, true, false);
            ctx.LineTo(new Point(42, 25), true, false);
        }

        geometry.Freeze();
        return geometry;
    }

    private static Geometry SmallPage()
    {
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(new Point(17, 16), true, true);
            ctx.LineTo(new Point(35, 16), true, false);
            ctx.LineTo(new Point(43, 24), true, false);
            ctx.LineTo(new Point(43, 52), true, false);
            ctx.ArcTo(new Point(39, 56), new Size(4, 4), 0, false, SweepDirection.Clockwise, true, false);
            ctx.LineTo(new Point(17, 56), true, false);
            ctx.ArcTo(new Point(13, 52), new Size(4, 4), 0, false, SweepDirection.Clockwise, true, false);
            ctx.LineTo(new Point(13, 20), true, false);
            ctx.ArcTo(new Point(17, 16), new Size(4, 4), 0, false, SweepDirection.Clockwise, true, false);
        }

        geometry.Freeze();
        return geometry;
    }

    private static SolidColorBrush Brush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
