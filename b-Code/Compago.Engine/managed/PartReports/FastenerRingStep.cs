using static Compago.FastenerRing;

namespace Compago;

internal static class FastenerRingStep
{
    internal static object WriteVerifiedStep(RingSpecs.Spec spec, string path)
    {
        using var geometry = new OcctGeometry();
        double Dimension(string name) => spec.Row.Dimensions.GetValueOrDefault(name);
        var thickness = spec.Row.Dimensions.GetValueOrDefault("Thickness", Dimension("S"));
        var shape = spec.Family.Type switch
        {
            "e_ring" => OpenRetainingRing.Build(geometry, nominalDiameterMm: Dimension("Insid_dia"),
                outsideDiameterMm: Dimension("Outside_Diameter"), pocketRadiusMm: Dimension("Radius"),
                openingWidthMm: Dimension("Slot_Width"), filletRadiusMm: Dimension("Radius2"), thicknessMm: thickness),
            "grip" => BuildGrip(geometry, insideRadiusMm: Dimension("Radius"), radialWidthMm: Dimension("Slot_Width"),
                tipGapMm: Dimension("Distance"), tipRadiusMm: Dimension("Radius2"), thicknessMm: thickness),
            "hole_a" => BuildHoleA(geometry, outsideDiameterMm: Dimension("Outside_Diameter"), insideDiameterMm: Dimension("Insid_dia"),
                eccentricityMm: Dimension("Chamfer"), openingAngleDeg: Dimension("Angle"), plierPitchRadiusMm: Dimension("Inside_radius"),
                plierHoleDiameterMm: Dimension("Hole_Diameter"), earRadiusMm: Dimension("Radius2"), blendRadiusMm: Dimension("Radius3"),
                thicknessMm: thickness),
            "hole_b" => BuildHoleB(geometry, outsideDiameterMm: Dimension("Outside_Diameter"), insideDiameterMm: Dimension("Insid_dia"),
                eccentricityMm: Dimension("Chamfer"), openingAngleDeg: Dimension("Angle"), plierPitchRadiusMm: Dimension("Radius"),
                plierHoleDiameterMm: Dimension("Hole_Diameter"), earDepthMm: Dimension("End_Width"),
                plierHoleOffsetMm: Dimension("Opening_Distance"), blendRadiusMm: Dimension("Radius3"),
                blendCenterAngleDeg: Dimension("Blend_Center_Angle"), thicknessMm: thickness),
            "shaft_a" when spec.Row.Dimensions.ContainsKey("H") => BuildSmallShaftA(geometry, outsideDiameterMm: Dimension("D"),
                insideDiameterMm: Dimension("Insid_dia"), eccentricityMm: Dimension("C"), openingWidthMm: Dimension("B1"),
                earRadiusMm: Dimension("H"), plierHoleDiameterMm: Dimension("d1"), thicknessMm: thickness),
            "shaft_a" => BuildShaftA(geometry, outsideDiameterMm: Dimension("outsid_dia"), insideDiameterMm: Dimension("Insid_dia"),
                eccentricityMm: Dimension("C"), openingWidthMm: Dimension("B1"),
                earRadiusMm: Dimension("R"), earSpanMm: Dimension("L"), outerBlendRadiusMm: Dimension("R2"),
                earBlendRadiusMm: Dimension("R3"), plierPitchRadiusMm: Dimension("R1"), plierSpacingMm: Dimension("B2"),
                plierHoleDiameterMm: Dimension("d1"), thicknessMm: thickness),
            "shaft_b" => BuildShaftB(geometry, outsideDiameterMm: Dimension("Outside_Diameter"), insideDiameterMm: Dimension("Insid_dia"),
                eccentricityMm: Dimension("Chamfer"), openingWidthMm: Dimension("Opening_Distance"),
                earDepthMm: Dimension("End_Width"), earSpanMm: Dimension("Hole_Offset"), blendRadiusMm: Dimension("Radius3"),
                plierPitchRadiusMm: Dimension("Radius2"), plierSpacingMm: Dimension("Hole_Distance"),
                plierHoleDiameterMm: Dimension("Hole_Diameter"), thicknessMm: thickness),
            "wire_hole" or "wire_shaft" => BuildOpenWire(geometry, wirePitchDiameterMm: Dimension("Diameter2"),
                wireDiameterMm: Dimension("Hole_Diameter"), slotWidthMm: Dimension("Slot_Width")),
            "wire_lock" => BuildWireLock(geometry, wirePitchDiameterMm: Dimension("Diameter2"),
                wireDiameterMm: Dimension("Hole_Diameter"), turns: Dimension("Diameter3")),
            "end_screw_a" or "end_screw_b" or "end_bolt_a" or "end_bolt_b" =>
                BuildEndPlate(geometry, spec.Family.Type, outsideDiameterMm: Dimension("Outside_Diameter"),
                    insideDiameterMm: Dimension("Insid_dia"), thicknessMm: thickness, chamferMm: Dimension("Chamfer"),
                    countersinkDiameterMm: Dimension("Diameter"), holeOffsetMm: Dimension("Hole_Offset"),
                    holeDiameterMm: Dimension("Hole_Diameter")),
            "lock_pin" or "lock_screw" or "lock_grooved" => BuildCollar(geometry, spec.Family.Type,
                outsideDiameterMm: Dimension("Outside_Diameter"), insideDiameterMm: Dimension("Insid_dia"),
                thicknessMm: thickness, chamferMm: Dimension("Chamfer"), slotDepthMm: Dimension("Slot_Depth"),
                slotWidthMm: Dimension("Slot_Width"), holeDiameterMm: Dimension("Hole_Diameter"), radialHoles: spec.Row.RadialHoles),
            "shoulder_light" or "shoulder_medium_light" or "shoulder_medium_heavy" =>
                BuildShoulder(geometry, insideDiameterMm: Dimension("Insid_dia"), outsideDiameterMm: Dimension("Outside_Diameter"),
                    thicknessMm: thickness),
            _ => throw new InvalidDataException($"未定义挡圈型式 {spec.Family.Type}。"),
        };
        using var doc = new StepDocument();
        Native.Check(Native.DefinePart(doc, spec.Name, shape));
        Native.Check(Native.Write(doc, path));
        using var tree = new StepTree(path);
        var node = tree.ReadNodes().Single();
        if (node.IsAssembly || node.Path != spec.Name) throw new InvalidDataException("挡圈产品结构不符。");
        using var imported = tree.ShapeAt(node.Index);
        var (_, bottom, top) = imported.Measure();
        Native.Check(Native.RingVolume(imported, out var volume));
        Native.Check(Native.RingVolume(shape, out var originalVolume));
        Verify(volume, originalVolume, 1e-5, "STEP 体积");
        Verify(volume, spec.Row.ReferenceVolume, .0008, "Toolbox 参考体积");
        Native.Check(Native.BoundsXY(imported, out var width, out var depth));
        double[] extents = spec.Row.ReferenceExtents;
        Verify(width, extents[0], 1e-6, "Toolbox X 外包尺寸");
        Verify(depth, extents[1], 1e-6, "Toolbox Y 外包尺寸");
        Verify(top - bottom, extents[2], 1e-6, "Toolbox Z 外包尺寸");
        var type = spec.Family.Type;
        if (type != "wire_lock")
        {
            var expectedThickness = spec.Row.Dimensions.GetValueOrDefault("Thickness",
                spec.Row.Dimensions.GetValueOrDefault("S", spec.Row.Dimensions.GetValueOrDefault("Hole_Diameter")));
            Verify(top-bottom, expectedThickness, 1e-5, "厚度");
        }
        return new { type, size = spec.Row.Size, standard = spec.Family.Standard, template = spec.Family.Template,
            solid_count = 1, width_mm = width, depth_mm = depth, height_mm = top-bottom, volume_mm3 = volume,
            toolbox_volume_mm3 = spec.Row.ReferenceVolume, radial_holes = spec.Row.RadialHoles };
    }

    private static void Verify(double actual, double expected, double relative, string label)
    {
        if (!double.IsFinite(actual) || !(actual > 0) || Math.Abs(actual-expected) > Math.Max(.002, relative*expected))
            throw new InvalidDataException($"{label} 回读 {actual:G10}，预期 {expected:G10}");
    }
}
