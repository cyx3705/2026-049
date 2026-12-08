using System.Globalization;
using Compago.ModelApi;
using static Compago.SketchEdge;
using static Compago.TransmissionSprocket;

namespace Compago;

/// <summary>
/// 依据国家标准与机械行业标准生成常用国标联轴器 STEP AP242 装配体：
/// 1. GB/T 5272-2017 梅花形弹性联轴器（LM 基本型：LM50–LM200）；
/// 2. GB/T 5843-2003 凸缘联轴器（GY 基本型 / GYS 对中榫型：GY1–GY8、GYS1–GYS8）；
/// 3. GB/T 4323-2017 弹性套柱销联轴器（LT 基本型：LT1–LT8）；
/// 4. GB/T 5014-2003 / 2017 弹性柱销联轴器（LX 基本型：LX1–LX6）；
/// 5. JB/T 9147-1999 膜片联轴器（JMI 基本型：JMI1–JMI6）；
/// 两端轴孔长度按 GB/T 3852-2017（Y 长圆柱孔 / J 短圆柱孔）选型，可选 GB/T 1095-2003 平键键槽及 GB/T 6403.4-2008 倒角。
/// </summary>
internal static class TransmissionCoupling
{
    internal const string DefaultBoreType = "Y";

    internal enum CouplingKind
    {
        JawSpider,     // GB/T 5272-2017 LM
        RigidFlange,   // GB/T 5843-2003 GY / GYS
        ElasticSleeve, // GB/T 4323-2017 LT
        NylonPin,      // GB/T 5014-2003 LX
        MetalDisc,     // JB/T 9147-1999 JMI
    }

    internal sealed record ModelSpec(
        string Designation,
        CouplingKind Kind,
        string FamilyLabel,
        string Standard,
        double OuterDiameterMm,
        double HubDiameterMm,
        double GapMm,
        double FlangeThicknessMm,
        double BoreMinMm,
        double BoreMaxMm,
        double NominalTorqueNm,
        int ElementCount,
        double PitchCircleMm,
        double ElementDiameterMm,
        double AuxiliaryDiameterMm = 0,
        bool HasSpigot = false,
        double MinHalfLengthMm = 0);

    internal sealed record BoreSpec(
        double DiameterMm,
        double LengthMm,
        double ChamferMm,
        KeywaySpec? Keyway);

    internal sealed record CouplingSpec(
        ModelSpec Model,
        string BoreType,
        BoreSpec DriveBore,
        BoreSpec DrivenBore,
        double OverallLengthMm,
        double HubDiameterMm,
        double DriveFlangeEndZMm,
        double DrivenFlangeStartZMm)
    {
        internal string ProductName => FormattableString.Invariant(
            $"{Model.Designation}-{BoreType}-{DriveBore.DiameterMm:0.##}x{DrivenBore.DiameterMm:0.##}{(DriveBore.Keyway is not null ? "-K" : "")}");
    }

