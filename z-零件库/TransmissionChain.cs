using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using static Compago.SketchEdge;

namespace Compago;

/// <summary>
/// 依据 GB/T 1243-2006（ISO 606）构建传动用短节距精密滚子链装配体，
/// 支持单/双/三排及按可选二维线条（折线或 SVG 直线/圆弧路径）精确节距排布。
/// </summary>
internal static class TransmissionChain
{
    internal const int DefaultLinks = 12;
    internal const int MinLinks = 2;
    internal const int MaxLinks = 400;
    internal const string DefaultClosedMode = "auto";
    internal static readonly string[] AllowedClosedModes = ["auto", "true", "false"];

    private const double AxialClearanceMm = 0.05;
    private const double RadialPlayMm = 0.02;
    private const double WaistWidthRatio = 0.78;
    private const double PitchToleranceMm = 1e-6;

    internal sealed record ChainDimensions(
        TransmissionSprocket.ChainSpec Base,
        double PinDiameterMm,
        double BushDiameterMm,
        double InnerPlateThicknessMm,
        double OuterPlateThicknessMm,
        double InnerPlateHeightMm,
        double OuterPlateHeightMm,
        double PinProtrusionMm)
    {
        internal double PitchMm => Base.PitchMm;
        internal double RollerDiameterMm => Base.RollerDiameterMm;
        internal double InnerWidthMm => Base.InnerWidthMm;
        internal double TransversePitchMm => Base.TransversePitchMm;
        internal double InnerLinkWidthMm => Round4(InnerWidthMm + 2 * InnerPlateThicknessMm);
    }

    internal sealed record Point2D(double X, double Y)
    {
        internal double DistanceTo(Point2D other) => Hypot(X - other.X, Y - other.Y);
        internal Point2D Plus(double dx, double dy) => new(X + dx, Y + dy);
        internal Point2D Minus(Point2D other) => new(X - other.X, Y - other.Y);
        internal Point2D Scale(double factor) => new(X * factor, Y * factor);
        internal double Length => Hypot(X, Y);
    }

    internal sealed record LinkPlacement(int Index, bool IsInner, Point2D Start, Point2D End, double AngleRad);

    internal sealed record ChainSpec(
        ChainDimensions Dimensions,
        int Strands,
        int Links,
        bool Closed,
        bool HasCustomPath,
        double OverallPinWidthMm,
        double PinLengthMm,
        double MaxPathDeviationMm,
        double MaxPitchErrorMm,
        Point2D[] Joints,
        LinkPlacement[] Placements)
    {
        internal string ProductName =>
            FormattableString.Invariant($"Chain-{Dimensions.Base.Designation}-x{Strands}-{Links}L");
    }

