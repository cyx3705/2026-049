namespace Compago;

internal static class ToolboxWasher
{
    internal static object WriteVerifiedStep(WasherSpecs.Spec spec, string path)
    {
        var model = spec.Toolbox!;
        var form = model.Form;
        double outside = (double)spec.Outside, bore = (double)spec.Bore, height = (double)spec.Thickness;
        using var g = new Geometry();
        var washer = g.Cut(g.Cylinder(outside, 0, height), g.Cylinder(bore, -1, height + 2));
        double angle = form.SlotAngleDeg * Math.PI / 180;
        if (form.SlotSide != 0)
        {
            // SlotOffset is measured normal to the cut plane at the top face.
            double reach = outside + height;
            var cutter = g.Box(form.SlotOffset, form.SlotSide > 0 ? 0 : -reach, -reach,
                model.SlotWidth, reach, 2 * reach);
            washer = g.Cut(washer, g.Reorient(cutter, 0, 1, 0, angle, 0, 0, height));
        }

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
        Native.Check(Native.RingVolume(shape, out var volume));
        Match(actualBore, bore, .002, "孔径");
        Match(top - bottom, height, .002, "高度");
        Match(width, outside, .002, "X 外包尺寸");
        Match(depth, model.ReferenceDepth, .002, "Y 外包尺寸");
        Match(volume, model.ReferenceVolume, Math.Max(.0001, model.ReferenceVolume * .00001), "体积");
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
                overall_height_mm = top - bottom, has_slit = form.SlotSide != 0, volume_mm3 = volume,
                toolbox_volume_mm3 = model.ReferenceVolume }
        };
    }

    private static void Match(double actual, double expected, double tolerance, string name)
    {
        if (!double.IsFinite(actual) || Math.Abs(actual - expected) > tolerance)
            throw new InvalidDataException($"垫圈{name}回读 {actual:G10}，预期 {expected:G10}。");
    }
}