    // 主流国标/行标联轴器标准系列表
    internal static readonly ModelSpec[] Catalog =
    [
        // 1. GB/T 5272-2017 梅花形弹性联轴器 (LM 基本型)
        // GapMm = 标准两半联轴器间距 H；ElementCount = 单侧半联轴器爪数（对应 2*ElementCount 瓣梅花垫）
        new("LM50",  CouplingKind.JawSpider, "梅花形弹性联轴器", "GB/T 5272-2017", 50,  42, 16, 10, 10, 20,   28, 3, 39, 12, 0, false, 22),
        new("LM70",  CouplingKind.JawSpider, "梅花形弹性联轴器", "GB/T 5272-2017", 70,  55, 23, 12, 12, 30,  112, 3, 54, 18, 0, false, 27),
        new("LM85",  CouplingKind.JawSpider, "梅花形弹性联轴器", "GB/T 5272-2017", 85,  60, 24, 14, 16, 35,  160, 4, 65, 18, 0, false, 30),
        new("LM105", CouplingKind.JawSpider, "梅花形弹性联轴器", "GB/T 5272-2017", 105, 65, 27, 16, 18, 40,  355, 4, 80, 20, 0, false, 30),
        new("LM125", CouplingKind.JawSpider, "梅花形弹性联轴器", "GB/T 5272-2017", 125, 85, 33, 18, 20, 48,  450, 4, 96, 25, 0, false, 38),
        new("LM145", CouplingKind.JawSpider, "梅花形弹性联轴器", "GB/T 5272-2017", 145, 95, 35, 20, 25, 55,  710, 4, 112, 28, 0, false, 44),
        new("LM170", CouplingKind.JawSpider, "梅花形弹性联轴器", "GB/T 5272-2017", 170, 120, 40, 22, 30, 75, 1250, 4, 134, 30, 0, false, 60),
        new("LM200", CouplingKind.JawSpider, "梅花形弹性联轴器", "GB/T 5272-2017", 200, 135, 45, 24, 35, 90, 2000, 5, 156, 35, 0, false, 60),

        // 2. GB/T 5843-2003 凸缘联轴器 (GY 基本型 + GYS 对中榫型)
        // AuxiliaryDiameterMm = 对中榫直径；GapMm = 0（法兰面对接贴合）
        new("GY1",  CouplingKind.RigidFlange, "凸缘联轴器", "GB/T 5843-2003", 80,  30, 0, 13, 12, 19,   25, 4, 55,  6,  0, false, 27),
        new("GY2",  CouplingKind.RigidFlange, "凸缘联轴器", "GB/T 5843-2003", 90,  40, 0, 14, 16, 25,   63, 4, 65,  8,  0, false, 30),
        new("GY3",  CouplingKind.RigidFlange, "凸缘联轴器", "GB/T 5843-2003", 100, 45, 0, 15, 20, 28,  112, 4, 73,  8,  0, false, 38),
        new("GY4",  CouplingKind.RigidFlange, "凸缘联轴器", "GB/T 5843-2003", 105, 55, 0, 16, 25, 35,  224, 4, 80,  10, 0, false, 44),
        new("GY5",  CouplingKind.RigidFlange, "凸缘联轴器", "GB/T 5843-2003", 120, 68, 0, 18, 30, 42,  400, 6, 94,  10, 0, false, 60),
        new("GY6",  CouplingKind.RigidFlange, "凸缘联轴器", "GB/T 5843-2003", 140, 80, 0, 20, 38, 50,  900, 6, 110, 12, 0, false, 60),
        new("GY7",  CouplingKind.RigidFlange, "凸缘联轴器", "GB/T 5843-2003", 160, 100, 0, 22, 48, 63, 1600, 8, 130, 14, 0, false, 84),
        new("GY8",  CouplingKind.RigidFlange, "凸缘联轴器", "GB/T 5843-2003", 200, 130, 0, 25, 60, 80, 3150, 8, 165, 16, 0, false, 107),

        new("GYS1", CouplingKind.RigidFlange, "对中榫凸缘联轴器", "GB/T 5843-2003", 80,  30, 0, 13, 12, 19,   25, 4, 55,  6,  38, true, 27),
        new("GYS2", CouplingKind.RigidFlange, "对中榫凸缘联轴器", "GB/T 5843-2003", 90,  40, 0, 14, 16, 25,   63, 4, 65,  8,  44, true, 30),
        new("GYS3", CouplingKind.RigidFlange, "对中榫凸缘联轴器", "GB/T 5843-2003", 100, 45, 0, 15, 20, 28,  112, 4, 73,  8,  52, true, 38),
        new("GYS4", CouplingKind.RigidFlange, "对中榫凸缘联轴器", "GB/T 5843-2003", 105, 55, 0, 16, 25, 35,  224, 4, 80,  10, 56, true, 44),
        new("GYS5", CouplingKind.RigidFlange, "对中榫凸缘联轴器", "GB/T 5843-2003", 120, 68, 0, 18, 30, 42,  400, 6, 94,  10, 70, true, 60),
        new("GYS6", CouplingKind.RigidFlange, "对中榫凸缘联轴器", "GB/T 5843-2003", 140, 80, 0, 20, 38, 50,  900, 6, 110, 12, 84, true, 60),
        new("GYS7", CouplingKind.RigidFlange, "对中榫凸缘联轴器", "GB/T 5843-2003", 160, 100, 0, 22, 48, 63, 1600, 8, 130, 14, 102, true, 84),
        new("GYS8", CouplingKind.RigidFlange, "对中榫凸缘联轴器", "GB/T 5843-2003", 200, 130, 0, 25, 60, 80, 3150, 8, 165, 16, 132, true, 107),

        // 3. GB/T 4323-2017 弹性套柱销联轴器 (LT 基本型)
        // ElementDiameterMm = 柱销杆径；AuxiliaryDiameterMm = 弹性套外径
        new("LT1", CouplingKind.ElasticSleeve, "弹性套柱销联轴器", "GB/T 4323-2017", 71,  28,  3, 13, 9,  14,  6.3, 3, 47,  8,  16, false, 18),
        new("LT2", CouplingKind.ElasticSleeve, "弹性套柱销联轴器", "GB/T 4323-2017", 80,  34,  3, 15, 12, 19,   16, 4, 55,  10, 19, false, 22),
        new("LT3", CouplingKind.ElasticSleeve, "弹性套柱销联轴器", "GB/T 4323-2017", 95,  42,  4, 20, 16, 22, 31.5, 4, 66,  10, 19, false, 30),
        new("LT4", CouplingKind.ElasticSleeve, "弹性套柱销联轴器", "GB/T 4323-2017", 106, 44,  4, 24, 20, 28,   63, 4, 73,  14, 26, false, 35),
        new("LT5", CouplingKind.ElasticSleeve, "弹性套柱销联轴器", "GB/T 4323-2017", 130, 56,  5, 28, 25, 35,  125, 5, 92,  14, 26, false, 40),
        new("LT6", CouplingKind.ElasticSleeve, "弹性套柱销联轴器", "GB/T 4323-2017", 160, 68,  5, 36, 32, 42,  250, 6, 116, 18, 35, false, 45),
        new("LT7", CouplingKind.ElasticSleeve, "弹性套柱销联轴器", "GB/T 4323-2017", 190, 84,  5, 38, 40, 48,  500, 6, 140, 18, 35, false, 50),
        new("LT8", CouplingKind.ElasticSleeve, "弹性套柱销联轴器", "GB/T 4323-2017", 224, 104, 6, 42, 45, 63,  710, 8, 168, 18, 35, false, 60),

        // 4. GB/T 5014-2003 / 2017 弹性柱销联轴器 (LX 基本型，兼容旧称 HL)
        // ElementDiameterMm = 尼龙柱销外径；AuxiliaryDiameterMm = 柱销长
        new("LX1", CouplingKind.NylonPin, "弹性柱销联轴器", "GB/T 5014-2003", 90,  46,  2.5, 16, 12, 24,  250, 6, 64,  10, 34, false, 27),
        new("LX2", CouplingKind.NylonPin, "弹性柱销联轴器", "GB/T 5014-2003", 120, 62,  2.5, 22, 20, 35,  560, 6, 86,  14, 46, false, 38),
        new("LX3", CouplingKind.NylonPin, "弹性柱销联轴器", "GB/T 5014-2003", 160, 82,  2.5, 28, 30, 48, 1250, 6, 116, 18, 58, false, 52),
        new("LX4", CouplingKind.NylonPin, "弹性柱销联轴器", "GB/T 5014-2003", 195, 104, 3.0, 32, 40, 63, 2500, 8, 144, 22, 67, false, 60),
        new("LX5", CouplingKind.NylonPin, "弹性柱销联轴器", "GB/T 5014-2003", 220, 120, 3.0, 36, 50, 75, 3150, 8, 164, 24, 75, false, 84),
        new("LX6", CouplingKind.NylonPin, "弹性柱销联轴器", "GB/T 5014-2003", 280, 142, 4.0, 44, 60, 85, 6300, 8, 206, 28, 92, false, 84),

        // 5. JB/T 9147-1999 膜片联轴器 (JMI 基本型)
        // ElementDiameterMm = 高强铰制螺栓直径 M；AuxiliaryDiameterMm = 膜片组总厚
        new("JMI1", CouplingKind.MetalDisc, "膜片联轴器", "JB/T 9147-1999", 90,  42, 14, 14, 14, 22,  25, 4, 66,  6,  2.4, false, 32),
        new("JMI2", CouplingKind.MetalDisc, "膜片联轴器", "JB/T 9147-1999", 100, 48, 16, 16, 18, 25,  63, 4, 74,  8,  2.8, false, 38),
        new("JMI3", CouplingKind.MetalDisc, "膜片联轴器", "JB/T 9147-1999", 120, 56, 16, 18, 20, 30, 100, 6, 88,  8,  2.8, false, 44),
        new("JMI4", CouplingKind.MetalDisc, "膜片联轴器", "JB/T 9147-1999", 130, 64, 18, 20, 24, 35, 160, 6, 96,  10, 3.2, false, 52),
        new("JMI5", CouplingKind.MetalDisc, "膜片联轴器", "JB/T 9147-1999", 150, 74, 18, 22, 28, 40, 250, 6, 112, 10, 3.2, false, 60),
        new("JMI6", CouplingKind.MetalDisc, "膜片联轴器", "JB/T 9147-1999", 170, 88, 22, 24, 32, 50, 400, 8, 128, 12, 3.6, false, 62),
    ];

    internal static readonly string[] AllowedModels = Catalog.Select(spec => spec.Designation).ToArray();
    internal static readonly string[] AllowedBoreTypes = ["Y", "J"];

    // GB/T 3852-2017 圆柱形轴孔标准长度表：(最大轴径, Y 长圆柱孔长 L, J 短圆柱孔长 L)
    private static readonly (double MaxDiameterMm, double YLengthMm, double JLengthMm)[] BoreLengthTable =
    [
        (11, 25, 22),
        (14, 32, 27),
        (19, 42, 30),
        (22, 52, 38),
        (28, 62, 44),
        (38, 82, 60),
        (48, 112, 84),
        (65, 142, 107),
        (80, 172, 132),
        (95, 212, 167),
    ];

    // GB/T 5782 / 6170 六角头螺栓与六角螺母公称包络尺寸：(螺纹 M, 对边 s, 螺栓头高 k, 螺母厚 m)
    private static readonly (int NominalM, double AcrossFlatsMm, double HeadHeightMm, double NutHeightMm)[] HexFastenerTable =
    [
        (6,  10, 4.0, 5.2),
        (8,  13, 5.3, 6.8),
        (10, 16, 6.4, 8.4),
        (12, 18, 7.5, 10.8),
        (14, 21, 8.8, 12.8),
        (16, 24, 10.0, 14.8),
    ];

