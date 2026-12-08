using System.Globalization;
using static Compago.SketchEdge;
using static Compago.TransmissionChain;
using static Compago.TransmissionTimingPulley;

namespace Compago;

/// <summary>
/// 依据国家标准构建同步带（同步齿形带）：
/// 英制梯形齿（GB/T 11616-2013 / ISO 5296：MXL/XXL/XL/L/H/XH/XXH）、
/// 圆弧齿 HTD（GB/T 24619-2021 / ISO 13050 H：3M/5M/8M/14M/20M）及
/// 公制梯形齿（GB/T 13487-2025 / ISO 17396：T2.5/T5/T10/T20/AT5/AT10/AT20），
/// 支持无路径默认环形闭合带/直线开口带及按可选二维线条（折线、JSON、SVG 路径）排布。
/// </summary>
internal static class TransmissionTimingBelt
{
    internal const int DefaultTeeth = 40;
    internal const int MinBeltTeeth = 6;
    internal const int MaxBeltTeeth = 600;
    internal const string DefaultClosedMode = "auto";
    internal static readonly string[] AllowedClosedModes = ["auto", "true", "false"];

    internal sealed record TimingBeltSpec(
        ProfileSpec Profile,
        int Teeth,
        double WidthMm,
        bool Closed,
        bool HasCustomPath,
        double PitchLengthMm,
        double ActualPathLengthMm,
        double? PitchDiameterMm,
        double BackingThicknessMm,
        double MaxPitchErrorMm,
        Point2D[] ToothCenters,
        List<CurveSegment> PathSegments,
        bool PathWasFlipped);

