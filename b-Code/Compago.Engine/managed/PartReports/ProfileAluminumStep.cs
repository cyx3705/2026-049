namespace Compago;

internal static class ProfileAluminumStep
{
    internal static object WriteVerifiedStep(AluminumProfileSpecs.Section section, double length, string path)
    {
        var inspection = section.Inspection;
        using var geometry = new OcctGeometry();
        var shape = ProfileAluminum.Build(geometry, section.Id, length);
        using var readback = WriteAndReadPart(shape, section.Model, path);
        var (volume, bottom, top) = readback.Measure();
        var (modeledVolume, _, _) = shape.Measure();
        Match(volume, modeledVolume, "STEP 导出前后体积", Math.Max(0.002, modeledVolume * 1e-6));
        Native.Check(Native.BoundsXY(readback, out var width, out var height));
        Match(width, inspection.Width, "截面宽度", 0.04);
        Match(height, inspection.Height, "截面高度", 0.04);
        Match(bottom, 0, "起始端面 Z");
        Match(top, length, "结束端面 Z");
        var area = volume / length;
        Match(area, inspection.Area, "截面积", Math.Max(0.08, inspection.Area * 0.0005));

        var midZ = length / 2;
        var throats = inspection.Slots.Select(slot =>
            ReadOpening(readback, midZ, slot.X, slot.Y, slot.Width, slot.AlongX, "槽喉")).ToArray();
        var bores = inspection.Voids.Where(hole => hole.Kind == "axial").Select(hole => new
        {
            x_mm = hole.X, y_mm = hole.Y,
            diameter_mm = ReadBore(readback, midZ, hole),
            lobed = hole.Lobed,
        }).ToArray();
        var corners = inspection.Voids.Where(hole => hole.Kind == "corner").Select(hole =>
            ReadOpening(readback, midZ, hole.X, hole.Y, hole.Width, true, "角孔")).ToArray();
        var pockets = inspection.Voids.Where(hole => hole.Kind == "pocket").ToArray();
        foreach (var pocket in pockets)
            ReadOpening(readback, midZ, pocket.X, pocket.Y, pocket.Width, true, "减重腔");

        return Report(section, length, new
        {
            width_mm = Round(width), height_mm = Round(height), length_mm = Round(top - bottom),
            slot_count = throats.Length, slot_throat_widths_mm = throats,
            center_bore_mm = bores.Length == 1 && Math.Abs(bores[0].x_mm) < .05 && Math.Abs(bores[0].y_mm) < .05
                ? (double?)bores[0].diameter_mm : null,
            axial_bores = bores, corner_bores_mm = corners, pocket_count = pockets.Length,
            bore_diameter_basis = "center_horizontal_chord",
            area_mm2 = Round(area), catalog_area_delta_pct = CatalogAreaDelta(section, area),
            volume_mm3 = Round(volume), solid_count = 1,
        });
    }

    private static double ReadBore(Shape shape, double z, AluminumProfileSpecs.VoidGauge hole)
    {
        if (hole.LobeTip is double tip)
        {
            const double tolerance = 0.12;
            var inner = (tip - tolerance) / Math.Sqrt(2);
            var outer = (tip + tolerance) / Math.Sqrt(2);
            foreach (var (x, y) in new[] { (1, 1), (-1, 1), (-1, -1), (1, -1) })
            {
                if (Native.Check(Native.Contains(shape, hole.X + x * inner, hole.Y + y * inner, z)) != 0
                    || Native.Check(Native.Contains(shape, hole.X + x * outer, hole.Y + y * outer, z)) != 1)
                    throw new InvalidOperationException("STEP 未保留四瓣通孔。");
            }
        }
        return ReadOpening(shape, z, hole.X, hole.Y, hole.Width, true, "轴向孔");
    }

    private static double ReadOpening(Shape shape, double z, double x, double y, double width,
        bool alongX, string dimension)
    {
        Native.Check(Native.SectionChord(shape, x, y, z, alongX ? 1 : 0, width / 2 + 0.15, out var actual));
        Match(actual, width, dimension, 0.06);
        return Round(actual);
    }

    private static Shape WriteAndReadPart(Shape shape, string model, string path)
    {
        using var document = new StepDocument();
        Native.Check(Native.DefinePart(document, model, shape));
        Native.Check(Native.Write(document, path));
        using var tree = new StepTree(path);
        if (tree.ReadNodes() is not [{ IsAssembly: false } product] || product.Path != model)
            throw new InvalidOperationException("STEP 未保留铝型材的单个产品及其型号。");
        return tree.ShapeAt(product.Index);
    }

    private static double? CatalogAreaDelta(AluminumProfileSpecs.Section section, double area) =>
        section.CatalogAreaMm2 is double catalogArea ? Round(100 * (area / catalogArea - 1)) : null;

    private static object Report(AluminumProfileSpecs.Section section, double length, object readback) =>
        new
        {
            section = section.Id, series = section.Series, model = section.Model, drawing_reference = section.Drawing,
            geometry = "nominal_reconstruction_from_drawing", length_mm = length,
            standards_context = new
            {
                gb = new[] { "GB/T 6892-2023", "GB/T 14846-2014" },
                en = new[] { "EN 755-1:2016", "EN 755-9:2016" },
            },
            catalog_area_mm2 = section.CatalogAreaMm2,
            readback,
        };

    private static double Round(double value) => Math.Round(value, 4);
    private static void Match(double actual, double expected, string dimension, double tolerance = 0.002)
    {
        if (Math.Abs(actual - expected) > tolerance)
            throw new InvalidOperationException(FormattableString.Invariant($"STEP {dimension}应为 {expected:0.####}，回读 {actual:0.####}。"));
    }
}