    internal static ModelSpec ResolveModel(string model)
    {
        if (string.IsNullOrWhiteSpace(model))
            throw new ArgumentException("model 不能为空。");
        var key = model.Trim().ToUpperInvariant();
        return Catalog.FirstOrDefault(item => string.Equals(item.Designation, key, StringComparison.Ordinal))
            ?? throw new ArgumentException($"未收录国标联轴器型号 {model}；可选 {string.Join("、", AllowedModels)}。");
    }

    internal static CouplingSpec Resolve(
        string model,
        double? bore1Mm = null,
        double? bore2Mm = null,
        string boreType = DefaultBoreType,
        bool keyway = false)
    {
        var spec = ResolveModel(model);
        var normalizedType = (boreType ?? "").Trim().ToUpperInvariant();
        if (normalizedType is not ("Y" or "J"))
            throw new ArgumentException($"bore_type 仅支持 Y（长圆柱轴孔）或 J（短圆柱轴孔），当前为 {boreType}。");

        var bore1 = bore1Mm ?? PickDefaultBore(spec);
        var bore2 = bore2Mm ?? bore1;
        var hubDia = EffectiveHubDiameter(spec, Math.Max(bore1, bore2), keyway);

        var driveBore = ResolveSideBore("bore1_mm", spec, bore1, normalizedType, hubDia, keyway);
        var drivenBore = ResolveSideBore("bore2_mm", spec, bore2, normalizedType, hubDia, keyway);

        var driveEndZ = driveBore.LengthMm;
        var drivenStartZ = driveEndZ + spec.GapMm;
        var overallLength = drivenStartZ + drivenBore.LengthMm;

        return new CouplingSpec(spec, normalizedType, driveBore, drivenBore,
            Round4(overallLength), Round4(hubDia), Round4(driveEndZ), Round4(drivenStartZ));
    }

    private static double PickDefaultBore(ModelSpec spec)
    {
        double[] preferred = [10, 12, 14, 16, 18, 19, 20, 22, 24, 25, 28, 30, 32, 35, 38, 40, 42, 45, 48, 50, 55, 60, 65, 70, 75, 80, 85];
        var mid = (spec.BoreMinMm + spec.BoreMaxMm) / 2.0;
        var exact = preferred.OrderBy(d => Math.Abs(d - mid))
            .FirstOrDefault(d => d >= spec.BoreMinMm && d <= spec.BoreMaxMm);
        return exact > 0 ? exact : Math.Round(mid, 1);
    }

    private static double EffectiveHubDiameter(ModelSpec spec, double maxBore, bool keyway)
    {
        var keyDepth = keyway && maxBore is >= 6 and <= 200 ? ResolveKeyway(maxBore, true)!.HubDepthMm : 0.0;
        var minRequired = maxBore + 2.0 * (keyDepth + 3.0);
        // LM/GY/LT/LX/JMI 轮毂不能侵犯分布圆上的紧固/弹性件让位空间
        if (spec.Kind == CouplingKind.JawSpider)
            return spec.HubDiameterMm;
        return Math.Max(spec.HubDiameterMm, minRequired);
    }

    private static BoreSpec ResolveSideBore(string paramName, ModelSpec spec, double boreMm,
        string boreType, double hubDia, bool keyway)
    {
        if (!double.IsFinite(boreMm) || boreMm <= 0)
            throw new ArgumentException($"{paramName} 必须是有限正数。");
        if (boreMm < spec.BoreMinMm - 1e-6 || boreMm > spec.BoreMaxMm + 1e-6)
            throw new ArgumentException(
                $"{spec.Designation} 按 {spec.Standard} 允许轴孔范围为 {spec.BoreMinMm:0.##}–{spec.BoreMaxMm:0.##} mm，当前 {paramName}={boreMm:0.##} mm。");

        var keywaySpec = ResolveKeyway(boreMm, keyway);
        var minWall = spec.OuterDiameterMm >= 160 ? 3.5 : 2.5;
        var requiredRadius = boreMm / 2.0 + (keywaySpec?.HubDepthMm ?? 0) + minWall;
        if (requiredRadius > hubDia / 2.0 + 1e-6)
            throw new ArgumentException(
                $"{paramName}={boreMm:0.##} mm{(keyway ? " 带键槽" : "")} 超过 {spec.Designation} 轮毂外径 {hubDia:0.##} mm 的最小壁厚限制。");

        var stdRow = BoreLengthTable.First(entry => boreMm <= entry.MaxDiameterMm);
        var rawLen = boreType == "Y" ? stdRow.YLengthMm : stdRow.JLengthMm;
        var boreLen = Math.Max(rawLen, spec.MinHalfLengthMm);
        if (spec.Kind is CouplingKind.RigidFlange or CouplingKind.ElasticSleeve or CouplingKind.NylonPin or CouplingKind.MetalDisc)
            boreLen = Math.Max(boreLen, spec.FlangeThicknessMm + 4.0);

        var chamfer = Math.Clamp(Math.Round(boreMm * 0.04, 1), 0.5, 2.0);
        return new BoreSpec(Round4(boreMm), Round4(boreLen), chamfer, keywaySpec);
    }

    internal static Assembly Build(Geometry geometry, CouplingSpec spec) => spec.Model.Kind switch
    {
        CouplingKind.JawSpider => BuildJawSpider(geometry, spec),
        CouplingKind.RigidFlange => BuildRigidFlange(geometry, spec),
        CouplingKind.ElasticSleeve => BuildElasticSleeve(geometry, spec),
        CouplingKind.NylonPin => BuildNylonPin(geometry, spec),
        CouplingKind.MetalDisc => BuildMetalDisc(geometry, spec),
        _ => throw new ArgumentOutOfRangeException(nameof(spec)),
    };

    private static Assembly BuildJawSpider(Geometry g, CouplingSpec spec)
    {
        var m = spec.Model;
        var nJaws = m.ElementCount;
        var halfStep = Math.PI / nJaws;
        var spiderThickness = m.ElementDiameterMm;
        var clawAxial = Round4(m.GapMm - Math.Max(2.0, Math.Round(0.12 * m.GapMm, 1)));
        var maxBore = Math.Max(spec.DriveBore.DiameterMm, spec.DrivenBore.DiameterMm);
        var spiderInnerR = Round4(maxBore / 2.0 + 2.0);
        var spiderRootR = Round4(spiderInnerR + Math.Max(3.0, Math.Round(0.06 * m.OuterDiameterMm, 1)));
        var spiderOuterR = Round4(m.OuterDiameterMm / 2.0 - 0.8);
        var clawInnerR = Round4(spiderRootR + 0.5);
        var flangeOuterR = Round4(m.OuterDiameterMm / 2.0);

        var driveHalf = BuildJawHalf(g, spec.DriveBore, spec.HubDiameterMm, flangeOuterR,
            m.FlangeThicknessMm, nJaws, clawInnerR, clawAxial, 0.22 * halfStep, facingPlusZ: true, postZRotateRad: 0);
        var drivenHalf = BuildJawHalf(g, spec.DrivenBore, spec.HubDiameterMm, flangeOuterR,
            m.FlangeThicknessMm, nJaws, clawInnerR, clawAxial, 0.22 * halfStep, facingPlusZ: false, postZRotateRad: halfStep);
        var spider = BuildSpiderRing(g, nJaws, spiderInnerR, spiderRootR, spiderOuterR, spiderThickness, halfStep);

        var drivenShape = g.Reorient(drivenHalf, 0, 0, 1, 0, z: spec.DrivenFlangeStartZMm);
        var spiderZ = spec.DriveFlangeEndZMm + (m.GapMm - spiderThickness) / 2.0;

        return new Assembly(spec.ProductName,
            new Occurrence(new Part("DriveHalf", driveHalf)),
            new Occurrence(new Part("Spider", spider), new Position(Z: spiderZ)),
            new Occurrence(new Part("DrivenHalf", drivenShape)));
    }

