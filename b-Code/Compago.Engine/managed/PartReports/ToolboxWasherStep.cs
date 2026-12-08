using static Compago.SketchEdge;
using static Compago.ToolboxWasher;

namespace Compago;

internal static class ToolboxWasherStep
{
    internal static object WriteVerifiedStep(WasherSpecs.Spec spec, string path)
    {
        var model = spec.Toolbox!;
        var form = model.Form;
        double outside = (double)spec.Outside, bore = (double)spec.Bore, height = (double)spec.Thickness;
        using var g = new OcctGeometry();
        var washer = Build(g, outside, bore, height, form.SlotSide, form.SlotAngleDeg, form.SlotOffset, model.SlotWidth);
        double angle = form.SlotAngleDeg * Math.PI / 180;

        using var document = new StepDocument();
        Native.Check(Native.DefinePart(document, spec.ProductName, washer));
        Native.Check(Native.Write(document, path));
        using var tree = new StepTree(path);
        if (tree.ReadNodes() is not [{ IsAssembly: false } node] || node.Path != spec.ProductName)
            throw new InvalidDataException("弹性垫圈 STEP 产品标识不符。");
        using var shape = tree.ShapeAt(node.Index);
        var (_, bottom, top) = shape.Measure();
        double actualBore = shape.DiameterAt((top + bottom) / 2);
        Native.Check(Native.BoundsXY(shape, out var width, out var depth));
        Native.Check(Native.RingVolume(washer, out var modelVolume));
        Native.Check(Native.RingVolume(shape, out var volume));
        Match(actualBore, bore, .002, "孔径");
        Match(top - bottom, height, .002, "高度");
        Match(width, outside, .002, "X 外包尺寸");
        Match(depth, model.ExpectedDepth(outside, height), .002, "Y 外包尺寸");
        Match(volume, modelVolume, Math.Max(.0001, modelVolume * .00001), "体积");
        double radius = (bore + outside) / 4;
        foreach (double fraction in new[] { .15, .85 })
        {
            double z = height * fraction;
            double center = (form.SlotOffset + model.SlotWidth / 2 + Math.Sin(angle) * (z - height)) / Math.Cos(angle);
            double side = form.SlotSide == 0 ? 1 : form.SlotSide;
            double y = side * Math.Sqrt(radius * radius - center * center);
            bool material = Native.Check(Native.Contains(shape, center, y, z)) == 1;
            bool opposite = Native.Check(Native.Contains(shape, -center, -y, z)) == 1;
            if (material != (form.SlotSide == 0) || !opposite)
                throw new InvalidDataException("垫圈开口或闭环与 Toolbox 模板不符。");
        }
        return new
        {
            type = spec.Family.Id, type_name = spec.Family.Title, standard = spec.Family.Standard, size = spec.Size,
            template = form.Template, inside_diameter_mm = bore, outside_diameter_mm = outside,
            template_height_mm = height, catalog_expanded_height_mm = spec.FreeHeight,
            slit_normal_width_mm = model.SlotWidth, slit_angle_deg = form.SlotAngleDeg,
            readback = new { solid_count = 1, inside_diameter_mm = actualBore, width_mm = width, depth_mm = depth,
                overall_height_mm = top - bottom, has_slit = form.SlotSide != 0, volume_mm3 = volume }
        };
    }

    private static void Match(double actual, double expected, double tolerance, string name)
    {
        if (!double.IsFinite(actual) || Math.Abs(actual - expected) > tolerance)
            throw new InvalidDataException($"垫圈{name}回读 {actual:G10}，预期 {expected:G10}。");
    }
}
