using static Compago.ProfileMachineFrameSpecs;

namespace Compago;

internal static class ProfileMachineFrame
{
    private const string PostName = "Post-4040-M8";
    private const string CrossRailName = "CrossRail-4040";
    private const string LongRailPrefix = "LongRail-4040-";
    private const double HalfProfile = ProfileSize / 2;
    private const double FootThreadEngagement = 14;
    private const double LowerRailOffset = 100;
    private const double Tolerance = 0.0001;

    internal static object WriteVerifiedStep(Layout layout, string path)
    {
        using var geometry = new Geometry();
        var footSpec = LevelingFootSpecs.Resolve(40, 8, 43);
        var postBase = footSpec.Height - FootThreadEngagement;
        var foot = LevelingFoot.Build(geometry, footSpec, postBase);
        var tabletop = new ProfileMachineFrameTabletop(geometry, layout.TabletopScrewHead);
        var frameTop = layout.Height - ProfileMachineFrameTabletop.Thickness;
        var postLength = frameTop - postBase;
        var postStock = Profile(geometry, postLength);
        var tap = geometry.Cylinder(footSpec.Thread, -1, FootThreadEngagement + 1);
        var post = new Part(PostName, geometry.UnifyFaces(tabletop.TapPost(geometry.Cut(postStock, tap), postLength)));
        var crossLength = layout.Width - 2 * ProfileSize;
        var crossRail = new Part(CrossRailName,
            geometry.Reorient(Profile(geometry, crossLength), 1, 0, 0, -Math.PI / 2));
        (double Z, bool Upper)[] railLevels = [(frameTop - HalfProfile, true), (postBase + LowerRailOffset, false)];
        double[] rows = [HalfProfile, layout.Width - HalfProfile];
        var joints = new ProfileMachineFrameJoints(geometry);
        var occurrences = new List<Occurrence>();
        foreach (var x in layout.Stations)
        {
            foreach (var y in rows)
            {
                occurrences.Add(new(post, new(x, y, postBase)));
                occurrences.Add(new(foot, new(x, y)));
            }
            foreach (var (z, upper) in railLevels)
            {
                occurrences.Add(new(crossRail, new(x, ProfileSize, z)));
                occurrences.Add(joints.AtRailEnd(x, ProfileSize, z, upper, Math.PI));
                occurrences.Add(joints.AtRailEnd(x, layout.Width - ProfileSize, z, upper, 0));
            }
        }

        var longitudinalRails = new Dictionary<double, Part>();
        var pitches = layout.Stations.Zip(layout.Stations.Skip(1), (first, next) => next - first).ToArray();
        for (var i = 0; i < pitches.Length; i++)
        {
            var cut = Math.Round(pitches[i] - ProfileSize, 8);
            if (!longitudinalRails.TryGetValue(cut, out var rail))
            {
                rail = new Part(FormattableString.Invariant($"{LongRailPrefix}{cut:R}"),
                    geometry.Reorient(Profile(geometry, cut), 0, 1, 0, Math.PI / 2));
                longitudinalRails.Add(cut, rail);
            }

            foreach (var y in rows)
            foreach (var (z, upper) in railLevels)
            {
                var start = layout.Stations[i] + HalfProfile;
                var end = layout.Stations[i + 1] - HalfProfile;
                occurrences.Add(new(rail, new(start, y, z)));
                occurrences.Add(joints.AtRailEnd(start, y, z, upper, Math.PI / 2));
                occurrences.Add(joints.AtRailEnd(end, y, z, upper, -Math.PI / 2));
            }
        }

        tabletop.AddToFrame(layout, rows, occurrences);
        var root = new Assembly(layout.Id, occurrences.ToArray());
        BearingModel.WriteStep(root, path);
        using var tree = new StepTree(path);
        var nodes = Verification.MatchStep(root, tree);
        var posts = nodes.Where(node => node.Path == $"{root.Name}/{PostName}").ToArray();
        var feet = nodes.Where(node => node.IsAssembly && node.Path == $"{root.Name}/{foot.Name}").ToArray();
        var footPath = $"{root.Name}/{foot.Name}/";
        var pads = nodes.Where(node => node.Path == footPath + LevelingFoot.Pad).ToArray();
        if (posts.Length != layout.FootCount || feet.Length != posts.Length || pads.Length != feet.Length)
            throw new InvalidOperationException("STEP 机台立柱、调平脚及接地垫数量不一致。");

