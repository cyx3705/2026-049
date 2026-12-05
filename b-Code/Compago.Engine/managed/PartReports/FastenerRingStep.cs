using static Compago.SketchEdge;
using static Compago.FastenerRing;

namespace Compago;

internal static class FastenerRingStep
{
    internal static object WriteVerifiedStep(RingSpecs.Spec spec, string path)
    {
        using var geometry = new OcctGeometry();
        double Dimension(string name) => spec.Row.Dimensions.GetValueOrDefault(name);
        var shape = Build(geometry, type: spec.Family.Type, profileLoops: ProfileLoops(spec.Family.Type, spec.Row.Size),
            thicknessMm: spec.Row.Dimensions.GetValueOrDefault("Thickness", Dimension("S")),
            insideDiameterMm: Dimension("Insid_dia"), outsideDiameterMm: Dimension("Outside_Diameter"),
            wirePitchDiameterMm: Dimension("Diameter2"),
            wireTurns: Dimension("Diameter3"), slotWidthMm: Dimension("Slot_Width"), slotDepthMm: Dimension("Slot_Depth"),
            chamferMm: Dimension("Chamfer"), countersinkDiameterMm: Dimension("Diameter"),
            holeOffsetMm: Dimension("Hole_Offset"), holeDiameterMm: Dimension("Hole_Diameter"), radialHoles: spec.Row.RadialHoles);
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
            var thickness = spec.Row.Dimensions.GetValueOrDefault("Thickness",
                spec.Row.Dimensions.GetValueOrDefault("S", spec.Row.Dimensions.GetValueOrDefault("Hole_Diameter")));
            Verify(top-bottom, thickness, 1e-5, "厚度");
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
