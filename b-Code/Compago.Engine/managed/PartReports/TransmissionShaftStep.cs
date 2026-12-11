using static Compago.TransmissionLeadScrewStep;
using static Compago.TransmissionShaft;

namespace Compago;

internal static class TransmissionShaftStep
{
    private const double ToleranceMm = 0.0001;

    private sealed record MeasuredSpan(ProfileSpan Span, double StartDiameterMm, double EndDiameterMm, double? FilletRadiusMm = null);

    internal static object WriteVerifiedStep(Specification specification, string path)
    {
        const string product = "Shaft";
        using var geometry = new OcctGeometry();
        using var shape = Build(geometry, specification);
        using var document = new StepDocument();
        Native.Check(Native.DefinePart(document, product, shape));
        Native.Check(Native.Write(document, path));

        using var tree = new StepTree(path);
        if (tree.ReadNodes() is not [{ IsAssembly: false } part] || part.Path != product)
            throw new InvalidOperationException("STEP 未保留单个轴零件。");
        using var imported = tree.ShapeAt(part.Index);
        var (volume, bottom, top) = imported.Measure();
        Match(bottom, 0, "起始端面", ToleranceMm);
        Match(top, specification.LengthMm, "末端端面", ToleranceMm);

        var profile = specification.Profile;
        var boreRadius = specification.BoreMm / 2;
        Native.Check(Native.MinimumBore(imported, bottom, top, out var measuredBore));
        Match(measuredBore, specification.BoreMm, "贯通孔径", ToleranceMm);
        var expectedVolume = specification.Keyways.Count != 0 || profile.Any(span => span.Arc is not null)
            ? shape.Measure().Volume
            : profile.Sum(span => StraightSpanVolume(span, boreRadius));
        if (!(Math.Abs(volume - expectedVolume) <= Math.Max(1e-8, expectedVolume * 1e-6)))
            throw new InvalidOperationException($"STEP 轴体积应为 {expectedVolume:G9} mm³，回读 {volume:G9} mm³。");

        var maxRadius = profile.Max(span => Math.Max(span.StartRadius, span.EndRadius));
        var measuredSpans = profile.Select(span => MeasureSpan(imported, span, boreRadius, maxRadius, specification.Keyways)).ToArray();
        var shoulders = new List<double>();
        foreach (var shoulder in specification.Shoulders)
        {
            var gaugeRadius = (shoulder.MinFaceRadius + shoulder.MaxFaceRadius) / 2;
            var crossings = Intersections(imported, gaugeRadius * 0.6, gaugeRadius * 0.8, shoulder.Z,
                0, 0, 1, -MinimumMm / 4, MinimumMm / 4);
            if (crossings.Length == 0)
                throw new InvalidOperationException($"STEP 未读到第 {shoulder.AfterSegment} 段后的轴肩端面。");
            var shoulderOffset = crossings.MinBy(distance => Math.Abs(distance));
            Match(shoulderOffset, 0, $"第 {shoulder.AfterSegment} 段后轴肩位置", ToleranceMm);
            shoulders.Add(Round(shoulder.Z + shoulderOffset));
        }

        return new
        {
            length_mm = Round(top - bottom),
            volume_mm3 = volume,
            solid_count = 1,
            bore_mm = Round(measuredBore),
            shoulder_z_mm = shoulders,
            shoulder_fillets = measuredSpans.Where(span => span.FilletRadiusMm is not null).Select(span => new
            {
                after_segment = span.Span.Segment,
                radius_mm = Round(span.FilletRadiusMm!.Value),
            }).ToArray(),
            keyways = specification.Keyways.Select(keyway => MeasureKeyway(imported, keyway)).ToArray(),
            profile = measuredSpans.Select(span => new
            {
                segment = span.Span.Segment,
                kind = span.Span.Kind,
                start_z_mm = Round(span.Span.StartZ),
                end_z_mm = Round(span.Span.EndZ),
                start_diameter_mm = Round(span.StartDiameterMm),
                end_diameter_mm = Round(span.EndDiameterMm),
            }).ToArray(),
        };
    }

    private static double StraightSpanVolume(ProfileSpan span, double boreRadius)
    {
        var startWall = span.StartRadius - boreRadius;
        var endWall = span.EndRadius - boreRadius;
        var meanArea = Math.PI * ((startWall * startWall + startWall * endWall + endWall * endWall) / 3
            + boreRadius * (startWall + endWall));
        return meanArea * span.Length;
    }

    private static MeasuredSpan MeasureSpan(Shape shape, ProfileSpan span, double boreRadius, double maxRadius,
        IReadOnlyList<Keyway> keyways)
    {
        if (span.Arc is { } arc)
        {
            var firstPoint = new ProfilePoint(MeasureSection(0.2) / 2, span.StartZ + span.Length * 0.2);
            var midpoint = new ProfilePoint(MeasureSection(0.5) / 2, span.StartZ + span.Length * 0.5);
            var lastPoint = new ProfilePoint(MeasureSection(0.8) / 2, span.StartZ + span.Length * 0.8);
            var (center, radius) = FitCircle(firstPoint, midpoint, lastPoint);
            var feature = $"第 {span.Segment} 段后轴肩圆角";
            Match(radius, arc.Radius, feature + "半径", ToleranceMm);
            Match(center.Radius, arc.Center.Radius, feature + "圆心径向位置", ToleranceMm);
            Match(center.Z, arc.Center.Z, feature + "圆心轴向位置", ToleranceMm);
            return new(span, 2 * span.StartRadius, 2 * span.EndRadius, radius);
        }

        var first = MeasureSection(0.25);
        var last = MeasureSection(0.75);
        var halfChange = (last - first) / 2;
        var start = first - halfChange;
        var end = last + halfChange;
        Match(start, 2 * span.StartRadius, $"第 {span.Segment} 段 {span.Kind} 起始外径", ToleranceMm);
        Match(end, 2 * span.EndRadius, $"第 {span.Segment} 段 {span.Kind} 末端外径", ToleranceMm);
        return new(span, start, end);

        double MeasureSection(double fraction)
        {
            var z = span.StartZ + span.Length * fraction;
            var angle = OpenGaugeAngle(keyways, z);
            var distances = Intersections(shape, 0, 0, z, Math.Cos(angle), Math.Sin(angle), 0, 0, maxRadius + 1);
            if (distances.Length != (boreRadius == 0 ? 1 : 2))
                throw new InvalidOperationException($"STEP 第 {span.Segment} 段在 Z={z:G9} mm 的径向截面有意外的交点数。");
            var bore = boreRadius == 0 ? 0 : 2 * distances[0];
            Match(bore, 2 * boreRadius, $"第 {span.Segment} 段通孔孔径", ToleranceMm);
            return 2 * distances[^1];
        }
    }

