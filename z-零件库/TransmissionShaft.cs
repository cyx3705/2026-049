using System.Globalization;

namespace Compago;

internal static class TransmissionShaft
{
    // Keep edges and walls larger than the STEP readback and OCCT tolerances.
    internal const double MinimumMm = 0.001;

    internal readonly record struct ProfilePoint(double Radius, double Z);

    internal sealed record FilletArc(double Radius, ProfilePoint Center, ProfilePoint Through);

    internal readonly record struct ProfileSpan(int Segment, string Kind, double StartZ, double EndZ,
        double StartRadius, double EndRadius, FilletArc? Arc = null)
    {
        internal double Length => EndZ - StartZ;
    }

    internal readonly record struct Shoulder(int AfterSegment, double Z, double MinFaceRadius, double MaxFaceRadius);

    internal sealed record Keyway(double StartZ, double EndZ, double Width, double Depth, double Angle, double LandRadius)
    {
        internal double Floor => LandRadius - Depth;
        internal double HalfAngle => Math.Atan2(Width / 2, Floor);
    }

    internal sealed record Specification(double BoreMm, IReadOnlyList<ProfileSpan> Profile,
        IReadOnlyList<Shoulder> Shoulders, IReadOnlyList<Keyway> Keyways)
    {
        internal double LengthMm => Profile[^1].EndZ;
    }

    internal static Specification Resolve(string segments, double bore, double startChamfer, double endChamfer,
        string? keyways = null, string? shoulderFillets = null)
    {
        ValidateOptional(bore, "bore_mm");
        ValidateOptional(startChamfer, "start_chamfer_mm");
        ValidateOptional(endChamfer, "end_chamfer_mm");

        var entries = segments.Split([',', '，'], StringSplitOptions.TrimEntries);
        var profile = new List<ProfileSpan>();
        var z = 0.0;
        var boreRadius = bore / 2;
        for (var index = 0; index < entries.Length; index++)
        {
            var segment = index + 1;
            var parts = entries[index].Split(['x', 'X', '×'], StringSplitOptions.TrimEntries);
            var diameters = parts[0].Split(':', StringSplitOptions.TrimEntries);
            if (parts.Length != 2 || diameters.Length is not (1 or 2))
                throw new ArgumentException($"segments 第 {segment} 段请填写 直径x长度 或 起始直径:末端直径x长度。");

            var startRadius = Dimension(diameters[0], segment, "起始直径", 2 * MinimumMm) / 2;
            var endRadius = Dimension(diameters[^1], segment, "末端直径", 2 * MinimumMm) / 2;
            var length = Dimension(parts[1], segment, "长度", MinimumMm);
            var endZ = z + length;
            if (!double.IsFinite(endZ) || endZ <= z)
                throw new ArgumentException($"segments 第 {segment} 段的长度无法计入总长。");

            var startCut = index == 0 ? startChamfer : 0;
            var endCut = index == entries.Length - 1 ? endChamfer : 0;
            var slope = (endRadius - startRadius) / length;
            var startTrim = TrimLength(startCut, 1 - slope, "start_chamfer_mm");
            var endTrim = TrimLength(endCut, 1 + slope, "end_chamfer_mm");
            var bodyStartZ = z + startTrim;
            var bodyEndZ = endZ - endTrim;
            if (bodyEndZ - bodyStartZ < MinimumMm - 1e-9)
                throw new ArgumentException($"segments 第 {segment} 段过短，端部倒角后需保留至少 0.001 mm 轴段。");
            if (Math.Min(startRadius - startCut, endRadius - endCut) - boreRadius < MinimumMm - 1e-9)
                throw new ArgumentException($"segments 第 {segment} 段的 bore_mm 或端部倒角过大，最薄径向壁厚需为 0.001 mm。");

            var radiusChange = endRadius - startRadius;
            var bodyStartRadius = startRadius + radiusChange * (startTrim / length);
            var bodyEndRadius = endRadius - radiusChange * (endTrim / length);
            if (profile.Count != 0 && Math.Abs(profile[^1].EndRadius - bodyStartRadius) is > 0 and < MinimumMm - 1e-9)
                throw new ArgumentException($"segments 第 {segment - 1}、{segment} 段的台阶高度至少为 0.001 mm，相同直径可直接相接。");
            if (startCut > 0)
                profile.Add(new(segment, "start_chamfer", z, bodyStartZ, startRadius - startCut, bodyStartRadius));
            profile.Add(new(segment, "body", bodyStartZ, bodyEndZ, bodyStartRadius, bodyEndRadius));
            if (endCut > 0)
                profile.Add(new(segment, "end_chamfer", bodyEndZ, endZ, bodyEndRadius, endRadius - endCut));
            z = endZ;
        }
        var (finishedProfile, shoulders) = ResolveShoulders(profile, shoulderFillets);
        return new(bore, finishedProfile, shoulders, ResolveKeyways(finishedProfile, boreRadius, keyways));
    }