    internal static TimingBeltSpec Resolve(string section, int? teeth = null, double? widthMm = null,
        string? path = null, string closedMode = DefaultClosedMode)
    {
        var profile = ResolveProfile(section);

        var normalizedClosed = (string.IsNullOrWhiteSpace(closedMode) ? DefaultClosedMode : closedMode.Trim()).ToLowerInvariant();
        if (!AllowedClosedModes.Contains(normalizedClosed))
            throw new ArgumentException("closed 可选 auto、true 或 false。");

        double width;
        if (widthMm is { } requestedWidth)
        {
            if (!double.IsFinite(requestedWidth) || requestedWidth < profile.MinBeltWidthMm || requestedWidth > profile.MaxBeltWidthMm)
                throw new ArgumentException(
                    $"{profile.Designation} 的带宽 width_mm 须在 {profile.MinBeltWidthMm:0.##}–{profile.MaxBeltWidthMm:0.##} mm。");
            width = Round2(requestedWidth);
        }
        else
        {
            width = profile.DefaultBeltWidthMm;
        }

        if (teeth is { } requestedTeeth && (requestedTeeth < MinBeltTeeth || requestedTeeth > MaxBeltTeeth))
            throw new ArgumentException($"同步带齿数 teeth 可选 {MinBeltTeeth}–{MaxBeltTeeth}。");

        var backingThickness = Round4(profile.BeltHeightMm - profile.BeltToothHeightMm);
        var hasCustomPath = !string.IsNullOrWhiteSpace(path);

        if (!hasCustomPath)
        {
            var isClosed = normalizedClosed != "false";
            var resolvedTeeth = teeth ?? DefaultTeeth;
            if (isClosed && resolvedTeeth < Math.Max(profile.MinTeeth, 12))
                throw new ArgumentException($"{profile.Designation} 闭环同步带齿数 teeth 须至少为 {Math.Max(profile.MinTeeth, 12)} 齿。");

            var pitchLength = Round4(resolvedTeeth * profile.PitchMm);
            double? pitchDia = isClosed ? Round4(pitchLength / Math.PI) : null;

            var centers = new Point2D[resolvedTeeth];
            if (isClosed)
            {
                var rp = pitchDia!.Value / 2.0;
                for (var i = 0; i < resolvedTeeth; i++)
                {
                    var ang = i * Math.Tau / resolvedTeeth;
                    centers[i] = new(rp * Math.Cos(ang), rp * Math.Sin(ang));
                }
            }
            else
            {
                for (var i = 0; i < resolvedTeeth; i++)
                    centers[i] = new((i + 0.5) * profile.PitchMm, 0);
            }

            return new(profile, resolvedTeeth, width, isClosed, HasCustomPath: false,
                pitchLength, pitchLength, pitchDia, backingThickness, 0.0, centers, [], false);
        }

        var (segments, implicitClosed) = ParsePath(path!);
        var customClosed = normalizedClosed switch
        {
            "true" => true,
            "false" => false,
            _ => implicitClosed,
        };

        if (customClosed && segments.Count > 0)
        {
            var startPt = segments[0].PointAt(0);
            var endPt = segments[^1].PointAt(1);
            if (startPt.DistanceTo(endPt) > 1e-4)
                segments.Add(new LineSeg(endPt, startPt));
        }

        var flipped = false;
        if (customClosed)
            (segments, flipped) = EnsureCounterClockwise(segments);

        var totalLen = segments.Sum(seg => seg.Length);
        if (totalLen < profile.PitchMm * MinBeltTeeth - 1e-4)
            throw new ArgumentException($"二维线条总长 {totalLen:0.##} mm 过短，无法布置 {profile.Designation} 同步带（至少需 {MinBeltTeeth} 齿 = {profile.PitchMm * MinBeltTeeth:0.##} mm）。");

        int resolvedPathTeeth;
        double effectivePitch;
        double pitchLengthCustom;
        double maxPitchErr;

        if (customClosed)
        {
            if (teeth is { } reqClosed)
            {
                resolvedPathTeeth = reqClosed;
                var reqLen = reqClosed * profile.PitchMm;
                if (reqLen > 2.0 * totalLen + 2.0 * profile.PitchMm || reqLen < 0.45 * totalLen - 2.0 * profile.PitchMm)
                    throw new ArgumentException($"闭环同步带 {reqClosed} 齿节线长 {reqLen:0.#} mm 与二维线条周长 {totalLen:0.#} mm 偏差过大。");
            }
            else
            {
                resolvedPathTeeth = Math.Clamp((int)Math.Round(totalLen / profile.PitchMm, MidpointRounding.AwayFromZero),
                    MinBeltTeeth, MaxBeltTeeth);
            }

            effectivePitch = totalLen / resolvedPathTeeth;
            pitchLengthCustom = Round4(resolvedPathTeeth * profile.PitchMm);
            maxPitchErr = Math.Round(Math.Abs(effectivePitch - profile.PitchMm), 6);
        }
        else
        {
            if (teeth is { } reqOpen)
            {
                if (totalLen < reqOpen * profile.PitchMm - 1e-4)
                    throw new ArgumentException($"二维线条总长 {totalLen:0.##} mm 不足以布置 {reqOpen} 齿（需 {reqOpen * profile.PitchMm:0.##} mm）。");
                resolvedPathTeeth = reqOpen;
            }
            else
            {
                resolvedPathTeeth = Math.Clamp((int)Math.Floor((totalLen + 1e-4) / profile.PitchMm),
                    1, MaxBeltTeeth);
                if (resolvedPathTeeth < MinBeltTeeth)
                    throw new ArgumentException($"二维线条总长 {totalLen:0.##} mm 仅可容纳 {resolvedPathTeeth} 齿，同步带至少需要 {MinBeltTeeth} 齿。");
            }

            effectivePitch = profile.PitchMm;
            pitchLengthCustom = Round4(resolvedPathTeeth * profile.PitchMm);
            maxPitchErr = 0.0;
        }

        var pathCenters = new Point2D[resolvedPathTeeth];
        for (var i = 0; i < resolvedPathTeeth; i++)
        {
            var s = (i + 0.5) * effectivePitch;
            pathCenters[i] = PointAtArcFraction(segments, totalLen, s / totalLen);
        }

        return new(profile, resolvedPathTeeth, width, customClosed, HasCustomPath: true,
            pitchLengthCustom, Round4(totalLen), null, backingThickness, maxPitchErr,
            pathCenters, segments, flipped);
    }

