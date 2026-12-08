using System.Globalization;
using static Compago.SketchEdge;

namespace Compago;

internal static class FastenerRing
{
    internal static Shape BuildWireLock(Geometry geometry, double wirePitchDiameterMm, double wireDiameterMm, double turns) =>
        geometry.RoundWireHelix(wirePitchDiameterMm / 2, wireDiameterMm / 2, wireDiameterMm + 0.1, turns);

    internal static Shape BuildShoulder(Geometry geometry, double insideDiameterMm, double outsideDiameterMm, double thicknessMm) =>
        geometry.RevolveProfile([insideDiameterMm / 2, 0, outsideDiameterMm / 2, 0,
            outsideDiameterMm / 2, thicknessMm, insideDiameterMm / 2, thicknessMm]);

    internal static Shape BuildOpenWire(Geometry g, double wirePitchDiameterMm, double wireDiameterMm, double slotWidthMm)
    {
        double radius = wirePitchDiameterMm/2, wire = wireDiameterMm/2, slot = slotWidthMm;
        return g.Cut(g.Torus(wire, radius, wire), g.Box(-slot/2,0,-1,slot,radius+wire+1,2*wire+2));
    }

    internal static Shape BuildEndPlate(Geometry g, string type, double outsideDiameterMm, double insideDiameterMm,
        double thicknessMm, double chamferMm, double countersinkDiameterMm, double holeOffsetMm, double holeDiameterMm)
    {
        double r = outsideDiameterMm/2, bore = insideDiameterMm/2, h = thicknessMm, c = chamferMm;
        var points = new List<double> {r-c,0,r,c,r,h,bore,h};
        if (type.StartsWith("end_screw", StringComparison.Ordinal))
        {
            double mouth = countersinkDiameterMm/2;
            points.AddRange([bore,mouth-bore,mouth,0]);
        }
        else points.AddRange([bore,0]);
        Shape body = g.RevolveProfile(points.ToArray());
        if (type.EndsWith("_a", StringComparison.Ordinal))
        {
            double offset = type == "end_screw_a" ? -holeOffsetMm : holeOffsetMm;
            body = g.Cut(body,g.Cylinder(holeDiameterMm,-1,h+2,0,offset));
        }
        return body;
    }

    internal static Shape BuildCollar(Geometry g, string type, double outsideDiameterMm, double insideDiameterMm,
        double thicknessMm, double chamferMm, double slotDepthMm, double slotWidthMm, double holeDiameterMm, int radialHoles)
    {
        double r = outsideDiameterMm/2, bore = insideDiameterMm/2, h = thicknessMm, c = chamferMm;
        // Toolbox uses a fixed 0.5 mm chamfer on the bore at both ends.
        const double boreChamfer = 0.5;
        var points = new List<double> {bore+boreChamfer,0,r-c,0,r,c};
        if (type == "lock_grooved")
        {
            double inner = r-slotDepthMm, low = (h-slotWidthMm)/2, high=h-low;
            points.AddRange([r,low,inner,low,inner,high,r,high]);
        }
        points.AddRange([r,h-c,r-c,h,bore+boreChamfer,h,bore,h-boreChamfer,bore,boreChamfer]);
        var body = g.RevolveProfile(points.ToArray());
        var drill = g.Reorient(g.Cylinder(holeDiameterMm,0,r+1),1,0,0,Math.PI/2,0,0,h/2);
        body = g.Cut(body,drill);
        if (radialHoles == 2) body = g.Cut(body,g.Reorient(drill,0,0,1,2*Math.PI/3));
        return body;
    }

    internal static Shape BuildGrip(Geometry geometry, double insideRadiusMm, double radialWidthMm,
        double tipGapMm, double tipRadiusMm, double thicknessMm)
    {
        var outside = insideRadiusMm + radialWidthMm;
        var center = Lower(default, insideRadiusMm + tipRadiusMm, tipGapMm / 2 + tipRadiusMm);
        var radial = center.Unit;
        var outerEnd = center + radial * tipRadiusMm;
        var innerEnd = center - radial * tipRadiusMm;
        var tip = center - radial.Perpendicular * tipRadiusMm;

        var edge = new Outline(outerEnd);
        edge.ArcTo(new(0, outside));
        edge.ArcTo(outerEnd.Mirror);
        edge.ArcThrough(innerEnd.Mirror, tip.Mirror);
        edge.ArcTo(new(0, insideRadiusMm));
        edge.ArcTo(innerEnd);
        edge.ArcThrough(outerEnd, tip);
        return geometry.RingPlate([edge.Edges], thicknessMm);
    }

    internal static Shape BuildHoleA(Geometry geometry, double outsideDiameterMm, double insideDiameterMm,
        double eccentricityMm, double openingAngleDeg, double plierPitchRadiusMm, double plierHoleDiameterMm,
        double earRadiusMm, double blendRadiusMm, double thicknessMm)
    {
        var outside = outsideDiameterMm / 2;
        var inside = insideDiameterMm / 2;
        var bore = new Point(0, -eccentricityMm);
        var angle = OpeningAngle(openingAngleDeg);
        var split = At(1, angle);
        var hole = At(plierPitchRadiusMm, angle + Math.Asin(earRadiusMm / plierPitchRadiusMm));
        var blend = CircleIntersection(bore, inside - blendRadiusMm, hole, earRadiusMm + blendRadiusMm);
        var boreTangent = bore + (blend - bore).Unit * inside;
        var earTangent = hole + (blend - hole).Unit * earRadiusMm;
        var earEnd = split * Chord(plierPitchRadiusMm, earRadiusMm);
        var outerEnd = split * outside;

        var edge = new Outline(boreTangent);
        edge.ArcTo(earTangent, blend);
        edge.ArcTo(earEnd, hole);
        edge.LineTo(outerEnd);
        CrossTop(edge, outerEnd.Mirror, default, outside);
        edge.LineTo(earEnd.Mirror);
        edge.ArcTo(earTangent.Mirror, hole.Mirror);
        edge.ArcTo(boreTangent.Mirror, blend.Mirror);
        CrossTop(edge, boreTangent, bore, inside);
        return PlateWithPlierHoles(geometry, edge, hole, plierHoleDiameterMm, thicknessMm);
    }