    internal static Shape Build(Geometry geometry, Specification specification)
    {
        var boreRadius = specification.BoreMm / 2;
        var outline = new List<SketchEdge> { SketchEdge.LineAt(boreRadius, 0) };
        foreach (var span in specification.Profile)
        {
            var start = SketchEdge.LineAt(span.StartRadius, span.StartZ);
            if (outline[^1] != start)
                outline.Add(start);
            if (span.Arc is { } arc)
                outline[^1] = SketchEdge.ArcAt(start.X, start.Y, arc.Through.Radius, arc.Through.Z);
            outline.Add(SketchEdge.LineAt(span.EndRadius, span.EndZ));
        }
        outline.Add(SketchEdge.LineAt(boreRadius, specification.LengthMm));
        var blank = geometry.RevolveMeridian(0, outline.ToArray());
        try
        {
            foreach (var keyway in specification.Keyways)
            {
                using var cutter = KeywayCutter(geometry, keyway);
                var cut = geometry.Cut(blank, cutter);
                blank.Dispose();
                blank = cut;
            }
            return blank;
        }
        catch
        {
            blank.Dispose();
            throw;
        }
    }

    private static (List<ProfileSpan> Profile, List<Shoulder> Shoulders) ResolveShoulders(
        List<ProfileSpan> profile, string? text)
    {
        var requested = new Dictionary<int, double>();
        foreach (var entry in FeatureEntries(text))
        {
            var pair = entry.Split(':', StringSplitOptions.TrimEntries);
            if (pair.Length != 2 || !int.TryParse(pair[0], NumberStyles.None, CultureInfo.InvariantCulture, out var segment) || segment < 1)
                throw new ArgumentException("shoulder_fillets 请填写 段号:半径，该段与下一段之间必须有轴肩。");
            var radius = FeatureDimension(pair[1], $"shoulder_fillets 第 {segment} 段的圆角半径", MinimumMm);
            if (!requested.TryAdd(segment, radius))
                throw new ArgumentException($"shoulder_fillets 第 {segment} 段后的轴肩重复设置。");
        }

        var spans = profile.ToArray();
        var connections = new Dictionary<int, ProfileSpan>();
        var shoulders = new List<Shoulder>();
        for (var i = 0; i < profile.Count - 1; i++)
        {
            var left = profile[i];
            var right = profile[i + 1];
            if (left.EndRadius == right.StartRadius)
                continue;

            var smallOnLeft = left.EndRadius < right.StartRadius;
            var shoulder = new Shoulder(left.Segment, left.EndZ, Math.Min(left.EndRadius, right.StartRadius),
                Math.Max(left.EndRadius, right.StartRadius));
            if (requested.Remove(shoulder.AfterSegment, out var radius))
            {
                var land = smallOnLeft ? left : right;
                var arc = RoundShoulder(shoulder, land, smallOnLeft, radius);
                connections.Add(i, arc);
                if (smallOnLeft)
                    spans[i] = spans[i] with { EndZ = arc.StartZ, EndRadius = arc.StartRadius };
                else
                    spans[i + 1] = spans[i + 1] with { StartZ = arc.EndZ, StartRadius = arc.EndRadius };
                shoulder = shoulder with { MinFaceRadius = smallOnLeft ? arc.EndRadius : arc.StartRadius };
            }
            shoulders.Add(shoulder);
        }
        if (requested.Count != 0)
            throw new ArgumentException($"shoulder_fillets 第 {requested.Keys.First()} 段后没有轴肩。");

        var finished = new List<ProfileSpan>();
        for (var i = 0; i < spans.Length; i++)
        {
            if (spans[i].Length < MinimumMm - 1e-9)
                throw new ArgumentException($"shoulder_fillets 第 {spans[i].Segment} 段的圆角没有留出足够轴段，可能与另一圆角或倒角相交。");
            finished.Add(spans[i]);
            if (connections.TryGetValue(i, out var arc))
                finished.Add(arc);
        }
        return (finished, shoulders);
    }

