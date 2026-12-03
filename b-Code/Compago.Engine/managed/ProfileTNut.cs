using static Compago.ProfileTNutSpecs;

namespace Compago;

internal static class ProfileTNut
{
    private const double Probe = 0.05;
    private const double Tolerance = 0.002;

    internal static Shape Build(Geometry geometry, Model model)
    {
        var family = model.Family;
        var baseStock = DiagonalCorners(geometry, family.Length, family.Width, family.CornerRadius, 0, family.BodyHeight);
        var half = family.Length / 2;
        var chamfer = family.EndChamfer;
        var y = -family.Width;
        var endProfile = geometry.Prism(
            [-half + chamfer, y, 0, half - chamfer, y, 0, half, y, chamfer,
                half, y, family.BodyHeight, -half, y, family.BodyHeight, -half, y, chamfer],
            0, 2 * family.Width, 0);
        var body = geometry.Intersect(baseStock, endProfile);
        var neck = DiagonalCorners(geometry, family.NeckLength, family.Width, family.NeckRadius,
            family.BodyHeight - 0.1, family.Height - family.BodyHeight + 0.1);
        var stock = geometry.Fuse(body, neck);
        var drill = geometry.Cylinder(model.Thread, -1, family.Height + 2);
        return geometry.UnifyFaces(geometry.Cut(stock, drill));
    }

    internal static object WriteVerifiedStep(Model model, string path)
    {
        var family = model.Family;
        using var geometry = new Geometry();
        var solid = Build(geometry, model);
        using var document = new StepDocument();
        Native.Check(Native.DefinePart(document, model.Id, solid));
        Native.Check(Native.Write(document, path));

        using var tree = new StepTree(path);
        if (tree.ReadNodes() is not [{ IsAssembly: false } product] || product.Path != model.Id)
            throw new InvalidOperationException("STEP 未保留单个型材 T 型螺母产品及其身份。");
        using var result = tree.ShapeAt(product.Index);
        var (volume, zMin, zMax) = result.Measure();
        Native.Check(Native.BoundsXY(result, out var length, out var width));
        var neckSection = geometry.Intersect(result, geometry.Box(-family.Length, -family.Width, family.BodyHeight + Probe,
            2 * family.Length, 2 * family.Width, family.Height));
        Native.Check(Native.BoundsXY(neckSection, out var neckLength, out var neckWidth));
        var shoulder = geometry.Intersect(result, geometry.Box(family.NeckLength / 2 + Probe, -family.Width, -1,
            family.Length, 2 * family.Width, family.Height + 2));
        var (_, _, shoulderHeight) = shoulder.Measure();
        var bore = result.DiameterAt(family.BodyHeight / 2);

        Match(length, family.Length, "锁紧方向总长");
        Match(width, family.Width, "沿槽总宽");
        Match(zMin, 0, "底面");
        Match(zMax, family.Height, "总高");
        Match(shoulderHeight, family.BodyHeight, "肩面高度");
        Match(neckLength, family.NeckLength, "定位肩横跨槽口宽度");
        Match(neckWidth, family.Width, "定位肩沿槽长度");
        Match(bore, model.Thread, "螺纹孔包络");
        if (Native.Check(Native.Contains(result, 0, 0, Probe)) != 0
            || Native.Check(Native.Contains(result, 0, 0, family.Height - Probe)) != 0)
            throw new InvalidOperationException("STEP 未回读到贯通的轴向螺纹孔。");

        var thread = HexNutSpecs.Resolve(model.ThreadName, "A");
        return new
        {
            model = model.Id, supplier = "Qiyu", supplier_model = model.SupplierModel,
            drawing_reference = Drawing, supplier_reference = SupplierPage,
            geometry = "nominal_reconstruction_from_drawing",
            thread = model.ThreadName, pitch_mm = thread.Pitch,
            thread_representation = "nominal-major-diameter-envelope",
            profile = new
            {
                type = family.Type, series = family.Series, slot_mm = family.Slot,
                example_sections = family.Examples, installation = "drop_in_twist",
            },
            readback = new
            {
                solid_count = 1, length_mm = Round(length), width_mm = Round(width),
                height_mm = Round(zMax - zMin), body_height_mm = Round(shoulderHeight),
                neck_across_slot_mm = Round(neckLength), neck_along_slot_mm = Round(neckWidth),
                bore_envelope_mm = Round(bore), volume_mm3 = Round(volume),
            },
        };
    }

    private static Shape DiagonalCorners(Geometry geometry, double length, double width,
        double radius, double z, double height)
    {
        var stock = geometry.Box(-length / 2, -width / 2, z, length, width, height);
        if (radius == 0) return stock;
        // Relieve opposite corners so the nut can turn into its locked orientation.
        var x = -length / 2;
        var y = width / 2 - radius;
        var square = geometry.Box(x - 0.1, y, z - 1, radius + 0.1, radius + 0.1, height + 2);
        var arc = geometry.Cylinder(2 * radius, z - 1, height + 2, x + radius, y);
        var cutter = geometry.Cut(square, arc);
        return geometry.Cut(geometry.Cut(stock, cutter), geometry.Reorient(cutter, 0, 0, 1, Math.PI));
    }

    private static void Match(double actual, double expected, string name)
    {
        if (Math.Abs(actual - expected) > Tolerance)
            throw new InvalidOperationException($"STEP {name}应为 {expected} mm，实测 {actual:F4} mm。");
    }

    private static double Round(double value) => Math.Round(value, 4);
}
