using System.Globalization;
using static Compago.SketchEdge;

namespace Compago;

/// <summary>
/// 依据 GB/T 1243-2006（ISO 606）与三圆弧一直线齿形构建传动用短节距精密滚子链链轮，
/// 支持单/双/三排、A/B/C 三种轮毂结构及可选 GB/T 1095 平键键槽。
/// </summary>
internal static class TransmissionSprocket
{
    internal const int MinTeeth = 9;
    internal const int MaxTeeth = 120;
    internal const int MinStrands = 1;
    internal const int MaxStrands = 3;
    internal const string DefaultHubType = "a";

    internal sealed record ChainSpec(
        string Designation,
        string Series,
        double PitchMm,
        double RollerDiameterMm,
        double InnerWidthMm,
        double TransversePitchMm,
        double InnerPlateHeightMm);

    internal sealed record KeywaySpec(double WidthMm, double HubDepthMm);

    internal sealed record SprocketSpec(
        ChainSpec Chain,
        int Teeth,
        int Strands,
        string HubType,
        double PitchDiameterMm,
        double RootDiameterMm,
        double SeatingDiameterMm,
        double TipDiameterMm,
        double MaxShroudDiameterMm,
        double ToothWidthMm,
        double OverallToothWidthMm,
        double ChamferRadiusMm,
        double ChamferWidthMm,
        double HubDiameterMm,
        double OverallLengthMm,
        double BoreDiameterMm,
        double BoreChamferMm,
        double HubChamferMm,
        KeywaySpec? Keyway)
    {
        internal string ProductName =>
            FormattableString.Invariant($"Sprocket-{Chain.Designation}-z{Teeth}-s{Strands}-{HubType.ToUpperInvariant()}");
    }

    // GB/T 1243-2006 / ISO 606 常用 A、B 系列滚子链基本尺寸（mm）
    internal static readonly ChainSpec[] Catalog =
    [
        new("04B", "B", 6.000, 4.00, 2.80, 5.50, 5.00),
        new("05B", "B", 8.000, 5.00, 3.00, 5.64, 7.11),
        new("06B", "B", 9.525, 6.35, 5.72, 10.24, 8.20),
        new("08B", "B", 12.700, 8.51, 7.75, 13.92, 11.80),
        new("10B", "B", 15.875, 10.16, 9.65, 16.59, 14.70),
        new("12B", "B", 19.050, 12.07, 11.68, 19.46, 16.00),
        new("16B", "B", 25.400, 15.88, 17.02, 31.88, 21.00),
        new("20B", "B", 31.750, 19.05, 19.56, 36.45, 26.40),
        new("24B", "B", 38.100, 25.40, 25.40, 48.36, 33.40),
        new("08A", "A", 12.700, 7.92, 7.85, 14.38, 12.00),
        new("10A", "A", 15.875, 10.16, 9.40, 18.11, 15.09),
        new("12A", "A", 19.050, 11.91, 12.57, 22.78, 18.00),
        new("16A", "A", 25.400, 15.88, 15.75, 29.29, 24.00),
        new("20A", "A", 31.750, 19.05, 18.90, 35.76, 30.00),
        new("24A", "A", 38.100, 22.23, 25.22, 45.44, 35.70),
    ];

    internal static readonly string[] AllowedChains = Catalog.Select(item => item.Designation).ToArray();
    internal static readonly string[] AllowedHubTypes = ["a", "b", "c"];

    // GB/T 1095-2003 平键键槽剖面尺寸：(适用最大轴径, 键宽 b, 轮毂槽深 t2)
    internal static readonly (double MaxDiameterMm, double WidthMm, double HubDepthMm)[] KeywayTable =
    [
        (8, 2, 1.0),
        (10, 3, 1.4),
        (12, 4, 1.8),
        (17, 5, 2.3),
        (22, 6, 2.8),
        (30, 8, 3.3),
        (38, 10, 3.3),
        (44, 12, 3.3),
        (50, 14, 3.8),
        (58, 16, 4.3),
        (65, 18, 4.4),
        (75, 20, 4.9),
        (85, 22, 5.4),
        (95, 25, 5.4),
        (110, 28, 6.4),
        (130, 32, 7.4),
        (150, 36, 8.4),
        (170, 40, 9.4),
        (200, 45, 10.4),
    ];