    internal static Shape BuildHoleB(Geometry geometry, double outsideDiameterMm, double insideDiameterMm,
        double eccentricityMm, double openingAngleDeg, double plierPitchRadiusMm, double plierHoleDiameterMm,
        double earDepthMm, double plierHoleOffsetMm, double blendRadiusMm, double blendCenterAngleDeg, double thicknessMm)
    {
        var outside = outsideDiameterMm / 2;
        var inside = insideDiameterMm / 2;
        var bore = new Point(0, -eccentricityMm);
        var angle = OpeningAngle(openingAngleDeg);
        var split = At(1, angle);
        var hole = At(plierPitchRadiusMm, angle + Math.Asin(plierHoleOffsetMm / plierPitchRadiusMm));
        var earInnerRadius = outside - earDepthMm;
        // The Toolbox template locates this blend separately from the ear opening.
        var blendDirection = At(1, blendCenterAngleDeg * Math.PI / 180);
        var blend = bore + blendDirection * (inside - blendRadiusMm);
        var boreTangent = bore + blendDirection * inside;
        var earJoin = CircleIntersection(default, earInnerRadius, blend, blendRadiusMm, positive: false);
        var earEnd = split * earInnerRadius;
        var outerEnd = split * outside;

        var edge = new Outline(boreTangent);
        edge.ArcTo(earJoin, blend);
        edge.ArcTo(earEnd);
        edge.LineTo(outerEnd);
        CrossTop(edge, outerEnd.Mirror, default, outside);
        edge.LineTo(earEnd.Mirror);
        edge.ArcTo(earJoin.Mirror);
        edge.ArcTo(boreTangent.Mirror, blend.Mirror);
        CrossTop(edge, boreTangent, bore, inside);
        return PlateWithPlierHoles(geometry, edge, hole, plierHoleDiameterMm, thicknessMm);
    }

    internal static Shape BuildShaftB(Geometry geometry, double outsideDiameterMm, double insideDiameterMm,
        double eccentricityMm, double openingWidthMm, double earDepthMm, double earSpanMm, double blendRadiusMm,
        double plierPitchRadiusMm, double plierSpacingMm, double plierHoleDiameterMm, double thicknessMm)
    {
        var outside = outsideDiameterMm / 2;
        var inside = insideDiameterMm / 2;
        var bore = new Point(0, -eccentricityMm);
        var earRadius = inside + earDepthMm;
        var innerEnd = Lower(bore, inside, openingWidthMm / 2);
        var earStart = Lower(bore, earRadius, openingWidthMm / 2);
        var earEnd = Lower(bore, earRadius, earSpanMm / 2);
        var hole = Lower(bore, plierPitchRadiusMm, plierSpacingMm / 2);

        // If the straight ear flank runs out before the fillet, take its end as
        // the junction. The outer end of the fillet remains tangent to the OD.
        var blend = Lower(default, outside + blendRadiusMm, earEnd.X + blendRadiusMm);
        bool straightFlank = earEnd.Y < blend.Y;
        if (!straightFlank)
            blend = CircleIntersection(default, outside + blendRadiusMm, earEnd, blendRadiusMm);
        var flankEnd = straightFlank ? new Point(earEnd.X, blend.Y) : earEnd;
        var outerTangent = blend.Unit * outside;

        var edge = new Outline(innerEnd);
        edge.LineTo(earStart);
        edge.ArcTo(earEnd, bore);
        if (straightFlank) edge.LineTo(flankEnd);
        edge.ArcTo(outerTangent, blend);
        CrossTop(edge, outerTangent.Mirror, default, outside);
        edge.ArcTo(flankEnd.Mirror, blend.Mirror);
        if (straightFlank) edge.LineTo(earEnd.Mirror);
        edge.ArcTo(earStart.Mirror, bore);
        edge.LineTo(innerEnd.Mirror);
        CrossTop(edge, innerEnd, bore, inside);
        return PlateWithPlierHoles(geometry, edge, hole, plierHoleDiameterMm, thicknessMm);
    }

    internal static Shape BuildShaftA(Geometry geometry, double outsideDiameterMm, double insideDiameterMm,
        double eccentricityMm, double openingWidthMm, double earRadiusMm, double earSpanMm,
        double outerBlendRadiusMm, double earBlendRadiusMm, double plierPitchRadiusMm,
        double plierSpacingMm, double plierHoleDiameterMm, double thicknessMm)
    {
        var outside = outsideDiameterMm / 2;
        var inside = insideDiameterMm / 2;
        var bore = new Point(0, -eccentricityMm);
        var innerEnd = Lower(bore, inside, openingWidthMm / 2);
        var earStart = Lower(bore, earRadiusMm, openingWidthMm / 2);
        var hole = Lower(bore, plierPitchRadiusMm, plierSpacingMm / 2);

        // The flank is inclined 10° from vertical. The midpoint between its
        // unrounded intersections with the ear and the OD sets the ear span.
        var normal = At(1, -10 * Math.PI / 180);
        var halfSpan = earSpanMm / 2;
        var from = Lower(default, outside, halfSpan).Dot(normal);
        var to = Lower(bore, earRadiusMm, halfSpan).Dot(normal);
        for (int i = 0; i < 48; i++)
        {
            var mid = (from + to) / 2;
            var bodyCorner = FlankIntersection(default, outside, normal, mid);
            var earCorner = FlankIntersection(bore, earRadiusMm, normal, mid);
            if (bodyCorner.X + earCorner.X < earSpanMm)
                from = mid;
            else
                to = mid;
        }
        var flank = (from + to) / 2;
        var outerBlend = FlankIntersection(default, outside + outerBlendRadiusMm, normal, flank + outerBlendRadiusMm);
        var earBlend = FlankIntersection(bore, earRadiusMm - earBlendRadiusMm, normal, flank - earBlendRadiusMm);
        var outerTangent = outerBlend.Unit * outside;
        var earTangent = bore + (earBlend - bore).Unit * earRadiusMm;
        var upperFlank = outerBlend - normal * outerBlendRadiusMm;
        var lowerFlank = earBlend + normal * earBlendRadiusMm;

        var edge = new Outline(innerEnd);
        edge.LineTo(earStart);
        edge.ArcTo(earTangent, bore);
        edge.ArcTo(lowerFlank, earBlend);
        edge.LineTo(upperFlank);
        edge.ArcTo(outerTangent, outerBlend);
        CrossTop(edge, outerTangent.Mirror, default, outside);
        edge.ArcTo(upperFlank.Mirror, outerBlend.Mirror);
        edge.LineTo(lowerFlank.Mirror);
        edge.ArcTo(earTangent.Mirror, earBlend.Mirror);
        edge.ArcTo(earStart.Mirror, bore);
        edge.LineTo(innerEnd.Mirror);
        CrossTop(edge, innerEnd, bore, inside);
        return PlateWithPlierHoles(geometry, edge, hole, plierHoleDiameterMm, thicknessMm);
    }

