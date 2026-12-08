using static Compago.SketchEdge;
using static Compago.TransmissionChain;
using static Compago.TransmissionPulley;

namespace Compago;

/// <summary>按配套带轮槽型生成非同步传动带。截面坐标为路径法向偏移及轴向 Z。</summary>
internal static class TransmissionBelt
{
    internal const string DefaultClosedMode = "auto";
    internal static readonly string[] AllowedClosedModes = ["auto", "true", "false"];

    internal sealed record BeltSpec(SectionSpec Section, int Grooves, double PulleyDiameterMm,
        double LengthMm, bool Closed, string Layout, double OutwardSide, Span[] Spans,
        SketchEdge[] Profile, double WidthMm, double InnerOffsetMm, double OuterOffsetMm,
        double ProbeZMm)
    {
        internal int BeltCount => Section.Kind == PulleyKind.PolyV ? 1 : Grooves;
        internal double PitchMm => Section.PitchSpacingMm;
        internal double? RibLandOffsetMm => Section.Kind == PulleyKind.PolyV ? RibClearance(PitchMm) : null;
        internal double ThicknessMm => OuterOffsetMm - InnerOffsetMm;
        internal double SetWidthMm => WidthMm + (BeltCount - 1) * PitchMm;
        internal string ProductName => FormattableString.Invariant(
            $"Belt-{Section.Designation}-g{Grooves}-L{LengthMm:0.##}-{Layout}");
    }

    // Miter values are the shifts along the line per millimetre of sectional offset.
    internal sealed record Span(CurveSegment Curve, double StartMiter, double EndMiter)
    {
        internal double LengthCorrection(double outwardSide) => Curve is ArcSeg arc
            ? -outwardSide * arc.SweepAngle
            : EndMiter - StartMiter;
    }

    internal static BeltSpec Resolve(string section, double? lengthMm, int grooves, double? widthMm,
        double? thicknessMm, double? pulleyDiameterMm, string? path, string closedMode)
    {
        var normalized = section.Trim().ToUpperInvariant();
        var pulleySection = Catalog.FirstOrDefault(item => item.Designation == normalized)
            ?? throw new ArgumentException($"section 可选 {string.Join("、", AllowedSections)}。");
        if (grooves < 1 || grooves > pulleySection.MaxGrooves)
            throw new ArgumentException($"{normalized} 的 grooves 可选 1–{pulleySection.MaxGrooves}。");
        if (pulleySection.Kind != PulleyKind.Flat && (widthMm.HasValue || thicknessMm.HasValue))
            throw new ArgumentException("width_mm 和 thickness_mm 仅适用于 FLAT 平带。");

        var referenceDiameter = pulleyDiameterMm ?? Math.Max(100.0, pulleySection.MinDiameterMm);
        if (!double.IsFinite(referenceDiameter) || referenceDiameter < pulleySection.MinDiameterMm
            || referenceDiameter > MaxDiameterMm)
            throw new ArgumentException($"{normalized} 的 pulley_diameter_mm 须在 {pulleySection.MinDiameterMm}–{MaxDiameterMm} mm。");

        var mode = closedMode.Trim().ToLowerInvariant();
        if (!AllowedClosedModes.Contains(mode))
            throw new ArgumentException("closed 可选 auto、true 或 false。");
        if (lengthMm is { } requestedLength &&
            (!double.IsFinite(requestedLength) || requestedLength < 0.1 || requestedLength > 100000))
            throw new ArgumentException("length_mm 须在 0.1–100000 mm。");

        var (profile, width, inner, outer, probeZ) = MakeProfile(pulleySection, grooves, referenceDiameter,
            widthMm, thicknessMm);
        var hasPath = !string.IsNullOrWhiteSpace(path);
        List<CurveSegment> curves;
        bool closed;
        string layout;
        double length;

        if (hasPath)
        {
            var (segments, implicitClosed) = ParsePath(path!);
            closed = mode == "true" || mode == "auto" && implicitClosed;
            curves = MergeCollinear(segments);
            var start = curves[0].PointAt(0);
            var end = curves[^1].PointAt(1);
            var endpointGap = start.DistanceTo(end);
            if (closed && endpointGap > 1e-6)
                curves.Add(new LineSeg(end, start));
            if (!closed && endpointGap <= 1e-6)
                throw new ArgumentException("开口带的 path 首尾须分开。");
            length = curves.Sum(curve => curve.Length);
            if (!double.IsFinite(length) || length < 0.1 || length > 100000 || curves.Count > 256)
                throw new ArgumentException("path 的长度须在 0.1–100000 mm，解析后最多 256 段。");
            if (lengthMm is { } target && Math.Abs(length - target) > 0.05)
                throw new ArgumentException($"length_mm 与 path 实际长度 {length:F3} mm 不符（容差 0.05 mm）。");
            layout = closed ? "closed-path" : "open-path";
        }
        else
        {
            closed = mode != "false";
            length = lengthMm ?? Math.PI * referenceDiameter;
            curves = closed
                ? [new ArcSeg(new Point2D(0, 0), length / Math.Tau, 0, Math.Tau)]
                : [new LineSeg(new Point2D(0, 0), new Point2D(length, 0))];
            layout = closed ? "loop" : "straight";
        }

        var side = 1.0;
        if (closed)
        {
            var origin = curves[0].PointAt(0);
            var signedAreaTwice = curves.Sum(curve =>
            {
                var chord = Cross(curve.PointAt(0).Minus(origin), curve.PointAt(1).Minus(origin));
                return curve is ArcSeg arc
                    ? chord + arc.Radius * arc.Radius * (arc.SweepAngle - Math.Sin(arc.SweepAngle))
                    : chord;
            });
            if (Math.Abs(signedAreaTwice) < 1e-6)
                throw new ArgumentException("闭环 path 须包围有效面积。");
            side = -Math.Sign(signedAreaTwice);
        }

        var spans = FitSpans(curves, closed, side, inner, outer);
        return new(pulleySection, grooves, referenceDiameter, length, closed, layout, side, spans,
            profile, width, inner, outer, probeZ);
    }