    internal static readonly double[] PreferredBoresMm =
    [
        4, 5, 6, 8, 10, 12, 14, 15, 16, 18, 20, 22, 25, 28, 30, 32, 35, 40, 45, 50, 55, 60, 65, 70, 75, 80, 90, 100
    ];

    internal static double PickPreferredBore(double targetMaxMm)
    {
        var bore = PreferredBoresMm.LastOrDefault(candidate => candidate <= targetMaxMm);
        return bore > 0 ? bore : Math.Max(3.0, Math.Floor(targetMaxMm));
    }

    internal static KeywaySpec? ResolveKeyway(double boreMm, bool keyway)
    {
        if (!keyway)
            return null;
        if (boreMm is < 6 or > 200)
            throw new ArgumentException($"keyway=true 时 bore_mm 须在 6–200 mm（GB/T 1095），当前为 {boreMm:0.##} mm。");
        var row = KeywayTable.First(entry => boreMm <= entry.MaxDiameterMm);
        return new(row.WidthMm, row.HubDepthMm);
    }

    internal static SprocketSpec Resolve(string chain, int teeth, int strands = 1, string hubType = DefaultHubType,
        double? boreMm = null, bool keyway = false)
    {
        var normalizedChain = chain.Trim().ToUpperInvariant();
        var chainSpec = Catalog.FirstOrDefault(item => item.Designation == normalizedChain)
            ?? throw new ArgumentException($"chain 可选 {string.Join("、", AllowedChains)}。");

        if (teeth is < MinTeeth or > MaxTeeth)
            throw new ArgumentException($"teeth 可选 {MinTeeth}–{MaxTeeth}。");
        if (strands is < MinStrands or > MaxStrands)
            throw new ArgumentException($"strands 可选 {MinStrands}–{MaxStrands}。");

        var normalizedHub = hubType.Trim().ToLowerInvariant();
        if (normalizedHub is not ("a" or "b" or "c"))
            throw new ArgumentException("hub_type 可选 a（平板式）、b（单侧凸台）或 c（双侧对称凸台）。");

        var phi = Math.PI / teeth;
        var p = chainSpec.PitchMm;
        var d1 = chainSpec.RollerDiameterMm;
        var b1 = chainSpec.InnerWidthMm;

        var pitchDiameter = p / Math.Sin(phi);
        var rootDiameter = pitchDiameter - d1;
        var seatingRadius = 0.5025 * d1 + 0.05;
        var seatingDiameter = pitchDiameter - 2 * seatingRadius;
        var tipDiameter = p * (0.54 + 1.0 / Math.Tan(phi));
        var maxShroudDiameter = Math.Min(rootDiameter - 0.2, p / Math.Tan(phi) - 1.04 * chainSpec.InnerPlateHeightMm - 0.76);

        var widthFactor = p <= 12.7001
            ? (strands == 1 ? 0.93 : 0.91)
            : (strands == 1 ? 0.95 : 0.93);
        var toothWidth = Round2(widthFactor * b1);
        var overallToothWidth = Round2((strands - 1) * chainSpec.TransversePitchMm + toothWidth);
        var chamferRadius = p;
        var chamferWidth = Round2(0.13 * p);

        var minWall = Math.Max(1.8, 0.2 * d1);
        var outerBoundary = normalizedHub == "a" ? Math.Min(seatingDiameter, rootDiameter) : maxShroudDiameter;

        double bore;
        if (boreMm is { } requestedBore)
        {
            if (!double.IsFinite(requestedBore) || requestedBore <= 0)
                throw new ArgumentException("bore_mm 必须是有限正数。");
            bore = requestedBore;
        }
        else
        {
            bore = PickPreferredBore(0.45 * outerBoundary);
        }

        var keywaySpec = ResolveKeyway(bore, keyway);

        var requiredRadius = bore / 2.0 + (keywaySpec?.HubDepthMm ?? 0) + minWall;
        var maxAllowedBore = outerBoundary - 2 * ((keywaySpec?.HubDepthMm ?? 0) + minWall);
        if (2 * requiredRadius > outerBoundary + 1e-6)
        {
            var hint = maxAllowedBore >= 3
                ? $"当前最大允许 bore_mm 约为 {Math.Floor(maxAllowedBore * 10) / 10:0.#} mm。"
                : "当前齿数与链号空间不足以开设所选轴孔或键槽。";
            throw new ArgumentException($"bore_mm={bore:0.##} 超出链轮最小壁厚限制。{hint}");
        }

        double hubDiameter;
        double overallLength;
        if (normalizedHub == "a")
        {
            hubDiameter = 0;
            overallLength = overallToothWidth;
        }
        else
        {
            hubDiameter = Round2(Math.Min(maxShroudDiameter, Math.Max(2 * requiredRadius + 1.0, 0.78 * maxShroudDiameter)));
            if (normalizedHub == "b")
            {
                var extension = RoundHalf(Math.Max(0.8 * p, 0.85 * bore));
                overallLength = Round2(overallToothWidth + extension);
            }
            else
            {
                var sideExtension = RoundHalf(Math.Max(0.5 * p, 0.55 * bore));
                overallLength = Round2(overallToothWidth + 2 * sideExtension);
            }
        }

        var boreWallMm = ((normalizedHub == "a" ? outerBoundary : hubDiameter) - bore) / 2.0;
        var boreChamfer = ClampChamfer(StandardChamferMm(bore), boreWallMm * 0.38, overallLength * 0.25);
        var hubChamfer = normalizedHub == "a"
            ? 0.0
            : ClampChamfer(StandardChamferMm(hubDiameter), (hubDiameter - bore) * 0.22,
                (normalizedHub == "b" ? overallLength - overallToothWidth : (overallLength - overallToothWidth) / 2.0) * 0.40);

        return new(chainSpec, teeth, strands, normalizedHub,
            Round4(pitchDiameter), Round4(rootDiameter), Round4(seatingDiameter), Round4(tipDiameter),
            Round4(maxShroudDiameter), toothWidth, overallToothWidth, chamferRadius, chamferWidth,
            hubDiameter, overallLength, Round4(bore), boreChamfer, hubChamfer, keywaySpec);
    }