    internal static Shape BuildSmallShaftA(Geometry geometry, double outsideDiameterMm, double insideDiameterMm,
        double eccentricityMm, double openingWidthMm, double earRadiusMm, double plierHoleDiameterMm, double thicknessMm)
    {
        var outside = outsideDiameterMm / 2;
        var inside = insideDiameterMm / 2;
        var bore = new Point(0, -eccentricityMm);
        var innerEnd = Lower(bore, inside, openingWidthMm / 2);
        // The small template opens both semicircular plier recesses into the slot.
        var ear = innerEnd - new Point(0, earRadiusMm);
        var holeRadius = plierHoleDiameterMm / 2;
        var recessTop = ear + new Point(0, holeRadius);
        var recessBottom = ear - new Point(0, holeRadius);
        var earBottom = ear - new Point(0, earRadiusMm);
        var blend = CircleIntersection(default, outside + earRadiusMm, ear, 2 * earRadiusMm);
        var outerTangent = blend.Unit * outside;
        var earTangent = (ear + blend) * 0.5;
        var recessMid = ear + new Point(holeRadius, 0);

        var edge = new Outline(innerEnd);
        edge.LineTo(recessTop);
        edge.ArcThrough(recessBottom, recessMid);
        edge.LineTo(earBottom);
        edge.ArcTo(earTangent, ear);
        edge.ArcTo(outerTangent, blend);
        CrossTop(edge, outerTangent.Mirror, default, outside);
        edge.ArcTo(earTangent.Mirror, blend.Mirror);
        edge.ArcTo(earBottom.Mirror, ear.Mirror);
        edge.LineTo(recessBottom.Mirror);
        edge.ArcThrough(recessTop.Mirror, recessMid.Mirror);
        edge.LineTo(innerEnd.Mirror);
        CrossTop(edge, innerEnd, bore, inside);
        return geometry.RingPlate([edge.Edges], thicknessMm);
    }

    private static Shape PlateWithPlierHoles(Geometry geometry, Outline edge, Point hole, double diameter, double thickness) =>
        geometry.RingPlate([edge.Edges, Circle(hole, diameter / 2), Circle(hole.Mirror, diameter / 2)], thickness);

    private static SketchEdge[] Circle(Point center, double radius) =>
    [
        ArcAt(center.X + radius, center.Y, center.X, center.Y - radius),
        ArcAt(center.X - radius, center.Y, center.X, center.Y + radius),
    ];

    private static void CrossTop(Outline edge, Point end, Point center, double radius)
    {
        edge.ArcTo(center + new Point(0, radius), center);
        edge.ArcTo(end, center);
    }

    private static double OpeningAngle(double degrees) => -Math.PI / 2 + degrees * Math.PI / 360;
    private static Point At(double radius, double angle) => new(radius * Math.Cos(angle), radius * Math.Sin(angle));
    private static double Chord(double radius, double offset) => Math.Sqrt(radius * radius - offset * offset);
    private static Point Lower(Point center, double radius, double x) => new(x, center.Y - Chord(radius, x - center.X));

    private static Point FlankIntersection(Point center, double radius, Point normal, double flank)
    {
        var offset = flank - center.Dot(normal);
        return center + normal * offset - normal.Perpendicular * Chord(radius, offset);
    }

    private static Point CircleIntersection(Point origin, double radius, Point other, double otherRadius, bool positive = true)
    {
        var direction = other - origin;
        var distance = direction.Length;
        direction *= 1 / distance;
        var along = (radius * radius - otherRadius * otherRadius + distance * distance) / (2 * distance);
        return origin + direction * along + direction.Perpendicular * (Chord(radius, along) * (positive ? 1 : -1));
    }

    private readonly record struct Point(double X, double Y)
    {
        internal Point Mirror => new(-X, Y);
        internal Point Perpendicular => new(-Y, X);
        internal double Length => Math.Sqrt(Dot(this));
        internal Point Unit => this * (1 / Length);
        internal double Dot(Point other) => X * other.X + Y * other.Y;
        public static Point operator +(Point a, Point b) => new(a.X + b.X, a.Y + b.Y);
        public static Point operator -(Point a, Point b) => new(a.X - b.X, a.Y - b.Y);
        public static Point operator *(Point a, double scale) => new(a.X * scale, a.Y * scale);
    }

    private sealed class Outline(Point first)
    {
        private readonly List<SketchEdge> edges = [];
        private Point current = first;
        internal SketchEdge[] Edges => edges.ToArray();

        internal void LineTo(Point end)
        {
            edges.Add(LineAt(current.X, current.Y));
            current = end;
        }

        internal void ArcTo(Point end, Point center = default)
        {
            var bisector = (current + end - center * 2).Unit;
            ArcThrough(end, center + bisector * (current - center).Length);
        }

        internal void ArcThrough(Point end, Point through)
        {
            edges.Add(ArcAt(current.X, current.Y, through.X, through.Y));
            current = end;
        }
    }
}

internal static class RingSpecs
{
    internal sealed record Family(string Type, string Title, string Standard, string Template, Row[] Sizes);
    internal sealed record Row(string Size, Dictionary<string, double> Dimensions, int RadialHoles = 0);
    internal sealed record Spec(Family Family, Row Row)
    {
        internal string Name => $"ring-{Family.Type}-{Row.Size}";
        internal double Get(string field) => Row.Dimensions[field];
    }

    internal static readonly Family[] Families = BuildFamilies();

    internal static string[] Types() => Families.Select(f => f.Type).Distinct().ToArray();

    internal static Spec Resolve(string type, string size)
    {
        var family = Families.Where(f => f.Type.Equals(type, StringComparison.OrdinalIgnoreCase)).ToArray();
        foreach (var f in family)
        {
            var row = Array.Find(f.Sizes, r => r.Size == size);
            if (row != null) return new(f, row);
        }
        throw new ArgumentException(family.Length == 0 ? $"挡圈型式可选 {string.Join("、", Types())}"
            : $"{type} 未收录 {size}，规格可选 {string.Join("、", family.SelectMany(f => f.Sizes).Select(r => r.Size))}");
    }

    private static string KeyStr(double value) => value.ToString(CultureInfo.InvariantCulture);

