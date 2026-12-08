using static Compago.TransmissionBelt;
using static Compago.TransmissionLeadScrewStep;

namespace Compago;

internal static class TransmissionBeltStep
{
    internal static object WriteVerifiedStep(string section, double? length, int grooves, double? width,
        double? thickness, double? diameter, string? path, string closed, string destination)
    {
        var spec = Resolve(section, length, grooves, width, thickness, diameter, path, closed);
        using var geometry = new OcctGeometry();
        var model = Build(geometry, spec);
        StepWriter.Write(model, destination);

        using var tree = new StepTree(destination);
        var parts = Verification.MatchStep(model, tree).Where(node => !node.IsAssembly).ToArray();
        using var imported = tree.ShapeAt(parts[0].Index);
        var (_, bottom, top) = imported.Measure();
        var widthMeasured = top - bottom;
        Match(bottom, 0, "带体端面 Z");
        Match(widthMeasured, spec.WidthMm, "带宽");
        var setWidth = parts[^1].World.Z + top;
        Match(setWidth, spec.SetWidthMm, "带组总宽");

        // The swept volume integrates A ds plus the first moment of the section times the
        // signed curvature (or the change in miter offset for a line). Invert it to check length.
        var area = Volume(ExtrudeProfile(geometry, spec, 10)) / 10;
        var referenceRadius = 10 + Math.Max(-spec.InnerOffsetMm, spec.OuterOffsetMm);
        var moment = Volume(RevolveSection(geometry, spec, referenceRadius, 1)) / Math.Tau - referenceRadius * area;
        var volume = Volume(imported);
        var correctedLength = (volume - moment * spec.Spans.Sum(span => span.LengthCorrection(spec.OutwardSide))) / area;
        Match(correctedLength, spec.LengthMm, "路径基准长度", 0.01);

        // Check both section faces in world coordinates on every span, and each rib on the longest span.
        var measuredThickness = spec.Spans.Select(span => ProbeSection(imported, spec, span, spec.ProbeZMm,
            spec.InnerOffsetMm)).Min();
        if (spec.RibLandOffsetMm is { } ribLand)
        {
            var longest = spec.Spans.MaxBy(span => span.Curve.Length)!;
            for (var rib = 1; rib < spec.Grooves; rib++)
            {
                ProbeSection(imported, spec, longest, (rib + 0.5) * spec.PitchMm, spec.InnerOffsetMm);
                ProbeSection(imported, spec, longest, rib * spec.PitchMm, ribLand);
            }
        }

        return new
        {
            designation = spec.ProductName,
            section = spec.Section.Designation,
            pulley_standard = spec.Section.Standard,
            pulley_diameter_mm = spec.PulleyDiameterMm,
            grooves = spec.Grooves,
            groove_spacing_mm = spec.PitchMm,
            belt_count = spec.BeltCount,
            width_mm = spec.WidthMm,
            set_width_mm = spec.SetWidthMm,
            thickness_mm = spec.ThicknessMm,
            inner_offset_mm = spec.InnerOffsetMm,
            outer_offset_mm = spec.OuterOffsetMm,
            length_mm = spec.LengthMm,
            closed = spec.Closed,
            layout = spec.Layout,
            path_segments = spec.Spans.Length,
            readback = new
            {
                width_mm = widthMeasured,
                set_width_mm = setWidth,
                thickness_mm = measuredThickness,
                length_mm = correctedLength,
                solid_count = parts.Length,
                volume_mm3 = volume * parts.Length,
            },
        };
    }

    internal static void VerifyPulleyFit(string section, double diameter, int grooves, string beltStep)
    {
        using var geometry = new OcctGeometry();
        using var tree = new StepTree(beltStep);
        var belt = Resolve(section, null, grooves, null, null, diameter, null, DefaultClosedMode);
        var wheel = TransmissionPulley.Resolve(section, diameter, grooves, structure: "solid", hubType: "a");
        var pulley = TransmissionPulley.Build(geometry, wheel);
        var firstBeltZ = wheel.Section.Kind == TransmissionPulley.PulleyKind.Flat
            ? wheel.RimStartZMm + (wheel.RimWidthMm - belt.WidthMm) / 2
            : wheel.RimStartZMm + wheel.Section.EdgeDistanceMm -
                (wheel.Section.Kind == TransmissionPulley.PulleyKind.PolyV ? belt.PitchMm : belt.WidthMm) / 2;
        var parts = tree.ReadNodes().Where(node => !node.IsAssembly).ToArray();
        if (parts.Length != belt.BeltCount)
            throw new InvalidOperationException($"STEP 须包含 {belt.BeltCount} 根配套传动带。");
        foreach (var node in parts)
        {
            using var shape = tree.ShapeAt(node.Index);
            var positioned = geometry.Reorient(shape, 0, 0, 1, 0, 0, 0, firstBeltZ + node.World.Z);
            var overlap = Volume(geometry.Intersect(pulley, positioned));
            if (Math.Abs(overlap) > 1e-4)
                throw new InvalidOperationException($"{section} 配套带轮与带体存在 {overlap:F5} mm³ 实体干涉。");
        }
    }

    private static double ProbeSection(Shape solid, BeltSpec spec, Span span, double z, double expectedInner)
    {
        var point = span.Curve.PointAt(0.5);
        var normal = Normal(Tangent(span.Curve, 0.5), spec.OutwardSide);
        var distances = Intersections(solid, point.X, point.Y, z, normal.X, normal.Y, 0,
            expectedInner - 0.02, spec.OuterOffsetMm + 0.02);
        if (distances.Length != 2)
            throw new InvalidOperationException("STEP 路径截面探测未找到一对内外带面。");
        Match(distances[0], expectedInner, "内带面位置");
        Match(distances[1], spec.OuterOffsetMm, "带背位置");
        return distances[1] - distances[0];
    }

    private static double Volume(Shape shape)
    {
        Native.Check(Native.RingVolume(shape, out var volume));
        return volume;
    }
}
