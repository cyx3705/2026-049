namespace Compago;

internal static class FlatLockWasherStep
{
    internal static object WriteVerifiedStep(WasherSpecs.Spec spec, string path)
    {
        var row = spec.FlatLock!;
        using var g = new OcctGeometry();
        var model = spec.Family.Id switch
        {
            "lock_long_tab" => TabLockWasher.BuildLongTab(g, boreMm: row.Bore, outsideMm: row.Outside,
                thicknessMm: row.Thickness, tabWidthMm: row.TabWidth, tabLengthMm: row.TabLength!.Value,
                bodyWidthMm: row.BodyWidth!.Value, cornerRadiusMm: row.CornerRadius!.Value),
            "lock_double_tab" => TabLockWasher.BuildDoubleTab(g, boreMm: row.Bore, outsideMm: row.Outside,
                thicknessMm: row.Thickness, tabWidthMm: row.TabWidth, tabLengthMm: row.TabLength!.Value,
                secondTabLengthMm: row.SecondTabLength!.Value, cornerRadiusMm: row.CornerRadius!.Value),
            "lock_external_tab" => TabLockWasher.BuildExternalTab(g, boreMm: row.Bore, outsideMm: row.Outside,
                thicknessMm: row.Thickness, tabWidthMm: row.TabWidth, tabLengthMm: row.TabLength!.Value,
                bendRadiusMm: row.BendRadius, tabDropMm: row.TabDrop),
            "lock_round_nut" => TabLockWasher.BuildRoundNut(g, boreMm: row.Bore, outsideMm: row.Outside,
                thicknessMm: row.Thickness, pitchDiameterMm: row.PitchDiameter!.Value, tabWidthMm: row.TabWidth,
                holeToTabMm: row.HoleToTab!.Value, tabHeightMm: row.TabHeight),
            _ when row.Teeth > 0 => ToothedLockWasher.Build(g, spec.Family.Id, boreMm: row.Bore, outsideMm: row.Outside,
                thicknessMm: row.Thickness, teeth: row.Teeth),
            _ => FastenerWasher.BuildFlat(g, boreMm: row.Bore, outsideMm: row.Outside,
                thicknessMm: row.Thickness, chamferMm: row.Chamfer),
        };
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
}
