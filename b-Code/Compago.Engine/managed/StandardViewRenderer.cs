using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Compago;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "compago_read_render_shape", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial nint ReadRenderShape(string path);

    [LibraryImport(Library, EntryPoint = "compago_render_bounds")]
    internal static partial int RenderBounds(ShapeHandle shape, out double minX, out double minY, out double minZ,
        out double maxX, out double maxY, out double maxZ);

    [LibraryImport(Library, EntryPoint = "compago_write_preview_mesh", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int WritePreviewMesh(ShapeHandle shape, string path);

    [LibraryImport(Library, EntryPoint = "compago_project_lines")]
    internal static partial nint ProjectLines(ShapeHandle shape, double nx, double ny, double nz,
        double ux, double uy, double uz, int hidden);

    [LibraryImport(Library, EntryPoint = "compago_projection_free")]
    internal static partial void FreeProjection(nint projection);

    [LibraryImport(Library, EntryPoint = "compago_projection_data")]
    internal static partial int ProjectionData(LineProjection projection, out nint runs, out nint points);
}

internal sealed class LineProjection : SafeHandleZeroOrMinusOneIsInvalid
{
    private LineProjection(nint pointer) : base(true) => SetHandle(Native.Check(pointer));

    internal static LineProjection Create(Shape shape, RenderViews.View view, bool hidden) =>
        new(Native.ProjectLines(shape, view.Normal.X, view.Normal.Y, view.Normal.Z,
            view.Right.X, view.Right.Y, view.Right.Z, hidden ? 1 : 0));

    internal (int[] Runs, double[] Points) Read()
    {
        var count = Native.ProjectionData(this, out var runs, out var points);
        var runValues = new int[count];
        if (count == 0) return (runValues, []);
        Marshal.Copy(runs, runValues, 0, count);
        var pointValues = new double[checked(2 * runValues.Sum(run => Math.Abs(run)))];
        Marshal.Copy(points, pointValues, 0, pointValues.Length);
        return (runValues, pointValues);
    }

    protected override bool ReleaseHandle()
    {
        Native.FreeProjection(handle);
        return true;
    }
}

internal static class StandardViewRenderer
{
    internal static void Mesh(string input, string output)
    {
        using var shape = new OcctShape(Native.ReadRenderShape(RenderViews.ResolveStep(input)));
        Native.Check(Native.WritePreviewMesh(shape, output));
    }

    internal static void Render(string input, string directory, bool hiddenLines)
    {
        using var shape = new OcctShape(Native.ReadRenderShape(RenderViews.ResolveStep(input)));
        Native.Check(Native.RenderBounds(shape, out var minX, out var minY, out var minZ,
            out var maxX, out var maxY, out var maxZ));
        var bounds = new RenderViews.Bounds(new(minX, minY, minZ), new(maxX, maxY, maxZ));
        var drawings = RenderViews.Layout.Select(view => Project(shape, view, hiddenLines)).ToArray();
        // The origin is the 3D bounds center in each view. A shared scale keeps the
        // X dimension aligned in front/top and the Z dimension aligned in front/right.
        var maxProjectedX = 0d;
        var maxProjectedY = 0d;
        foreach (var drawing in drawings)
            for (var index = 0; index < drawing.Points.Length; index += 2)
            {
                maxProjectedX = Math.Max(maxProjectedX, Math.Abs(drawing.Points[index]));
                maxProjectedY = Math.Max(maxProjectedY, Math.Abs(drawing.Points[index + 1]));
            }
        var scale = Math.Min((MeasuredViewDrawing.CenterX - MeasuredViewDrawing.Left - 14) / maxProjectedX,
            (MeasuredViewDrawing.CenterY - MeasuredViewDrawing.Top - 14) / maxProjectedY);
        if (!double.IsFinite(scale) || scale <= 0)
            throw new InvalidOperationException("STEP 投影没有可渲染的尺寸。");

        Directory.CreateDirectory(directory);
        var sheet = new byte[4 * RenderViews.Width * RenderViews.Height];
        var panels = new RenderViews.ViewMeasurement[drawings.Length];
        for (var index = 0; index < drawings.Length; index++)
        {
            var drawing = drawings[index];
            var panel = new ViewRaster(RenderViews.Width, RenderViews.Height);
            panels[index] = MeasuredViewDrawing.Annotate(panel, drawing.View, bounds, scale);
            DrawGeometry(panel, drawing, scale);
            var pixels = panel.Pixels();
            for (var y = 0; y < RenderViews.Height; y++)
            {
                var target = (drawing.View.Row * RenderViews.Height + y) * (2 * RenderViews.Width)
                    + drawing.View.Column * RenderViews.Width;
                pixels.AsSpan(y * RenderViews.Width, RenderViews.Width).CopyTo(sheet.AsSpan(target));
            }
            ViewPng.Write(Path.Combine(directory, drawing.View.Name + ".png"), RenderViews.Width, RenderViews.Height, pixels);
        }
        ViewPng.Write(Path.Combine(directory, RenderViews.Sheet), 2 * RenderViews.Width, 2 * RenderViews.Height, sheet);
        RenderViews.WriteReport(directory, new(bounds, scale, panels));
    }

    private sealed record Drawing(RenderViews.View View, int[] Runs, double[] Points);

    private static Drawing Project(Shape shape, RenderViews.View view, bool hiddenLines)
    {
        using var projection = LineProjection.Create(shape, view, hiddenLines && view.Name != "isometric");
        var (runs, points) = projection.Read();
        return new(view, runs, points);
    }

    private static void DrawGeometry(ViewRaster panel, Drawing drawing, double scale)
    {
        const double centerX = MeasuredViewDrawing.CenterX;
        const double centerY = MeasuredViewDrawing.CenterY;
        var start = 0;
        foreach (var run in drawing.Runs)
        {
            var end = start + 2 * Math.Abs(run);
            var phase = 0d;
            for (var index = start; index < end - 2; index += 2)
                phase = panel.Line(centerX + drawing.Points[index] * scale, centerY - drawing.Points[index + 1] * scale,
                    centerX + drawing.Points[index + 2] * scale, centerY - drawing.Points[index + 3] * scale,
                    run < 0, phase);
            start = end;
        }
    }
}
