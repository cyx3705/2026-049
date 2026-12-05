using static Compago.ProfileMachineFrameSpecs;

namespace Compago;

internal static class ProfileMachineFrame
{
    internal const string PostName = "Post-4040-M8";
    internal const string CrossRailName = "CrossRail-4040";
    internal const string LongRailPrefix = "LongRail-4040-";
    internal static readonly double HalfProfile = ProfileSize / 2;
    internal static readonly double FootThreadEngagement = 14;
    private const double LowerRailOffset = 100;
    internal static readonly double Tolerance = 0.0001;

    internal static (Assembly Model, string FootName, int FootThreadMm, double PostLengthMm, double CrossRailLengthMm,
        double[] RowsMm, (double Z, bool Upper)[] RailLevels, double[] PitchesMm,
        ProfileMachineFrameJoints Joints, ProfileMachineFrameTabletop Tabletop) Build(
        Geometry geometry, string productName, double lengthMm, double widthMm, double heightMm,
        double[] stationPositionsMm, string tabletopScrewHead)
    {
        var footSpec = LevelingFootSpecs.Resolve(40, 8, 43);
        var postBase = footSpec.Height - FootThreadEngagement;
        var foot = ProfileLevelingFoot.BuildFromSpec(geometry, footSpec, postBase);
        var tabletop = new ProfileMachineFrameTabletop(geometry, tabletopScrewHead);
        var frameTop = heightMm - ProfileMachineFrameTabletop.Thickness;
        var postLength = frameTop - postBase;
        var postStock = Profile(geometry, postLength);
        var tap = geometry.Cylinder(footSpec.Thread, -1, FootThreadEngagement + 1);
        var post = new Part(PostName, geometry.UnifyFaces(tabletop.TapPost(geometry.Cut(postStock, tap), postLength)));
        var crossLength = widthMm - 2 * ProfileSize;
        var crossRail = new Part(CrossRailName,
            geometry.Reorient(Profile(geometry, crossLength), 1, 0, 0, -Math.PI / 2));
        (double Z, bool Upper)[] railLevels = [(frameTop - HalfProfile, true), (postBase + LowerRailOffset, false)];
        double[] rows = [HalfProfile, widthMm - HalfProfile];
        var joints = new ProfileMachineFrameJoints(geometry);
        var occurrences = new List<Occurrence>();
        foreach (var x in stationPositionsMm)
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
                occurrences.Add(joints.AtRailEnd(x, widthMm - ProfileSize, z, upper, 0));
            }
        }

        var longitudinalRails = new Dictionary<double, Part>();
        var pitches = stationPositionsMm.Zip(stationPositionsMm.Skip(1), (first, next) => next - first).ToArray();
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
                var start = stationPositionsMm[i] + HalfProfile;
                var end = stationPositionsMm[i + 1] - HalfProfile;
                occurrences.Add(new(rail, new(start, y, z)));
                occurrences.Add(joints.AtRailEnd(start, y, z, upper, Math.PI / 2));
                occurrences.Add(joints.AtRailEnd(end, y, z, upper, -Math.PI / 2));
            }
        }

        tabletop.AddToFrame(lengthMm, widthMm, heightMm, stationPositionsMm, rows, occurrences);
        var root = new Assembly(productName, occurrences.ToArray());
        return (root, foot.Name, footSpec.Thread, postLength, crossLength, rows, railLevels, pitches, joints, tabletop);
    }

    private static Shape Profile(Geometry geometry, double length) =>
        ProfileAluminum.EuJ4040Ge(geometry, length);
}

internal sealed class ProfileMachineFrameJoints
{
    internal const string Model = "TPFE-408-4040";
    internal const string Hardware = "eu";
    internal static readonly double HalfProfile = ProfileMachineFrameSpecs.ProfileSize / 2;
    internal static readonly double Tolerance = 0.0001;
    internal Assembly AboveRail { get; }
    internal Assembly BelowRail { get; }
    internal string ScrewDesignation { get; }