        using var postReadback = tree.ShapeAt(posts[0].Index);
        using var padReadback = tree.ShapeAt(pads[0].Index);
        var (_, postMin, postMax) = postReadback.Measure();
        var (_, padMin, _) = padReadback.Measure();
        Native.Check(Native.BoundsXY(postReadback, out var postWidth, out var postDepth));
        Match(postWidth, ProfileSize, "立柱截面宽");
        Match(postDepth, ProfileSize, "立柱截面深");
        Match(postMin, 0, "立柱下端");
        Match(postReadback.DiameterAt(FootThreadEngagement / 2), footSpec.Thread, "立柱端部螺纹包络");
        foreach (var component in nodes.Where(node => !node.IsAssembly && node.Path.StartsWith(footPath, StringComparison.Ordinal)
            && node.World.X == posts[0].World.X && node.World.Y == posts[0].World.Y))
        {
            using var footPart = tree.ShapeAt(component.Index);
            var aligned = geometry.Reorient(footPart, 0, 0, 1, 0, z: component.World.Z - posts[0].World.Z);
            using var common = new Shape(Native.Intersect(postReadback, aligned));
            Native.Check(Native.RingVolume(common, out var volume));
            if (Math.Abs(volume) > Tolerance)
                throw new InvalidOperationException($"STEP 机台立柱与调平脚有实体干涉 ({volume:F5} mm³)。");
        }
        var ground = pads.Min(node => node.World.Z) + padMin;
        var length = posts.Max(node => node.World.X) - posts.Min(node => node.World.X) + postWidth;
        var width = posts.Max(node => node.World.Y) - posts.Min(node => node.World.Y) + postDepth;
        var postTop = posts.Max(node => node.World.Z) + postMax;
        var tabletopNode = nodes.Single(node => !node.IsAssembly && node.Path == $"{root.Name}/{ProfileMachineFrameTabletop.PartName}");
        using var tabletopReadback = tree.ShapeAt(tabletopNode.Index);
        var (_, tabletopMin, tabletopMax) = tabletopReadback.Measure();
        Native.Check(Native.BoundsXY(tabletopReadback, out var tabletopLength, out var tabletopWidth));
        var tabletopBottom = tabletopNode.World.Z + tabletopMin;
        var tabletopTop = tabletopNode.World.Z + tabletopMax;
        var height = tabletopTop - ground;
        Match(tabletopLength, length, "桌板长度");
        Match(tabletopWidth, width, "桌板宽度");
        Match(tabletopMax - tabletopMin, ProfileMachineFrameTabletop.Thickness, "桌板厚度");
        Match(tabletopBottom, postTop, "柱顶与桌板贴合面");
        var upperRails = nodes.Where(node => Math.Abs(node.World.Z - railLevels[0].Z) < Tolerance &&
            (node.Path == $"{root.Name}/{CrossRailName}" ||
                node.Path.StartsWith($"{root.Name}/{LongRailPrefix}", StringComparison.Ordinal)));
        foreach (var rail in upperRails.DistinctBy(node => node.DefinitionId))
        {
            using var upperRail = tree.ShapeAt(rail.Index);
            var (_, _, railTop) = upperRail.Measure();
            Match(rail.World.Z + railTop, tabletopBottom, "顶梁与桌板贴合面");
        }
        Match(ground, 0, "接地面");
        Match(length, layout.Length, "总长");
        Match(width, layout.Width, "总宽");
        Match(height, layout.Height, "总高");
        var crossRailCount = layout.Stations.Length * railLevels.Length;
        var jointReport = joints.Verify(geometry, root.Name, nodes, crossRailCount + pitches.Length * rows.Length * railLevels.Length);
        var tabletopFasteners = tabletop.Verify(tree, root.Name, nodes, tabletopNode, tabletopReadback, tabletopTop,
            posts, postReadback, postMax);

        return new
        {
            model = layout.Id, mode = layout.Mode,
            section = AluminumProfileSpecs.EuSection, foot_model = foot.Name,
            joints = jointReport,
            coordinate_axes = new { length = "+X", width = "+Y", height = "+Z" },
            grid = new
            {
                target_bay_mm = Round(layout.TargetPitch), ratio = layout.Ratio, bay_count = pitches.Length,
                bay_lengths_mm = pitches.Select(Round).ToArray(),
                foot_stations_x_mm = layout.Stations.Select(Round).ToArray(), foot_rows_y_mm = rows.Select(Round).ToArray(),
            },
            readback = new
            {
                length_mm = Round(length), width_mm = Round(width), height_mm = Round(height),
                tabletop = new
                {
                    length_mm = Round(tabletopLength), width_mm = Round(tabletopWidth),
                    thickness_mm = Round(tabletopMax - tabletopMin), quantity = 1,
                    bottom_z_mm = Round(tabletopBottom), top_z_mm = Round(tabletopTop),
                    fasteners = tabletopFasteners,
                },
                foot_count = feet.Length, post_count = posts.Length, part_count = nodes.Count(node => !node.IsAssembly),
                foot_thread_engagement_mm = FootThreadEngagement,
                foot_positions_mm = feet.Select(node => new
                {
                    x = Round(node.World.X), y = Round(node.World.Y), z = Round(node.World.Z),
                }).ToArray(),
                profile_cut_list = new[]
                {
                    new { role = "post", length_mm = Round(postLength), quantity = posts.Length },
                    new { role = "cross_rail", length_mm = Round(crossLength), quantity = crossRailCount },
                }.Concat(pitches.GroupBy(pitch => Round(pitch - ProfileSize)).Select(group =>
                    new { role = "long_rail", length_mm = group.Key, quantity = group.Count() * rows.Length * railLevels.Length })),
            },
        };
    }

    private static Shape Profile(Geometry geometry, double length) =>
        AluminumProfile.BuildStandardShape(geometry, AluminumProfileSpecs.EuSection, length);

    private static void Match(double measured, double expected, string name)
    {
        if (Math.Abs(measured - expected) > Tolerance)
            throw new InvalidOperationException($"STEP 机台{name}应为 {expected} mm，实测 {measured:F5} mm。");
    }

    private static double Round(double value) => Math.Round(value, 6) + 0.0;
}
