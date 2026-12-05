using static Compago.SketchEdge;

namespace Compago;

internal static class TabLockWasher
{
    internal static Shape BuildLongTab(Geometry geometry, double boreMm, double outsideMm, double thicknessMm,
        double tabWidthMm, double tabLengthMm, double bodyWidthMm, double cornerRadiusMm)
    {
        var outside = outsideMm / 2;
        var halfTab = tabWidthMm / 2;
        var halfBody = bodyWidthMm / 2;
        var fillet = TabRoot(outside, halfTab, cornerRadiusMm);
        var chord = ChordX(outside, halfBody);
        var tabTip = new Point(-tabLengthMm, halfTab);
        var edge = new Outline(tabTip.MirrorY);
        edge.LineTo(fillet.Straight.MirrorY);
        edge.ArcTo(fillet.Circle.MirrorY, fillet.Center.MirrorY);
        edge.ArcTo(new(-chord, -halfBody));
        edge.LineTo(new(chord, -halfBody));
        edge.ArcTo(new(chord, halfBody));
        edge.LineTo(new(-chord, halfBody));
        edge.ArcTo(fillet.Circle);
        edge.ArcTo(fillet.Straight, fillet.Center);
        edge.LineTo(tabTip);
        edge.LineTo(tabTip.MirrorY);
        return geometry.RingPlate([edge.Edges, RoundBore(boreMm / 2)], thicknessMm);
    }

    internal static Shape BuildDoubleTab(Geometry geometry, double boreMm, double outsideMm, double thicknessMm,
        double tabWidthMm, double tabLengthMm, double secondTabLengthMm, double cornerRadiusMm)
    {
        var outside = outsideMm / 2;
        var halfTab = tabWidthMm / 2;
        var fillet = TabRoot(outside, halfTab, cornerRadiusMm);
        var insideCorner = new Point(-halfTab - cornerRadiusMm, -halfTab - cornerRadiusMm);
        var start = new Point(outside, 0);

        var edge = new Outline(start);
        edge.ArcTo(fillet.Circle);
        edge.ArcTo(fillet.Straight, fillet.Center);
        edge.LineTo(new(-tabLengthMm, halfTab));
        edge.LineTo(new(-tabLengthMm, -halfTab));
        edge.LineTo(new(insideCorner.X, -halfTab));
        edge.ArcTo(new(-halfTab, insideCorner.Y), insideCorner);
        edge.LineTo(new(-halfTab, -secondTabLengthMm));
        edge.LineTo(new(halfTab, -secondTabLengthMm));
        edge.LineTo(fillet.Straight.Transpose);
        edge.ArcTo(fillet.Circle.Transpose, fillet.Center.Transpose);
        edge.ArcTo(start);
        return geometry.RingPlate([edge.Edges, RoundBore(boreMm / 2)], thicknessMm);
    }

    internal static Shape BuildExternalTab(Geometry geometry, double boreMm, double outsideMm, double thicknessMm,
        double tabWidthMm, double tabLengthMm, double bendRadiusMm, double tabDropMm)
    {
        var outside = outsideMm / 2;
        var halfTab = tabWidthMm / 2;
        var outerBend = bendRadiusMm + thicknessMm;
        var rootX = outerBend - tabLengthMm;
        var circleTop = new Point(-ChordX(outside, halfTab), halfTab);
        var edge = new Outline(circleTop);
        edge.LineTo(new(rootX, halfTab));
        edge.LineTo(new(rootX, -halfTab));
        edge.LineTo(circleTop.MirrorY);
        edge.ArcTo(new(outside, 0));
        edge.ArcTo(circleTop);
        var plate = geometry.RingPlate([edge.Edges, RoundBore(boreMm / 2)], thicknessMm);

        // The bent sheet occupies an annular 90° section and a straight leg.
        var center = new Point(rootX, -bendRadiusMm);
        var bend = new Outline(new(rootX, thicknessMm));
        bend.ArcTo(new(rootX - outerBend, -bendRadiusMm), center);
        bend.LineTo(new(rootX - outerBend, -tabDropMm));
        bend.LineTo(new(rootX - bendRadiusMm, -tabDropMm));
        bend.LineTo(new(rootX - bendRadiusMm, -bendRadiusMm));
        bend.ArcTo(new(rootX, 0), center);
        bend.LineTo(new(rootX, thicknessMm));
        var flange = geometry.RingPlate([bend.Edges], tabWidthMm);
        return geometry.Fuse(plate, geometry.Reorient(flange, 1, 0, 0, Math.PI / 2, y: halfTab));
    }