    private static Shape BuildJawHalf(Geometry g, BoreSpec bore, double hubDia, double outerR,
        double flangeThick, int nJaws, double clawInnerR, double clawAxial, double clawHalfAngle,
        bool facingPlusZ, double postZRotateRad)
    {
        var boreR = bore.DiameterMm / 2.0;
        var hubR = Math.Min(outerR, hubDia / 2.0);
        var stepZ = bore.LengthMm - flangeThick;
        var hubC = ClampChamfer(1.0, (hubR - boreR) * 0.35, stepZ * 0.35);
        var rimC = ClampChamfer(1.2, (outerR - clawInnerR) * 0.25, flangeThick * 0.25);
        var tipC = ClampChamfer(0.8, (outerR - clawInnerR) * 0.2, clawAxial * 0.15);
        var totalZ = bore.LengthMm + clawAxial;

        // 一次回转构造轮毂+法兰+整圈凸爪毛坯，再切除圆周槽形成 N 个凸爪（避免共柱面布尔熔合退化）
        var contour = new List<SketchEdge>
        {
            LineAt(boreR, bore.ChamferMm),
            LineAt(boreR + bore.ChamferMm, 0),
        };
        if (hubR < outerR - 0.5 && stepZ > 2.0)
        {
            contour.Add(hubC > 0 ? LineAt(hubR - hubC, 0) : LineAt(hubR, 0));
            if (hubC > 0) contour.Add(LineAt(hubR, hubC));
            contour.Add(LineAt(hubR, stepZ));
            contour.Add(rimC > 0 ? LineAt(outerR - rimC, stepZ) : LineAt(outerR, stepZ));
            if (rimC > 0) contour.Add(LineAt(outerR, stepZ + rimC));
        }
        else
        {
            contour.Add(rimC > 0 ? LineAt(outerR - rimC, 0) : LineAt(outerR, 0));
            if (rimC > 0) contour.Add(LineAt(outerR, rimC));
        }

        if (tipC > 0)
        {
            contour.Add(LineAt(outerR, totalZ - tipC));
            contour.Add(LineAt(outerR - tipC, totalZ));
        }
        else
        {
            contour.Add(LineAt(outerR, totalZ));
        }
        contour.Add(LineAt(clawInnerR, totalZ));
        contour.Add(LineAt(clawInnerR, bore.LengthMm));
        contour.Add(LineAt(boreR + bore.ChamferMm, bore.LengthMm));
        contour.Add(LineAt(boreR, bore.LengthMm - bore.ChamferMm));

        var body = g.RevolveMeridian(0, contour.ToArray());

        // 在相邻两爪之间切出圆周开口槽（沿径向向内外与 +Z 均多切出余量）
        var halfSlotAngle = Math.PI / nJaws - clawHalfAngle;
        var slotSector = BuildAnnularSector(g, Math.Max(boreR + 0.5, clawInnerR - 0.5), outerR + 1.0,
            -halfSlotAngle, halfSlotAngle, clawAxial + 1.0);
        var step = Math.Tau / nJaws;
        for (var k = 0; k < nJaws; k++)
        {
            var placed = g.Reorient(slotSector, 0, 0, 1, (k + 0.5) * step, z: bore.LengthMm);
            body = g.Cut(body, placed);
        }

        if (!facingPlusZ)
            body = g.Reorient(body, 1, 0, 0, Math.PI, z: bore.LengthMm);
        if (Math.Abs(postZRotateRad) > 1e-9)
            body = g.Reorient(body, 0, 0, 1, postZRotateRad);
        body = CutKeyway(g, body, bore, -clawAxial - 1.0, bore.LengthMm + 2.0 * clawAxial + 2.0);
        return g.UnifyFaces(body);
    }

    private static Shape BuildSpiderRing(Geometry g, int nJaws, double innerR, double rootR, double outerR,
        double thickness, double halfStep)
    {
        var lobes = 2 * nJaws;
        var lobePitch = Math.Tau / lobes;
        var lobeHalfAngle = 0.21 * halfStep;
        var rootHalfAngle = 0.245 * halfStep;

        var outerLoop = new List<SketchEdge>(lobes * 6);
        for (var k = 0; k < lobes; k++)
        {
            var center = (k + 0.5) * lobePitch;
            var a0 = center - rootHalfAngle;
            var a1 = center - lobeHalfAngle;
            var a2 = center + lobeHalfAngle;
            var a3 = center + rootHalfAngle;
            var nextCenter = (k + 1.5) * lobePitch;
            var nextA0 = nextCenter - rootHalfAngle;

            var p0 = Polar(rootR, a0);
            var p1 = Polar(outerR, a1);
            var pTipMid = Polar(outerR, center);
            var p2 = Polar(outerR, a2);
            var p3 = Polar(rootR, a3);
            var pRootMid = Polar(rootR, (a3 + nextA0) / 2.0);

            outerLoop.Add(LineAt(p0.X, p0.Y));
            outerLoop.Add(ArcAt(p1.X, p1.Y, pTipMid.X, pTipMid.Y));
            outerLoop.Add(LineAt(p2.X, p2.Y));
            outerLoop.Add(ArcAt(p3.X, p3.Y, pRootMid.X, pRootMid.Y));
        }

        var innerHole = CircleLoopCw(0, 0, innerR);
        var spider = g.RingPlate([outerLoop.ToArray(), innerHole], thickness);
        return g.UnifyFaces(spider);
    }

    private static Assembly BuildRigidFlange(Geometry g, CouplingSpec spec)
    {
        var m = spec.Model;
        var boltM = m.ElementDiameterMm;
        var boltHoleDia = boltM + 0.2;
        var nutHoleDia = boltM + 0.1;
        var (_, flats, headH, nutH) = ResolveHexFastener((int)boltM);
        var spigotH = m.HasSpigot ? 4.0 : 0.0;
        var spigotDia = m.AuxiliaryDiameterMm;

        var driveHalf = BuildFlangedHalfWithHoles(g, spec.DriveBore, spec.HubDiameterMm, m.OuterDiameterMm,
            m.FlangeThicknessMm, m.ElementCount, m.PitchCircleMm, boltHoleDia,
            facingPlusZ: true, spigotDia: m.HasSpigot ? spigotDia : 0, spigotHeight: spigotH, recessDepth: 0);

        var drivenHalf = BuildFlangedHalfWithHoles(g, spec.DrivenBore, spec.HubDiameterMm, m.OuterDiameterMm,
            m.FlangeThicknessMm, m.ElementCount, m.PitchCircleMm, boltHoleDia,
            facingPlusZ: false, spigotDia: m.HasSpigot ? spigotDia + 0.04 : 0, spigotHeight: 0, recessDepth: m.HasSpigot ? spigotH + 0.4 : 0);

        var drivenPlaced = g.Reorient(drivenHalf, 0, 0, 1, 0, z: spec.DrivenFlangeStartZMm);

        // 六角螺栓与六角螺母（零重叠穿入两端凸缘）
        var shankLen = 2.0 * m.FlangeThicknessMm + nutH + 2.0;
        var bolt = BuildHexBolt(g, boltM, shankLen, flats, headH);
        var nut = HexNut.BuildMetalBody(g, flats, nutH, nutHoleDia, chamferEnds: true);

        var boltPart = new Part("Bolt", bolt);
        var nutPart = new Part("Nut", nut);

        var flangeFront = spec.DriveFlangeEndZMm - m.FlangeThicknessMm;
        var nutBaseZ = spec.DriveFlangeEndZMm + m.FlangeThicknessMm;
        var occurrences = new List<Occurrence>
        {
            new(new Part("DriveHalf", driveHalf)),
            new(new Part("DrivenHalf", drivenPlaced)),
        };

        AddCircularFasteners(occurrences, m.ElementCount, m.PitchCircleMm / 2.0,
            (px, py, angle) =>
            [
                new Occurrence(boltPart, new Position(X: px, Y: py, Z: flangeFront, RotationZ: angle)),
                new Occurrence(nutPart, new Position(X: px, Y: py, Z: nutBaseZ, RotationZ: angle)),
            ]);

        return new Assembly(spec.ProductName, occurrences.ToArray());
    }