    internal static Shape Build(Geometry geometry, TimingBeltSpec spec)
    {
        if (!spec.HasCustomPath)
        {
            return spec.Closed
                ? BuildCircularBelt(geometry, spec)
                : BuildStraightOpenBelt(geometry, spec);
        }

        return BuildPathBelt(geometry, spec);
    }

    private static Shape BuildCircularBelt(Geometry geometry, TimingBeltSpec spec)
    {
        var p = spec.Profile;
        var teeth = spec.Teeth;
        var a = p.PitchDiff2aMm / 2.0;
        var rp = spec.PitchDiameterMm!.Value / 2.0;
        var rRoot = rp - a;
        var rBack = rRoot + spec.BackingThicknessMm;
        if (rRoot - p.BeltToothHeightMm <= 0.5)
            throw new ArgumentException("同步带直径过小，内齿空间不足。");

        SketchEdge[] outerBacking =
        [
            ArcAt(rBack, 0, 0, rBack),
            ArcAt(-rBack, 0, 0, -rBack),
        ];

        // 环形同步带内孔需按顺时针（CW）方向绕齿圈排列（tooth k 在 -k*step）
        var localTeeth = SampleLocalBeltToothHalfProfile(p);
        var step = Math.Tau / teeth;
        var innerPts = new List<Point2D>(teeth * (localTeeth.Count * 2 + 2));

        for (var k = 0; k < teeth; k++)
        {
            var centerAng = -k * step;
            var prevAng = centerAng + step / 2.0;
            var firstRootArcAng = centerAng + localTeeth[0].X / rp;

            AppendCircleArcPoints(innerPts, rRoot, prevAng, firstRootArcAng, cw: true);

            // 沿顺时针经过齿廓：xLocal 从 +max -> -max
            for (var j = 0; j < localTeeth.Count; j++)
            {
                var pt = localTeeth[j];
                var ang = centerAng + pt.X / rp;
                var rad = rRoot - pt.Y;
                innerPts.Add(new(rad * Math.Cos(ang), rad * Math.Sin(ang)));
            }
            for (var j = localTeeth.Count - 2; j >= 0; j--)
            {
                var pt = localTeeth[j];
                var ang = centerAng - pt.X / rp;
                var rad = rRoot - pt.Y;
                innerPts.Add(new(rad * Math.Cos(ang), rad * Math.Sin(ang)));
            }

            var nextLandMidAng = centerAng - step / 2.0;
            var lastRootAng = centerAng - localTeeth[0].X / rp;
            AppendCircleArcPoints(innerPts, rRoot, lastRootAng, nextLandMidAng, cw: true);
        }

        var innerEdges = PointsToEdges(innerPts, isOuter: false);
        return geometry.RingPlate([outerBacking, innerEdges], spec.WidthMm);
    }

    private static Shape BuildStraightOpenBelt(Geometry geometry, TimingBeltSpec spec)
    {
        var p = spec.Profile;
        var a = p.PitchDiff2aMm / 2.0;
        var yRoot = -a;
        var yBack = yRoot + spec.BackingThicknessMm;
        var localTeeth = SampleLocalBeltToothHalfProfile(p);
        var pts = new List<Point2D>(spec.Teeth * (localTeeth.Count * 2 + 2) + 4);

        // 底侧（含带齿，沿 +X 从 0 到 PitchLength）-> 右端上行 -> 顶背沿 -X 回到 (0, yBack) -> 闭合回底面（CCW）
        pts.Add(new(0, yRoot));
        for (var k = 0; k < spec.Teeth; k++)
        {
            var xc = (k + 0.5) * p.PitchMm;
            for (var j = 0; j < localTeeth.Count; j++)
                pts.Add(new(xc - localTeeth[j].X, yRoot - localTeeth[j].Y));
            for (var j = localTeeth.Count - 2; j >= 0; j--)
                pts.Add(new(xc + localTeeth[j].X, yRoot - localTeeth[j].Y));
        }
        pts.Add(new(spec.PitchLengthMm, yRoot));
        pts.Add(new(spec.PitchLengthMm, yBack));
        pts.Add(new(0, yBack));

        var loop = PointsToEdges(pts, isOuter: true);
        return geometry.RingPlate([loop], spec.WidthMm);
    }