    private static ProfileSpan RoundShoulder(Shoulder shoulder, ProfileSpan land, bool smallOnLeft, double radius)
    {
        var sign = smallOnLeft ? -1 : 1;
        var deltaR = sign * (land.EndRadius - land.StartRadius);
        var deltaZ = sign * land.Length;
        var cornerAngle = Math.Atan2(Math.Abs(deltaZ), deltaR);
        var tangentDistance = radius / Math.Tan(cornerAngle / 2);
        if (shoulder.MaxFaceRadius - shoulder.MinFaceRadius - tangentDistance < MinimumMm - 1e-9)
            throw new ArgumentException($"shoulder_fillets 第 {shoulder.AfterSegment} 段后的圆角过大，轴肩端面需保留至少 0.001 mm。");

        var face = new ProfilePoint(shoulder.MinFaceRadius + tangentDistance, shoulder.Z);
        var fractionOfLand = tangentDistance / double.Hypot(deltaR, deltaZ);
        var tangent = new ProfilePoint(shoulder.MinFaceRadius + deltaR * fractionOfLand, shoulder.Z + deltaZ * fractionOfLand);
        if (Math.Abs(tangent.Z - face.Z) < MinimumMm - 1e-9)
            throw new ArgumentException($"shoulder_fillets 第 {shoulder.AfterSegment} 段后的圆角轴向长度不足 0.001 mm。");

        var center = new ProfilePoint(face.Radius, shoulder.Z + sign * radius);
        var through = new ProfilePoint(center.Radius - radius * Math.Cos(cornerAngle / 2),
            center.Z - sign * radius * Math.Sin(cornerAngle / 2));
        var (start, end) = smallOnLeft ? (tangent, face) : (face, tangent);
        return new(shoulder.AfterSegment, "shoulder_fillet", start.Z, end.Z, start.Radius, end.Radius,
            new(radius, center, through));
    }

    private static List<Keyway> ResolveKeyways(List<ProfileSpan> profile, double boreRadius, string? text)
    {
        var lands = new List<ProfileSpan>();
        foreach (var span in profile.Where(span => span.Kind == "body" && span.StartRadius == span.EndRadius))
        {
            if (lands.Count != 0 && lands[^1].EndZ == span.StartZ && lands[^1].EndRadius == span.StartRadius)
                lands[^1] = lands[^1] with { EndZ = span.EndZ };
            else
                lands.Add(span);
        }

        var keyways = new List<Keyway>();
        foreach (var entry in FeatureEntries(text))
        {
            var label = $"keyways 第 {keyways.Count + 1} 槽";
            var fields = entry.Split(':', StringSplitOptions.TrimEntries);
            if (fields.Length is not (4 or 5))
                throw new ArgumentException($"{label}请填写 起点Z:总长:宽:深[:周向角度]。");
            var start = FeatureDimension(fields[0], label + "的起点 Z", 0);
            var length = FeatureDimension(fields[1], label + "的总长", MinimumMm);
            var width = FeatureDimension(fields[2], label + "的宽度", MinimumMm);
            var depth = FeatureDimension(fields[3], label + "的深度", MinimumMm);
            var angle = fields.Length == 5 ? FeatureDimension(fields[4], label + "的周向角度", double.NegativeInfinity) : 0;
            if (length < width || length > width && length - width < MinimumMm)
                throw new ArgumentException($"{label}的总长需等于槽宽，或比槽宽至少多 0.001 mm。");

            var end = start + length;
            var land = lands.Find(span => start >= span.StartZ + MinimumMm && end <= span.EndZ - MinimumMm);
            if (land == default)
                throw new ArgumentException($"{label}必须完全位于同一圆柱面内，并避开轴肩、圆角和倒角至少 0.001 mm。");
            var keyway = new Keyway(start, end, width, depth, PositiveAngle(angle % 360 * Math.PI / 180), land.StartRadius);
            if (keyway.Floor - boreRadius < MinimumMm - 1e-9)
                throw new ArgumentException($"{label}过深，槽底到通孔或轴线之间需留至少 0.001 mm。");
            var halfWidth = width / 2;
            var edgeHeight = Math.Sqrt((keyway.LandRadius - halfWidth) * (keyway.LandRadius + halfWidth));
            if (!(edgeHeight - keyway.Floor >= MinimumMm - 1e-9))
                throw new ArgumentException($"{label}太宽或太浅，圆柱面在设定宽度处需高于槽底至少 0.001 mm。");

            foreach (var other in keyways)
            {
                var axialGap = Math.Max(start - other.EndZ, other.StartZ - end);
                var angleGap = Math.Abs(Math.IEEERemainder(keyway.Angle - other.Angle, Math.Tau));
                if (axialGap < MinimumMm && angleGap <= keyway.HalfAngle + other.HalfAngle + MinimumMm / keyway.LandRadius)
                    throw new ArgumentException($"{label}与另一个键槽的加工范围重叠或间距不足。");
            }
            keyways.Add(keyway);
        }
        return keyways;
    }