    private static Assembly BuildElasticSleeve(Geometry g, CouplingSpec spec)
    {
        var m = spec.Model;
        var pinDia = m.ElementDiameterMm;
        var sleeveOd = m.AuxiliaryDiameterMm;
        var driveFlangeT = Math.Min(m.FlangeThicknessMm * 0.65, spec.DriveBore.LengthMm - 4.0);
        driveFlangeT = Math.Max(8.0, Math.Round(driveFlangeT, 1));
        var drivenFlangeT = Math.Min(spec.DrivenBore.LengthMm - 3.0, Math.Max(14.0, Math.Round(m.FlangeThicknessMm * 0.90, 1)));
        var sleeveLen = Round4(drivenFlangeT - 2.0);
        var nutM = pinDia <= 8 ? 6 : pinDia <= 10 ? 8 : pinDia <= 14 ? 12 : 16;
        var (_, flats, _, nutH) = ResolveHexFastener(nutM);

        var driveHalf = BuildFlangedHalfWithHoles(g, spec.DriveBore, spec.HubDiameterMm, m.OuterDiameterMm,
            driveFlangeT, m.ElementCount, m.PitchCircleMm, pinDia + 0.04,
            facingPlusZ: true, spigotDia: 0, spigotHeight: 0, recessDepth: 0);

        var drivenHalf = BuildFlangedHalfWithHoles(g, spec.DrivenBore, spec.HubDiameterMm, m.OuterDiameterMm,
            drivenFlangeT, m.ElementCount, m.PitchCircleMm, sleeveOd + 0.04,
            facingPlusZ: false, spigotDia: 0, spigotHeight: 0, recessDepth: 0);
        var drivenPlaced = g.Reorient(drivenHalf, 0, 0, 1, 0, z: spec.DrivenFlangeStartZMm);

        // 钢制柱销（带挡肩与锁紧螺母）及带减振沟槽的橡胶弹性套
        var flangeRearZ = spec.DriveFlangeEndZMm - driveFlangeT;
        var pinBodyLen = driveFlangeT + m.GapMm + sleeveLen - 0.5;
        var pinShape = BuildShoulderPin(g, pinDia, driveFlangeT, pinBodyLen, nutM, nutH, m.GapMm);
        var sleeveShape = BuildGroovedSleeve(g, pinDia + 0.04, sleeveOd, sleeveLen);
        var nutShape = HexNut.BuildMetalBody(g, flats, nutH, nutM + 0.1, chamferEnds: true);

        var pinPart = new Part("Pin", pinShape);
        var sleevePart = new Part("ElasticSleeve", sleeveShape);
        var nutPart = new Part("Nut", nutShape);

        var occurrences = new List<Occurrence>
        {
            new(new Part("DriveHalf", driveHalf)),
            new(new Part("DrivenHalf", drivenPlaced)),
        };

        AddCircularFasteners(occurrences, m.ElementCount, m.PitchCircleMm / 2.0,
            (px, py, angle) =>
            [
                new Occurrence(pinPart, new Position(X: px, Y: py, Z: flangeRearZ, RotationZ: angle)),
                new Occurrence(nutPart, new Position(X: px, Y: py, Z: flangeRearZ - nutH, RotationZ: angle)),
                new Occurrence(sleevePart, new Position(X: px, Y: py, Z: spec.DrivenFlangeStartZMm + 0.5, RotationZ: angle)),
            ]);

        return new Assembly(spec.ProductName, occurrences.ToArray());
    }

    private static Assembly BuildNylonPin(Geometry g, CouplingSpec spec)
    {
        var m = spec.Model;
        var pinDia = m.ElementDiameterMm;
        var flangeT = m.FlangeThicknessMm;
        var pinLen = Round4(2.0 * flangeT + m.GapMm - 0.4);
        var ringThick = Math.Clamp(Math.Round(m.OuterDiameterMm * 0.025, 1), 3.0, 5.0);
        var ringInner = Round4(spec.HubDiameterMm + 1.0);
        var ringOuter = Round4(m.OuterDiameterMm - 2.0);

        var driveHalf = BuildFlangedHalfWithHoles(g, spec.DriveBore, spec.HubDiameterMm, m.OuterDiameterMm,
            flangeT, m.ElementCount, m.PitchCircleMm, pinDia + 0.04,
            facingPlusZ: true, spigotDia: 0, spigotHeight: 0, recessDepth: 0);

        var drivenHalf = BuildFlangedHalfWithHoles(g, spec.DrivenBore, spec.HubDiameterMm, m.OuterDiameterMm,
            flangeT, m.ElementCount, m.PitchCircleMm, pinDia + 0.04,
            facingPlusZ: false, spigotDia: 0, spigotHeight: 0, recessDepth: 0);
        var drivenPlaced = g.Reorient(drivenHalf, 0, 0, 1, 0, z: spec.DrivenFlangeStartZMm);

        var nylonPin = BuildChamferedCylinderPin(g, pinDia, pinLen, Math.Min(1.2, pinDia * 0.1));
        var baffleRing = BuildRetainingRing(g, ringInner / 2.0, ringOuter / 2.0, ringThick);

        var pinPart = new Part("NylonPin", nylonPin);
        var ringPart = new Part("RetainingRing", baffleRing);

        var occurrences = new List<Occurrence>
        {
            new(new Part("DriveHalf", driveHalf)),
            new(new Part("DrivenHalf", drivenPlaced)),
            new(ringPart, new Position(Z: spec.DriveFlangeEndZMm - flangeT - ringThick - 0.05)),
            new(ringPart, new Position(Z: spec.DrivenFlangeStartZMm + flangeT + 0.05)),
        };

        var pinStartZ = spec.DriveFlangeEndZMm - flangeT + 0.2;
        AddCircularFasteners(occurrences, m.ElementCount, m.PitchCircleMm / 2.0,
            (px, py, angle) =>
            [
                new Occurrence(pinPart, new Position(X: px, Y: py, Z: pinStartZ, RotationZ: angle)),
            ]);

        return new Assembly(spec.ProductName, occurrences.ToArray());
    }