    // GB/T 6403.4-2008 45° 零件倒角优先系列
    internal static double StandardChamferMm(double diameterMm) => diameterMm switch
    {
        <= 6.0 => 0.5,
        <= 18.0 => 1.0,
        <= 30.0 => 1.5,
        <= 50.0 => 2.0,
        <= 80.0 => 2.5,
        _ => 3.0,
    };

    internal static double ClampChamfer(double nominal, double maxRadial, double maxAxial)
    {
        var limited = Math.Min(nominal, Math.Min(maxRadial, maxAxial));
        var rounded = Math.Round(limited, 1, MidpointRounding.AwayFromZero);
        return rounded >= 0.2 ? rounded : 0.0;
    }

    internal static Shape CutChamferedHole(Geometry geometry, Shape body, double diameterMm, double zStart, double lengthMm,
        double bottomChamferMm, double topChamferMm, double x = 0, double y = 0)
    {
        var tool = geometry.Cylinder(diameterMm, zStart - 1.0, lengthMm + 2.0, x, y);
        var r = diameterMm / 2.0;
        if (bottomChamferMm > 0)
        {
            var cone = geometry.Frustum(r + bottomChamferMm + 0.5, r, bottomChamferMm + 0.5, zStart - 0.5);
            if (x != 0 || y != 0)
                cone = geometry.Reorient(cone, 0, 0, 1, 0, x: x, y: y);
            tool = geometry.Fuse(tool, cone);
        }
        if (topChamferMm > 0)
        {
            var cone = geometry.Frustum(r, r + topChamferMm + 0.5, topChamferMm + 0.5, zStart + lengthMm - topChamferMm);
            if (x != 0 || y != 0)
                cone = geometry.Reorient(cone, 0, 0, 1, 0, x: x, y: y);
            tool = geometry.Fuse(tool, cone);
        }
        return geometry.Cut(body, tool);
    }