    private static Family[] BuildFamilies()
    {
        // Shared hole_a / hole_b dimensions and step thresholds.
        (double sz, double od, double id, double ch, double ir, double? bca)[] holeRows =
        [
            (20, 21.5, 17.7, 0.6, 8.7, 3.7216079), (21, 22.5, 18.7, 0.6, 9.2, -2.1941219),
            (22, 23.5, 19.7, 0.6, 9.7, -7.1830692), (24, 25.9, 22.1, 0.6, 10.8, -16.4951584),
            (25, 26.9, 22.7, 0.7, 11.3, -18.7365185), (26, 27.9, 23.7, 0.7, 11.8, -21.5243631),
            (28, 30.1, 25.7, 0.8, 12.8, -24.2923868), (30, 32.1, 27.3, 0.8, 13.7, -28.1807467),
            (31, 33.4, 28.6, 0.8, 14.0, -20.1750786), (32, 34.4, 29.6, 0.8, 14.4, -22.2864232),
            (34, 36.5, 31.1, 0.9, 15.5, -25.7270346), (35, 37.8, 32.4, 0.9, 16.0, -25.5149741),
            (36, 38.8, 33.4, 0.9, 16.5, -27.1784757), (37, 39.8, 34.4, 0.9, 17.0, -28.7148278),
            (38, 40.8, 35.4, 0.9, 17.5, -30.1380501), (40, 43.5, 37.3, 1.0, 18.6, -33.0163014),
            (42, 45.5, 39.3, 1.0, 19.3, -25.7842897), (45, 48.5, 41.5, 1.2, 20.8, -28.8848303),
            (47, 50.5, 43.5, 1.2, 21.8, -31.1473294), (48, 51.5, 44.5, 1.2, 22.2, -32.1818911),
            (50, 54.2, 47.5, 1.2, 23.3, -34.7595197), (52, 56.2, 49.5, 1.2, 24.3, -36.4017898),
            (55, 59.2, 52.2, 1.2, 25.8, -38.5294001), (56, 60.2, 52.4, 1.3, 26.3, -33.5366671),
            (58, 62.2, 54.4, 1.3, 27.3, -39.6958902), (60, 64.2, 56.4, 1.3, 28.3, -41.0658017),
            (62, 66.2, 58.4, 1.3, 29.3, -42.3237963), (63, 67.2, 59.4, 1.3, 29.8, -33.7888022),
            (65, 69.2, 61.4, 1.3, 30.4, -35.3842393), (68, 72.5, 63.9, 1.4, 32.0, -37.4148511),
            (70, 74.5, 65.9, 1.4, 33.0, -38.7160854), (72, 76.5, 67.9, 1.4, 34.0, -39.9222749),
            (75, 79.5, 70.1, 1.6, 35.3, -41.2072003), (78, 82.5, 73.1, 1.6, 36.5, -42.7233099),
            (80, 85.5, 75.3, 1.7, 37.7, -43.9087066), (82, 87.5, 77.3, 1.7, 38.7, -47.8804771),
            (85, 90.5, 80.3, 1.7, 40.2, -49.0640358), (88, 93.5, 82.6, 1.8, 41.7, -50.0229237),
            (90, 95.5, 84.5, 1.8, 42.7, -50.6996725), (92, 97.5, 86.0, 1.9, 43.7, -51.2470933),
            (95, 100.5, 88.9, 1.9, 45.2, -52.1567892), (98, 103.5, 92.0, 1.9, 46.7, -42.9538416),
            (100, 105.5, 93.9, 1.9, 47.7, -43.7649178), (102, 108.0, 95.9, 2.0, 48.9, -44.5870209),
            (105, 112.0, 99.6, 2.0, 50.4, -45.9974615), (108, 115.0, 101.8, 2.2, 51.9, -46.7675029),
            (110, 117.0, 103.8, 2.2, 52.9, -47.4049927), (112, 119.0, 105.1, 2.3, 53.9, -47.8851343),
            (115, 122.0, 108.0, 2.3, 55.4, -48.7484942), (120, 127.0, 113.0, 2.3, 57.8, -50.0806794),
            (125, 132.0, 117.0, 2.5, 60.3, -51.1170878), (130, 137.0, 121.0, 2.7, 62.8, -51.7364924),
            (135, 142.0, 126.0, 2.7, 65.3, -52.7844797), (140, 147.0, 131.0, 2.7, 67.8, -53.7418164),
            (145, 152.0, 135.7, 2.75, 70.3, -47.8456776), (150, 158.0, 141.2, 2.8, 72.8, -49.1358143),
            (155, 164.0, 146.6, 2.9, 75.3, -49.4184412), (160, 169.0, 151.6, 2.9, 77.8, -50.3809205),
            (165, 174.5, 156.8, 2.95, 81.0, -51.3276293), (170, 179.5, 161.0, 3.1, 83.0, -52.0710212),
            (175, 184.5, 165.5, 3.2, 85.5, -52.7962755), (180, 189.5, 170.2, 3.2, 87.5, -53.5218806),
            (185, 194.5, 175.3, 3.3, 90.0, -54.1582464), (190, 199.5, 180.0, 3.3, 92.5, -54.798139),
            (195, 204.5, 184.9, 3.3, 95.0, -55.3998171), (200, 209.5, 189.7, 3.3, 97.5, -55.9678832),
            (8, 8.7, 7.0, 0.3, 3.2, null), (9, 9.8, 8.0, 0.3, 3.6, null),
            (10, 10.8, 8.3, 0.4, 4.1, null), (11, 11.8, 9.2, 0.4, 4.6, null),
            (12, 13.0, 10.4, 0.4, 5.1, null), (13, 14.1, 11.5, 0.4, 5.5, null),
            (14, 15.1, 11.9, 0.5, 6.0, null), (15, 16.2, 13.0, 0.5, 6.5, null),
            (16, 17.3, 14.1, 0.5, 7.0, null), (17, 18.3, 15.1, 0.5, 7.5, null),
            (18, 19.5, 16.3, 0.5, 7.9, null), (19, 20.5, 16.7, 0.6, 8.2, null),
        ];

        // Shared shaft_a (large) / shaft_b dimensions. For shaft_b >= 20, Radius2 == R1 except 185 & 195 (+0.4).
        (double sz, double od, double id, double c, double r, double r1)[] shaftRows =
        [
            (10, 11.5, 9.3, 0.36, 7.95, 6.3), (11, 12.5, 10.2, 0.38, 8.4, 6.8), (12, 13.6, 11.0, 0.43, 8.8, 7.2),
            (13, 14.7, 11.9, 0.47, 9.35, 7.7), (14, 15.7, 12.9, 0.47, 9.95, 8.2), (15, 16.8, 13.8, 0.5, 10.5, 8.7),
            (16, 18.2, 14.7, 0.58, 11.05, 9.2), (17, 19.4, 15.7, 0.62, 11.65, 9.7), (18, 20.2, 16.5, 0.62, 12.2, 10.2),
            (19, 21.2, 17.5, 0.62, 12.7, 10.7), (20, 22.5, 18.5, 0.67, 13.3, 11.2), (21, 23.5, 19.5, 0.67, 13.9, 11.8),
            (22, 24.5, 20.5, 0.67, 14.5, 12.4), (24, 27.2, 22.2, 0.83, 15.5, 13.3), (25, 28.2, 23.2, 0.83, 16.0, 13.8),
            (26, 29.2, 24.2, 0.83, 16.6, 14.4), (28, 31.3, 25.9, 0.9, 17.7, 15.3), (29, 32.5, 26.9, 0.93, 18.3, 15.9),
            (30, 33.5, 27.9, 0.93, 18.95, 16.5), (32, 35.5, 29.6, 0.98, 20.0, 17.4), (34, 38.0, 31.5, 1.08, 21.2, 18.5),
            (35, 39.0, 32.2, 1.13, 21.7, 18.9), (36, 40.0, 33.2, 1.13, 22.2, 19.4), (37, 41.0, 34.2, 1.13, 22.7, 19.9),
            (38, 42.7, 35.2, 1.25, 23.4, 20.5), (40, 44.0, 36.5, 1.25, 24.3, 21.3), (42, 46.0, 38.5, 1.25, 25.8, 22.5),
            (45, 49.0, 41.5, 1.25, 27.5, 24.1), (48, 52.0, 44.5, 1.25, 29.5, 25.7), (50, 54.0, 45.8, 1.37, 29.8, 26.4),
            (52, 56.0, 47.8, 1.37, 30.9, 27.4), (55, 59.0, 50.8, 1.37, 32.6, 29.0), (56, 61.0, 51.8, 1.37, 33.2, 29.6),
            (58, 63.0, 53.8, 1.53, 34.2, 30.6), (60, 65.0, 55.8, 1.53, 35.3, 31.6), (62, 67.0, 57.8, 1.53, 36.4, 32.7),
            (63, 68.0, 58.8, 1.53, 37.0, 33.2), (65, 70.0, 60.8, 1.53, 38.2, 34.3), (68, 73.0, 63.5, 1.58, 39.8, 35.8),
            (70, 75.0, 65.5, 1.58, 41.4, 37.3), (72, 77.0, 67.5, 1.58, 41.95, 37.9), (75, 80.0, 70.5, 1.58, 43.7, 39.5),
            (78, 83.0, 73.5, 1.58, 45.4, 41.1), (80, 85.0, 74.5, 1.75, 45.9, 41.6), (82, 87.0, 76.5, 1.75, 47.0, 42.7),
            (85, 90.0, 79.5, 1.75, 48.5, 44.1), (88, 93.0, 82.5, 1.9, 50.1, 45.7), (90, 96.0, 84.5, 1.9, 51.1, 46.7),
            (95, 103.3, 89.5, 2.3, 54.2, 49.5), (100, 108.5, 94.5, 2.3, 56.9, 52.1), (105, 114.0, 98.0, 2.67, 58.9, 54.0),
            (110, 120.0, 103.0, 2.83, 61.6, 56.6), (115, 126.0, 108.0, 3.0, 64.6, 59.3), (120, 131.0, 113.0, 3.0, 67.5, 62.0),
            (125, 137.0, 118.0, 3.16, 70.4, 64.7), (130, 142.0, 123.0, 3.16, 73.1, 67.3), (135, 148.0, 128.0, 3.33, 75.8, 69.9),
            (140, 153.0, 133.0, 3.33, 78.5, 72.5), (145, 158.0, 138.0, 3.33, 81.2, 75.1), (150, 162.0, 142.0, 3.33, 84.0, 77.5),
            (155, 167.0, 146.0, 3.5, 86.0, 79.5), (160, 172.0, 151.0, 3.5, 88.8, 82.2), (165, 177.1, 155.5, 3.6, 91.3, 84.6),
            (170, 182.0, 160.5, 3.6, 93.8, 87.0), (175, 187.5, 165.5, 3.75, 96.3, 89.6), (180, 193.0, 170.5, 3.75, 98.8, 92.0),
            (185, 198.3, 175.5, 3.8, 101.3, 94.5), (190, 203.3, 180.5, 3.8, 103.8, 97.0), (195, 209.0, 185.5, 3.8, 106.3, 99.5),
            (200, 214.0, 190.5, 3.9, 108.8, 102.0),
        ];

        // Shared lock_grooved / lock_screw / lock_pin base collar table.
        (double sz, double od, double thk)[] lockRows =
        [
            (8, 20, 10), (9, 22, 10), (10, 22, 10), (12, 25, 10), (13, 25, 10), (14, 28, 12),
            (15, 30, 12), (16, 30, 12), (17, 32, 12), (18, 32, 12), (19, 35, 12), (20, 35, 12),
            (22, 38, 12), (25, 42, 14), (28, 45, 14), (30, 48, 14), (32, 52, 14), (35, 56, 16),
            (40, 62, 16), (45, 70, 18), (50, 80, 18), (55, 85, 18), (60, 90, 20), (65, 95, 20),
            (70, 100, 20), (75, 110, 22), (80, 115, 22), (85, 120, 22), (90, 125, 22), (95, 130, 25),
            (100, 135, 25), (105, 140, 25), (110, 150, 30), (115, 155, 30), (120, 160, 30), (125, 165, 30),
            (130, 170, 30), (135, 175, 30), (140, 180, 30), (145, 190, 30), (150, 200, 30), (160, 210, 30),
            (170, 220, 30), (180, 230, 30), (190, 240, 30), (200, 250, 30),
        ];

        // Shared end_screw_a/b & end_bolt_a/b table (Outside_Diameter == Size).
        (double sz, double id, double thk, double ch, double dia, double off, double hd)[] endRows =
        [
            (20, 5.5, 4, 0.5, 11, 6, 2.1), (22, 5.5, 4, 0.5, 11, 6, 2.1), (25, 5.5, 4, 0.5, 11, 6, 2.1),
            (28, 5.5, 4, 0.5, 11, 7.5, 2.1), (30, 5.5, 4, 0.5, 11, 7.5, 2.1), (32, 6.6, 5, 1, 13, 10, 3.2),
            (35, 6.6, 5, 1, 13, 10, 3.2), (38, 6.6, 5, 1, 13, 10, 3.2), (40, 6.6, 5, 1, 13, 12, 3.2),
            (45, 6.6, 5, 1, 13, 12, 3.2), (50, 6.6, 5, 1, 13, 12, 3.2), (55, 9, 6, 1.5, 17, 16, 4.2),
            (60, 9, 6, 1.5, 17, 16, 4.2), (65, 9, 6, 1.5, 17, 16, 4.2), (70, 9, 6, 1.5, 17, 20, 4.2),
            (75, 9, 6, 1.5, 17, 20, 4.2), (80, 9, 6, 1.5, 17, 20, 4.2), (90, 13, 8, 2, 25, 25, 5.2),
            (100, 13, 8, 2, 25, 25, 5.2),
        ];

        static double HoleAngle(double s) => s <= 56 ? 45 : s <= 80 ? 36 : 30;
        static double HoleDia(double s) => s <= 9 ? 1.0 : s <= 12 ? 1.5 : s <= 18 ? 1.7 : s <= 30 ? 2.0 : s <= 40 ? 2.5 : s <= 100 ? 3.0 : 4.0;
        static double HoleThk(double s) => s <= 9 ? 0.6 : s <= 13 ? 0.8 : s <= 22 ? 1.0 : s <= 32 ? 1.2 : s <= 48 ? 1.5 : s <= 63 ? 2.0 : s <= 100 ? 2.5 : 3.0;
        static double HoleR2(double s) => s <= 9 ? 1.0 : s <= 12 ? 1.5 : s <= 18 ? 1.7 : s <= 30 ? 2.0 : s <= 40 ? 2.5 : s <= 62 ? 3.0 : s <= 95 ? 4.0 : s <= 140 ? 5.0 : s == 160 ? 4.0 : 6.0;
        static double HoleR3(double s) => s <= 9 ? 0.8 : s <= 18 ? 1.0 : s <= 30 ? 1.2 : s <= 62 ? 1.5 : s <= 95 ? 2.0 : s <= 140 ? 2.5 : 3.0;
        static double HoleEndW(double s) => s <= 26 ? 4.45 : s <= 34 ? 5.05 : s <= 40 ? 5.85 : s <= 62 ? 6.98 : s == 78 ? 8.889 : s <= 95 ? 8.89 : s <= 125 ? 11.35 : s <= 150 ? 12.35 : 14.35;
        static double HoleOpenDist(double s) => s <= 30 ? 2.0 : s <= 40 ? 2.5 : s <= 55 ? 3.0 : s <= 62 ? 4.0 : s <= 95 ? 5.0 : s <= 140 ? 6.0 : 8.0;
        static double HoleBR3(double s) => s <= 30 ? 2.8 : s <= 40 ? 3.6 : s <= 62 ? 4.4 : s <= 95 ? 5.2 : s <= 140 ? 6.0 : 8.0;

        static double ShaftS(double s) => s <= 22 ? 1.0 : s <= 32 ? 1.2 : s <= 48 ? 1.5 : s <= 63 ? 2.0 : s <= 100 ? 2.5 : 3.0;
        static double ShaftD1(double s) => s <= 12 ? 1.5 : s <= 18 ? 1.7 : s <= 30 ? 2.0 : s <= 40 ? 2.5 : s <= 105 ? 3.0 : 4.0;
        static double ShaftB1(double s) => s <= 17 ? 2.0 : s <= 26 ? 2.5 : s <= 48 ? 3.0 : s <= 80 ? 4.0 : 6.0;
        static double ShaftB2(double s) => s <= 17 ? 6.0 : s <= 26 ? 8.5 : s <= 48 ? 11.0 : s <= 80 ? 12.0 : 16.0;
        static double ShaftL(double s) => s == 10 ? 9.0 : s <= 17 ? 10.0 : s <= 26 ? 14.5 : s <= 48 ? 19.0 : s <= 80 ? 20.0 : 26.0;
        static double ShaftR2(double s) => s <= 19 ? 0.5 : s <= 42 ? 1.0 : s <= 62 ? 1.5 : s <= 85 ? 2.0 : s <= 100 ? 3.0 : s <= 140 ? 4.0 : 5.0;
        static double ShaftR3(double s) => s <= 19 ? 0.2 : s <= 42 ? 0.5 : s <= 62 ? 0.7 : s <= 85 ? 1.0 : s <= 100 ? 1.2 : s <= 140 ? 1.5 : 2.0;
        static double ShaftBEndW(double s) => s <= 26 ? 4.45 : s <= 34 ? 5.05 : s <= 38 ? 5.85 : s <= 58 ? 6.98 : s <= 68 ? 8.29 : s <= 95 ? 8.89 : s <= 125 ? 11.35 : s <= 150 ? 12.35 : 14.35;
        static double ShaftBR3(double s) => s <= 26 ? 4.5 : s <= 34 ? 5.0 : s <= 38 ? 6.0 : s <= 58 ? 7.0 : s <= 95 ? 9.0 : s <= 125 ? 11.0 : s <= 150 ? 12.0 : 14.0;

        static Row EndRow(string type, (double sz, double id, double thk, double ch, double dia, double off, double hd) r)
        {
            Dictionary<string, double> dims = new()
            {
                ["Outside_Diameter"] = r.sz, ["Insid_dia"] = r.id, ["Thickness"] = r.thk,
                ["Chamfer"] = r.ch, ["Hole_Offset"] = r.off, ["Hole_Diameter"] = r.hd,
            };
            if (type.StartsWith("end_screw", StringComparison.Ordinal)) dims["Diameter"] = r.dia;
            return new(KeyStr(r.sz), dims);
        }

        return
        [
            new("grip", "夹紧挡圈", "GB/T 960-1986", "Grip rings GB",
                new (double sz, double dist, double r, double sw, double thk)[]
                {
                    (1.5, 1.2, 0.65, 0.6, 0.35), (2, 1.7, 0.95, 0.6, 0.4), (3, 2.5, 1.4, 0.8, 0.6), (4, 3.2, 1.9, 1.0, 0.6),
                    (5, 4.3, 2.5, 1.2, 0.8), (6, 5.6, 3.2, 1.2, 0.8), (8, 7.7, 4.5, 1.6, 1.0), (10, 9.6, 5.8, 1.6, 1.0),
                }.Select(x => new Row(KeyStr(x.sz), new()
                {
                    ["Distance"] = x.dist, ["Radius"] = x.r, ["Slot_Width"] = x.sw,
                    ["Radius2"] = x.sw / 2, ["Thickness"] = x.thk,
                })).ToArray()),

            new("hole_b", "孔用弹性挡圈 B 型", "GB/T 893.2-1986", "Circlips for hole--Type B GB",
                holeRows.Where(r => r.bca.HasValue).Select(r => new Row(KeyStr(r.sz), new()
                {
                    ["Outside_Diameter"] = r.od, ["Insid_dia"] = r.id, ["Chamfer"] = r.ch,
                    ["End_Width"] = HoleEndW(r.sz), ["Hole_Diameter"] = HoleDia(r.sz),
                    ["Radius"] = r.ir, ["Radius3"] = HoleBR3(r.sz),
                    ["Opening_Distance"] = HoleOpenDist(r.sz), ["Angle"] = HoleAngle(r.sz),
                    ["Thickness"] = r.sz == 65 ? 2.0 : HoleThk(r.sz), ["Blend_Center_Angle"] = r.bca!.Value,
                })).ToArray()),

            new("wire_hole", "孔用钢丝挡圈", "GB/T 895.1-1986", "Roundwire snap rings for hole GB",
                new (double sz, double d2, double hd, double sw)[]
                {
                    (7,7.2,0.8,4), (8,8.2,0.8,4), (10,10.2,0.8,4), (12,12.5,1,6), (14,14.5,1,6),
                    (16,16.4,1.6,8), (18,18.4,1.6,8), (20,20.5,2,10), (22,22.5,2,10), (24,24.5,2,10),
                    (25,25.5,2,10), (26,26.5,2,10), (28,28.5,2,10), (30,30.5,2,10), (32,32.5,2.5,12),
                    (35,35.5,2.5,12), (38,38.5,2.5,12), (40,40.5,2.5,12), (42,42.5,2.5,16), (45,45.5,2.5,16),
                    (48,48.5,2.5,16), (50,50.5,2.5,16), (55,55.8,3.2,20), (60,60.8,3.2,20), (65,65.8,3.2,20),
                    (70,70.8,3.2,25), (75,75.8,3.2,25), (80,80.8,3.2,25), (85,85.8,3.2,25), (90,90.8,3.2,25),
                    (95,95.8,3.2,25), (100,100.8,3.2,32), (105,105.8,3.2,32), (110,110.8,3.2,32),
                    (115,115.8,3.2,32), (120,120.8,3.2,32), (125,125.8,3.2,32),
                }.Select(x => new Row(KeyStr(x.sz), new()
                {
                    ["Diameter2"] = x.d2, ["Hole_Diameter"] = x.hd, ["Slot_Width"] = x.sw,
                })).ToArray()),

            new("e_ring", "开口挡圈", "GB/T 896-1986", "E rings GB",
                new (double sz, double od, double r, double sw, double r2, double thk)[]
                {
                    (1.2, 3, 0.9, 0.9, 0.2, 0.3), (1.5, 4, 1.2, 1.2, 0.3, 0.4), (2, 5, 1.6, 1.7, 0.3, 0.4),
                    (2.5, 6, 2.0, 2.2, 0.3, 0.4), (3, 7, 2.5, 2.5, 0.4, 0.6), (3.5, 8, 2.8, 3.0, 0.4, 0.6),
                    (4, 9, 3.2, 3.5, 0.4, 0.8), (5, 10, 3.5, 4.5, 0.6, 0.8), (6, 12, 4.5, 5.5, 0.6, 1.0),
                    (8, 16, 6.0, 7.5, 0.6, 1.0), (9, 18, 7.0, 8.0, 1.0, 1.0), (12, 24, 9.0, 10.5, 1.2, 1.2),
                    (15, 30, 12.0, 13.0, 1.2, 1.5),
                }.Select(x => new Row(KeyStr(x.sz), new()
                {
                    ["Insid_dia"] = x.sz, ["Outside_Diameter"] = x.od, ["Radius"] = x.r,
                    ["Slot_Width"] = x.sw, ["Radius2"] = x.r2, ["Thickness"] = x.thk,
                })).ToArray()),

            new("shaft_b", "轴用弹性挡圈 B 型", "GB/T 894.2-1986", "Circlips for shaft--Type B GB",
                shaftRows.Where(r => r.sz >= 20).Select(r => new Row(KeyStr(r.sz), new()
                {
                    ["Outside_Diameter"] = r.od, ["Insid_dia"] = r.id, ["Chamfer"] = r.c,
                    ["End_Width"] = ShaftBEndW(r.sz), ["Hole_Diameter"] = r.sz == 110 ? 3.0 : ShaftD1(r.sz),
                    ["Radius2"] = r.sz is 185 or 195 ? r.r1 + 0.4 : r.r1, ["Radius3"] = ShaftBR3(r.sz),
                    ["Hole_Distance"] = ShaftB2(r.sz), ["Opening_Distance"] = ShaftB1(r.sz),
                    ["Hole_Offset"] = ShaftL(r.sz), ["Thickness"] = ShaftS(r.sz),
                })).ToArray()),

            new("wire_shaft", "轴用钢丝挡圈", "GB/T 895.2-1986", "Roundwire snap rings for shaft GB",
                new (double sz, double d2, double hd, double sw)[]
                {
                    (4,3.6,0.6,1), (5,4.6,0.6,1), (6,5.6,0.6,1), (7,6.8,0.8,2), (8,7.8,0.8,2), (10,9.8,0.8,2),
                    (12,11.5,1,3), (14,13.5,1,3), (16,15.6,1.6,3), (18,17.6,1.6,3), (20,19.5,2,3),
                    (22,21.5,2,3), (24,23.5,2,3), (25,24.5,2,3), (26,25.5,2,3), (28,27.5,2,3), (30,29.5,2,3),
                    (32,31.5,2.5,4), (35,34.5,2.5,4), (38,37.5,2.5,4), (40,39.5,2.5,4), (42,41.5,2.5,4),
                    (45,44.5,2.5,4), (48,47.5,2.5,4), (50,49.5,2.5,4), (55,54.2,3.2,4), (60,59.2,3.2,4),
                    (65,64.2,3.2,4), (70,69.2,3.2,5), (75,74.2,3.2,5), (80,79.2,3.2,5), (85,84.2,3.2,5),
                    (90,89.2,3.2,5), (95,94.2,3.2,5), (100,99.2,3.2,5), (105,104.2,3.2,5), (110,109.2,3.2,5),
                    (115,114.2,3.2,5), (120,119.2,3.2,5), (125,124.2,3.2,5),
                }.Select(x => new Row(KeyStr(x.sz), new()
                {
                    ["Diameter2"] = x.d2, ["Hole_Diameter"] = x.hd, ["Slot_Width"] = x.sw,
                })).ToArray()),

            // GB/T 921-1986 wire_lock: Diameter2 = Inside_Diameter + Hole_Diameter; Diameter3 = 1 + K / (3.14 * Diameter2).
            new("wire_lock", "弹性锁圈", "GB/T 921-1986", "Round wire circlips GB",
                new (double sz, double hd, double k)[]
                {
                    (15,0.7,2), (17,0.7,2), (20,0.7,2), (23,0.8,3), (25,0.8,3), (27,0.8,3), (30,0.8,3), (32,0.8,3),
                    (35,1,6), (38,1,6), (41,1,6), (44,1,6), (47,1.4,6), (54,1.4,6), (62,1.4,6), (71,1.4,9),
                    (76,1.4,9), (81,1.4,9), (86,1.4,9), (91,1.4,9), (100,1.8,9), (105,1.8,9), (110,1.8,9),
                    (115,1.8,9), (120,1.8,9), (124,1.8,12), (129,1.8,12), (136,1.8,12), (142,1.8,12), (147,1.8,12),
                    (152,1.8,12), (156,1.8,12), (162,1.8,12), (166,1.8,12), (176,1.8,12), (186,1.8,12),
                    (196,1.8,12), (206,1.8,12), (216,1.8,12), (226,1.8,12), (236,1.8,12),
                }.Select(x =>
                {
                    double d2 = x.sz + x.hd;
                    return new Row(KeyStr(x.sz), new()
                    {
                        ["Diameter2"] = d2, ["Hole_Diameter"] = x.hd, ["Diameter3"] = 1 + x.k / (3.14 * d2),
                    });
                }).ToArray()),

            new("lock_grooved", "螺钉锁紧挡圈带槽", "GB/T 885-1986", "Lock rings with screw and circlip GB",
                lockRows.Select(r => new Row(KeyStr(r.sz), new()
                {
                    ["Insid_dia"] = r.sz, ["Outside_Diameter"] = r.od, ["Thickness"] = r.thk,
                    ["Chamfer"] = r.sz <= 13 ? 0.5 : r.sz <= 90 ? 1.0 : 1.5,
                    ["Hole_Diameter"] = r.sz <= 13 ? 5 : r.sz <= 22 ? 6 : r.sz <= 32 ? 8 : r.sz <= 70 ? 10 : 12,
                    ["Slot_Depth"] = r.sz <= 13 ? 1.8 : r.sz <= 22 ? 2.0 : r.sz <= 32 ? 2.5 : r.sz <= 70 ? 3.0 : r.sz <= 105 ? 3.6 : 4.5,
                    ["Slot_Width"] = r.sz <= 22 ? 1.0 : r.sz <= 32 ? 1.2 : r.sz <= 70 ? 1.6 : 2.0,
                }, r.sz >= 32 ? 2 : 1)).ToArray()),

            new("end_screw_a", "螺钉紧固轴端挡圈 A 型", "GB/T 891-1986", "Lock rings end of shaft with screw GB",
                endRows.Select(r => EndRow("end_screw_a", r)).ToArray()),
            new("end_screw_b", "螺钉紧固轴端挡圈 B 型", "GB/T 891-1986", "Lock rings end of shaft with screw GB",
                endRows.Select(r => EndRow("end_screw_b", r)).ToArray()),

            new("lock_screw", "螺钉锁紧挡圈", "GB/T 884-1986", "Lock ring with screw GB",
                lockRows.Select(r => new Row(KeyStr(r.sz), new()
                {
                    ["Insid_dia"] = r.sz, ["Outside_Diameter"] = r.od, ["Thickness"] = r.thk,
                    ["Chamfer"] = r.sz <= 13 ? 0.5 : r.sz <= 90 ? 1.0 : 1.5,
                    ["Hole_Diameter"] = r.sz <= 13 ? 5 : r.sz <= 22 ? 6 : r.sz <= 32 ? 8 : r.sz <= 70 ? 10 : 12,
                }, r.sz >= 32 ? 2 : 1)).ToArray()),

            new("shoulder_medium_light", "中轻系列轴肩挡圈", "GB/T 886-1986", "Shoulder Rings radial for thrust bearing GB",
                new (double sz, double od, double thk)[]
                {
                    (20,27,4), (25,32,4), (30,38,4), (35,45,4), (40,50,4), (45,55,4), (50,60,4),
                    (55,68,5), (60,72,5), (65,78,5), (70,82,5), (75,88,5), (80,95,6), (85,100,6),
                    (90,105,6), (95,110,6), (100,115,8), (105,120,8), (110,130,8), (120,140,8),
                }.Select(x => new Row(KeyStr(x.sz), new()
                {
                    ["Insid_dia"] = x.sz, ["Outside_Diameter"] = x.od, ["Thickness"] = x.thk,
                })).ToArray()),

            new("hole_a", "孔用弹性挡圈 A 型", "GB/T 893.1-1986", "Circlips for holes--Type A GB",
                holeRows.Select(r => new Row(KeyStr(r.sz), new()
                {
                    ["Outside_Diameter"] = r.od, ["Insid_dia"] = r.id, ["Chamfer"] = r.ch,
                    ["Inside_radius"] = r.ir, ["Angle"] = HoleAngle(r.sz), ["Hole_Diameter"] = HoleDia(r.sz),
                    ["Radius2"] = HoleR2(r.sz), ["Radius3"] = HoleR3(r.sz), ["Thickness"] = HoleThk(r.sz),
                })).ToArray()),

            new("end_bolt_a", "螺栓紧固轴端挡圈 A 型", "GB/T 892-1986", "Lock rings end of shaft with bolt GB",
                endRows.Select(r => EndRow("end_bolt_a", r)).ToArray()),
            new("end_bolt_b", "螺栓紧固轴端挡圈 B 型", "GB/T 892-1986", "Lock rings end of shaft with bolt GB",
                endRows.Select(r => EndRow("end_bolt_b", r)).ToArray()),

            new("shaft_a", "轴用弹性挡圈 A 型", "GB/T 894.1-1986", "Circlips for shaft--Type A large GB",
                shaftRows.Select(r => new Row(KeyStr(r.sz), new()
                {
                    ["outsid_dia"] = r.od, ["Insid_dia"] = r.id, ["C"] = r.c, ["R"] = r.r, ["R1"] = r.r1,
                    ["B1"] = ShaftB1(r.sz), ["B2"] = ShaftB2(r.sz), ["L"] = ShaftL(r.sz),
                    ["R2"] = ShaftR2(r.sz), ["R3"] = ShaftR3(r.sz), ["S"] = ShaftS(r.sz), ["d1"] = ShaftD1(r.sz),
                })).ToArray()),

            new("lock_pin", "锥销锁紧挡圈", "GB/T 883-1986", "Lock rings with cone pin GB",
                lockRows.Where(r => r.sz <= 130).Select(r => new Row(KeyStr(r.sz), new()
                {
                    ["Insid_dia"] = r.sz, ["Outside_Diameter"] = r.od, ["Thickness"] = r.thk,
                    ["Chamfer"] = r.sz <= 20 ? 0.5 : r.sz <= 90 ? 1.0 : 1.5,
                    ["Hole_Diameter"] = r.sz <= 13 ? 3 : r.sz <= 20 ? 4 : r.sz <= 28 ? 5 : r.sz <= 45 ? 6 : r.sz <= 60 ? 8 : r.sz <= 105 ? 10 : 12,
                }, 1)).ToArray()),

            new("shoulder_light", "轻系列轴肩挡圈", "GB/T 886-1986", "Rings for shoulder light series GB",
                new (double sz, double od, double thk)[]
                {
                    (30,36,4), (35,42,4), (40,47,4), (45,52,4), (50,58,4), (55,65,5),
                    (60,70,5), (65,75,5), (70,80,5), (75,85,5), (80,90,6), (85,95,6),
                    (90,100,6), (95,110,6), (100,115,8), (105,120,8), (110,125,8), (120,135,8),
                }.Select(x => new Row(KeyStr(x.sz), new()
                {
                    ["Insid_dia"] = x.sz, ["Outside_Diameter"] = x.od, ["Thickness"] = x.thk,
                })).ToArray()),

            new("shoulder_medium_heavy", "中重系列轴肩挡圈", "GB/T 886-1986", "Rings for shoulder MH series GB",
                new (double sz, double od, double thk)[]
                {
                    (20,30,5), (25,35,5), (30,40,5), (35,47,5), (40,52,5), (45,58,5), (50,65,5),
                    (55,70,6), (60,75,6), (65,80,6), (70,85,6), (75,90,6), (80,100,8), (85,105,8),
                    (90,110,8), (95,115,8), (100,120,10), (105,130,10), (110,135,10), (120,145,10),
                }.Select(x => new Row(KeyStr(x.sz), new()
                {
                    ["Insid_dia"] = x.sz, ["Outside_Diameter"] = x.od, ["Thickness"] = x.thk,
                })).ToArray()),

            new("shaft_a", "轴用弹性挡圈 A 型", "GB/T 894.1-1986", "Circlips for shaft--Type A small GB",
                new (double sz, double c, double id, double d, double h)[]
                {
                    (3, 0.2, 2.7, 3.9, 0.95), (4, 0.22, 3.7, 5.0, 1.1), (5, 0.28, 4.7, 6.4, 1.25),
                    (6, 0.33, 5.6, 7.6, 1.35), (7, 0.33, 6.5, 8.48, 1.55), (8, 0.33, 7.4, 9.38, 1.6),
                    (9, 0.36, 8.4, 10.56, 1.65),
                }.Select(x => new Row(KeyStr(x.sz), new()
                {
                    ["B1"] = x.sz <= 5 ? 1.0 : 1.2, ["d1"] = x.sz <= 5 ? 1.0 : 1.2, ["C"] = x.c,
                    ["S"] = x.sz <= 4 ? 0.4 : x.sz <= 7 ? 0.6 : 0.8,
                    ["Insid_dia"] = x.id, ["D"] = x.d, ["H"] = x.h,
                })).ToArray()),
        ];
    }
}
