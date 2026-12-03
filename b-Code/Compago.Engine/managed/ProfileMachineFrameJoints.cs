namespace Compago;

internal sealed class ProfileMachineFrameJoints
{
    private const string Model = "TPFE-408-4040";
    private const string Hardware = "eu";
    private const double HalfProfile = ProfileMachineFrameSpecs.ProfileSize / 2;
    private const double Tolerance = 0.0001;
    private readonly Assembly aboveRail;
    private readonly Assembly belowRail;
    private readonly string screwDesignation;

    internal ProfileMachineFrameJoints(Geometry geometry)
    {
        var spec = ProfileBracketSpecs.Resolve(Model);
        var mount = ProfileBracketSpecs.ResolveHardware(spec, Hardware);
        var kit = new ProfileBracketHardware(geometry, spec, ProfileBracket.Build(geometry, spec), mount.Fasteners);
        aboveRail = kit.Root;
        screwDesignation = kit.ScrewDesignation;
        // Flip the two perpendicular mounting faces about Y. In-plane directions stay instance rotations.
        belowRail = new Assembly(aboveRail.Name + "-inverted", aboveRail.Components.Select(occurrence =>
        {
            var source = (Part)occurrence.Definition;
            var position = occurrence.Local;
            var flipped = geometry.Reorient(source.Shape, 0, 1, 0, Math.PI);
            return new Occurrence(new Part(source.Name, flipped), new(-position.X, position.Y, -position.Z));
        }).ToArray());
    }

    internal Occurrence AtRailEnd(double x, double y, double centerZ, bool upper, double rotation)
    {
        var mountZ = centerZ + (upper ? -HalfProfile : HalfProfile);
        return new(upper ? belowRail : aboveRail, new(x, y, mountZ, rotation));
    }

    internal object Verify(Geometry geometry, string root, IReadOnlyList<StepNode> nodes, int railCount)
    {
        var lowerPath = $"{root}/{aboveRail.Name}";
        var upperPath = $"{root}/{belowRail.Name}";
        var bracketNodes = nodes.Where(node => node.IsAssembly &&
            (node.Path == lowerPath || node.Path == upperPath)).ToArray();
        var upperCount = bracketNodes.Count(node => node.Path == upperPath);
        var lowerCount = bracketNodes.Length - upperCount;
        if (upperCount != railCount || lowerCount != railCount)
            throw new InvalidOperationException("STEP 机台上下两层的每根纵横梁两端须各有一套角码。");

        var partPaths = new[] { lowerPath + "/", upperPath + "/" };
        var screws = nodes.Count(node => partPaths.Any(path => node.Path.StartsWith(path + "Screw-", StringComparison.Ordinal)));
        var nuts = nodes.Count(node => partPaths.Any(path => node.Path.StartsWith(path + "t-nut-", StringComparison.Ordinal)));
        if (screws != 2 * bracketNodes.Length || nuts != screws)
            throw new InvalidOperationException("STEP 机台角码缺少配套螺丝或 T 型螺母。");

        VerifySharedInterfaces(geometry);
        return new
        {
            bracket_model = Model, mounting_series = Hardware, bracket_count = bracketNodes.Length,
            upper_bracket_count = upperCount, lower_bracket_count = lowerCount,
            screw = screwDesignation, screw_count = screws, t_nut_count = nuts,
            interference_checks = "4040 rail and post slots and adjacent joints on one post",
            interference_count = 0,
        };
    }

    private void VerifySharedInterfaces(Geometry geometry)
    {
        // Replay the shared cross-section at an interior post with a transverse and both longitudinal joints.
        // Reflection in the rail plane gives the upper joint, and the slots repeat on all four faces.
        var section = AluminumProfileSpecs.EuSection;
        var stock = AluminumProfile.BuildStandardShape(geometry, section, 120);
        var post = geometry.Reorient(stock, 0, 0, 1, 0, y: HalfProfile, z: -60);
        var rail = geometry.Reorient(stock, 1, 0, 0, Math.PI / 2, z: -HalfProfile);
        var crossJoint = Place(0, 0, 0);
        var leftJoint = Place(-HalfProfile, HalfProfile, -Math.PI / 2);
        var rightJoint = Place(HalfProfile, HalfProfile, Math.PI / 2);
        foreach (var shape in crossJoint)
        {
            Check(shape, post, "角码装配与立柱槽");
            Check(shape, rail, "角码装配与横梁槽");
        }
        for (var first = 0; first < crossJoint.Length; first++)
        for (var second = first + 1; second < crossJoint.Length; second++)
            Check(crossJoint[first], crossJoint[second], "角码与自身紧固件");
        CheckNeighbors(crossJoint, leftJoint);
        CheckNeighbors(crossJoint, rightJoint);
        CheckNeighbors(leftJoint, rightJoint);

        Shape[] Place(double x, double y, double rotation) => aboveRail.Components.Select(occurrence =>
        {
            var world = new Position(x, y, 0, rotation) + occurrence.Local;
            return geometry.Reorient(((Part)occurrence.Definition).Shape, 0, 0, 1, rotation, world.X, world.Y, world.Z);
        }).ToArray();

        void CheckNeighbors(Shape[] first, Shape[] second)
        {
            foreach (var a in first)
            foreach (var b in second)
                Check(a, b, "同柱相邻角码装配");
        }
    }

    private static void Check(Shape first, Shape second, string label)
    {
        using var common = new Shape(Native.Intersect(first, second));
        Native.Check(Native.RingVolume(common, out var volume));
        if (Math.Abs(volume) > Tolerance)
            throw new InvalidOperationException($"机台{label}有实体干涉 ({volume:F5} mm³)。");
    }
}