    internal static Shape Build(Geometry geometry, SprocketSpec spec)
    {
        var outline = ToothProfileOutline(spec.Chain.PitchMm, spec.Chain.RollerDiameterMm, spec.Teeth, spec.TipDiameterMm);
        var strandPlate = BuildChamferedStrandPlate(geometry, outline, spec.ToothWidthMm,
            spec.TipDiameterMm, spec.ChamferRadiusMm, spec.ChamferWidthMm);

        var toothStartZ = spec.HubType == "c" ? (spec.OverallLengthMm - spec.OverallToothWidthMm) / 2.0 : 0.0;
        var body = geometry.Reorient(strandPlate, 0, 0, 1, 0, z: toothStartZ);
        for (var strand = 1; strand < spec.Strands; strand++)
        {
            var next = geometry.Reorient(strandPlate, 0, 0, 1, 0,
                z: toothStartZ + strand * spec.Chain.TransversePitchMm);
            body = geometry.Fuse(body, next);
        }

        if (spec.Strands > 1)
        {
            var spacer = geometry.Cylinder(spec.MaxShroudDiameterMm, toothStartZ, spec.OverallToothWidthMm);
            body = geometry.Fuse(body, spacer);
        }

        if (spec.HubType is "b" or "c")
        {
            var hc = spec.HubChamferMm;
            var hr = spec.HubDiameterMm / 2.0;
            var bottomC = spec.HubType == "c" ? hc : 0.0;
            var hub = geometry.Cylinder(spec.HubDiameterMm, bottomC, spec.OverallLengthMm - bottomC - hc);
            if (bottomC > 0)
                hub = geometry.Fuse(hub, geometry.Frustum(hr - bottomC, hr, bottomC, 0));
            if (hc > 0)
                hub = geometry.Fuse(hub, geometry.Frustum(hr, hr - hc, hc, spec.OverallLengthMm - hc));
            body = geometry.Fuse(body, hub);
        }

        body = CutChamferedHole(geometry, body, spec.BoreDiameterMm, 0, spec.OverallLengthMm,
            spec.BoreChamferMm, spec.BoreChamferMm);

        if (spec.Keyway is { } keyway)
        {
            var topY = spec.BoreDiameterMm / 2.0 + keyway.HubDepthMm;
            var keywayTool = geometry.Box(-keyway.WidthMm / 2.0, 0, -1, keyway.WidthMm, topY, spec.OverallLengthMm + 2);
            body = geometry.Cut(body, keywayTool);
        }

        return geometry.UnifyFaces(body);
    }

