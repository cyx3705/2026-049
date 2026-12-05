using static Compago.SketchEdge;
using System.Text.Json;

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
    internal sealed record Row(string Size, Dictionary<string, double> Dimensions,
        double ReferenceVolume, int RadialHoles, double[] ReferenceExtents);
    internal sealed record Spec(Family Family, Row Row)
    {
        internal string Name => $"ring-{Family.Type}-{Row.Size}";
        internal double Get(string field) => Row.Dimensions[field];
    }

    internal static readonly Family[] Families = Load();
    private static Family[] Load()
    {
        using var stream = typeof(RingSpecs).Assembly.GetManifestResourceStream("Compago.RingCatalog.json")
            ?? throw new InvalidDataException("Missing retaining-ring catalog.");
        return JsonSerializer.Deserialize<Family[]>(stream) ?? throw new InvalidDataException("Empty ring catalog.");
    }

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
}