    private static Assembly BuildMetalDisc(Geometry g, CouplingSpec spec)
    {
        var m = spec.Model;
        var boltM = (int)m.ElementDiameterMm;
        var packThick = m.AuxiliaryDiameterMm;
        var (_, flats, headH, nutH) = ResolveHexFastener(boltM);
        var washerThick = Math.Clamp(Math.Round((m.GapMm / 2.0 - packThick / 2.0) * 0.30, 2), 1.2, 2.2);
        var lugHeight = Round4(m.GapMm / 2.0 - packThick / 2.0 - washerThick);
        if (lugHeight < 1.5)
            throw new InvalidOperationException($"{m.Designation} 膜片间隙设置不足以布置凸台。");

        var halfBolts = m.ElementCount / 2;
        var lugOuterDia = Round4(Math.Min(m.OuterDiameterMm - 2.0 - m.PitchCircleMm, flats * 1.45));
        var lugDia = Math.Max(boltM * 2.0 + 2.0, Math.Min(lugOuterDia, m.OuterDiameterMm - m.PitchCircleMm - 1.0));

        var driveHalf = BuildDiscHalf(g, spec.DriveBore, spec.HubDiameterMm, m.OuterDiameterMm,
            m.FlangeThicknessMm, halfBolts, m.PitchCircleMm, boltM + 0.1, lugDia, lugHeight, facingPlusZ: true, postZRotateRad: 0);
        var drivenHalf = BuildDiscHalf(g, spec.DrivenBore, spec.HubDiameterMm, m.OuterDiameterMm,
            m.FlangeThicknessMm, halfBolts, m.PitchCircleMm, boltM + 0.1, lugDia, lugHeight, facingPlusZ: false, postZRotateRad: Math.Tau / m.ElementCount);
        var drivenPlaced = g.Reorient(drivenHalf, 0, 0, 1, 0, z: spec.DrivenFlangeStartZMm);

        var discInnerDia = Math.Max(spec.HubDiameterMm + 2.0, m.PitchCircleMm - lugDia - 1.0);
        var discPack = BuildDiscPack(g, discInnerDia / 2.0, m.OuterDiameterMm / 2.0 - 0.5, packThick,
            m.ElementCount, m.PitchCircleMm / 2.0, (boltM + 0.1) / 2.0);
        var washer = BuildRetainingRing(g, (boltM + 0.1) / 2.0, lugDia / 2.0, washerThick);

        var boltShankLen = m.FlangeThicknessMm + lugHeight + washerThick + packThick + nutH + 1.5;
        var drivenBolt = BuildHexBolt(g, boltM, boltShankLen, flats, headH);
        var driveBolt = g.Reorient(drivenBolt, 1, 0, 0, Math.PI);
        var nut = HexNut.BuildMetalBody(g, flats, nutH, boltM + 0.1, chamferEnds: true);

        var driveBoltPart = new Part("DriveBolt", driveBolt);
        var drivenBoltPart = new Part("DrivenBolt", drivenBolt);
        var washerPart = new Part("SpacerWasher", washer);
        var nutPart = new Part("Nut", nut);

        var midZ = spec.DriveFlangeEndZMm + m.GapMm / 2.0;
        var packStartZ = midZ - packThick / 2.0;
        var packEndZ = midZ + packThick / 2.0;

        var occurrences = new List<Occurrence>
        {
            new(new Part("DriveHalf", driveHalf)),
            new(new Part("DiscPack", discPack), new Position(Z: packStartZ)),
            new(new Part("DrivenHalf", drivenPlaced)),
        };

        var pitchR = m.PitchCircleMm / 2.0;
        var angleStep = Math.Tau / m.ElementCount;
        var driveFlangeRearZ = spec.DriveFlangeEndZMm - m.FlangeThicknessMm;
        var drivenFlangeRearZ = spec.DrivenFlangeStartZMm + m.FlangeThicknessMm;

        for (var k = 0; k < m.ElementCount; k++)
        {
            var angle = k * angleStep;
            var px = pitchR * Math.Cos(angle);
            var py = pitchR * Math.Sin(angle);
            if ((k & 1) == 0)
            {
                // 偶数孔位连主动端：螺栓头在膜片外侧（+Z），螺母在主动端法兰背侧
                occurrences.Add(new Occurrence(washerPart, new Position(X: px, Y: py, Z: packStartZ - washerThick, RotationZ: angle)));
                occurrences.Add(new Occurrence(driveBoltPart, new Position(X: px, Y: py, Z: packEndZ, RotationZ: angle)));
                occurrences.Add(new Occurrence(nutPart, new Position(X: px, Y: py, Z: driveFlangeRearZ - nutH, RotationZ: angle)));
            }
            else
            {
                // 奇数孔位连从动端：螺栓头在膜片主动侧（-Z），螺母在从动端法兰背侧
                occurrences.Add(new Occurrence(washerPart, new Position(X: px, Y: py, Z: packEndZ, RotationZ: angle)));
                occurrences.Add(new Occurrence(drivenBoltPart, new Position(X: px, Y: py, Z: packStartZ, RotationZ: angle)));
                occurrences.Add(new Occurrence(nutPart, new Position(X: px, Y: py, Z: drivenFlangeRearZ, RotationZ: angle)));
            }
        }

        return new Assembly(spec.ProductName, occurrences.ToArray());
    }

    private static Shape BuildFlangedHalfWithHoles(Geometry g, BoreSpec bore, double hubDia, double outerDia,
        double flangeThick, int holeCount, double holePitchDia, double holeDia, bool facingPlusZ,
        double spigotDia, double spigotHeight, double recessDepth)
    {
        var outerR = outerDia / 2.0;
        var boreR = bore.DiameterMm / 2.0;
        var hubR = Math.Min(outerR - 0.5, Math.Max(hubDia / 2.0, boreR + 2.5));
        var pitchR = holePitchDia / 2.0;
        var holeR = holeDia / 2.0;
        var hubLen = bore.LengthMm - flangeThick;
        var rimC = ClampChamfer(1.0, (outerR - pitchR - holeR) * 0.4, flangeThick * 0.25);

        // 轮毂主体（带轴孔与倒角）
        var hub = BuildHubCore(g, boreR, bore.ChamferMm, hubR, outerR, flangeThick, bore.LengthMm,
            spigotDia / 2.0, spigotHeight, recessDepth: 0);

        // 带圆周多孔的一次成型法兰盘（外环逆时针，中心交叠孔及圆周孔顺时针）
        var overlapInnerR = Math.Min(hubR - 0.3, Math.Max(boreR + 0.5, pitchR - holeR - 1.5));
        var loops = new List<SketchEdge[]>(holeCount + 2)
        {
            CircleLoopCcw(0, 0, outerR),
            CircleLoopCw(0, 0, overlapInnerR),
        };
        for (var k = 0; k < holeCount; k++)
        {
            var angle = k * Math.Tau / holeCount;
            loops.Add(CircleLoopCw(pitchR * Math.Cos(angle), pitchR * Math.Sin(angle), holeR));
        }

        var flange = g.RingPlate(loops.ToArray(), flangeThick);
        if (rimC >= 0.25)
            flange = ApplyOuterRimChamfer(g, flange, outerR, flangeThick, rimC);

        flange = g.Reorient(flange, 0, 0, 1, 0, z: hubLen);
        var body = g.Fuse(hub, flange);

        if (recessDepth > 0 && spigotDia > bore.DiameterMm + 1.6)
            body = g.Cut(body, g.Cylinder(spigotDia, bore.LengthMm - recessDepth, recessDepth + 0.5));

        if (!facingPlusZ)
            body = g.Reorient(body, 1, 0, 0, Math.PI, z: bore.LengthMm);
        body = CutKeyway(g, body, bore, -recessDepth - 1.0, bore.LengthMm + spigotHeight + recessDepth + 2.0);
        return g.UnifyFaces(body);
    }