    private static (SketchEdge[] Edges, double Width, double Inner, double Outer, double ProbeZ)
        MakeProfile(SectionSpec section, int grooves, double diameter, double? widthMm, double? thicknessMm)
    {
        if (section.Kind == PulleyKind.Round)
        {
            var radius = section.DatumWidthMm / 2;
            var diagonal = radius / Math.Sqrt(2);
            return ([ArcAt(-radius, radius, -diagonal, radius - diagonal),
                ArcAt(0, 0, diagonal, radius - diagonal),
                ArcAt(radius, radius, diagonal, radius + diagonal),
                ArcAt(0, 2 * radius, -diagonal, radius + diagonal)],
                2 * radius, -radius, radius, radius);
        }

        if (section.Kind == PulleyKind.Flat)
        {
            var width = widthMm ?? 0.85 * PickFlatDefaultWidth(diameter);
            var thickness = thicknessMm ?? 2;
            if (!double.IsFinite(width) || width < 1 || width > 600)
                throw new ArgumentException("FLAT 平带的 width_mm 须在 1–600 mm。");
            if (!double.IsFinite(thickness) || thickness < 0.2 || thickness > 30)
                throw new ArgumentException("FLAT 平带的 thickness_mm 须在 0.2–30 mm。");
            return ([LineAt(0, 0), LineAt(0, width), LineAt(thickness, width), LineAt(thickness, 0)],
                width, 0, thickness, width / 2);
        }

        if (section.Kind == PulleyKind.PolyV)
            return MakeRibbedProfile(section, grooves);

        var halfAngle = VGrooveAngleDeg(section.Designation, diameter) * Math.PI / 360;
        var inner = -section.BelowDatumMm + Math.Max(0.2 * section.BelowDatumMm, section.BottomRadiusMm);
        var outer = section.AboveDatumMm + 0.08 * section.DatumWidthMm;
        var datumHalfWidth = section.DatumWidthMm * 0.498;
        var topWidth = 2 * (datumHalfWidth + outer * Math.Tan(halfAngle));
        var bottomInset = topWidth / 2 - (datumHalfWidth + inner * Math.Tan(halfAngle));
        return ([LineAt(inner, bottomInset), LineAt(inner, topWidth - bottomInset),
            LineAt(outer, topWidth), LineAt(outer, 0)], topWidth, inner, outer, topWidth / 2);
    }

    private static (SketchEdge[] Edges, double Width, double Inner, double Outer, double ProbeZ)
        MakeRibbedProfile(SectionSpec section, int grooves)
    {
        // Offset the mating pulley profile radially to give the ribs clearance at the flanks and valley.
        var pitch = section.PitchSpacingMm;
        var clearance = RibClearance(pitch);
        var outer = 0.65 * pitch;
        var inner = clearance - section.BelowDatumMm;
        var width = pitch * grooves;
        var edges = new List<SketchEdge> { LineAt(outer, 0) };
        AppendPolyVGrooves(edges, section, grooves, clearance, inner, 0);
        edges.Add(LineAt(outer, width));
        return (edges.ToArray(), width, inner, outer, pitch / 2);
    }