    /// <summary>
    /// 按 GB/T 1243 / GB 1244 三圆弧一直线齿形构造完整链轮外轮廓（CCW）。
    /// </summary>
    internal static SketchEdge[] ToothProfileOutline(double pitchMm, double rollerDiameterMm, int teeth, double tipDiameterMm)
    {
        var phi = Math.PI / teeth;
        var pitchRadius = pitchMm / (2.0 * Math.Sin(phi));
        var tipRadius = tipDiameterMm / 2.0;

        var r1 = 0.5025 * rollerDiameterMm + 0.05;
        var r2 = 1.3025 * rollerDiameterMm + 0.05;
        var alphaHalf = (55.0 - 60.0 / teeth) * Math.PI / 180.0;
        var beta = (18.0 - 56.0 / teeth) * Math.PI / 180.0;
        var gammaHalf = (17.0 - 64.0 / teeth) * Math.PI / 180.0;
        var r3 = rollerDiameterMm * (1.3 * Math.Cos(gammaHalf) + 0.8 * Math.Cos(beta) - 1.3025) - 0.05;

        // 局部坐标系：以当前齿槽中心线为 +X，齿根底部点 a 在 (R - r1, 0)
        var (sinA, cosA) = Math.SinCos(alphaHalf);
        var o2x = pitchRadius + 0.8 * rollerDiameterMm * cosA;
        var o2y = -0.8 * rollerDiameterMm * sinA;

        var angleB = Math.PI / 2.0 + phi + gammaHalf;
        var (sinB, cosB) = Math.SinCos(angleB);
        var aPrime = (X: pitchRadius - r1 * cosA, Y: r1 * sinA);
        var b = (X: o2x + r2 * cosB, Y: o2y + r2 * sinB);

        var (sinPhi, cosPhi) = Math.SinCos(phi);
        var o3x = pitchRadius - 1.3 * rollerDiameterMm * sinPhi;
        var o3y = 1.3 * rollerDiameterMm * cosPhi;
        var c = (X: o3x - r3 * cosB, Y: o3y - r3 * sinB);

        // 确定齿顶圆弧段 cd 终点：优先在齿顶圆 Ra 截断，极小齿数若未及 Ra 则截于齿中心线 phi
        var distO3 = Math.Sqrt(o3x * o3x + o3y * o3y);
        var angO3 = Math.Atan2(o3y, o3x);
        var angC = Math.Atan2(c.Y - o3y, c.X - o3x);

        (double X, double Y) tipJoin;
        bool hasAddendumArc = false;
        if (distO3 + r3 > tipRadius + 1e-6 && Math.Abs(distO3 - r3) < tipRadius - 1e-6)
        {
            var cosPsi = Math.Clamp((distO3 * distO3 + tipRadius * tipRadius - r3 * r3) / (2.0 * distO3 * tipRadius), -1.0, 1.0);
            var angD = angO3 - Math.Acos(cosPsi);
            if (angD < phi - 1e-5)
            {
                tipJoin = (tipRadius * Math.Cos(angD), tipRadius * Math.Sin(angD));
                hasAddendumArc = true;
            }
            else
            {
                tipJoin = IntersectCircleWithCenterline(o3x, o3y, r3, phi);
            }
        }
        else
        {
            tipJoin = IntersectCircleWithCenterline(o3x, o3y, r3, phi);
        }

        var angJoin = Math.Atan2(tipJoin.Y - o3y, tipJoin.X - o3x);
        var arc2MidAngle = (Math.PI - alphaHalf + angleB) / 2.0;
        var arc3Delta = UnwrapPositive(angJoin - angC);
        var arc3MidAngle = angC + arc3Delta / 2.0;

        var edges = new List<SketchEdge>(teeth * 9);
        var step = Math.Tau / teeth;
        for (var k = 0; k < teeth; k++)
        {
            var baseAngle = k * step;
            var nextAngle = (k + 1) * step;

            // 上半齿槽 (CCW): a -> a' -> b -> c -> tipJoin
            var pA = Rotate(pitchRadius - r1, 0, baseAngle);
            var m1 = Rotate(pitchRadius - r1 * Math.Cos(alphaHalf / 2.0), r1 * Math.Sin(alphaHalf / 2.0), baseAngle);
            var pAPrime = Rotate(aPrime.X, aPrime.Y, baseAngle);
            var m2 = Rotate(o2x + r2 * Math.Cos(arc2MidAngle), o2y + r2 * Math.Sin(arc2MidAngle), baseAngle);
            var pB = Rotate(b.X, b.Y, baseAngle);
            var pC = Rotate(c.X, c.Y, baseAngle);
            var m3 = Rotate(o3x + r3 * Math.Cos(arc3MidAngle), o3y + r3 * Math.Sin(arc3MidAngle), baseAngle);

            edges.Add(ArcAt(pA.X, pA.Y, m1.X, m1.Y));
            edges.Add(ArcAt(pAPrime.X, pAPrime.Y, m2.X, m2.Y));
            edges.Add(LineAt(pB.X, pB.Y));
            edges.Add(ArcAt(pC.X, pC.Y, m3.X, m3.Y));

            if (hasAddendumArc)
            {
                var dUp = Rotate(tipJoin.X, tipJoin.Y, baseAngle);
                (double X, double Y) midTip = (tipRadius * Math.Cos(baseAngle + phi), tipRadius * Math.Sin(baseAngle + phi));
                edges.Add(ArcAt(dUp.X, dUp.Y, midTip.X, midTip.Y));
            }

            // 下一齿槽的镜像下半段 (CCW): tipJoin' -> c' -> b' -> a'' -> a(next)
            var dDown = Rotate(tipJoin.X, -tipJoin.Y, nextAngle);
            var m3Down = Rotate(o3x + r3 * Math.Cos(arc3MidAngle), -(o3y + r3 * Math.Sin(arc3MidAngle)), nextAngle);
            var pCDown = Rotate(c.X, -c.Y, nextAngle);
            var pBDown = Rotate(b.X, -b.Y, nextAngle);
            var m2Down = Rotate(o2x + r2 * Math.Cos(arc2MidAngle), -(o2y + r2 * Math.Sin(arc2MidAngle)), nextAngle);
            var pAPrimeDown = Rotate(aPrime.X, -aPrime.Y, nextAngle);
            var m1Down = Rotate(pitchRadius - r1 * Math.Cos(alphaHalf / 2.0), -(r1 * Math.Sin(alphaHalf / 2.0)), nextAngle);

            edges.Add(ArcAt(dDown.X, dDown.Y, m3Down.X, m3Down.Y));
            edges.Add(LineAt(pCDown.X, pCDown.Y));
            edges.Add(ArcAt(pBDown.X, pBDown.Y, m2Down.X, m2Down.Y));
            edges.Add(ArcAt(pAPrimeDown.X, pAPrimeDown.Y, m1Down.X, m1Down.Y));
        }

        return edges.ToArray();
    }