    private static Shape BuildPathBelt(Geometry geometry, TimingBeltSpec spec)
    {
        var p = spec.Profile;
        var a = p.PitchDiff2aMm / 2.0;
        var backOffset = spec.BackingThicknessMm - a;
        var rootOffset = -a;
        var totalLen = spec.ActualPathLengthMm;
        var sampler = new PathFrameSampler(spec.PathSegments, spec.Closed, Math.Max(2.5, 1.8 * p.BeltHeightMm));
        var localTeeth = SampleLocalBeltToothHalfProfile(p);

        if (spec.Closed)
        {
            var effectivePitch = totalLen / spec.Teeth;
            var outerPts = new List<Point2D>(256);
            AppendSampledOffsetSpan(outerPts, sampler, 0, totalLen, +backOffset);
            var outerEdges = PointsToEdges(outerPts, isOuter: true);

            // 闭环内腔需按 CW（弧长 s 逆向减少）采样
            var innerPts = new List<Point2D>(spec.Teeth * (localTeeth.Count * 2 + 4));
            var toothHalfW = localTeeth[0].X;
            for (var k = spec.Teeth - 1; k >= 0; k--)
            {
                var sc = (k + 0.5) * effectivePitch;
                var landEnd = (k + 1.0) * effectivePitch;
                var toothEnd = sc + toothHalfW;
                if (landEnd > toothEnd + 1e-4)
                    AppendSampledOffsetSpan(innerPts, sampler, landEnd, toothEnd, rootOffset);

                // 从右侧 (+X) 扫向齿顶再回左侧 (-X)
                for (var j = 0; j < localTeeth.Count; j++)
                {
                    var s = WrapArc(sc + localTeeth[j].X, totalLen);
                    innerPts.Add(sampler.OffsetPointAt(s, rootOffset - localTeeth[j].Y));
                }
                for (var j = localTeeth.Count - 2; j >= 0; j--)
                {
                    var s = WrapArc(sc - localTeeth[j].X, totalLen);
                    innerPts.Add(sampler.OffsetPointAt(s, rootOffset - localTeeth[j].Y));
                }

                var toothStart = sc - toothHalfW;
                var landStart = k * effectivePitch;
                if (toothStart > landStart + 1e-4)
                    AppendSampledOffsetSpan(innerPts, sampler, toothStart, landStart, rootOffset);
            }

            var innerEdges = PointsToEdges(innerPts, isOuter: false);
            return geometry.RingPlate([outerEdges, innerEdges], spec.WidthMm);
        }
        else
        {
            var usedLength = spec.Teeth * p.PitchMm;
            var pts = new List<Point2D>(spec.Teeth * (localTeeth.Count * 2 + 4) + 128);
            var toothHalfW = localTeeth[0].X;

            // 先沿齿侧从 0 -> usedLength，再沿带背从 usedLength -> 0（CCW 单闭合环）
            for (var k = 0; k < spec.Teeth; k++)
            {
                var landStart = k * p.PitchMm;
                var sc = (k + 0.5) * p.PitchMm;
                var toothStart = sc - toothHalfW;
                if (toothStart > landStart + 1e-4)
                    AppendSampledOffsetSpan(pts, sampler, landStart, toothStart, rootOffset);

                for (var j = 0; j < localTeeth.Count; j++)
                {
                    var s = Math.Clamp(sc - localTeeth[j].X, 0.0, totalLen);
                    pts.Add(sampler.OffsetPointAt(s, rootOffset - localTeeth[j].Y));
                }
                for (var j = localTeeth.Count - 2; j >= 0; j--)
                {
                    var s = Math.Clamp(sc + localTeeth[j].X, 0.0, totalLen);
                    pts.Add(sampler.OffsetPointAt(s, rootOffset - localTeeth[j].Y));
                }

                var toothEnd = sc + toothHalfW;
                var landEnd = (k + 1.0) * p.PitchMm;
                if (landEnd > toothEnd + 1e-4)
                    AppendSampledOffsetSpan(pts, sampler, toothEnd, landEnd, rootOffset);
            }

            AppendSampledOffsetSpan(pts, sampler, usedLength, 0.0, +backOffset);
            var loop = PointsToEdges(pts, isOuter: true);
            return geometry.RingPlate([loop], spec.WidthMm);
        }
    }

