using static Compago.SketchEdge;

namespace Compago;

internal static class OpenRetainingRing
{
    // GB/T 896-1986 Toolbox. The three inner tips lie on the nominal circle.
    internal static Shape Build(Geometry geometry, double nominalDiameterMm, double outsideDiameterMm,
        double pocketRadiusMm, double openingWidthMm, double filletRadiusMm, double thicknessMm)
    {
        var innerRadius = nominalDiameterMm / 2;
        var outsideRadius = outsideDiameterMm / 2;
        var halfOpening = openingWidthMm / 2;
        var round = filletRadiusMm;
        var innerTip = new Point(halfOpening, -Math.Sqrt(innerRadius * innerRadius - halfOpening * halfOpening));

        // The lead-in flank leans 16° from the opening axis. Offset the flank by the
        // fillet radius, then intersect it with the circle of possible fillet centers.
        var normal = At(1, 16 * Math.PI / 180);
        var direction = new Point(normal.Y, -normal.X);
        var onOffset = innerTip + normal * round;
        var projection = onOffset.X * direction.X + onOffset.Y * direction.Y;
        var centerRadius = outsideRadius - round;
        var along = -projection + Math.Sqrt(projection * projection + centerRadius * centerRadius - onOffset.LengthSquared);
        var entryCenter = onOffset + direction * along;
        var entryTangent = entryCenter - normal * round;
        var outerTangent = entryCenter * (outsideRadius / centerRadius);

        var outline = new List<SketchEdge>();
        Line(innerTip);
        Arc(entryTangent, outerTangent, entryCenter);
        var outerTop = new Point(0, outsideRadius);
        Arc(outerTangent, outerTop);
        Arc(outerTop, outerTangent.Mirror());
        Arc(outerTangent.Mirror(), entryTangent.Mirror(), entryCenter.Mirror());
        Line(entryTangent.Mirror());

        // Each pocket spans 54°. Its two fillets are tangent to radial flanks and
        // to the circular pocket. The remaining bore arcs form the three tips.
        const double degrees = Math.PI / 180;
        Arc(innerTip.Mirror(), At(innerRadius, 162 * degrees));
        Pocket(162 * degrees, 108 * degrees);
        Arc(At(innerRadius, 108 * degrees), At(innerRadius, 72 * degrees));
        Pocket(72 * degrees, 18 * degrees);
        Arc(At(innerRadius, 18 * degrees), innerTip);
        return geometry.RingPlate([outline.ToArray()], thicknessMm);

        void Line(Point from) => outline.Add(LineAt(from.X, from.Y));

        void Arc(Point from, Point to, Point center = default)
        {
            var bisector = from + to - center * 2;
            var through = center + bisector * Math.Sqrt((from - center).LengthSquared / bisector.LengthSquared);
            outline.Add(ArcAt(from.X, from.Y, through.X, through.Y));
        }

        void Pocket(double start, double end)
        {
            var filletCenterRadius = pocketRadiusMm - round;
            var offset = Math.Asin(round / filletCenterRadius);
            var radialTangent = Math.Sqrt(filletCenterRadius * filletCenterRadius - round * round);
            Line(At(innerRadius, start));
            Arc(At(radialTangent, start), At(pocketRadiusMm, start - offset), At(filletCenterRadius, start - offset));
            Arc(At(pocketRadiusMm, start - offset), At(pocketRadiusMm, end + offset));
            Arc(At(pocketRadiusMm, end + offset), At(radialTangent, end), At(filletCenterRadius, end + offset));
            Line(At(radialTangent, end));
        }
    }

    private static Point At(double radius, double angle) => new(radius * Math.Cos(angle), radius * Math.Sin(angle));

    private readonly record struct Point(double X, double Y)
    {
        internal double LengthSquared => X * X + Y * Y;
        internal Point Mirror() => new(-X, Y);
        public static Point operator +(Point a, Point b) => new(a.X + b.X, a.Y + b.Y);
        public static Point operator -(Point a, Point b) => new(a.X - b.X, a.Y - b.Y);
        public static Point operator *(Point a, double scale) => new(a.X * scale, a.Y * scale);
    }
}
