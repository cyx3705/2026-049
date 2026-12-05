using static Compago.ProfileLevelingFoot;

namespace Compago;

internal static class ProfileLevelingFootStep
{
    internal static object WriteVerifiedStep(LevelingFootSpecs.Spec spec, string path)
    {
        using var geometry = new OcctGeometry();
        var nut = ResolveNut(spec);
        var root = BuildFromSpec(geometry, spec);
        BearingModel.WriteStep(root, path);

        using var tree = new StepTree(path);
        var nodes = Verification.MatchStep(root, tree);
        using var padReadback = tree.ShapeAt(nodes[1].Index);
        using var housingReadback = tree.ShapeAt(nodes[2].Index);
        using var studReadback = tree.ShapeAt(nodes[3].Index);
        using var nutReadback = tree.ShapeAt(nodes[4].Index);
        var (_, ground, padHeight) = padReadback.Measure();
        var (_, _, baseHeight) = housingReadback.Measure();
        var (_, _, studTop) = studReadback.Measure();
        var (_, _, nutHeight) = nutReadback.Measure();
        Native.Check(Native.BoundsXY(housingReadback, out var width, out var depth));
        Native.Check(Native.FlatsY(nutReadback, out var nutFlats));
        var threadDiameter = studReadback.DiameterAt(studTop / 2);
        var bore = nutReadback.DiameterAt(nutHeight / 2);
        var height = nodes[3].World.Z + studTop - ground;
        Match(ground, 0, "接地面 Z");
        Match(padHeight, LevelingFootSpecs.PadHeight, "防滑垫厚度");
        Match(baseHeight, spec.Foot.Height, "底盘高度");
        Match(width, spec.Foot.Diameter, "底盘 X 向直径");
        Match(depth, spec.Foot.Diameter, "底盘 Y 向直径");
        Match(studTop, spec.Length, "螺纹段长度");
        Match(threadDiameter, spec.Thread, "螺纹外径");
        Match(bore, spec.Thread, "锁紧螺母孔包络");
        Match(nutFlats, (double)nut.AcrossFlats, "锁紧螺母对边");
        Match(height, spec.Height, "总高");
        VerifyClearance(geometry, nodes, [padReadback, housingReadback, studReadback, nutReadback]);

        return new
        {
            model = spec.Id, reference_model = spec.ReferenceModel, drawing_reference = spec.Drawing,
            geometry = "nominal_round_non_anchored_leveling_foot",
            thread = nut.Thread, thread_representation = "nominal-major-diameter-envelope",
            ground_plane_z_mm = 0, mounting_axis = "+Z", swivel_angle_deg = 0,
            readback = new
            {
                part_count = nodes.Count - 1, interference_count = 0,
                base_diameter_mm = Round(width), base_height_mm = Round(baseHeight),
                pad_thickness_mm = Round(padHeight), thread_diameter_mm = Round(threadDiameter),
                thread_length_mm = Round(studTop), thread_start_z_mm = Round(nodes[3].World.Z),
                overall_height_mm = Round(height), locknut_bore_mm = Round(bore),
                locknut_across_flats_mm = Round(nutFlats),
            },
        };
    }

    private static void VerifyClearance(Geometry geometry, IReadOnlyList<StepNode> nodes, Shape[] localParts)
    {
        var parts = localParts.Select((part, index) =>
            geometry.Reorient(part, 0, 0, 1, 0, z: nodes[index + 1].World.Z)).ToArray();
        for (int first = 0; first < parts.Length; first++)
        for (int second = first + 1; second < parts.Length; second++)
        {
            using var common = new OcctShape(Native.Intersect(parts[first], parts[second]));
            Native.Check(Native.RingVolume(common, out var volume));
            Match(Math.Abs(volume), 0, $"{nodes[first + 1].Path} 与 {nodes[second + 1].Path} 的交叠体积");
        }
    }

    private static void Match(double actual, double expected, string feature)
    {
        if (Math.Abs(actual - expected) > Tolerance)
            throw new InvalidOperationException($"STEP {feature}应为 {expected}，实测 {actual:F5}。");
    }

    private static double Round(double value) => Math.Round(value, 4) + 0.0;
}