    private static Shape BuildChamferedStrandPlate(Geometry geometry, SketchEdge[] outline, double toothWidth,
        double tipDiameter, double rx, double ba)
    {
        var plate = geometry.RingPlate([outline], toothWidth);
        if (ba <= 0 || 2 * ba >= toothWidth - 0.05)
            return plate;

        var tipRadius = tipDiameter / 2.0;
        var radialSpan = Math.Sqrt(Math.Max(0, 2 * rx * ba - ba * ba));
        var startRadius = Math.Max(0.5, tipRadius - radialSpan);
        var halfTheta = Math.Asin(Math.Clamp((tipRadius - startRadius) / rx, 0, 1)) / 2.0;
        var midRadius = startRadius + rx * Math.Sin(halfTheta);
        var midZ = rx * (1.0 - Math.Cos(halfTheta));
        var outer = tipRadius + 1.0;

        var bottomCut = geometry.RevolveMeridian(0,
        [
            LineAt(startRadius, -0.5),
            LineAt(outer, -0.5),
            LineAt(outer, ba),
            ArcAt(tipRadius, ba, midRadius, midZ),
            LineAt(startRadius, 0),
        ]);
        var topCut = geometry.Reorient(bottomCut, 1, 0, 0, Math.PI, z: toothWidth);
        return geometry.Cut(geometry.Cut(plate, bottomCut), topCut);
    }

    private static (double X, double Y) IntersectCircleWithCenterline(double cx, double cy, double r, double phi)
    {
        var proj = cx * Math.Cos(phi) + cy * Math.Sin(phi);
        var perp = -cx * Math.Sin(phi) + cy * Math.Cos(phi);
        var dist = proj + Math.Sqrt(Math.Max(0, r * r - perp * perp));
        return (dist * Math.Cos(phi), dist * Math.Sin(phi));
    }

    private static double UnwrapPositive(double angle)
    {
        while (angle <= 0) angle += Math.Tau;
        while (angle > Math.Tau) angle -= Math.Tau;
        return angle;
    }

    private static (double X, double Y) Rotate(double x, double y, double angle)
    {
        var (sin, cos) = Math.SinCos(angle);
        return (x * cos - y * sin, x * sin + y * cos);
    }

    private static double Round2(double value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
    private static double Round4(double value) => Math.Round(value, 4, MidpointRounding.AwayFromZero);
    private static double RoundHalf(double value) => Math.Round(value * 2.0, MidpointRounding.AwayFromZero) / 2.0;
}
