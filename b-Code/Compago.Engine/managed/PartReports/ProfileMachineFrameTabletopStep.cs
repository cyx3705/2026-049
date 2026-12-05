using static Compago.ProfileMachineFrameTabletop;

namespace Compago;

internal static class ProfileMachineFrameTabletopStep
{
    internal static object Verify(this ProfileMachineFrameTabletop tabletop, Geometry geometry, StepTree tree, string root, IReadOnlyList<StepNode> nodes, StepNode panelNode,
        Shape panel, double panelTop, StepNode[] posts, Shape post, double localPostTop)
    {
        var screw = tabletop.Screw;
        var screws = nodes.Where(node => node.Path == $"{root}/{tabletop.ScrewName}").ToArray();
        if (screws.Length != posts.Length)
            throw new InvalidOperationException("STEP 桌板每根立柱正上方须保留一颗沉头螺钉。");

        using var screwShape = tree.ShapeAt(screws[0].Index);
        var (_, screwBottom, screwTop) = screwShape.Measure();
        Match(tabletop.IsConical ? screwTop - screwBottom : -screwBottom, (double)screw.Length, "螺钉公称长度");
        Match(post.DiameterAt(localPostTop - tabletop.TapDepth / 2), screw.Dimensions.Diameter, "柱顶攻丝包络");
        foreach (var (fastener, column) in screws.Zip(posts))
        {
            Match(fastener.World.X, column.World.X, "螺钉与立柱 X 同轴");
            Match(fastener.World.Y, column.World.Y, "螺钉与立柱 Y 同轴");
            Match(panelTop - (fastener.World.Z + screwTop), HeadRecess, "螺钉头下沉深度");
            var x = fastener.World.X - panelNode.World.X;
            var y = fastener.World.Y - panelNode.World.Y;
            var floor = Thickness - tabletop.SeatDepth;
            CheckRadius(floor / 2, ClearanceDiameter / 2);
            CheckRadius(Thickness - HeadRecess / 2, tabletop.MouthRadius);
            if (tabletop.IsConical)
            {
                var headTop = Thickness - HeadRecess;
                CheckRadius(headTop - tabletop.ConeDepth * 0.75, tabletop.MouthRadius - tabletop.ConeDepth * 0.75);
                CheckRadius(headTop - tabletop.ConeDepth * 0.25, tabletop.MouthRadius - tabletop.ConeDepth * 0.25);
            }
            else
            {
                CheckRadius(floor - Probe, ClearanceDiameter / 2);
                CheckRadius(floor + Probe, tabletop.MouthRadius);
            }

            void CheckRadius(double z, double radius)
            {
                var inside = Native.Check(Native.Contains(panel, x + radius - Probe, y, z));
                var outside = Native.Check(Native.Contains(panel, x + radius + Probe, y, z));
                if (inside != 0 || outside != 1)
                    throw new InvalidOperationException($"STEP 桌板沉头通孔的截面不符 ({x}, {y}, {z})。");
            }
        }

        var first = screws[0].World;
        var columnBase = posts[0].World.Z;
        var screwInColumn = geometry.Reorient(screwShape, 0, 0, 1, 0, z: first.Z - columnBase);
        var screwInPanel = geometry.Reorient(screwShape, 0, 0, 1, 0,
            first.X - panelNode.World.X, first.Y - panelNode.World.Y, first.Z - panelNode.World.Z);
        CheckClearance(post, screwInColumn);
        CheckClearance(panel, screwInPanel);
        var engagement = columnBase + localPostTop - (first.Z + screwBottom);
        Match(engagement, tabletop.Engagement, "螺钉伸入立柱深度");

        return new
        {
            hole_count = screws.Length, through_diameter_mm = ClearanceDiameter,
            hole_profile = tabletop.IsConical ? "countersink" : "counterbore",
            seat_diameter_mm = Math.Round(2 * tabletop.MouthRadius, 6), seat_depth_mm = Math.Round(tabletop.SeatDepth, 6),
            countersink_angle_deg = tabletop.IsConical ? (int?)90 : null,
            countersink_diameter_mm = tabletop.IsConical ? (double?)Math.Round(2 * tabletop.MouthRadius, 6) : null,
            countersink_depth_mm = tabletop.IsConical ? (double?)Math.Round(tabletop.SeatDepth, 6) : null,
            countersink_cone_depth_mm = tabletop.IsConical ? (double?)Math.Round(tabletop.ConeDepth, 6) : null,
            screw = screw.Designation, screw_head = screw.Head.Id, screw_count = screws.Length,
            thread_engagement_mm = Math.Round(engagement, 6), post_tap_depth_mm = tabletop.TapDepth,
            screw_head_recess_mm = Math.Round(panelTop - (first.Z + screwTop), 6), interference_count = 0,
        };
    }

    private static void CheckClearance(Shape stock, Shape fastener)
    {
        using var common = new OcctShape(Native.Intersect(stock, fastener));
        Native.Check(Native.RingVolume(common, out var volume));
        Match(Math.Abs(volume), 0, "桌板螺钉实体交叠体积");
    }

    private static void Match(double actual, double expected, string name)
    {
        if (Math.Abs(actual - expected) > Tolerance)
            throw new InvalidOperationException($"STEP {name}应为 {expected}，实测 {actual:F5}。");
    }
}
