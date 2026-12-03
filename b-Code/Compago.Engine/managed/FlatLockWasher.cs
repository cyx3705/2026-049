namespace Compago;

internal static class FlatLockWasher
{
    internal static object WriteVerifiedStep(WasherSpecs.Spec spec, string path)
    {
        var row = spec.FlatLock!;
        using var g = new Geometry();
        var model = Build(g, spec.Family.Id, row);
        using var doc = new StepDocument();
        Native.Check(Native.DefinePart(doc, spec.ProductName, model));
        Native.Check(Native.Write(doc, path));
        using var tree = new StepTree(path);
        if (tree.ReadNodes() is not [{ IsAssembly: false } part] || part.Path != spec.ProductName)
            throw new InvalidDataException("垫圈 STEP 产品名不符。");
        using var imported = tree.ShapeAt(part.Index);
        var (_, low, high) = imported.Measure();
        Native.Check(Native.RingVolume(imported, out double volume));
        Native.Check(Native.BoundsXY(imported, out double width, out double depth));
        double[] extents = [width, depth, high - low];
        for (int i = 0; i < 3; i++)
            Check(extents[i], row.Extents[i], .002, "外包尺寸");
        Check(volume, row.Volume, Math.Max(.0005, row.Volume * .00002), "体积");
        int measuredTeeth = 0;
        if (row.Teeth > 0)
        {
            Native.Check(Native.WasherToothCount(imported, out measuredTeeth));
            if (measuredTeeth != row.Teeth)
                throw new InvalidDataException($"锁紧垫圈回读齿数 {measuredTeeth}，预期 {row.Teeth}。");
        }
        return new { type = spec.Family.Id, size = spec.Size, standard = spec.Family.Standard,
            template = spec.Family.Reference, nominal_bore_mm = row.Bore, catalog_outside_mm = row.Outside,
            thickness_mm = row.Thickness, teeth = row.Teeth, readback = new { solid_count = 1, measured_teeth = measuredTeeth,
                extents_mm = extents, volume_mm3 = volume, toolbox_volume_mm3 = row.Volume } };
    }

    private static void Check(double actual, double expected, double tolerance, string label)
    {
        if (!double.IsFinite(actual) || Math.Abs(actual - expected) > tolerance)
            throw new InvalidDataException($"垫圈{label}回读 {actual:G12}，Toolbox 参考 {expected:G12}。");
    }

    private static Shape Build(Geometry g, string type, WasherSpecs.FlatLockRow row)
    {
        double r = row.Outside / 2, bore = row.Bore / 2, h = row.Thickness;
        if (type is "lock_round_nut" or "lock_countersunk_serrated")
        {
            // The punched opening removes the axis and all material inside the inner lug.
            var profile = row.Profile!.ToArray();
            if (type == "lock_round_nut")
                for (int i = 0; i < profile.Length; i += 2)
                    profile[i] = Math.Max(row.TabX / 2, profile[i]);
            var blank = g.RevolveProfile(profile);
            double reach = row.Outside + row.TabHeight;
            var tool = g.Reorient(g.RingPlate(row.Loops!, 2 * reach), 0, 0, 1, 0, 0, 0, -reach);
            if (type == "lock_round_nut")
            {
                var basePlate = g.Intersect(blank, tool);
                double bottom = row.Profile!.Where((_, i) => i % 2 == 1).Min();
                var lug = g.Box(row.TabX, -row.TabWidth / 2, bottom, h, row.TabWidth, row.TabHeight);
                return g.Fuse(basePlate, lug);
            }
            for (int i = 0; i < row.Teeth; i++)
                blank = g.Cut(blank, g.Reorient(tool, 0, 0, 1, i * 2 * Math.PI / row.Teeth));
            return blank;
        }
        if (row.Loops != null)
        {
            var body = g.RingPlate(row.Loops, h);
            if (type != "lock_external_tab") return body;
            double x = row.BendX, inner = row.BendRadius, outer = inner + h, k = 1 / Math.Sqrt(2);
            double[][] bend = [
                [x, h, x - outer*k, -inner + outer*k], [x - outer, -inner],
                [x - outer, row.Bottom], [x - inner, row.Bottom],
                [x - inner, -inner, x - inner*k, -inner + inner*k], [x, 0]
            ];
            var flange = g.RingPlate([bend], row.TabWidth);
            return g.Fuse(body, g.Reorient(flange, 1, 0, 0, Math.PI / 2, 0, row.TabWidth / 2, 0));
        }
        if (row.Chamfer > 0)
            return g.RevolveProfile([bore, 0, r, 0, r, h-row.Chamfer, r-row.Chamfer, h, bore, h]);
        return g.Cut(g.Cylinder(row.Outside, 0, h), g.Cylinder(row.Bore, -1, h+2));
    }
}