    private static Shape KeywayCutter(Geometry geometry, Keyway keyway)
    {
        var halfWidth = keyway.Width / 2;
        var firstCenter = keyway.StartZ + halfWidth;
        var circular = keyway.EndZ - keyway.StartZ - keyway.Width < MinimumMm / 2;
        var lastCenter = circular ? firstCenter : keyway.EndZ - halfWidth;
        var sketch = new SectionSketch().BeginLoop(-halfWidth, firstCenter)
            .ArcTo(0, keyway.StartZ, halfWidth, firstCenter);
        if (!circular)
            sketch.LineTo(halfWidth, lastCenter);
        sketch.ArcTo(0, keyway.EndZ, -halfWidth, lastCenter);
        sketch.CloseLoop();
        using var prism = sketch.Extrude(geometry, keyway.Depth + 1);
        // Cycle sketch axes to tangential Y, axial Z and radial X, then place the slot at its azimuth.
        using var aligned = geometry.Reorient(prism, 1, 1, 1, Math.Tau / 3, x: keyway.Floor);
        return geometry.Reorient(aligned, 0, 0, 1, keyway.Angle);
    }

    internal static double PositiveAngle(double angle) => (angle % Math.Tau + Math.Tau) % Math.Tau;

    private static string[] FeatureEntries(string? text) => string.IsNullOrWhiteSpace(text) || text == "-"
        ? [] : text.Split([',', '，'], StringSplitOptions.TrimEntries);

    private static double FeatureDimension(string text, string name, double minimum)
    {
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) &&
            double.IsFinite(value) && value >= minimum)
            return value;
        throw new ArgumentException(double.IsNegativeInfinity(minimum) ? $"{name}必须是有限数。" :
            FormattableString.Invariant($"{name}必须是有限数且至少为 {minimum}。"));
    }

    private static double Dimension(string text, int segment, string name, double minimum)
    {
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) &&
            double.IsFinite(value) && value >= minimum)
            return value;
        throw new ArgumentException(FormattableString.Invariant($"segments 第 {segment} 段的{name}必须为有限尺寸且至少 {minimum} mm。"));
    }

    private static void ValidateOptional(double value, string name)
    {
        if (!double.IsFinite(value) || (value != 0 && value < MinimumMm))
            throw new ArgumentException($"{name} 必须为 0 或至少 0.001 mm 的有限尺寸。");
    }

    private static double TrimLength(double cut, double relativeSlope, string name)
    {
        if (cut == 0)
            return 0;
        var trim = cut / relativeSlope;
        if (relativeSlope <= 0 || trim < MinimumMm || !double.IsFinite(trim))
            throw new ArgumentException($"{name} 无法在该轴端形成轴向长度至少 0.001 mm 的 45° 倒角。");
        return trim;
    }
}