    internal static Shape BuildRoundNut(Geometry geometry, double boreMm, double outsideMm, double thicknessMm,
        double pitchDiameterMm, double tabWidthMm, double holeToTabMm, double tabHeightMm)
    {
        var bore = boreMm / 2;
        var outside = outsideMm / 2;
        var pitch = pitchDiameterMm / 2;
        var halfTab = tabWidthMm / 2;
        var tabX = holeToTabMm - bore;
        var rootX = ChordX(pitch, halfTab);
        var tipX = ChordX(outside, halfTab);
        var boreX = ChordX(bore, halfTab);
        var rootAngle = Math.Asin(halfTab / pitch);

        // Two groups of three tabs share the same width and radial limits.
        double[] tabAnglesDeg = [0, 30, 60, 195, 225, 255];
        var tabAngles = tabAnglesDeg.Select(degrees => degrees * Math.PI / 180).ToArray();
        var edge = new Outline(new(rootX, -halfTab));
        for (var index = 0; index < tabAngles.Length; index++)
        {
            var angle = tabAngles[index];
            var next = index + 1 < tabAngles.Length ? tabAngles[index + 1] : Math.Tau;
            edge.LineTo(new Point(tipX, -halfTab).Rotate(angle));
            edge.ArcTo(new Point(tipX, halfTab).Rotate(angle));
            edge.LineTo(new Point(rootX, halfTab).Rotate(angle));
            var middle = (angle + next) / 2;
            var end = index + 1 < tabAngles.Length ? At(pitch, next - rootAngle) : new Point(rootX, -halfTab);
            edge.ArcThrough(end, At(pitch, middle));
        }
        var hole = new Outline(new(boreX, -halfTab));
        hole.ArcThrough(new(boreX, halfTab), new(-bore, 0));
        hole.LineTo(new(tabX, halfTab));
        hole.LineTo(new(tabX, -halfTab));
        hole.LineTo(new(boreX, -halfTab));

        // Match the 25° top cone to the lower cone while keeping the stock
        // thickness normal to the lower cone at the rim.
        const double topAngle = 25 * Math.PI / 180;
        var span = outside - pitch;
        var topSlope = Math.Tan(topAngle);
        var low = 0.0;
        var high = topAngle;
        for (var i = 0; i < 48; i++)
        {
            var angle = (low + high) / 2;
            var lowerDepth = span * Math.Tan(angle) + thicknessMm * Math.Cos(angle);
            var upperDepth = (span - thicknessMm * Math.Sin(angle)) * topSlope + thicknessMm;
            if (lowerDepth < upperDepth)
                low = angle;
            else
                high = angle;
        }
        var (sine, cosine) = Math.SinCos((low + high) / 2);
        var rimBottom = -thicknessMm * cosine;
        var bottom = rimBottom - span * sine / cosine;
        var top = bottom + thicknessMm;
        var blank = geometry.RevolveProfile([tabX / 2, bottom, pitch, bottom, outside, rimBottom,
            outside - thicknessMm * sine, 0, pitch, top, tabX / 2, top]);
        var reach = outsideMm + tabHeightMm;
        var punch = geometry.RingPlate([edge.Edges, hole.Edges], 2 * reach);
        var plate = geometry.Intersect(blank, geometry.Reorient(punch, 0, 0, 1, 0, z: -reach));
        var lug = geometry.Box(tabX, -halfTab, bottom, thicknessMm, tabWidthMm, tabHeightMm);
        return geometry.Fuse(plate, lug);
    }

    private static (Point Center, Point Straight, Point Circle) TabRoot(double outside, double halfTab, double radius)
    {
        var y = halfTab + radius;
        var center = new Point(-ChordX(outside + radius, y), y);
        return (center, new(center.X, halfTab), center * (outside / (outside + radius)));
    }

    private static double ChordX(double radius, double y) => Math.Sqrt(radius * radius - y * y);
    private static Point At(double radius, double angle) => new(radius * Math.Cos(angle), radius * Math.Sin(angle));

    private static SketchEdge[] RoundBore(double radius) =>
        [ArcAt(radius, 0, 0, -radius), ArcAt(-radius, 0, 0, radius)];

    private readonly record struct Point(double X, double Y)
    {
        internal Point MirrorY => new(X, -Y);
        internal Point Transpose => new(Y, X);
        internal double Length => Math.Sqrt(X * X + Y * Y);
        internal Point Rotate(double angle)
        {
            var (sine, cosine) = Math.SinCos(angle);
            return new(X * cosine - Y * sine, X * sine + Y * cosine);
        }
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
            var bisector = current + end - center * 2;
            ArcThrough(end, center + bisector * ((current - center).Length / bisector.Length));
        }

        internal void ArcThrough(Point end, Point through)
        {
            edges.Add(ArcAt(current.X, current.Y, through.X, through.Y));
            current = end;
        }
    }
}