    // GB/T 1243-2006 / ISO 606 销轴直径 d2 与内外链板厚度（mm），基本节距/滚子/内宽沿用 TransmissionSprocket.Catalog
    private static readonly Dictionary<string, (double PinDia, double InnerT, double OuterT)> ChainPlateTable =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["04B"] = (1.85, 0.60, 0.60),
            ["05B"] = (2.31, 0.75, 0.75),
            ["06B"] = (3.28, 1.10, 1.30),
            ["08B"] = (4.45, 1.50, 1.50),
            ["10B"] = (5.08, 1.70, 1.70),
            ["12B"] = (5.72, 1.85, 1.85),
            ["16B"] = (8.28, 3.10, 4.15),
            ["20B"] = (10.19, 3.50, 4.50),
            ["24B"] = (14.63, 5.00, 6.00),
            ["08A"] = (3.96, 1.50, 1.50),
            ["10A"] = (5.08, 2.03, 2.03),
            ["12A"] = (5.94, 2.42, 2.42),
            ["16A"] = (7.92, 3.25, 3.25),
            ["20A"] = (9.53, 4.00, 4.00),
            ["24A"] = (11.10, 4.80, 4.80),
        };

    internal static ChainSpec Resolve(string chain, int strands = 1, int? links = null,
        string? path = null, string closedMode = DefaultClosedMode)
    {
        var normalizedChain = chain.Trim().ToUpperInvariant();
        var baseSpec = TransmissionSprocket.Catalog.FirstOrDefault(item => item.Designation == normalizedChain)
            ?? throw new ArgumentException($"chain 可选 {string.Join("、", TransmissionSprocket.AllowedChains)}。");

        if (strands is < TransmissionSprocket.MinStrands or > TransmissionSprocket.MaxStrands)
            throw new ArgumentException($"strands 可选 {TransmissionSprocket.MinStrands}–{TransmissionSprocket.MaxStrands}。");

        var normalizedClosed = (string.IsNullOrWhiteSpace(closedMode) ? DefaultClosedMode : closedMode.Trim()).ToLowerInvariant();
        if (!AllowedClosedModes.Contains(normalizedClosed))
            throw new ArgumentException("closed 可选 auto、true 或 false。");

        if (links is { } requestedLinks && (requestedLinks < MinLinks || requestedLinks > MaxLinks))
            throw new ArgumentException($"links 可选 {MinLinks}–{MaxLinks}。");

        var extra = ChainPlateTable[baseSpec.Designation];
        var bushDia = Round2(extra.PinDia + 0.52 * (baseSpec.RollerDiameterMm - extra.PinDia));
        var innerH = baseSpec.InnerPlateHeightMm;
        var outerH = baseSpec.Series == "B"
            ? Round2(0.88 * innerH)
            : Round2(Math.Min(0.92 * innerH, 0.82 * baseSpec.PitchMm));
        var pinProtrusion = Round2(Math.Clamp(0.25 * extra.PinDia, 0.20, 2.0));

        var dims = new ChainDimensions(baseSpec, extra.PinDia, bushDia, extra.InnerT, extra.OuterT,
            innerH, outerH, pinProtrusion);

        var halfOuterPlatesSpan = ((strands - 1) / 2.0) * dims.TransversePitchMm
            + dims.InnerWidthMm / 2.0 + dims.InnerPlateThicknessMm + AxialClearanceMm + dims.OuterPlateThicknessMm;
        var overallPlateSpan = Round4(2.0 * halfOuterPlatesSpan);
        var pinLength = Round4(overallPlateSpan + 2.0 * dims.PinProtrusionMm);

        var hasCustomPath = !string.IsNullOrWhiteSpace(path);
        if (!hasCustomPath)
        {
            if (normalizedClosed == "true")
                throw new ArgumentException("未传入 path 时不能使用 closed=true，直线链条请使用 auto 或 false。");

            var count = links ?? DefaultLinks;
            var joints = new Point2D[count + 1];
            for (var i = 0; i <= count; i++)
                joints[i] = new(i * dims.PitchMm, 0);

            var placements = BuildPlacements(joints, closed: false, dims.PitchMm);
            return new(dims, strands, count, Closed: false, HasCustomPath: false,
                overallPlateSpan, pinLength, 0, 0, joints, placements);
        }

        var (segments, implicitClosed) = ParsePath(path!);
        var isClosed = normalizedClosed switch
        {
            "true" => true,
            "false" => false,
            _ => implicitClosed,
        };

        var totalCurveLength = segments.Sum(seg => seg.Length);
        if (totalCurveLength < dims.PitchMm - 1e-4)
            throw new ArgumentException($"二维线条总长 {totalCurveLength:0.##} mm 小于链条单节距 {dims.PitchMm:0.###} mm。");

        Point2D[] resolvedJoints;
        double maxDeviation;
        if (isClosed)
        {
            if (links is { } req && (req < 4 || req % 2 != 0))
                throw new ArgumentException("闭合链条环路的节数 links 必须为大于等于 4 的偶数（内外链节交替闭环）。");

            (resolvedJoints, maxDeviation) = SolveClosedChain(segments, dims.PitchMm, links);
        }
        else
        {
            resolvedJoints = SolveOpenChain(segments, dims.PitchMm, links);
            maxDeviation = 0;
        }

        var linkCount = isClosed ? resolvedJoints.Length : resolvedJoints.Length - 1;
        var pathPlacements = BuildPlacements(resolvedJoints, isClosed, dims.PitchMm);
        var maxPitchError = pathPlacements.Max(item => Math.Abs(item.Start.DistanceTo(item.End) - dims.PitchMm));

        return new(dims, strands, linkCount, isClosed, HasCustomPath: true,
            overallPlateSpan, pinLength, Round4(maxDeviation), Math.Round(maxPitchError, 7),
            resolvedJoints, pathPlacements);
    }

    internal static Assembly Build(Geometry geometry, ChainSpec spec)
    {
        var d = spec.Dimensions;
        var innerPlatePart = new Part("InnerPlate", BuildPlate(geometry, d.PitchMm, d.InnerPlateHeightMm, d.BushDiameterMm, d.InnerPlateThicknessMm));
        var outerPlatePart = new Part("OuterPlate", BuildPlate(geometry, d.PitchMm, d.OuterPlateHeightMm, d.PinDiameterMm, d.OuterPlateThicknessMm));
        var bushLen = Round4(d.InnerWidthMm + 2 * d.InnerPlateThicknessMm);
        var bushPart = new Part("Bush", BuildHollowCylinder(geometry, d.PinDiameterMm + RadialPlayMm, d.BushDiameterMm, bushLen, chamferMm: 0));
        var rollerLen = Round4(d.InnerWidthMm - 2 * AxialClearanceMm);
        var rollerChamfer = Round2(Math.Clamp(0.08 * d.RollerDiameterMm, 0.10, 0.80));
        var rollerPart = new Part("Roller", BuildHollowCylinder(geometry, d.BushDiameterMm + RadialPlayMm, d.RollerDiameterMm, rollerLen, rollerChamfer));
        var pinChamfer = Round2(Math.Clamp(0.15 * d.PinDiameterMm, 0.12, 1.00));
        var pinPart = new Part("Pin", BuildSolidPin(geometry, d.PinDiameterMm, spec.PinLengthMm, pinChamfer));

        var innerParts = new List<Occurrence>(spec.Strands * 6);
        var outerParts = new List<Occurrence>(spec.Strands + 3);
        var halfCenter = (spec.Strands - 1) / 2.0;

        for (var s = 0; s < spec.Strands; s++)
        {
            var cz = (s - halfCenter) * d.TransversePitchMm;
            var leftPlateZ = cz - d.InnerWidthMm / 2.0 - d.InnerPlateThicknessMm;
            var rightPlateZ = cz + d.InnerWidthMm / 2.0;

            innerParts.Add(new(innerPlatePart, new(Z: leftPlateZ)));
            innerParts.Add(new(innerPlatePart, new(Z: rightPlateZ)));
            innerParts.Add(new(bushPart, new(Z: cz)));
            innerParts.Add(new(bushPart, new(X: d.PitchMm, Z: cz)));
            innerParts.Add(new(rollerPart, new(Z: cz)));
            innerParts.Add(new(rollerPart, new(X: d.PitchMm, Z: cz)));
        }

        // 最外侧两片外链板 + 多排中间链板
        var outerLeftZ = -halfCenter * d.TransversePitchMm - d.InnerWidthMm / 2.0 - d.InnerPlateThicknessMm - AxialClearanceMm - d.OuterPlateThicknessMm;
        var outerRightZ = halfCenter * d.TransversePitchMm + d.InnerWidthMm / 2.0 + d.InnerPlateThicknessMm + AxialClearanceMm;
        outerParts.Add(new(outerPlatePart, new(Z: outerLeftZ)));
        outerParts.Add(new(outerPlatePart, new(Z: outerRightZ)));
        for (var s = 0; s < spec.Strands - 1; s++)
        {
            var midZ = (s + 0.5 - halfCenter) * d.TransversePitchMm - d.OuterPlateThicknessMm / 2.0;
            outerParts.Add(new(outerPlatePart, new(Z: midZ)));
        }

        outerParts.Add(new(pinPart));
        outerParts.Add(new(pinPart, new(X: d.PitchMm)));

        var innerLinkAssembly = new Assembly("InnerLink", innerParts.ToArray());
        var outerLinkAssembly = new Assembly("OuterLink", outerParts.ToArray());

        var links = new Occurrence[spec.Placements.Length];
        for (var i = 0; i < spec.Placements.Length; i++)
        {
            var p = spec.Placements[i];
            links[i] = new(p.IsInner ? innerLinkAssembly : outerLinkAssembly,
                new(X: p.Start.X, Y: p.Start.Y, Z: 0, RotationZ: p.AngleRad));
        }

        return new(spec.ProductName, links);
    }

    private static Shape BuildPlate(Geometry geometry, double pitchMm, double heightMm, double holeDiaMm, double thicknessMm)
    {
        var r = heightMm / 2.0;
        var waist = WaistWidthRatio * r;
        var diff = r - waist;
        var halfP = pitchMm / 2.0;
        var yc = (halfP * halfP - diff * diff) / (2.0 * diff);
        var theta = Math.Atan2(yc, halfP);
        var tx = r * Math.Cos(theta);
        var ty = r * Math.Sin(theta);

        var mLeftBot = (Math.PI + (Math.Tau - theta)) / 2.0;
        var mRightBot = (Math.PI + theta + Math.Tau) / 2.0;
        var mRightTop = (Math.PI - theta) / 2.0;
        var mLeftTop = (theta + Math.PI) / 2.0;

        // 外轮廓 CCW：两圆端 + 两段相切凹腰圆弧
        SketchEdge[] outer =
        [
            ArcAt(-r, 0, r * Math.Cos(mLeftBot), r * Math.Sin(mLeftBot)),
            ArcAt(tx, -ty, halfP, -waist),
            ArcAt(pitchMm - tx, -ty, pitchMm + r * Math.Cos(mRightBot), r * Math.Sin(mRightBot)),
            ArcAt(pitchMm + r, 0, pitchMm + r * Math.Cos(mRightTop), r * Math.Sin(mRightTop)),
            ArcAt(pitchMm - tx, ty, halfP, waist),
            ArcAt(tx, ty, r * Math.Cos(mLeftTop), r * Math.Sin(mLeftTop)),
        ];

        var hr = holeDiaMm / 2.0;
        SketchEdge[] hole0 =
        [
            ArcAt(hr, 0, 0, -hr),
            ArcAt(-hr, 0, 0, hr),
        ];
        SketchEdge[] hole1 =
        [
            ArcAt(pitchMm + hr, 0, pitchMm, -hr),
            ArcAt(pitchMm - hr, 0, pitchMm, hr),
        ];

        return geometry.RingPlate([outer, hole0, hole1], thicknessMm);
    }

    private static Shape BuildHollowCylinder(Geometry geometry, double boreDiaMm, double outerDiaMm,
        double lengthMm, double chamferMm)
    {
        var ri = boreDiaMm / 2.0;
        var ro = outerDiaMm / 2.0;
        var hz = lengthMm / 2.0;
        if (chamferMm <= 0 || chamferMm >= (ro - ri) * 0.45 || chamferMm >= hz * 0.45)
        {
            return geometry.RevolveMeridian(0,
            [
                LineAt(ri, -hz),
                LineAt(ro, -hz),
                LineAt(ro, hz),
                LineAt(ri, hz),
            ]);
        }

        var rc = ro - chamferMm;
        return geometry.RevolveMeridian(0,
        [
            LineAt(ri, -hz),
            LineAt(rc, -hz),
            LineAt(ro, -hz + chamferMm),
            LineAt(ro, hz - chamferMm),
            LineAt(rc, hz),
            LineAt(ri, hz),
        ]);
    }

    private static Shape BuildSolidPin(Geometry geometry, double pinDiaMm, double lengthMm, double chamferMm)
    {
        var rp = pinDiaMm / 2.0;
        var hz = lengthMm / 2.0;
        var rc = Math.Max(0.1, rp - chamferMm);
        return geometry.RevolveMeridian(0,
        [
            LineAt(0, -hz),
            LineAt(rc, -hz),
            LineAt(rp, -hz + chamferMm),
            LineAt(rp, hz - chamferMm),
            LineAt(rc, hz),
            LineAt(0, hz),
        ]);
    }

    private static LinkPlacement[] BuildPlacements(Point2D[] joints, bool closed, double pitchMm)
    {
        var count = closed ? joints.Length : joints.Length - 1;
        var placements = new LinkPlacement[count];
        for (var i = 0; i < count; i++)
        {
            var start = joints[i];
            var end = joints[(i + 1) % joints.Length];
            var angle = Math.Atan2(end.Y - start.Y, end.X - start.X);
            if (Math.Abs(start.DistanceTo(end) - pitchMm) > 1e-3)
                throw new InvalidOperationException($"第 {i} 节链节节距误差超限：{start.DistanceTo(end):F5} mm != {pitchMm:F5} mm。");
            placements[i] = new(i, i % 2 == 0, start, end, angle);
        }
        return placements;
    }

    #region 2D 路径段与运动学排布求解

    internal abstract record CurveSegment(double Length)
    {
        internal abstract Point2D PointAt(double t);
        internal abstract (double T, Point2D Point) Project(Point2D p);
        internal abstract List<(double T, Point2D Point)> IntersectCircle(Point2D center, double radius, double minT);
    }

    internal sealed record LineSeg(Point2D A, Point2D B) : CurveSegment(A.DistanceTo(B))
    {
        internal override Point2D PointAt(double t) => new(A.X + (B.X - A.X) * t, A.Y + (B.Y - A.Y) * t);

        internal override (double T, Point2D Point) Project(Point2D p)
        {
            var dx = B.X - A.X;
            var dy = B.Y - A.Y;
            var lenSq = dx * dx + dy * dy;
            var t = lenSq < 1e-18 ? 0.0 : Math.Clamp(((p.X - A.X) * dx + (p.Y - A.Y) * dy) / lenSq, 0.0, 1.0);
            return (t, PointAt(t));
        }

        internal override List<(double T, Point2D Point)> IntersectCircle(Point2D center, double radius, double minT)
        {
            var hits = new List<(double T, Point2D Point)>(2);
            var dx = B.X - A.X;
            var dy = B.Y - A.Y;
            var fx = A.X - center.X;
            var fy = A.Y - center.Y;

            var a = dx * dx + dy * dy;
            if (a < 1e-18) return hits;
            var b = 2.0 * (fx * dx + fy * dy);
            var c = fx * fx + fy * fy - radius * radius;
            var disc = b * b - 4.0 * a * c;
            if (disc < -1e-9) return hits;
            var sqrtD = Math.Sqrt(Math.Max(0.0, disc));

            foreach (var rawT in new[] { (-b - sqrtD) / (2.0 * a), (-b + sqrtD) / (2.0 * a) })
            {
                if (rawT >= minT - 1e-9 && rawT <= 1.0 + 1e-9)
                {
                    var t = Math.Clamp(rawT, 0.0, 1.0);
                    if (t >= minT)
                        hits.Add((t, PointAt(t)));
                }
            }
            return hits;
        }
    }

    internal sealed record ArcSeg(Point2D Center, double Radius, double StartAngle, double SweepAngle)
        : CurveSegment(Radius * Math.Abs(SweepAngle))
    {
        internal override Point2D PointAt(double t)
        {
            var ang = StartAngle + SweepAngle * t;
            return new(Center.X + Radius * Math.Cos(ang), Center.Y + Radius * Math.Sin(ang));
        }

        internal override (double T, Point2D Point) Project(Point2D p)
        {
            var ang = Math.Atan2(p.Y - Center.Y, p.X - Center.X);
            if (TryAngleToT(ang, out var t))
                return (t, PointAt(t));

            var p0 = PointAt(0);
            var p1 = PointAt(1);
            return p.DistanceTo(p0) <= p.DistanceTo(p1) ? (0.0, p0) : (1.0, p1);
        }

        internal override List<(double T, Point2D Point)> IntersectCircle(Point2D query, double rQuery, double minT)
        {
            var hits = new List<(double T, Point2D Point)>(2);
            var dx = query.X - Center.X;
            var dy = query.Y - Center.Y;
            var d = Hypot(dx, dy);
            if (d < 1e-9 || d > Radius + rQuery + 1e-9 || d < Math.Abs(Radius - rQuery) - 1e-9)
                return hits;

            var x = (d * d - rQuery * rQuery + Radius * Radius) / (2.0 * d);
            var h = Math.Sqrt(Math.Max(0.0, Radius * Radius - x * x));
            var baseAng = Math.Atan2(dy, dx);
            var offsetAng = Math.Atan2(h, x);

            foreach (var ang in h < 1e-9 ? [baseAng] : new[] { baseAng - offsetAng, baseAng + offsetAng })
            {
                if (TryAngleToT(ang, out var t) && t >= minT)
                    hits.Add((t, PointAt(t)));
            }
            return hits;
        }

        private bool TryAngleToT(double angle, out double t)
        {
            var delta = angle - StartAngle;
            if (SweepAngle >= 0)
            {
                while (delta < -1e-9) delta += Math.Tau;
                while (delta >= Math.Tau - 1e-9) delta -= Math.Tau;
                if (delta <= SweepAngle + 1e-9)
                {
                    t = Math.Clamp(delta / SweepAngle, 0.0, 1.0);
                    return true;
                }
            }
            else
            {
                while (delta > 1e-9) delta -= Math.Tau;
                while (delta <= -Math.Tau + 1e-9) delta += Math.Tau;
                if (delta >= SweepAngle - 1e-9)
                {
                    t = Math.Clamp(delta / SweepAngle, 0.0, 1.0);
                    return true;
                }
            }
            t = 0;
            return false;
        }
    }

    private static List<(Point2D Point, int SegIdx, double SegT)> MarchForward(
        IReadOnlyList<CurveSegment> segments, double pitchMm, int maxSteps)
    {
        var list = new List<(Point2D Point, int SegIdx, double SegT)>(Math.Min(maxSteps + 1, 256))
        {
            (segments[0].PointAt(0), 0, 0.0),
        };

        for (var step = 0; step < maxSteps; step++)
        {
            var (curPt, curSeg, curT) = list[^1];
            var found = false;
            for (var idx = curSeg; idx < segments.Count; idx++)
            {
                var minT = idx == curSeg ? curT + 1e-8 : 0.0;
                if (minT > 1.0) continue;
                var hits = segments[idx].IntersectCircle(curPt, pitchMm, minT);
                if (hits.Count == 0) continue;

                hits.Sort((a, b) => a.T.CompareTo(b.T));
                var next = hits[0];
                list.Add((next.Point, idx, next.T));
                found = true;
                break;
            }
            if (!found) break;
        }

        return list;
    }

    private static Point2D[] SolveOpenChain(IReadOnlyList<CurveSegment> segments, double pitchMm, int? requestedLinks)
    {
        var limit = requestedLinks ?? MaxLinks;
        var marched = MarchForward(segments, pitchMm, limit);
        var fitCount = marched.Count - 1;
        if (fitCount < 1)
            throw new ArgumentException($"二维线条起点附近有效伸展长度不足一个节距 {pitchMm:0.###} mm。");

        if (requestedLinks is { } req && fitCount < req)
            throw new ArgumentException($"二维线条长度仅能容纳 {fitCount} 节，不足以摆放 {req} 节（每节 {pitchMm:0.###} mm）。");

        return marched.Select(item => item.Point).ToArray();
    }

    private static (Point2D[] Joints, double MaxDeviationMm) SolveClosedChain(
        IReadOnlyList<CurveSegment> segments, double pitchMm, int? requestedLinks)
    {
        var totalLength = segments.Sum(seg => seg.Length);
        var marched = MarchForward(segments, pitchMm, MaxLinks);
        int linkCount;
        if (requestedLinks is { } req)
        {
            linkCount = req;
            if (linkCount * pitchMm > 2.2 * totalLength + 4 * pitchMm)
                throw new ArgumentException($"闭合链条 {linkCount} 节总长 {linkCount * pitchMm:0.#} mm 远超线条周长 {totalLength:0.#} mm。");
        }
        else
        {
            // 按自然行进剩余闭环缺口推算最贴近路径周长的偶数节数（>= 4）
            var naturalJoints = marched.Count - 1;
            var remainder = marched[^1].Point.DistanceTo(marched[0].Point);
            var approxLinks = naturalJoints + remainder / pitchMm;
            linkCount = Math.Max(4, (int)Math.Round(approxLinks / 2.0, MidpointRounding.AwayFromZero) * 2);
            if (linkCount > MaxLinks)
                throw new ArgumentException($"闭合线条周长 {totalLength:0.#} mm 换算节数 {linkCount} 超出上限 {MaxLinks}。");
        }

        // 优先检测精确步进是否已天然闭合（例如精确配对双链轮包络线）
        if (marched.Count >= linkCount)
        {
            var naturalCandidate = marched.Take(linkCount).Select(item => item.Point).ToArray();
            var naturalClosureError = Math.Abs(naturalCandidate[^1].DistanceTo(naturalCandidate[0]) - pitchMm);
            if (naturalClosureError <= 1e-3 && linkCount * pitchMm > totalLength * 0.75)
            {
                // 仅当闭合点前一段距离占足循环圈且误差极小时采用精确贴合解
                var refined = EnforceClosedPitch(naturalCandidate, segments, pitchMm, anchorWeight: 0.15, iterations: 40);
                var dev = MaxDistanceToCurve(refined, segments);
                return (refined, dev);
            }
        }

        // 按弧长等分初始化闭合点阵，随后交替投影回路径与刚性节距约束
        var initial = new Point2D[linkCount];
        for (var k = 0; k < linkCount; k++)
            initial[k] = PointAtArcFraction(segments, totalLength, (double)k / linkCount);

        var solved = EnforceClosedPitch(initial, segments, pitchMm, anchorWeight: 0.25, iterations: 240);
        var maxDeviation = MaxDistanceToCurve(solved, segments);
        return (solved, maxDeviation);
    }

    private static Point2D[] EnforceClosedPitch(Point2D[] startJoints, IReadOnlyList<CurveSegment> segments,
        double pitchMm, double anchorWeight, int iterations)
    {
        var pts = (Point2D[])startJoints.Clone();
        var n = pts.Length;

        for (var iter = 0; iter < iterations; iter++)
        {
            var decay = 1.0 - (double)iter / iterations;
            var w = anchorWeight * decay * decay;
            if (w > 1e-4)
            {
                for (var k = 1; k < n; k++)
                {
                    var closest = ClosestPointOnCurve(pts[k], segments);
                    pts[k] = new(pts[k].X + w * (closest.X - pts[k].X),
                                 pts[k].Y + w * (closest.Y - pts[k].Y));
                }
            }

            for (var k = 0; k < n; k++)
            {
                var next = (k + 1) % n;
                var dx = pts[next].X - pts[k].X;
                var dy = pts[next].Y - pts[k].Y;
                var dist = Hypot(dx, dy);
                if (dist < 1e-12)
                {
                    dx = 1.0;
                    dy = 0.0;
                    dist = 1.0;
                }
                var err = (dist - pitchMm) / dist;
                // 锁定起点 0 不漂移（当刚度收尾阶段外仍轻微跟随以防止累积不均时分半修正）
                if (k == 0)
                {
                    pts[next] = new(pts[next].X - err * dx, pts[next].Y - err * dy);
                }
                else if (next == 0)
                {
                    pts[k] = new(pts[k].X + err * dx, pts[k].Y + err * dy);
                }
                else
                {
                    pts[k] = new(pts[k].X + 0.5 * err * dx, pts[k].Y + 0.5 * err * dy);
                    pts[next] = new(pts[next].X - 0.5 * err * dx, pts[next].Y - 0.5 * err * dy);
                }
            }
        }

        // 终段纯刚性约束扫掠，确保每节节距精确到 PitchToleranceMm
        var maxSweeps = Math.Max(400, n * 16);
        for (var sweep = 0; sweep < maxSweeps; sweep++)
        {
            double worst = 0;
            for (var k = 0; k < n; k++)
            {
                var next = (k + 1) % n;
                var dx = pts[next].X - pts[k].X;
                var dy = pts[next].Y - pts[k].Y;
                var dist = Hypot(dx, dy);
                worst = Math.Max(worst, Math.Abs(dist - pitchMm));
                var err = (dist - pitchMm) / dist;
                if (k == 0)
                    pts[next] = new(pts[next].X - err * dx, pts[next].Y - err * dy);
                else if (next == 0)
                    pts[k] = new(pts[k].X + err * dx, pts[k].Y + err * dy);
                else
                {
                    pts[k] = new(pts[k].X + 0.5 * err * dx, pts[k].Y + 0.5 * err * dy);
                    pts[next] = new(pts[next].X - 0.5 * err * dx, pts[next].Y - 0.5 * err * dy);
                }
            }
            if (worst < PitchToleranceMm)
                break;
        }

        return pts;
    }

    internal static Point2D PointAtArcFraction(IReadOnlyList<CurveSegment> segments, double totalLength, double fraction)
    {
        var target = Math.Clamp(fraction, 0.0, 1.0) * totalLength;
        double acc = 0;
        foreach (var seg in segments)
        {
            if (acc + seg.Length >= target - 1e-9 || seg == segments[^1])
            {
                var t = seg.Length < 1e-12 ? 0.0 : Math.Clamp((target - acc) / seg.Length, 0.0, 1.0);
                return seg.PointAt(t);
            }
            acc += seg.Length;
        }
        return segments[^1].PointAt(1.0);
    }

    internal static Point2D ClosestPointOnCurve(Point2D p, IReadOnlyList<CurveSegment> segments)
    {
        var bestDist = double.PositiveInfinity;
        var best = segments[0].PointAt(0);
        foreach (var seg in segments)
        {
            var (_, candidate) = seg.Project(p);
            var d = p.DistanceTo(candidate);
            if (d < bestDist)
            {
                bestDist = d;
                best = candidate;
            }
        }
        return best;
    }

    private static double MaxDistanceToCurve(IReadOnlyList<Point2D> pts, IReadOnlyList<CurveSegment> segments)
    {
        double max = 0;
        foreach (var p in pts)
            max = Math.Max(max, p.DistanceTo(ClosestPointOnCurve(p, segments)));
        return max;
    }

    #endregion

    #region 2D 二维线条解析（点列 / JSON / SVG Path M,L,H,V,A,Q,C,Z）

    internal static (List<CurveSegment> Segments, bool ImplicitClosed) ParsePath(string raw)
    {
        var text = raw.Trim();
        if (text.StartsWith('['))
            return ParseJsonPoints(text);

        if (Regex.IsMatch(text, @"[MLHVQCAmlhvqca]"))
            return ParseSvgPath(text);

        return ParseDelimitedPoints(text);
    }

    private static (List<CurveSegment> Segments, bool ImplicitClosed) ParseJsonPoints(string json)
    {
        var points = new List<Point2D>();
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
                throw new ArgumentException("JSON 格式的 path 须为坐标点数组，例如 [[0,0],[100,0],[150,50]]。");

            foreach (var item in doc.RootElement.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.Array && item.GetArrayLength() == 2)
                {
                    points.Add(new(item[0].GetDouble(), item[1].GetDouble()));
                }
                else if (item.ValueKind == JsonValueKind.Object &&
                         item.TryGetProperty("x", out var xProp) && item.TryGetProperty("y", out var yProp))
                {
                    points.Add(new(xProp.GetDouble(), yProp.GetDouble()));
                }
                else
                {
                    throw new ArgumentException("JSON path 数组元素须为 [x,y] 或 {\"x\":..,\"y\":..}。");
                }
            }
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            throw new ArgumentException($"path JSON 解析失败：{ex.Message}");
        }

        return BuildPolylineSegments(points, forceClose: false);
    }

    private static (List<CurveSegment> Segments, bool ImplicitClosed) ParseDelimitedPoints(string text)
    {
        var forceClose = false;
        var clean = Regex.Replace(text, @"\b(closed|close)\b", "", RegexOptions.IgnoreCase).Trim();
        if (clean.Length != text.Trim().Length)
            forceClose = true;

        clean = Regex.Replace(clean, @"[Zz]\s*$", "").TrimEnd();
        if (clean.Length != text.Trim().Length && !forceClose)
        {
            // 检查是否末尾带独立 Z/z
            if (Regex.IsMatch(text.Trim(), @"(^|[\s;|,)])[Zz]\s*$"))
                forceClose = true;
        }

        var tokens = Regex.Matches(clean, @"[-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?");
        if (tokens.Count % 2 != 0)
            throw new ArgumentException("二维线条坐标数量必须成对出现（x,y）。");

        var points = new List<Point2D>(tokens.Count / 2);
        for (var i = 0; i < tokens.Count; i += 2)
        {
            var x = double.Parse(tokens[i].Value, CultureInfo.InvariantCulture);
            var y = double.Parse(tokens[i + 1].Value, CultureInfo.InvariantCulture);
            if (!double.IsFinite(x) || !double.IsFinite(y))
                throw new ArgumentException("二维线条坐标必须为有限数值。");
            points.Add(new(x, y));
        }

        return BuildPolylineSegments(points, forceClose);
    }

    private static (List<CurveSegment> Segments, bool ImplicitClosed) BuildPolylineSegments(
        List<Point2D> rawPoints, bool forceClose)
    {
        if (rawPoints.Count < 2)
            throw new ArgumentException("二维线条至少需要 2 个坐标点。");

        var dedup = new List<Point2D>(rawPoints.Count) { rawPoints[0] };
        for (var i = 1; i < rawPoints.Count; i++)
        {
            if (rawPoints[i].DistanceTo(dedup[^1]) > 1e-6)
                dedup.Add(rawPoints[i]);
        }
        if (dedup.Count < 2)
            throw new ArgumentException("二维线条包含的有效非重合线段不足。");

        var implicitClosed = forceClose;
        if (dedup.Count >= 3 && dedup[^1].DistanceTo(dedup[0]) <= 1e-3)
        {
            implicitClosed = true;
            dedup.RemoveAt(dedup.Count - 1);
        }

        var segments = new List<CurveSegment>(dedup.Count);
        for (var i = 0; i < dedup.Count - 1; i++)
            segments.Add(new LineSeg(dedup[i], dedup[i + 1]));

        if (implicitClosed && dedup[^1].DistanceTo(dedup[0]) > 1e-6)
            segments.Add(new LineSeg(dedup[^1], dedup[0]));

        return (segments, implicitClosed);
    }

    private static (List<CurveSegment> Segments, bool ImplicitClosed) ParseSvgPath(string text)
    {
        var tokenMatches = Regex.Matches(text, @"[A-Za-z]|[-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?");
        var segments = new List<CurveSegment>();
        Point2D start = new(0, 0);
        Point2D current = new(0, 0);
        var hasStart = false;
        var closed = false;
        var idx = 0;

        double NextDouble()
        {
            if (idx >= tokenMatches.Count || char.IsLetter(tokenMatches[idx].Value[0]))
                throw new ArgumentException("二维 SVG 路径参数数量不完整。");
            var val = double.Parse(tokenMatches[idx++].Value, CultureInfo.InvariantCulture);
            if (!double.IsFinite(val))
                throw new ArgumentException("二维路径坐标必须为有限数值。");
            return val;
        }

        bool HasNumber() => idx < tokenMatches.Count && !char.IsLetter(tokenMatches[idx].Value[0]);

        char cmd = '\0';
        while (idx < tokenMatches.Count)
        {
            var token = tokenMatches[idx].Value;
            if (token.Length == 1 && char.IsLetter(token[0]))
            {
                cmd = token[0];
                idx++;
            }
            else if (cmd == '\0')
            {
                throw new ArgumentException("二维 SVG 路径应以命令字符（如 M）开头。");
            }

            switch (cmd)
            {
                case 'M':
                case 'm':
                {
                    if (segments.Count > 0)
                        throw new ArgumentException("path 仅支持单条连续二维线条，暂不支持断开的多段子路径。");
                    var x = NextDouble();
                    var y = NextDouble();
                    current = cmd == 'm' && hasStart ? current.Plus(x, y) : new(x, y);
                    start = current;
                    hasStart = true;
                    cmd = cmd == 'm' ? 'l' : 'L';
                    break;
                }
                case 'L':
                case 'l':
                {
                    if (!hasStart) throw new ArgumentException("SVG 路径缺少起点 M。");
                    do
                    {
                        var x = NextDouble();
                        var y = NextDouble();
                        var next = cmd == 'l' ? current.Plus(x, y) : new(x, y);
                        if (next.DistanceTo(current) > 1e-6)
                            segments.Add(new LineSeg(current, next));
                        current = next;
                    } while (HasNumber());
                    break;
                }
                case 'H':
                case 'h':
                {
                    if (!hasStart) throw new ArgumentException("SVG 路径缺少起点 M。");
                    do
                    {
                        var x = NextDouble();
                        var next = cmd == 'h' ? current.Plus(x, 0) : new(x, current.Y);
                        if (next.DistanceTo(current) > 1e-6)
                            segments.Add(new LineSeg(current, next));
                        current = next;
                    } while (HasNumber());
                    break;
                }
                case 'V':
                case 'v':
                {
                    if (!hasStart) throw new ArgumentException("SVG 路径缺少起点 M。");
                    do
                    {
                        var y = NextDouble();
                        var next = cmd == 'v' ? current.Plus(0, y) : new(current.X, y);
                        if (next.DistanceTo(current) > 1e-6)
                            segments.Add(new LineSeg(current, next));
                        current = next;
                    } while (HasNumber());
                    break;
                }
                case 'A':
                case 'a':
                {
                    if (!hasStart) throw new ArgumentException("SVG 路径缺少起点 M。");
                    do
                    {
                        var rx = Math.Abs(NextDouble());
                        var ry = Math.Abs(NextDouble());
                        var rotDeg = NextDouble();
                        var largeArc = NextDouble() != 0;
                        var sweep = NextDouble() != 0;
                        var ex = NextDouble();
                        var ey = NextDouble();
                        var end = cmd == 'a' ? current.Plus(ex, ey) : new(ex, ey);
                        AddSvgArc(segments, current, end, rx, ry, rotDeg, largeArc, sweep);
                        current = end;
                    } while (HasNumber());
                    break;
                }
                case 'Q':
                case 'q':
                {
                    if (!hasStart) throw new ArgumentException("SVG 路径缺少起点 M。");
                    do
                    {
                        var cx1 = NextDouble();
                        var cy1 = NextDouble();
                        var ex = NextDouble();
                        var ey = NextDouble();
                        var p1 = cmd == 'q' ? current.Plus(cx1, cy1) : new(cx1, cy1);
                        var p2 = cmd == 'q' ? current.Plus(ex, ey) : new(ex, ey);
                        SubdivideQuadratic(segments, current, p1, p2);
                        current = p2;
                    } while (HasNumber());
                    break;
                }
                case 'C':
                case 'c':
                {
                    if (!hasStart) throw new ArgumentException("SVG 路径缺少起点 M。");
                    do
                    {
                        var cx1 = NextDouble();
                        var cy1 = NextDouble();
                        var cx2 = NextDouble();
                        var cy2 = NextDouble();
                        var ex = NextDouble();
                        var ey = NextDouble();
                        var p1 = cmd == 'c' ? current.Plus(cx1, cy1) : new(cx1, cy1);
                        var p2 = cmd == 'c' ? current.Plus(cx2, cy2) : new(cx2, cy2);
                        var p3 = cmd == 'c' ? current.Plus(ex, ey) : new(ex, ey);
                        SubdivideCubic(segments, current, p1, p2, p3);
                        current = p3;
                    } while (HasNumber());
                    break;
                }
                case 'Z':
                case 'z':
                {
                    closed = true;
                    if (current.DistanceTo(start) > 1e-6)
                        segments.Add(new LineSeg(current, start));
                    current = start;
                    cmd = '\0';
                    break;
                }
                default:
                    throw new ArgumentException($"不支持的二维路径命令 '{cmd}'，支持 M/L/H/V/A/Q/C/Z。");
            }
        }

        if (segments.Count == 0)
            throw new ArgumentException("二维线条不包含有效线段。");

        if (!closed && current.DistanceTo(start) <= 1e-3)
            closed = true;

        return (segments, closed);
    }

    private static void AddSvgArc(List<CurveSegment> segments, Point2D p0, Point2D p1,
        double rx, double ry, double xAxisRotationDeg, bool largeArc, bool sweep)
    {
        if (p0.DistanceTo(p1) <= 1e-6) return;
        if (rx < 1e-6 || ry < 1e-6)
        {
            segments.Add(new LineSeg(p0, p1));
            return;
        }

        // SVG 规范 F.6.5 - F.6.6 弧心参数化
        var phi = xAxisRotationDeg * Math.PI / 180.0;
        var (sinPhi, cosPhi) = Math.SinCos(phi);
        var dx2 = (p0.X - p1.X) / 2.0;
        var dy2 = (p0.Y - p1.Y) / 2.0;
        var x1p = cosPhi * dx2 + sinPhi * dy2;
        var y1p = -sinPhi * dx2 + cosPhi * dy2;

        var rxSq = rx * rx;
        var rySq = ry * ry;
        var x1pSq = x1p * x1p;
        var y1pSq = y1p * y1p;
        var lambda = x1pSq / rxSq + y1pSq / rySq;
        if (lambda > 1.0)
        {
            var scale = Math.Sqrt(lambda);
            rx *= scale;
            ry *= scale;
            rxSq = rx * rx;
            rySq = ry * ry;
        }

        var denom = rxSq * y1pSq + rySq * x1pSq;
        var num = Math.Max(0.0, rxSq * rySq - denom);
        var factor = denom < 1e-18 ? 0.0 : Math.Sqrt(num / denom) * (largeArc == sweep ? -1.0 : 1.0);
        var cxp = factor * rx * y1p / ry;
        var cyp = -factor * ry * x1p / rx;

        var cx = cosPhi * cxp - sinPhi * cyp + (p0.X + p1.X) / 2.0;
        var cy = sinPhi * cxp + cosPhi * cyp + (p0.Y + p1.Y) / 2.0;

        static double VecAngle(double ux, double uy, double vx, double vy)
        {
            var dot = ux * vx + uy * vy;
            var len = Hypot(ux, uy) * Hypot(vx, vy);
            var ang = Math.Acos(Math.Clamp(dot / len, -1.0, 1.0));
            return ux * vy - uy * vx < 0 ? -ang : ang;
        }

        var theta1 = VecAngle(1, 0, (x1p - cxp) / rx, (y1p - cyp) / ry);
        var dTheta = VecAngle((x1p - cxp) / rx, (y1p - cyp) / ry, (-x1p - cxp) / rx, (-y1p - cyp) / ry);
        if (!sweep && dTheta > 0) dTheta -= Math.Tau;
        if (sweep && dTheta < 0) dTheta += Math.Tau;

        // 圆弧直接保留精确解析圆弧段；椭圆按弦高 < 0.002 mm 细分
        if (Math.Abs(rx - ry) <= 1e-4 * Math.Max(rx, ry))
        {
            var startWorld = theta1 + phi;
            segments.Add(new ArcSeg(new(cx, cy), (rx + ry) / 2.0, startWorld, dTheta));
            return;
        }

        var steps = Math.Max(16, (int)Math.Ceiling(Math.Abs(dTheta) * Math.Max(rx, ry) / 0.5));
        var prev = p0;
        for (var i = 1; i <= steps; i++)
        {
            var t = theta1 + dTheta * i / steps;
            var px = cx + rx * cosPhi * Math.Cos(t) - ry * sinPhi * Math.Sin(t);
            var py = cy + rx * sinPhi * Math.Cos(t) + ry * cosPhi * Math.Sin(t);
            var next = i == steps ? p1 : new Point2D(px, py);
            if (next.DistanceTo(prev) > 1e-6)
            {
                segments.Add(new LineSeg(prev, next));
                prev = next;
            }
        }
    }

    private static void SubdivideQuadratic(List<CurveSegment> segments, Point2D p0, Point2D p1, Point2D p2)
    {
        var estLen = p0.DistanceTo(p1) + p1.DistanceTo(p2);
        var steps = Math.Clamp((int)Math.Ceiling(estLen / 0.5), 8, 256);
        var prev = p0;
        for (var i = 1; i <= steps; i++)
        {
            var t = (double)i / steps;
            var u = 1.0 - t;
            var next = i == steps ? p2
                : new Point2D(u * u * p0.X + 2 * u * t * p1.X + t * t * p2.X,
                              u * u * p0.Y + 2 * u * t * p1.Y + t * t * p2.Y);
            if (next.DistanceTo(prev) > 1e-6)
            {
                segments.Add(new LineSeg(prev, next));
                prev = next;
            }
        }
    }

    private static void SubdivideCubic(List<CurveSegment> segments, Point2D p0, Point2D p1, Point2D p2, Point2D p3)
    {
        var estLen = p0.DistanceTo(p1) + p1.DistanceTo(p2) + p2.DistanceTo(p3);
        var steps = Math.Clamp((int)Math.Ceiling(estLen / 0.5), 12, 256);
        var prev = p0;
        for (var i = 1; i <= steps; i++)
        {
            var t = (double)i / steps;
            var u = 1.0 - t;
            var u2 = u * u;
            var t2 = t * t;
            var next = i == steps ? p3
                : new Point2D(
                    u2 * u * p0.X + 3 * u2 * t * p1.X + 3 * u * t2 * p2.X + t2 * t * p3.X,
                    u2 * u * p0.Y + 3 * u2 * t * p1.Y + 3 * u * t2 * p2.Y + t2 * t * p3.Y);
            if (next.DistanceTo(prev) > 1e-6)
            {
                segments.Add(new LineSeg(prev, next));
                prev = next;
            }
        }
    }

    #endregion

    internal static double Hypot(double x, double y) => Math.Sqrt(x * x + y * y);
    private static double Round2(double value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
    private static double Round4(double value) => Math.Round(value, 4, MidpointRounding.AwayFromZero);
}
