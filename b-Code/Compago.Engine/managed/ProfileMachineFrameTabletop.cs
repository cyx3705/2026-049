namespace Compago;

internal sealed class ProfileMachineFrameTabletop(Geometry geometry, string screwHead)
{
    internal const string PartName = "Tabletop";
    internal const double Thickness = 12;
    private const double ClearanceDiameter = 9;
    private const double CapDiametralClearance = 1;
    private const double HeadRecess = 1;
    private const double ThreadEndClearance = 2;
    private const double Probe = 0.02;
    private const double Tolerance = 0.0001;

    private readonly ScrewSpecs.Spec screw = ScrewSpecs.Resolve("M8",
        screwHead == ProfileMachineFrameSpecs.Cap ? "16" : "25", screwHead);
    private string ScrewName => "Tabletop-" + screw.ProductName;
    private bool IsConical => screw.IncludesHead;
    // The cone continues past the short rim to the plane of the screw's top.
    private double MouthRadius => IsConical
        ? screw.Dimensions.Diameter / 2 + screw.Dimensions.Height
        : (screw.Dimensions.HeadDiameter + CapDiametralClearance) / 2;
    private double ConeDepth => MouthRadius - ClearanceDiameter / 2;
    private double SeatDepth => HeadRecess + (IsConical ? ConeDepth : screw.Dimensions.Height);
    private double ScrewDatumBelowPanelTop => HeadRecess + screw.Dimensions.Height;
    private double Engagement => screw.ShankLength - (Thickness - ScrewDatumBelowPanelTop);
    private double TapDepth => Engagement + ThreadEndClearance;

    internal Shape TapPost(Shape stock, double postLength) =>
        geometry.Cut(stock, geometry.Cylinder(screw.Dimensions.Diameter, postLength - TapDepth, TapDepth + 1));

    internal void AddToFrame(ProfileMachineFrameSpecs.Layout layout, double[] rows, List<Occurrence> occurrences)
    {
        var panel = geometry.Box(0, 0, 0, layout.Length, layout.Width, Thickness);
        var tool = BuildHoleTool();
        var fastener = new Part(ScrewName, Screw.Build(geometry, screw));
        foreach (var x in layout.Stations)
        foreach (var y in rows)
        {
            panel = geometry.Cut(panel, geometry.Reorient(tool, 0, 0, 1, 0, x, y));
            occurrences.Add(new(fastener, new(x, y, layout.Height - ScrewDatumBelowPanelTop)));
        }
        occurrences.Add(new(new Part(PartName, geometry.UnifyFaces(panel)), new(Z: layout.Height - Thickness)));
    }

    private Shape BuildHoleTool()
    {
        var bore = geometry.Cylinder(ClearanceDiameter, -1, Thickness + 2);
        var floor = Thickness - SeatDepth;
        if (!IsConical)
            return geometry.Fuse(bore, geometry.Cylinder(2 * MouthRadius, floor, SeatDepth + 1));

        var cone = geometry.Frustum(ClearanceDiameter / 2, MouthRadius, ConeDepth, floor);
        var mouth = geometry.Cylinder(2 * MouthRadius, Thickness - HeadRecess, HeadRecess + 1);
        return geometry.Fuse(geometry.Fuse(bore, cone), mouth);
    }

    internal object Verify(StepTree tree, string root, IReadOnlyList<StepNode> nodes, StepNode panelNode,
        Shape panel, double panelTop, StepNode[] posts, Shape post, double localPostTop)
    {
        var screws = nodes.Where(node => node.Path == $"{root}/{ScrewName}").ToArray();
        if (screws.Length != posts.Length)
            throw new InvalidOperationException("STEP 桌板每根立柱正上方须保留一颗沉头螺钉。");

        using var screwShape = tree.ShapeAt(screws[0].Index);
        var (_, screwBottom, screwTop) = screwShape.Measure();
        Match(IsConical ? screwTop - screwBottom : -screwBottom, (double)screw.Length, "螺钉公称长度");
        Match(post.DiameterAt(localPostTop - TapDepth / 2), screw.Dimensions.Diameter, "柱顶攻丝包络");
        foreach (var (fastener, column) in screws.Zip(posts))
        {
            Match(fastener.World.X, column.World.X, "螺钉与立柱 X 同轴");
            Match(fastener.World.Y, column.World.Y, "螺钉与立柱 Y 同轴");
            Match(panelTop - (fastener.World.Z + screwTop), HeadRecess, "螺钉头下沉深度");
            var x = fastener.World.X - panelNode.World.X;
            var y = fastener.World.Y - panelNode.World.Y;
            var floor = Thickness - SeatDepth;
            CheckRadius(floor / 2, ClearanceDiameter / 2);
            CheckRadius(Thickness - HeadRecess / 2, MouthRadius);
            if (IsConical)
            {
                var headTop = Thickness - HeadRecess;
                CheckRadius(headTop - ConeDepth * 0.75, MouthRadius - ConeDepth * 0.75);
                CheckRadius(headTop - ConeDepth * 0.25, MouthRadius - ConeDepth * 0.25);
            }
            else
            {
                CheckRadius(floor - Probe, ClearanceDiameter / 2);
                CheckRadius(floor + Probe, MouthRadius);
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
        Match(engagement, Engagement, "螺钉伸入立柱深度");

        return new
        {
            hole_count = screws.Length, through_diameter_mm = ClearanceDiameter,
            hole_profile = IsConical ? "countersink" : "counterbore",
            seat_diameter_mm = Math.Round(2 * MouthRadius, 6), seat_depth_mm = Math.Round(SeatDepth, 6),
            countersink_angle_deg = IsConical ? (int?)90 : null,
            countersink_diameter_mm = IsConical ? (double?)Math.Round(2 * MouthRadius, 6) : null,
            countersink_depth_mm = IsConical ? (double?)Math.Round(SeatDepth, 6) : null,
            countersink_cone_depth_mm = IsConical ? (double?)Math.Round(ConeDepth, 6) : null,
            screw = screw.Designation, screw_head = screw.Head.Id, screw_count = screws.Length,
            thread_engagement_mm = Math.Round(engagement, 6), post_tap_depth_mm = TapDepth,
            screw_head_recess_mm = Math.Round(panelTop - (first.Z + screwTop), 6), interference_count = 0,
        };
    }

    private static void CheckClearance(Shape stock, Shape fastener)
    {
        using var common = new Shape(Native.Intersect(stock, fastener));
        Native.Check(Native.RingVolume(common, out var volume));
        Match(Math.Abs(volume), 0, "桌板螺钉实体交叠体积");
    }

    private static void Match(double actual, double expected, string name)
    {
        if (Math.Abs(actual - expected) > Tolerance)
            throw new InvalidOperationException($"STEP {name}应为 {expected}，实测 {actual:F5}。");
    }
}