    private static Shape BuildDiscHalf(Geometry g, BoreSpec bore, double hubDia, double outerDia,
        double flangeThick, int lugCount, double pitchDia, double holeDia, double lugDia, double lugHeight,
        bool facingPlusZ, double postZRotateRad)
    {
        var outerR = outerDia / 2.0;
        var boreR = bore.DiameterMm / 2.0;
        var hubR = Math.Max(hubDia / 2.0, boreR + 2.5);
        var pitchR = pitchDia / 2.0;
        var holeR = holeDia / 2.0;
        var hubLen = bore.LengthMm - flangeThick;
        var rimC = ClampChamfer(1.0, (outerR - pitchR - holeR) * 0.4, flangeThick * 0.25);

        var hub = BuildHubCore(g, boreR, bore.ChamferMm, hubR, outerR, flangeThick, bore.LengthMm, 0, 0, 0);

        var overlapInnerR = Math.Min(hubR - 0.3, Math.Max(boreR + 0.5, pitchR - lugDia / 2.0 - 1.0));
        var totalHoles = lugCount * 2;
        var loops = new List<SketchEdge[]>(lugCount + 2)
        {
            CircleLoopCcw(0, 0, outerR),
            CircleLoopCw(0, 0, overlapInnerR),
        };
        for (var k = 0; k < lugCount; k++)
        {
            var angle = 2 * k * Math.Tau / totalHoles;
            loops.Add(CircleLoopCw(pitchR * Math.Cos(angle), pitchR * Math.Sin(angle), holeR));
        }

        var flange = g.RingPlate(loops.ToArray(), flangeThick);
        if (rimC >= 0.25)
            flange = ApplyOuterRimChamfer(g, flange, outerR, flangeThick, rimC);
        flange = g.Reorient(flange, 0, 0, 1, 0, z: hubLen);
        var body = g.Fuse(hub, flange);

        // 加配对应数目的带孔精密传动凸台
        var lugLoop = new SketchEdge[][] { CircleLoopCcw(0, 0, lugDia / 2.0), CircleLoopCw(0, 0, holeR) };
        var singleLug = g.RingPlate(lugLoop, lugHeight + 0.3);
        for (var k = 0; k < lugCount; k++)
        {
            var angle = 2 * k * Math.Tau / totalHoles;
            var lx = pitchR * Math.Cos(angle);
            var ly = pitchR * Math.Sin(angle);
            body = g.Fuse(body, g.Reorient(singleLug, 0, 0, 1, angle, x: lx, y: ly, z: bore.LengthMm - 0.3));
        }

        if (!facingPlusZ)
            body = g.Reorient(body, 1, 0, 0, Math.PI, z: bore.LengthMm);
        if (Math.Abs(postZRotateRad) > 1e-9)
            body = g.Reorient(body, 0, 0, 1, postZRotateRad);
        body = CutKeyway(g, body, bore, -lugHeight - 1.0, bore.LengthMm + 2.0 * lugHeight + 2.0);
        return g.UnifyFaces(body);
    }

    private static Shape BuildHubCore(Geometry g, double boreR, double boreC, double hubR, double outerR,
        double flangeThick, double boreLen, double spigotR, double spigotHeight, double recessDepth)
    {
        var stepZ = boreLen - flangeThick;
        var hubC = ClampChamfer(1.0, (hubR - boreR) * 0.35, stepZ * 0.35);
        var overlapOuterR = Math.Min(outerR - 0.2, Math.Max(hubR + 0.8, boreR + 2.0));
        if (spigotHeight > 0 && overlapOuterR < spigotR + 0.5)
            overlapOuterR = Math.Min(outerR - 0.2, spigotR + 0.8);
        if (recessDepth > 0 && overlapOuterR < spigotR + 0.8)
            overlapOuterR = Math.Min(outerR - 0.2, spigotR + 1.2);

        var contour = new List<SketchEdge>
        {
            LineAt(boreR, boreC),
            LineAt(boreR + boreC, 0),
        };
        if (stepZ > 1.0)
        {
            contour.Add(hubC > 0 ? LineAt(hubR - hubC, 0) : LineAt(hubR, 0));
            if (hubC > 0) contour.Add(LineAt(hubR, hubC));
            contour.Add(LineAt(hubR, stepZ + 0.2));
            contour.Add(LineAt(overlapOuterR, stepZ + 0.2));
        }
        else
        {
            contour.Add(LineAt(overlapOuterR, 0));
        }

        if (spigotHeight > 0 && spigotR > boreR + 0.8)
        {
            var spC = ClampChamfer(0.5, spigotHeight * 0.25, (spigotR - boreR) * 0.25);
            contour.Add(LineAt(overlapOuterR, boreLen));
            contour.Add(LineAt(spigotR, boreLen));
            contour.Add(spC > 0 ? LineAt(spigotR, boreLen + spigotHeight - spC) : LineAt(spigotR, boreLen + spigotHeight));
            if (spC > 0) contour.Add(LineAt(spigotR - spC, boreLen + spigotHeight));
            contour.Add(LineAt(boreR + boreC, boreLen + spigotHeight));
            contour.Add(LineAt(boreR, boreLen + spigotHeight - boreC));
        }
        else if (recessDepth > 0 && spigotR > boreR + 0.8)
        {
            contour.Add(LineAt(overlapOuterR, boreLen));
            contour.Add(LineAt(spigotR, boreLen));
            contour.Add(LineAt(spigotR, boreLen - recessDepth));
            contour.Add(LineAt(boreR + boreC, boreLen - recessDepth));
            contour.Add(LineAt(boreR, boreLen - recessDepth - boreC));
        }
        else
        {
            contour.Add(LineAt(overlapOuterR, boreLen));
            contour.Add(LineAt(boreR + boreC, boreLen));
            contour.Add(LineAt(boreR, boreLen - boreC));
        }

        return g.RevolveMeridian(0, contour.ToArray());
    }

    private static Shape BuildDiscPack(Geometry g, double innerR, double outerR, double thickness,
        int boltCount, double pitchR, double holeR)
    {
        var loops = new List<SketchEdge[]>(boltCount + 2)
        {
            CircleLoopCcw(0, 0, outerR),
            CircleLoopCw(0, 0, innerR),
        };
        for (var k = 0; k < boltCount; k++)
        {
            var angle = k * Math.Tau / boltCount;
            loops.Add(CircleLoopCw(pitchR * Math.Cos(angle), pitchR * Math.Sin(angle), holeR));
        }
        return g.UnifyFaces(g.RingPlate(loops.ToArray(), thickness));
    }

    private static Shape BuildRetainingRing(Geometry g, double innerR, double outerR, double thickness)
    {
        var c = ClampChamfer(0.5, thickness * 0.25, (outerR - innerR) * 0.25);
        var contour = new List<SketchEdge> { LineAt(innerR, 0) };
        if (c > 0)
        {
            contour.Add(LineAt(outerR - c, 0));
            contour.Add(LineAt(outerR, c));
            contour.Add(LineAt(outerR, thickness - c));
            contour.Add(LineAt(outerR - c, thickness));
        }
        else
        {
            contour.Add(LineAt(outerR, 0));
            contour.Add(LineAt(outerR, thickness));
        }
        contour.Add(LineAt(innerR, thickness));
        return g.RevolveMeridian(0, contour.ToArray());
    }