    private static (ProfilePoint Center, double Radius) FitCircle(ProfilePoint first, ProfilePoint origin, ProfilePoint last)
    {
        var ar = first.Radius - origin.Radius;
        var az = first.Z - origin.Z;
        var br = last.Radius - origin.Radius;
        var bz = last.Z - origin.Z;
        var aSquared = ar * ar + az * az;
        var bSquared = br * br + bz * bz;
        var determinant = 2 * (ar * bz - br * az);
        var r = (aSquared * bz - bSquared * az) / determinant;
        var z = (ar * bSquared - br * aSquared) / determinant;
        return (new(origin.Radius + r, origin.Z + z), Math.Sqrt(r * r + z * z));
    }

    private static double OpenGaugeAngle(IReadOnlyList<Keyway> keyways, double z)
    {
        var active = keyways.Where(slot => slot.StartZ <= z && slot.EndZ >= z).ToArray();
        if (active.Length == 0)
            return Math.Atan2(0.8, 0.6);
        var edge = active[0].Angle + active[0].HalfAngle;
        var gap = active.Min(slot => PositiveAngle(slot.Angle - slot.HalfAngle - edge));
        return edge + gap / 2;
    }

    private static object MeasureKeyway(Shape shape, Keyway keyway)
    {
        var cos = Math.Cos(keyway.Angle);
        var sin = Math.Sin(keyway.Angle);
        var z = (keyway.StartZ + keyway.EndZ) / 2;
        var halfWidth = keyway.Width / 2;
        var flankProbe = halfWidth / 2;
        var edgeHeight = Math.Sqrt((keyway.LandRadius - halfWidth) * (keyway.LandRadius + halfWidth));
        var gaugeRadius = (edgeHeight + keyway.Floor) / 2;
        var floor = FloorAt(0);
        var rotation = Math.Atan2(FloorAt(-flankProbe) - FloorAt(flankProbe), 2 * flankProbe);
        var depth = keyway.LandRadius - floor * Math.Cos(rotation);
        Match(depth, keyway.Depth, "键槽深度", ToleranceMm);
        if (Math.Abs(Math.Sin(rotation) * keyway.LandRadius) > ToleranceMm)
            throw new InvalidOperationException($"STEP Z={z:G9} mm 处的键槽周向角度超出公差。");

        var left = WallAt(-1);
        var right = WallAt(1);
        Match(left + right, keyway.Width, "键槽宽度", ToleranceMm);
        Match(left, right, "键槽周向位置", ToleranceMm);

        var start = z - EndAt(0, -1);
        var end = z + EndAt(0, 1);
        Match(start, keyway.StartZ, "键槽起点", ToleranceMm);
        Match(end, keyway.EndZ, "键槽终点", ToleranceMm);
        var capInset = halfWidth - Math.Sqrt(halfWidth * halfWidth - flankProbe * flankProbe);
        Match(z - EndAt(flankProbe, -1), start + capInset, "键槽起点圆弧", ToleranceMm);
        Match(z + EndAt(flankProbe, 1), end - capInset, "键槽终点圆弧", ToleranceMm);

        var angleDegrees = Round(PositiveAngle(keyway.Angle + rotation) * 180 / Math.PI) % 360;
        return new { start_z_mm = Round(start), end_z_mm = Round(end), length_mm = Round(end - start),
            width_mm = Round(left + right), depth_mm = Round(depth), angle_deg = angleDegrees };

        double FloorAt(double tangent) => Hit(-tangent * sin, tangent * cos, cos, sin, 0,
            keyway.Floor - MinimumMm / 4, gaugeRadius, "槽底");

        double WallAt(int side) => Hit(gaugeRadius * cos, gaugeRadius * sin, -side * sin, side * cos, 0,
            0, halfWidth + MinimumMm / 4, "槽壁");

        double EndAt(double tangent, int side) => Hit(gaugeRadius * cos - tangent * sin, gaugeRadius * sin + tangent * cos,
            0, 0, side, 0, (keyway.EndZ - keyway.StartZ) / 2 + MinimumMm / 4, "槽端");

        double Hit(double x, double y, double dx, double dy, double dz, double from, double to, string feature)
        {
            var crossings = Intersections(shape, x, y, z, dx, dy, dz, from, to);
            return crossings.Length != 0 ? crossings[0]
                : throw new InvalidOperationException($"STEP 未读到 Z={z:G9} mm 附近的键槽{feature}。");
        }
    }

    private static double Round(double value) => Math.Round(value, 6);
}
