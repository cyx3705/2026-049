using System.Numerics;
using System.Text.Json;

namespace Compago;

internal static class RenderViews
{
    internal const int Width = 640;
    internal const int Height = 480;
    internal const string Sheet = "views.png";
    internal const string Measurements = "measurements.json";
    internal const string Command = "--render-step";

    internal sealed record View(string Name, int Row, int Column, string LookingFrom, Vector3 Normal, Vector3 Right);
    internal readonly record struct Axis(char Name, double Dx, double Dy);
    internal sealed record PointMm(double X, double Y, double Z)
    {
        internal double Along(string axis) => axis == "X" ? X : axis == "Y" ? Y : Z;
    }
    internal sealed record Bounds(PointMm Min, PointMm Max)
    {
        internal PointMm Size() => new(Max.X - Min.X, Max.Y - Min.Y, Max.Z - Min.Z);
    }
    internal sealed record Ruler(string Axis, double CenterMm, double CenterPx, double PixelsPerMm, double TickMm)
    {
        internal double Pixel(double mm) => CenterPx + (mm - CenterMm) * PixelsPerMm;
        internal double Coordinate(double px) => CenterMm + (px - CenterPx) / PixelsPerMm;
    }
    internal sealed record ViewMeasurement(Ruler? Horizontal, Ruler? Vertical, double? IsometricAxisTickMm);
    internal sealed record Report(Bounds BoundsMm, double PixelsPerMm, ViewMeasurement[] Panels);

    private static readonly JsonSerializerOptions JsonFormat = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    internal static readonly IReadOnlyList<View> Layout = Array.AsReadOnly<View>(
    [
        new("right", 0, 0, "+X", Vector3.UnitX, Vector3.UnitY),
        new("front", 0, 1, "-Y", -Vector3.UnitY, Vector3.UnitX),
        new("isometric", 1, 0, "+X,-Y,+Z", new(1, -1, 1), new(1, 1, 0)),
        new("top", 1, 1, "+Z", Vector3.UnitZ, Vector3.UnitX),
    ]);

    private static readonly (char Name, Vector3 Direction)[] ModelAxes =
        [('X', Vector3.UnitX), ('Y', Vector3.UnitY), ('Z', Vector3.UnitZ)];

    internal static IEnumerable<Axis> Axes(View view, double length)
    {
        var right = Vector3.Normalize(view.Right);
        var up = Vector3.Normalize(Vector3.Cross(view.Normal, view.Right));
        foreach (var (name, direction) in ModelAxes)
        {
            var dx = length * Vector3.Dot(direction, right);
            var dy = -length * Vector3.Dot(direction, up);
            if (dx != 0 || dy != 0)
                yield return new(name, dx, dy);
        }
    }

    internal static void WriteReport(string directory, Report report)
    {
        using var stream = new FileStream(Path.Combine(directory, Measurements), FileMode.CreateNew, FileAccess.Write);
        JsonSerializer.Serialize(stream, report, JsonFormat);
    }

    internal static async Task<Report> ReadReportAsync(string directory, CancellationToken cancellation = default)
    {
        await using var stream = File.OpenRead(Path.Combine(directory, Measurements));
        var report = await JsonSerializer.DeserializeAsync<Report>(stream, JsonFormat, cancellation);
        if (report?.Panels is null || report.Panels.Length != Layout.Count)
            throw new JsonException("渲染测量回执缺少视图。");
        return report;
    }

    internal static string ResolveStep(string path)
    {
        if (!Path.IsPathFullyQualified(path) ||
            !(Path.GetExtension(path).Equals(".step", StringComparison.OrdinalIgnoreCase)
              || Path.GetExtension(path).Equals(".stp", StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("step_path 须为 .step 或 .stp 文件的绝对路径。");
        var fullPath = Path.GetFullPath(path);
        if (!File.Exists(fullPath))
            throw new FileNotFoundException("找不到 STEP 文件。", fullPath);
        return fullPath;
    }

    internal static object Result(string directory, bool hiddenLines, Report report) => new
    {
        image_path = Path.Combine(directory, Sheet),
        mime_type = "image/png",
        projection = "first_angle",
        shared_scale = true,
        width_px = 2 * Width,
        height_px = 2 * Height,
        hidden_lines = hiddenLines,
        unit = "mm",
        pixels_per_mm = report.PixelsPerMm,
        measurement_path = Path.Combine(directory, Measurements),
        bounds_mm = new { min = PointResult(report.BoundsMm.Min), max = PointResult(report.BoundsMm.Max) },
        dimensions_mm = PointResult(report.BoundsMm.Size()),
        views = Layout.Select((view, index) => new
        {
            name = view.Name, looking_from = view.LookingFrom,
            image_path = Path.Combine(directory, view.Name + ".png"),
            x_px = view.Column * Width, y_px = view.Row * Height,
            width_px = Width, height_px = Height,
            coordinate_axes = new
            {
                horizontal = RulerResult(report.Panels[index].Horizontal),
                vertical = RulerResult(report.Panels[index].Vertical),
                isometric_axis_tick_mm = report.Panels[index].IsometricAxisTickMm,
            },
        }).ToArray(),
    };

    private static object PointResult(PointMm point) => new { x = point.X, y = point.Y, z = point.Z };

    private static object? RulerResult(Ruler? ruler) => ruler is null ? null : new
    {
        axis = ruler.Axis, center_mm = ruler.CenterMm, center_px = ruler.CenterPx,
        pixels_per_mm = ruler.PixelsPerMm, tick_mm = ruler.TickMm,
    };

    internal static void DeleteStaged(string directory)
    {
        try
        {
            if (!Directory.Exists(directory)) return;
            foreach (var file in Layout.Select(view => view.Name + ".png").Append(Sheet).Append(Measurements))
                File.Delete(Path.Combine(directory, file));
            Directory.Delete(directory);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