    /// <summary>
    /// 返回半个带齿轮廓点列：X 从齿根半宽向右收拢至 0（齿顶中心），Y 从 0（带齿根线）增至 BeltToothHeightMm（齿顶）。
    /// </summary>
    private static List<Point2D> SampleLocalBeltToothHalfProfile(ProfileSpec p)
    {
        var pts = new List<Point2D>(14);
        var ht = p.BeltToothHeightMm;

        if (p.Kind == ProfileKind.CurvilinearHtd)
        {
            var beta = p.BeltToothHalfAngleDeg * Math.PI / 180.0;
            var (sinB, cosB) = Math.SinCos(beta);
            var rootR = p.BeltRootRadiusMm;
            var tipR = Math.Min(p.BeltTipRadiusMm, ht * 0.90);

            var dyTipArc = tipR * (1.0 - sinB);
            var dyRootArc = rootR * (1.0 - sinB);
            var totalArcY = dyTipArc + dyRootArc;
            if (totalArcY > ht * 0.92)
            {
                var scale = ht * 0.90 / totalArcY;
                tipR *= scale;
                rootR *= scale;
                dyTipArc = tipR * (1.0 - sinB);
                dyRootArc = rootR * (1.0 - sinB);
            }

            var dyFlank = ht - dyTipArc - dyRootArc;
            var xTipTan = tipR * cosB;
            var xBotTan = xTipTan + dyFlank * Math.Tan(beta);
            var xRoot = xBotTan + rootR * cosB;

            // 齿根过渡圆弧：(xRoot, 0) -> (xBotTan, dyRootArc)
            const int arcSamples = 5;
            var rootArcCx = xRoot;
            var rootArcCy = rootR;
            for (var i = 0; i <= arcSamples; i++)
            {
                var theta = -Math.PI / 2.0 - (Math.PI / 2.0 - beta) * i / arcSamples;
                pts.Add(new(rootArcCx + rootR * Math.Cos(theta), rootArcCy + rootR * Math.Sin(theta)));
            }

            // 齿顶圆弧：(xTipTan, ht - dyTipArc) -> (0, ht)
            var tipArcCx = 0.0;
            var tipArcCy = ht - tipR;
            for (var i = 0; i <= arcSamples; i++)
            {
                var theta = beta + (Math.PI / 2.0 - beta) * i / arcSamples;
                pts.Add(new(tipArcCx + tipR * Math.Cos(theta), tipArcCy + tipR * Math.Sin(theta)));
            }
            return pts;
        }

        // 梯形齿：GB/T 11616-2013 & GB/T 13487-2025 / ISO 17396
        var halfAngle = p.BeltToothHalfAngleDeg * Math.PI / 180.0;
        var kTan = Math.Tan(Math.PI / 4.0 - halfAngle / 2.0);
        var tanH = Math.Tan(halfAngle);
        var halfRootW = p.BeltToothRootWidthMm / 2.0;
        var halfTipW = Math.Max(0.15, halfRootW - ht * tanH);

        var r1 = Math.Min(p.BeltRootRadiusMm, Math.Min(0.42 * (p.PitchMm / 2.0 - halfRootW) / kTan, 0.35 * ht));
        var r2 = Math.Min(p.BeltTipRadiusMm, Math.Min(0.45 * halfTipW / kTan, 0.35 * ht));

        var dx1 = r1 * kTan;
        var dx2 = r2 * kTan;
        const int trapSamples = 4;

        // 齿根圆角 r1：中心在 (halfRootW + dx1, r1)，角从 -π/2 到 -(π/2 + π/2 - halfAngle)
        var c1x = halfRootW + dx1;
        var c1y = r1;
        for (var i = 0; i <= trapSamples; i++)
        {
            var theta = -Math.PI / 2.0 - (Math.PI / 2.0 - halfAngle) * i / trapSamples;
            pts.Add(new(c1x + r1 * Math.Cos(theta), c1y + r1 * Math.Sin(theta)));
        }

        // 齿顶圆角 r2：中心在 (halfTipW - dx2, ht - r2)，角从 halfAngle 到 π/2
        var c2x = halfTipW - dx2;
        var c2y = ht - r2;
        for (var i = 0; i <= trapSamples; i++)
        {
            var theta = halfAngle + (Math.PI / 2.0 - halfAngle) * i / trapSamples;
            pts.Add(new(c2x + r2 * Math.Cos(theta), c2y + r2 * Math.Sin(theta)));
        }

        // 齿顶中心平面 (0, ht)
        if (c2x > 1e-4)
            pts.Add(new(0, ht));

        return pts;
    }

