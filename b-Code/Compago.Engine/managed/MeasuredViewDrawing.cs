using System.Globalization;

namespace Compago;

internal static class MeasuredViewDrawing
{
    internal const int Left = 94;
    internal const int Top = 77;
    private const int Right = 550;
    private const int Bottom = 392;
    internal const double CenterX = (Left + Right) / 2d;
    internal const double CenterY = (Top + Bottom) / 2d;
    private const byte Guide = 220;
    private const byte Datum = 199;
    private const byte RulerInk = 120;

    internal static RenderViews.ViewMeasurement Annotate(ViewRaster panel, RenderViews.View view,
        RenderViews.Bounds bounds, double scale)
    {
        var isometric = view.Name == "isometric";
        panel.Label(isometric ? "ISOMETRIC" : view.Name.ToUpperInvariant(), 18, 17);
        var size = bounds.Size();
        if (isometric)
        {
            Caption(panel, $"X {SizeLabel(size.X)}   Y {SizeLabel(size.Y)}   Z {SizeLabel(size.Z)} mm");
            var interval = NiceStep(48 / scale, roundUp: false);
            foreach (var axis in RenderViews.Axes(view, interval * scale))
                panel.Axis(101, 442, axis);
            panel.Label($"1 TICK = {Number(interval)} mm", 168, 430);
            return new(null, null, interval);
        }

        var axes = RenderViews.Axes(view, 1).ToArray();
        var horizontal = axes.Single(axis => axis.Dx != 0).Name.ToString();
        var vertical = axes.Single(axis => axis.Dy != 0).Name.ToString();
        var step = NiceStep(67 / scale, roundUp: true);
        var h = new RenderViews.Ruler(horizontal, Midpoint(bounds, horizontal), CenterX, scale, step);
        var v = new RenderViews.Ruler(vertical, Midpoint(bounds, vertical), CenterY, -scale, step);
        DrawRulers(panel, h, v);
        DrawDimensions(panel, h, v, bounds);
        return new(h, v, null);
    }

    private static void DrawRulers(ViewRaster panel, RenderViews.Ruler h, RenderViews.Ruler v)
    {
        foreach (var tick in Ticks(h, Left, Right))
        {
            var x = h.Pixel(tick);
            panel.Stroke(x, Top, x, Bottom, tick == 0 ? Datum : Guide);
            panel.Stroke(x, Bottom, x, Bottom + 5, RulerInk);
            var label = Number(tick, 12);
            var size = label.Length <= 5 ? 2 : 1;
            panel.Label(label, (int)Math.Round(x) - ViewRaster.TextWidth(label, size) / 2, Bottom + 11, size);
        }
        foreach (var tick in Ticks(v, Top, Bottom))
        {
            var y = v.Pixel(tick);
            panel.Stroke(Left, y, Right, y, tick == 0 ? Datum : Guide);
            panel.Stroke(Left - 5, y, Left, y, RulerInk);
            var label = Number(tick, 12);
            var size = label.Length <= 6 ? 2 : 1;
            panel.Label(label, Left - 9 - ViewRaster.TextWidth(label, size), (int)Math.Round(y) - 7 * size / 2, size);
        }
        panel.Stroke(Left, Top, Left, Bottom, RulerInk);
        panel.Stroke(Left, Bottom, Right, Bottom, RulerInk);
        panel.Label(h.Axis + " (mm)", (int)CenterX - 35, Bottom + 38);
        panel.Label(v.Axis + " (mm)", 16, Top - 26);
    }

    private static void DrawDimensions(ViewRaster panel, RenderViews.Ruler h, RenderViews.Ruler v, RenderViews.Bounds bounds)
    {
        var x1 = h.Pixel(bounds.Min.Along(h.Axis));
        var x2 = h.Pixel(bounds.Max.Along(h.Axis));
        var y1 = v.Pixel(bounds.Max.Along(v.Axis));
        var y2 = v.Pixel(bounds.Min.Along(v.Axis));
        var size = bounds.Size();
        const int above = Top - 14;
        const int beside = Right + 18;
        if (x2 > x1)
        {
            panel.Stroke(x1, above - 4, x1, Top - 4, RulerInk);
            panel.Stroke(x2, above - 4, x2, Top - 4, RulerInk);
            panel.Dimension(x1, above, x2, above, RulerInk);
            var label = SizeLabel(size.Along(h.Axis));
            panel.Label(label, (int)Math.Round((x1 + x2) / 2) - ViewRaster.TextWidth(label, 2) / 2, above - 20);
        }
        if (y2 > y1)
        {
            panel.Stroke(Right + 4, y1, beside + 4, y1, RulerInk);
            panel.Stroke(Right + 4, y2, beside + 4, y2, RulerInk);
            panel.Dimension(beside, y1, beside, y2, RulerInk);
            var label = SizeLabel(size.Along(v.Axis));
            var fontSize = ViewRaster.TextWidth(label, 2) <= RenderViews.Width - beside - 12 ? 2 : 1;
            panel.Label(label, beside + 8, (int)Math.Round((y1 + y2) / 2) - 7 * fontSize / 2, fontSize);
        }
    }

    private static IEnumerable<double> Ticks(RenderViews.Ruler ruler, int pixel1, int pixel2)
    {
        var world1 = ruler.Coordinate(pixel1);
        var world2 = ruler.Coordinate(pixel2);
        var min = Math.Min(world1, world2);
        var max = Math.Max(world1, world2);
        var first = Math.Ceiling(min / ruler.TickMm);
        // A fixed count also handles inputs far from the STEP origin without repeated floating-point additions.
        var count = (int)Math.Ceiling((pixel2 - pixel1) / Math.Abs(ruler.TickMm * ruler.PixelsPerMm)) + 1;
        for (var i = 0; i < count; i++)
        {
            var tick = (first + i) * ruler.TickMm;
            if (tick >= min && tick <= max) yield return tick;
        }
    }

    private static double Midpoint(RenderViews.Bounds bounds, string axis) =>
        (bounds.Min.Along(axis) + bounds.Max.Along(axis)) * 0.5;

    private static double NiceStep(double desired, bool roundUp)
    {
        var power = Math.Pow(10, Math.Floor(Math.Log10(desired)));
        var digit = desired / power;
        return power * (roundUp ? digit <= 1 ? 1 : digit <= 2 ? 2 : digit <= 5 ? 5 : 10
            : digit >= 5 ? 5 : digit >= 2 ? 2 : 1);
    }

    private static string Number(double mm, int digits = 7) =>
        (mm == 0 ? 0d : mm).ToString($"G{digits}", CultureInfo.InvariantCulture);

    private static string SizeLabel(double mm) =>
        mm is >= 0.01 and < 1_000_000 ? mm.ToString("0.###", CultureInfo.InvariantCulture) : Number(mm);

    private static void Caption(ViewRaster panel, string dimension)
    {
        var size = ViewRaster.TextWidth(dimension, 2) > 462 ? 1 : 2;
        panel.Label(dimension, RenderViews.Width - 20 - ViewRaster.TextWidth(dimension, size), 17, size);
    }
}