    private static List<CurveSegment> MergeCollinear(List<CurveSegment> segments)
    {
        var merged = new List<CurveSegment>(segments.Count);
        foreach (var segment in segments)
        {
            if (segment is LineSeg line && merged.LastOrDefault() is LineSeg previous
                && previous.B.DistanceTo(line.A) <= 1e-8)
            {
                var first = Tangent(previous, 0);
                var second = Tangent(line, 0);
                if (Math.Abs(Cross(first, second)) < 1e-10 && first.X * second.X + first.Y * second.Y > 0)
                {
                    merged[^1] = new LineSeg(previous.A, line.B);
                    continue;
                }
            }
            merged.Add(segment);
        }
        return merged;
    }

    private static double RibClearance(double pitch) => 0.025 * pitch;

    private static Span[] FitSpans(List<CurveSegment> curves, bool closed, double side, double inner, double outer)
    {
        var startMiters = new double[curves.Count];
        var endMiters = new double[curves.Count];
        for (var i = closed ? 0 : 1; i < curves.Count; i++)
        {
            var previousIndex = (i + curves.Count - 1) % curves.Count;
            var previous = curves[previousIndex];
            var current = curves[i];
            if (previous.PointAt(1).DistanceTo(current.PointAt(0)) > 1e-6)
                throw new ArgumentException("path 须为连续线条。");
            var a = Tangent(previous, 1);
            var b = Tangent(current, 0);
            var dot = a.X * b.X + a.Y * b.Y;
            if (dot < -0.99)
                throw new ArgumentException("path 折返角过大，带截面会重叠。");
            var turn = Cross(a, b);
            if ((previous is ArcSeg || current is ArcSeg) && Math.Abs(turn) > 1e-7)
                throw new ArgumentException("path 中圆弧与相邻线段须相切。");
            endMiters[previousIndex] = -side * turn / (1 + dot);
            startMiters[i] = side * turn / (1 + dot);
        }

        return curves.Select((curve, index) =>
        {
            var span = new Span(curve, startMiters[index], endMiters[index]);
            var correction = span.LengthCorrection(side);
            if (curve.Length + Math.Min(inner * correction, outer * correction) < 1e-5)
                throw new ArgumentException("path 的局部弯曲半径或线段长度不足以容纳带截面。");
            return span;
        }).ToArray();
    }

    internal static Definition Build(Geometry geometry, BeltSpec spec)
    {
        var swept = BuildSpans(0, spec.Spans.Length);
        var shape = spec.Spans.Length > 1 ? geometry.UnifyFaces(swept) : swept;
        if (spec.BeltCount == 1)
            return new Part(spec.ProductName, shape);

        var part = new Part($"Belt-{spec.Section.Designation}", shape);
        return new Assembly(spec.ProductName, Enumerable.Range(0, spec.BeltCount)
            .Select(index => new Occurrence(part, new Position(Z: spec.PitchMm * index))).ToArray());

        Shape BuildSpans(int start, int count)
        {
            // Fuse adjacent spans in pairs so a long approximated curve does not repeatedly
            // compare a new span against the whole belt.
            if (count == 1)
            {
                var span = spec.Spans[start];
                return span.Curve is ArcSeg arc ? BuildArc(geometry, spec, arc) : BuildLine(geometry, spec, span);
            }
            var half = count / 2;
            return geometry.Fuse(BuildSpans(start, half), BuildSpans(start + half, count - half));
        }
    }

    internal static Shape ExtrudeProfile(Geometry geometry, BeltSpec spec, double length)
    {
        var sketch = new SectionSketch().BeginLoop(spec.OutwardSide * spec.Profile[0].X, spec.Profile[0].Y);
        for (var i = 0; i < spec.Profile.Length; i++)
        {
            var end = spec.Profile[(i + 1) % spec.Profile.Length];
            if (spec.Profile[i].Through is { } mid)
                sketch.ArcTo(spec.OutwardSide * mid.X, mid.Y, spec.OutwardSide * end.X, end.Y);
            else
                sketch.LineTo(spec.OutwardSide * end.X, end.Y);
        }
        sketch.CloseLoop();
        return sketch.Extrude(geometry, length);
    }