    private static void AppendCircleArcPoints(List<Point2D> pts, double radius, double startAng, double endAng, bool cw)
    {
        var delta = endAng - startAng;
        if (cw)
        {
            while (delta > 0) delta -= Math.Tau;
            while (delta <= -Math.Tau) delta += Math.Tau;
        }
        else
        {
            while (delta < 0) delta += Math.Tau;
            while (delta >= Math.Tau) delta -= Math.Tau;
        }

        var arcLen = Math.Abs(delta) * radius;
        var steps = Math.Max(1, (int)Math.Ceiling(arcLen / 0.6));
        for (var i = 0; i <= steps; i++)
        {
            var ang = startAng + delta * i / steps;
            pts.Add(new(radius * Math.Cos(ang), radius * Math.Sin(ang)));
        }
    }

    private static void AppendSampledOffsetSpan(List<Point2D> pts, PathFrameSampler sampler,
        double sStart, double sEnd, double signedOffset)
    {
        var span = Math.Abs(sEnd - sStart);
        if (span < 1e-6)
            return;

        var breakpoints = sampler.InternalBreaksBetween(sStart, sEnd);
        var anchors = new List<double>(breakpoints.Count + 2) { sStart };
        anchors.AddRange(breakpoints);
        anchors.Add(sEnd);

        for (var i = 0; i < anchors.Count - 1; i++)
        {
            var a = anchors[i];
            var b = anchors[i + 1];
            var len = Math.Abs(b - a);
            if (len < 1e-6) continue;

            var maxStep = sampler.IsCurvedAt((a + b) * 0.5) ? 0.5 : Math.Max(1.0, len / 4.0);
            var steps = Math.Max(1, (int)Math.Ceiling(len / maxStep));
            for (var k = i == 0 ? 0 : 1; k <= steps; k++)
            {
                var s = a + (b - a) * k / steps;
                pts.Add(sampler.OffsetPointAt(s, signedOffset));
            }
        }
    }

    private sealed class PathFrameSampler
    {
        private readonly IReadOnlyList<CurveSegment> _segments;
        private readonly double[] _cumStart;
        private readonly double _totalLen;
        private readonly bool _closed;
        private readonly double _cornerBlendMm;
        private readonly bool[] _sharpJoint;