    private static Shape BuildChamferedCylinderPin(Geometry g, double diameterMm, double lengthMm, double chamferMm)
    {
        var r = diameterMm / 2.0;
        var c = Math.Min(chamferMm, Math.Min(r * 0.3, lengthMm * 0.1));
        var shaft = g.Cylinder(diameterMm, c, lengthMm - 2.0 * c);
        var bot = g.Frustum(r - c, r, c, 0);
        var top = g.Frustum(r, r - c, c, lengthMm - c);
        return g.UnifyFaces(g.Fuse(shaft, g.Fuse(bot, top)));
    }

    private static Shape BuildShoulderPin(Geometry g, double pinDia, double driveFlangeT, double bodyLen,
        int nutM, double nutH, double gapMm)
    {
        var pinR = pinDia / 2.0;
        var threadR = nutM / 2.0;
        var collarR = Math.Min(pinR + 1.5, pinR * 1.15);
        var collarLen = Math.Clamp(Math.Round(gapMm * 0.55, 2), 1.2, Math.Max(1.2, gapMm - 0.5));
        var tipC = ClampChamfer(0.5, threadR * 0.2, 0.8);
        var bodyC = ClampChamfer(0.8, pinR * 0.18, 1.2);

        // 从 -nutH-1.5（外端紧固螺纹端）经主动端法兰、间隙内挡肩[driveFlangeT..driveFlangeT+collarLen]延伸到 +bodyLen（从动端弹性套内）
        return g.RevolveMeridian(0,
        [
            LineAt(0, -nutH - 1.5),
            LineAt(threadR - tipC, -nutH - 1.5),
            LineAt(threadR, -nutH - 1.5 + tipC),
            LineAt(threadR, 0),
            LineAt(pinR, 0),
            LineAt(pinR, driveFlangeT),
            LineAt(collarR, driveFlangeT),
            LineAt(collarR, driveFlangeT + collarLen),
            LineAt(pinR, driveFlangeT + collarLen),
            LineAt(pinR, bodyLen - bodyC),
            LineAt(pinR - bodyC, bodyLen),
            LineAt(0, bodyLen),
        ]);
    }

    private static Shape BuildGroovedSleeve(Geometry g, double innerDia, double outerDia, double lengthMm)
    {
        var rIn = innerDia / 2.0;
        var rOut = outerDia / 2.0;
        var rGroove = Math.Max(rIn + 1.2, rOut - Math.Max(1.0, (rOut - rIn) * 0.25));
        var c = ClampChamfer(0.5, (rOut - rIn) * 0.2, 1.0);
        var gSpan = lengthMm / 6.0;

        var contour = new List<SketchEdge>
        {
            LineAt(rIn, 0),
            LineAt(rOut - c, 0),
            LineAt(rOut, c),
            LineAt(rOut, gSpan * 1.5),
            LineAt(rGroove, gSpan * 1.9),
            LineAt(rGroove, gSpan * 2.5),
            LineAt(rOut, gSpan * 2.9),
            LineAt(rOut, gSpan * 3.5),
            LineAt(rGroove, gSpan * 3.9),
            LineAt(rGroove, gSpan * 4.5),
            LineAt(rOut, gSpan * 4.9),
            LineAt(rOut, lengthMm - c),
            LineAt(rOut - c, lengthMm),
            LineAt(rIn, lengthMm),
        };
        return g.RevolveMeridian(0, contour.ToArray());
    }

    private static Shape BuildHexBolt(Geometry g, double boltM, double shankLen, double flats, double headH)
    {
        var hex = g.HexPrism(flats, headH, -headH);
        var topR = flats / 2.0;
        hex = g.Intersect(hex, g.Frustum(topR, topR + Math.Sqrt(3) * headH, headH, -headH));

        var r = boltM / 2.0;
        var c = Math.Clamp(boltM * 0.08, 0.4, 1.0);
        var shank = g.Cylinder(boltM, 0, shankLen - c);
        var tip = g.Frustum(r, r - c, c, shankLen - c);
        return g.UnifyFaces(g.Fuse(hex, g.Fuse(shank, tip)));
    }

    private static Shape BuildAnnularSector(Geometry g, double innerR, double outerR, double a0, double a1, double height)
    {
        var mid = (a0 + a1) / 2.0;
        var p0 = Polar(innerR, a0);
        var p1 = Polar(outerR, a0);
        var pOuterMid = Polar(outerR, mid);
        var p2 = Polar(outerR, a1);
        var p3 = Polar(innerR, a1);
        var pInnerMid = Polar(innerR, mid);

        SketchEdge[] loop =
        [
            LineAt(p0.X, p0.Y),
            ArcAt(p1.X, p1.Y, pOuterMid.X, pOuterMid.Y),
            LineAt(p2.X, p2.Y),
            ArcAt(p3.X, p3.Y, pInnerMid.X, pInnerMid.Y),
        ];
        return g.RingPlate([loop], height);
    }

    private static Shape ApplyOuterRimChamfer(Geometry g, Shape ring, double outerR, double thickness, double chamferMm)
    {
        var toolOuter = outerR + 1.0;
        var toolInner = Math.Max(0.5, outerR - chamferMm);
        var botCut = g.RevolveMeridian(0,
        [
            LineAt(toolInner, -0.5),
            LineAt(toolOuter, -0.5),
            LineAt(toolOuter, chamferMm),
            LineAt(outerR, chamferMm),
            LineAt(toolInner, 0),
        ]);
        var topCut = g.Reorient(botCut, 1, 0, 0, Math.PI, z: thickness);
        return g.Cut(g.Cut(ring, botCut), topCut);
    }

    private static Shape CutKeyway(Geometry g, Shape body, BoreSpec bore, double zStart, double zHeight)
    {
        if (bore.Keyway is not { } kw)
            return body;
        var topY = bore.DiameterMm / 2.0 + kw.HubDepthMm;
        var keywayTool = g.Box(-kw.WidthMm / 2.0, 0, zStart, kw.WidthMm, topY, zHeight);
        return g.Cut(body, keywayTool);
    }

    private static void AddCircularFasteners(List<Occurrence> list, int count, double pitchRadius,
        Func<double, double, double, IEnumerable<Occurrence>> makeAt)
    {
        var step = Math.Tau / count;
        for (var k = 0; k < count; k++)
        {
            var angle = k * step;
            var px = pitchRadius * Math.Cos(angle);
            var py = pitchRadius * Math.Sin(angle);
            list.AddRange(makeAt(px, py, angle));
        }
    }

    private static (int NominalM, double AcrossFlatsMm, double HeadHeightMm, double NutHeightMm) ResolveHexFastener(int m) =>
        HexFastenerTable.First(row => row.NominalM == m);

    private static SketchEdge[] CircleLoopCcw(double cx, double cy, double r) =>
    [
        ArcAt(cx + r, cy, cx, cy + r),
        ArcAt(cx - r, cy, cx, cy - r),
    ];

    private static SketchEdge[] CircleLoopCw(double cx, double cy, double r) =>
    [
        ArcAt(cx + r, cy, cx, cy - r),
        ArcAt(cx - r, cy, cx, cy + r),
    ];

    private static (double X, double Y) Polar(double r, double angle) =>
        (r * Math.Cos(angle), r * Math.Sin(angle));

    private static double ClampChamfer(double preferred, double maxRadial, double maxAxial)
    {
        var max = Math.Min(maxRadial, maxAxial);
        return max < 0.35 ? 0 : Math.Min(preferred, Round4(max));
    }

    private static double Round4(double value) => Math.Round(value, 4, MidpointRounding.AwayFromZero);
}