    internal ProfileMachineFrameJoints(Geometry geometry)
    {
        var spec = ProfileBracketSpecs.Resolve(Model);
        var mount = ProfileBracketSpecs.ResolveHardware(spec, Hardware);
        var kit = ProfileBracket.BuildHardwareFromSpec(geometry, spec,
            ProfileBracket.BuildFromSpec(geometry, spec), mount.Fasteners);
        AboveRail = kit.Root;
        ScrewDesignation = kit.ScrewDesignation;
        // Flip the two perpendicular mounting faces about Y. In-plane directions stay instance rotations.
        BelowRail = new Assembly(AboveRail.Name + "-inverted", AboveRail.Components.Select(occurrence =>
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
        return new(upper ? BelowRail : AboveRail, new(x, y, mountZ, rotation));
    }
}

internal sealed class ProfileMachineFrameTabletop(Geometry geometry, string screwHead)
{
    internal const string PartName = "Tabletop";
    internal static readonly double Thickness = 12;
    internal static readonly double ClearanceDiameter = 9;
    private const double CapDiametralClearance = 1;
    internal static readonly double HeadRecess = 1;
    private const double ThreadEndClearance = 2;
    internal static readonly double Probe = 0.02;
    internal static readonly double Tolerance = 0.0001;

    internal ScrewSpecs.Spec Screw { get; } = ScrewSpecs.Resolve("M8",
        screwHead == ProfileMachineFrameSpecs.Cap ? "16" : "25", screwHead);
    internal string ScrewName => "Tabletop-" + Screw.ProductName;
    internal bool IsConical => Screw.IncludesHead;
    // The cone continues past the short rim to the plane of the screw's top.
    internal double MouthRadius => IsConical
        ? Screw.Dimensions.Diameter / 2 + Screw.Dimensions.Height
        : (Screw.Dimensions.HeadDiameter + CapDiametralClearance) / 2;
    internal double ConeDepth => MouthRadius - ClearanceDiameter / 2;
    internal double SeatDepth => HeadRecess + (IsConical ? ConeDepth : Screw.Dimensions.Height);
    private double ScrewDatumBelowPanelTop => HeadRecess + Screw.Dimensions.Height;
    internal double Engagement => Screw.ShankLength - (Thickness - ScrewDatumBelowPanelTop);
    internal double TapDepth => Engagement + ThreadEndClearance;

    internal Shape TapPost(Shape stock, double postLength) =>
        geometry.Cut(stock, geometry.Cylinder(Screw.Dimensions.Diameter, postLength - TapDepth, TapDepth + 1));

    internal void AddToFrame(double lengthMm, double widthMm, double heightMm,
        double[] stationPositionsMm, double[] rows, List<Occurrence> occurrences)
    {
        var panel = geometry.Box(0, 0, 0, lengthMm, widthMm, Thickness);
        var tool = BuildHoleTool();
        var fastener = new Part(ScrewName, FastenerScrew.BuildFromSpec(geometry, Screw));
        foreach (var x in stationPositionsMm)
        foreach (var y in rows)
        {
            panel = geometry.Cut(panel, geometry.Reorient(tool, 0, 0, 1, 0, x, y));
            occurrences.Add(new(fastener, new(x, y, heightMm - ScrewDatumBelowPanelTop)));
        }
        occurrences.Add(new(new Part(PartName, geometry.UnifyFaces(panel)), new(Z: heightMm - Thickness)));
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
}

internal static class ProfileMachineFrameSpecs
{
    internal const string FixedBay = "fixed_bay";
    internal const string Proportional = "proportional";
    internal const string Countersunk = "countersunk";
    internal const string Cap = "cap";
    internal static readonly double ProfileSize = 40;
    internal static readonly double DefaultBayLength = 800;
    internal static readonly double DefaultBayRatio = 1.5;
    private const double MinEndBay = 120;
    private const int MaxBays = 16;

    internal sealed record Layout(double Length, double Width, double Height, string Mode,
        double TargetPitch, double? Ratio, double[] Stations, string TabletopScrewHead)
    {
        internal int FootCount => Stations.Length * 2;
        internal string Id
        {
            get
            {
                var pitch = Ratio is { } ratio ? FormattableString.Invariant($"ratio{ratio:R}")
                    : FormattableString.Invariant($"bay{TargetPitch:R}");
                var headSuffix = TabletopScrewHead == Cap ? "-cap" : "";
                return FormattableString.Invariant($"machine-frame-{Length:R}x{Width:R}x{Height:R}-{pitch}-{FootCount}feet{headSuffix}");
            }
        }
    }

    internal static string[] Modes() => [FixedBay, Proportional];
    internal static string[] TabletopScrewHeads() => [Countersunk, Cap];

    internal static Layout Resolve(double length, double width, double height, string mode,
        double? bayLength, double? bayRatio, string tabletopScrewHead = Countersunk)
    {
        CheckRange(length, 400, 6000, "length_mm");
        CheckRange(width, 300, 2400, "width_mm");
        CheckRange(height, 450, 1800, "height_mm");
        tabletopScrewHead = tabletopScrewHead.ToLowerInvariant();
        if (tabletopScrewHead is not (Countersunk or Cap))
            throw new ArgumentException("tabletop_screw_head 可选 countersunk 或 cap。");

        mode = mode.ToLowerInvariant();
        var span = length - ProfileSize;
        var pitch = mode switch
        {
            FixedBay when bayRatio is null => CheckRange(bayLength ?? DefaultBayLength, 300, 1500, "bay_length_mm"),
            Proportional when bayLength is null =>
                (width - ProfileSize) * CheckRange(bayRatio ?? DefaultBayRatio, 0.75, 3, "bay_ratio"),
            FixedBay => throw new ArgumentException("fixed_bay 模式请省略 bay_ratio。"),
            Proportional => throw new ArgumentException("proportional 模式请省略 bay_length_mm。"),
            _ => throw new ArgumentException("mode 可选 fixed_bay 或 proportional。"),
        };
        var bays = Math.Max(1, (int)Math.Ceiling((span - 0.000001) / pitch));
        if (bays > MaxBays)
            throw new ArgumentException($"当前组合需要 {bays} 格，最多支持 {MaxBays} 格。请增大目标格长或比例。");
        var end = length - ProfileSize / 2;
        var interval = mode == FixedBay ? pitch : span / bays;
        var stations = Enumerable.Range(0, bays).Select(index => ProfileSize / 2 + index * interval).Append(end).ToArray();
        if (mode == FixedBay && bays > 1 && end - stations[^2] < MinEndBay)
            stations[^2] = (stations[^3] + end) / 2;

        return new(length, width, height, mode, pitch, mode == Proportional ? bayRatio ?? DefaultBayRatio : null,
            stations, tabletopScrewHead);
    }

    private static double CheckRange(double value, double minimum, double maximum, string parameter)
    {
        if (!double.IsFinite(value) || value < minimum || value > maximum)
            throw new ArgumentException(FormattableString.Invariant($"{parameter} 可选 {minimum}–{maximum}。"));
        return value;
    }
}