        internal PathFrameSampler(IReadOnlyList<CurveSegment> segments, bool closed, double cornerBlendMm)
        {
            _segments = segments;
            _closed = closed;
            _cornerBlendMm = cornerBlendMm;
            _cumStart = new double[segments.Count + 1];
            for (var i = 0; i < segments.Count; i++)
                _cumStart[i + 1] = _cumStart[i] + segments[i].Length;
            _totalLen = _cumStart[^1];

            _sharpJoint = new bool[segments.Count];
            for (var i = 0; i < segments.Count; i++)
            {
                if (!closed && i == 0) continue;
                var prev = segments[(i - 1 + segments.Count) % segments.Count];
                var curr = segments[i];
                var tPrev = SegmentTangent(prev, 1.0);
                var tCurr = SegmentTangent(curr, 0.0);
                var dot = Math.Clamp(tPrev.X * tCurr.X + tPrev.Y * tCurr.Y, -1.0, 1.0);
                _sharpJoint[i] = dot < Math.Cos(3.0 * Math.PI / 180.0);
            }
        }

        internal bool IsCurvedAt(double s)
        {
            var (idx, _) = Locate(s);
            return _segments[idx] is ArcSeg || _sharpJoint[idx] || _sharpJoint[(idx + 1) % _segments.Count];
        }

        internal List<double> InternalBreaksBetween(double sA, double sB)
        {
            var lo = Math.Min(sA, sB);
            var hi = Math.Max(sA, sB);
            var list = new List<double>();
            for (var i = 1; i < _segments.Count; i++)
            {
                var s = _cumStart[i];
                if (s > lo + 1e-5 && s < hi - 1e-5)
                    list.Add(s);
            }
            if (sB < sA)
                list.Reverse();
            return list;
        }

        internal Point2D OffsetPointAt(double s, double backingSignedOffset)
        {
            s = _closed ? WrapArc(s, _totalLen) : Math.Clamp(s, 0.0, _totalLen);
            var (idx, t) = Locate(s);
            var basePt = _segments[idx].PointAt(t);
            var tangent = SegmentTangent(_segments[idx], t);
            var norm = BackingNormal(tangent, _closed);

            // 若邻近锐角折点，对法向做平滑过渡以避免多边形偏置自交
            var localOffset = s - _cumStart[idx];
            var segLen = _segments[idx].Length;
            var remEnd = segLen - localOffset;

            if (_sharpJoint[idx])
            {
                var blend = Math.Min(_cornerBlendMm, Math.Min(segLen * 0.42,
                    _segments[(idx - 1 + _segments.Count) % _segments.Count].Length * 0.42));
                if (localOffset < blend && blend > 1e-4)
                {
                    var prev = _segments[(idx - 1 + _segments.Count) % _segments.Count];
                    var nPrev = BackingNormal(SegmentTangent(prev, 1.0), _closed);
                    var alpha = 0.5 + 0.5 * (localOffset / blend);
                    norm = BlendNormals(nPrev, norm, alpha);
                }
            }

            var nextIdx = (idx + 1) % _segments.Count;
            if ((_closed || nextIdx != 0) && _sharpJoint[nextIdx])
            {
                var blend = Math.Min(_cornerBlendMm, Math.Min(segLen * 0.42, _segments[nextIdx].Length * 0.42));
                if (remEnd < blend && blend > 1e-4)
                {
                    var next = _segments[nextIdx];
                    var nNext = BackingNormal(SegmentTangent(next, 0.0), _closed);
                    var alpha = 0.5 * (1.0 - remEnd / blend);
                    norm = BlendNormals(norm, nNext, alpha);
                }
            }

            return new(basePt.X + backingSignedOffset * norm.X, basePt.Y + backingSignedOffset * norm.Y);
        }

        private (int Index, double T) Locate(double s)
        {
            for (var i = 0; i < _segments.Count; i++)
            {
                if (s <= _cumStart[i + 1] + 1e-9 || i == _segments.Count - 1)
                {
                    var len = _segments[i].Length;
                    var t = len < 1e-12 ? 0.0 : Math.Clamp((s - _cumStart[i]) / len, 0.0, 1.0);
                    return (i, t);
                }
            }
            return (_segments.Count - 1, 1.0);
        }
    }