    private static Shape BuildLine(Geometry geometry, BeltSpec spec, Span span)
    {
        var start = span.Curve.PointAt(0);
        var tangent = Tangent(span.Curve, 0);
        var normal = Normal(tangent, spec.OutwardSide);
        var mitered = Math.Abs(span.StartMiter) > 1e-8 || Math.Abs(span.EndMiter) > 1e-8;
        var minOffset = spec.InnerOffsetMm - 0.01;
        var maxOffset = spec.OuterOffsetMm + 0.01;
        var startShift = mitered ? Math.Min(minOffset * span.StartMiter, maxOffset * span.StartMiter) - 0.1 : 0;
        var endShift = mitered ? Math.Max(minOffset * span.EndMiter, maxOffset * span.EndMiter) + 0.1 : 0;
        var stock = ExtrudeProfile(geometry, spec, span.Curve.Length + endShift - startShift);
        var upright = geometry.Reorient(stock, 1, 0, 0, Math.PI / 2);
        var rotated = geometry.Reorient(upright, 0, 0, 1, Math.Atan2(tangent.Y, tangent.X) + Math.PI / 2,
            start.X + startShift * tangent.X, start.Y + startShift * tangent.Y);
        if (!mitered)
            return rotated;

        Point2D EndPoint(double along, double offset) =>
            start.Plus(along * tangent.X + offset * normal.X, along * tangent.Y + offset * normal.Y);

        var end = span.Curve.Length;
        var clip = ClipPrism(geometry, spec.WidthMm,
            EndPoint(minOffset * span.StartMiter, minOffset), EndPoint(end + minOffset * span.EndMiter, minOffset),
            EndPoint(end + maxOffset * span.EndMiter, maxOffset), EndPoint(maxOffset * span.StartMiter, maxOffset));
        return geometry.Intersect(rotated, clip);
    }

    internal static Shape RevolveSection(Geometry geometry, BeltSpec spec, double radius, double offsetSign) =>
        geometry.RevolveMeridian(radius, spec.Profile.Select(edge => edge.Through is { } mid
            ? ArcAt(offsetSign * edge.X, edge.Y, offsetSign * mid.X, mid.Y)
            : LineAt(offsetSign * edge.X, edge.Y)).ToArray());

    private static Shape BuildArc(Geometry geometry, BeltSpec spec, ArcSeg arc)
    {
        var ring = RevolveSection(geometry, spec, arc.Radius, -spec.OutwardSide * Math.Sign(arc.SweepAngle));
        var placed = geometry.Reorient(ring, 0, 0, 1, 0, arc.Center.X, arc.Center.Y);
        if (Math.Abs(arc.SweepAngle) >= Math.Tau - 1e-8)
            return placed;

        var pieces = (int)Math.Ceiling(Math.Abs(arc.SweepAngle) / Math.PI);
        var reach = 2 * (arc.Radius + Math.Max(-spec.InnerOffsetMm, spec.OuterOffsetMm) + 1);
        Shape Sector(int index)
        {
            Point2D Ray(double fraction)
            {
                var angle = arc.StartAngle + arc.SweepAngle * (index + fraction) / pieces;
                return arc.Center.Plus(reach * Math.Cos(angle), reach * Math.Sin(angle));
            }
            return geometry.Intersect(placed, ClipPrism(geometry, spec.WidthMm, arc.Center, Ray(0), Ray(0.5), Ray(1)));
        }
        var first = Sector(0);
        return pieces == 1 ? first : geometry.Fuse(first, Sector(1));
    }

    private static Shape ClipPrism(Geometry geometry, double width, params Point2D[] corners) =>
        geometry.Prism(corners.SelectMany(point => new[] { point.X, point.Y, -1.0 }).ToArray(), 0, 0, width + 2);

    internal static Point2D Tangent(CurveSegment curve, double fraction)
    {
        if (curve is ArcSeg arc)
        {
            var angle = arc.StartAngle + fraction * arc.SweepAngle;
            var sign = Math.Sign(arc.SweepAngle);
            return new(-sign * Math.Sin(angle), sign * Math.Cos(angle));
        }
        return curve.PointAt(1).Minus(curve.PointAt(0)).Scale(1 / curve.Length);
    }

    internal static Point2D Normal(Point2D tangent, double side) => new(-side * tangent.Y, side * tangent.X);
    private static double Cross(Point2D a, Point2D b) => a.X * b.Y - a.Y * b.X;
}
