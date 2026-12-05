namespace Compago;

internal static class ProfileBracketHardwareStep
{
    internal static object Verify(this ProfileBracketHardware kit, StepTree tree, List<StepNode> nodes)
    {
        var (fit, nut, screw, recess, reach, fasteners) =
            (kit.Fit, kit.Nut, kit.Screw, kit.Recess, kit.Reach, kit.Fasteners);
        using var geometry = new OcctGeometry();
        var parts = nodes.Where(node => !node.IsAssembly).ToArray();
        var shapes = parts.Select(node =>
        {
            using var local = tree.ShapeAt(node.Index);
            return geometry.Reorient(local, 0, 0, 1, 0, node.World.X, node.World.Y, node.World.Z);
        }).ToArray();
        for (int first = 0; first < shapes.Length; first++)
        for (int second = first + 1; second < shapes.Length; second++)
        {
            using var common = new OcctShape(Native.Intersect(shapes[first], shapes[second]));
            Native.Check(Native.RingVolume(common, out var volume));
            if (Math.Abs(volume) > 0.0001)
                throw new InvalidOperationException($"STEP 装配零件相交：{parts[first].Path} / {parts[second].Path} ({volume:F4} mm³)。");
        }

        return new
        {
            type = fit.Type, series = fit.Series, slot_mm = fit.Slot,
            part_count = parts.Length, interference_count = 0,
            thread_representation = "nominal-major-diameter-envelope",
            nut = new { model = nut.Id, quantity = fasteners.Length },
            screw = new
            {
                designation = screw.Designation, head = screw.Head.Id, standard = screw.Head.Standard,
                length_mm = screw.Length, pitch_mm = screw.Dimensions.Pitch, quantity = fasteners.Length,
            },
            lip_depth_mm = fit.LipDepth, nut_recess_mm = Round(recess),
            nominal_engagement_mm = Round(Math.Min(reach - screw.Dimensions.Pitch / 4, nut.Family.Height)),
            tip_extension_mm = Round(Math.Max(reach - nut.Family.Height, 0)),
            mounting_positions = fasteners.Select(item => new
            {
                face = item.Face, screw_head_seat_mm = Coordinates(item.ScrewSeat), nut_base_mm = Coordinates(item.NutBase),
            }).ToArray(),
        };
    }

    private static object Coordinates(Position position) =>
        new { x = Round(position.X), y = Round(position.Y), z = Round(position.Z) };

    private static double Round(double value) => Math.Round(value, 4) + 0.0;
}