    private static (List<CurveSegment> Segments, bool Flipped) EnsureCounterClockwise(List<CurveSegment> segments)
    {
        var poly = new List<Point2D>(segments.Count * 8);
        foreach (var seg in segments)
        {
            var steps = seg is ArcSeg arc ? Math.Max(8, (int)Math.Ceiling(Math.Abs(arc.SweepAngle) * 12.0 / Math.PI)) : 1;
            for (var i = 0; i < steps; i++)
                poly.Add(seg.PointAt((double)i / steps));
        }

        var area2 = SignedArea2(poly);
        if (area2 >= 0)
            return (segments, false);

        var rev = new List<CurveSegment>(segments.Count);
        for (var i = segments.Count - 1; i >= 0; i--)
        {
            rev.Add(segments[i] switch
            {
                LineSeg l => new LineSeg(l.B, l.A),
                ArcSeg arc => new ArcSeg(arc.Center, arc.Radius, arc.StartAngle + arc.SweepAngle, -arc.SweepAngle),
                var other => other,
            });
        }
        return (rev, true);
    }

    private static Point2D SegmentTangent(CurveSegment seg, double t)
    {
        if (seg is LineSeg line)
        {
            var len = Math.Max(1e-12, line.Length);
            return new((line.B.X - line.A.X) / len, (line.B.Y - line.A.Y) / len);
        }
        if (seg is ArcSeg arc)
        {
            var ang = arc.StartAngle + arc.SweepAngle * t;
            var dir = arc.SweepAngle >= 0 ? 1.0 : -1.0;
            return new(-dir * Math.Sin(ang), dir * Math.Cos(ang));
        }
        return new(1, 0);
    }

    private static Point2D BackingNormal(Point2D tangent, bool closedCcw) =>
        closedCcw ? new(tangent.Y, -tangent.X) : new(-tangent.Y, tangent.X);

    private static Point2D BlendNormals(Point2D n0, Point2D n1, double alpha)
    {
        var bx = n0.X * (1.0 - alpha) + n1.X * alpha;
        var by = n0.Y * (1.0 - alpha) + n1.Y * alpha;
        var len = Hypot(bx, by);
        return len > 1e-9 ? new(bx / len, by / len) : n0;
    }

    private static SketchEdge[] PointsToEdges(List<Point2D> rawPoints, bool isOuter)
    {
        var pts = new List<Point2D>(rawPoints.Count);
        foreach (var pt in rawPoints)
        {
            if (pts.Count == 0 || pt.DistanceTo(pts[^1]) > 1e-4)
                pts.Add(pt);
        }
        while (pts.Count > 2 && pts[^1].DistanceTo(pts[0]) <= 1e-4)
            pts.RemoveAt(pts.Count - 1);

        if (pts.Count < 3)
            throw new InvalidOperationException("同步带截面闭合轮廓有效顶点数不足。");

        var area2 = SignedArea2(pts);
        if ((isOuter && area2 < 0) || (!isOuter && area2 > 0))
            pts.Reverse();

        var edges = new SketchEdge[pts.Count];
        for (var i = 0; i < pts.Count; i++)
            edges[i] = LineAt(pts[i].X, pts[i].Y);
        return edges;
    }

    private static double SignedArea2(IReadOnlyList<Point2D> pts)
    {
        double area2 = 0;
        for (var i = 0; i < pts.Count; i++)
        {
            var a = pts[i];
            var b = pts[(i + 1) % pts.Count];
            area2 += a.X * b.Y - b.X * a.Y;
        }
        return area2;
    }

    private static double WrapArc(double s, double totalLen)
    {
        var m = s % totalLen;
        return m < 0 ? m + totalLen : m;
    }

    private static double Round2(double value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
    private static double Round4(double value) => Math.Round(value, 4, MidpointRounding.AwayFromZero);
}
