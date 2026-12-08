using System.Globalization;
using static Compago.SketchEdge;
using static Compago.TransmissionSprocket;

namespace Compago;

/// <summary>
/// 依据国家标准构建常用传动件齿轮与齿条（全部采用 GB/T 标准模数与 20° 压力角基本齿廓）：
/// 1. spur：直齿圆柱齿轮（GB/T 1356-2001 / GB/T 1357-2008 / GB/T 10095.1）；
/// 2. helical：斜齿圆柱齿轮（GB/T 1356-2001 / GB/T 1357-2008）；
/// 3. herringbone：人字齿轮 / 双斜齿圆柱齿轮（带中心退刀槽，GB/T 1356-2001 / GB/T 1357-2008）；
/// 4. internal：内啮合直齿圆柱齿轮 / 内齿圈（GB/T 1356-2001 / GB/T 1357-2008）；
/// 5. bevel：直齿锥齿轮（90° 轴交角，GB/T 12368-1990 / GB/T 12369-1990）；
/// 6. rack：直齿条（GB/T 1356-2001 / GB/T 1357-2008）。
/// 轴装圆柱齿轮支持实心/腹板/孔板/轮辐（solid/web/holed/spoked）、A/B/C 轮毂、GB/T 6403.4 倒角与 GB/T 1095 平键键槽。
/// </summary>
internal static class TransmissionGear
{
    internal const string DefaultType = "spur";
    internal const string DefaultStructure = "auto";
    internal const string DefaultHubType = "auto";
    internal const double PressureAngleDeg = 20.0;
    internal const double AddendumFactor = 1.0;
    internal const double CylindricalClearanceFactor = 0.25;
    internal const double CylindricalRootFilletFactor = 0.38;
    internal const double BevelClearanceFactor = 0.20;
    internal const double DefaultHelicalAngleDeg = 15.0;
    internal const double DefaultHerringboneAngleDeg = 25.0;

    internal static readonly string[] AllowedTypes = ["spur", "helical", "herringbone", "internal", "bevel", "rack"];
    internal static readonly string[] AllowedStructures = ["auto", "solid", "web", "holed", "spoked"];
    internal static readonly string[] AllowedHubTypes = ["auto", "a", "b", "c"];
    internal static readonly string[] AllowedHands = ["right", "left"];

    // GB/T 1357-2008 第一系列与第二系列标准模数（同时覆盖 GB/T 12368-1990 常用锥齿轮模数，mm）
    internal static readonly double[] StandardModulesMm =
    [
        0.5, 0.6, 0.7, 0.8, 0.9,
        1.0, 1.25, 1.5, 1.75, 2.0, 2.25, 2.5, 2.75, 3.0, 3.5, 4.0, 4.5, 5.0, 5.5, 6.0,
        7.0, 8.0, 9.0, 10.0, 11.0, 12.0, 14.0, 16.0, 18.0, 20.0,
    ];

    internal sealed record GearSpec(
        string GearType,
        string FamilyLabel,
        string Standard,
        double NormalModuleMm,
        double TransverseModuleMm,
        int Teeth,
        int? MateTeeth,
        double NormalPressureAngleDeg,
        double TransversePressureAngleDeg,
        double HelixAngleDeg,
        string? Hand,
        double ProfileShift,
        double PitchDiameterMm,
        double BaseDiameterMm,
        double TipDiameterMm,
        double RootDiameterMm,
        double OuterDiameterMm,
        double FaceWidthMm,
        double OverallLengthMm,
        double TotalHeightMm,
        double PitchLengthMm,
        double? PitchConeAngleDeg,
        double? FaceConeAngleDeg,
        double? RootConeAngleDeg,
        double? OuterConeDistanceMm,
        double? GrooveWidthMm,
        double? GrooveDepthMm,
        string Structure,
        double RimInnerDiameterMm,
        double WebThicknessMm,
        double WebFilletMm,
        int FeatureCount,
        double FeatureSizeMm,
        double FeatureSecondarySizeMm,
        double? HolePitchDiameterMm,
        double HoleChamferMm,
        string HubType,
        double HubDiameterMm,
        double HubChamferMm,
        double BottomHubChamferMm,
        double RimStartZMm,
        double ToothStartZMm,
        double ToothEndChamferMm,
        double? BoreDiameterMm,
        double BoreChamferMm,
        KeywaySpec? Keyway)
    {
        internal string ProductName => GearType switch
        {
            "rack" => FormattableString.Invariant($"GearRack-m{NormalModuleMm:0.##}-z{Teeth}-w{FaceWidthMm:0.##}"),
            "internal" => FormattableString.Invariant($"InternalGear-m{NormalModuleMm:0.##}-z{Teeth}-D{OuterDiameterMm:0.##}"),
            "bevel" => FormattableString.Invariant($"BevelGear-m{NormalModuleMm:0.##}-z{Teeth}-m{MateTeeth}-d{BoreDiameterMm:0.##}"),
            "helical" => FormattableString.Invariant($"HelicalGear-m{NormalModuleMm:0.##}-z{Teeth}-b{HelixAngleDeg:0.##}{(Hand == "left" ? "L" : "R")}-{HubType.ToUpperInvariant()}"),
            "herringbone" => FormattableString.Invariant($"HerringboneGear-m{NormalModuleMm:0.##}-z{Teeth}-b{HelixAngleDeg:0.##}-{HubType.ToUpperInvariant()}"),
            _ => FormattableString.Invariant($"SpurGear-m{NormalModuleMm:0.##}-z{Teeth}-{HubType.ToUpperInvariant()}-d{BoreDiameterMm:0.##}"),
        };
    }

    internal static GearSpec Resolve(
        string gearType,
        double moduleMm,
        int teeth,
        double? widthMm = null,
        double? helixAngleDeg = null,
        string? hand = null,
        int? mateTeeth = null,
        double? outerDiameterMm = null,
        double? heightMm = null,
        double profileShift = 0.0,
        string structure = DefaultStructure,
        string hubType = DefaultHubType,
        double? boreMm = null,
        bool keyway = false)
    {
        var type = (gearType ?? DefaultType).Trim().ToLowerInvariant();
        if (!AllowedTypes.Contains(type, StringComparer.Ordinal))
            throw new ArgumentException($"type 可选 {string.Join("、", AllowedTypes)}。");

        if (!double.IsFinite(moduleMm) || !StandardModulesMm.Any(m => Math.Abs(m - moduleMm) < 1e-6))
            throw new ArgumentException(
                $"module_mm 须符合 GB/T 1357-2008 标准模数：{string.Join("、", StandardModulesMm.Select(m => m.ToString("0.##", CultureInfo.InvariantCulture)))}。");
        var mn = StandardModulesMm.First(m => Math.Abs(m - moduleMm) < 1e-6);

        if (!double.IsFinite(profileShift) || profileShift < -0.5 || profileShift > 1.0)
            throw new ArgumentException("profile_shift 须在 -0.5 至 +1.0 之间。");
        if (type is "bevel" or "rack" && Math.Abs(profileShift) > 1e-6)
            throw new ArgumentException($"{type} 暂按标准零变位齿廓生成，请省略 profile_shift 或设为 0。");

        var normStructure = (structure ?? DefaultStructure).Trim().ToLowerInvariant();
        if (!AllowedStructures.Contains(normStructure, StringComparer.Ordinal))
            throw new ArgumentException($"structure 可选 {string.Join("、", AllowedStructures)}。");

        var normHub = (hubType ?? DefaultHubType).Trim().ToLowerInvariant();
        if (!AllowedHubTypes.Contains(normHub, StringComparer.Ordinal))
            throw new ArgumentException($"hub_type 可选 {string.Join("、", AllowedHubTypes)}。");

        if (helixAngleDeg is not null && type is not ("helical" or "herringbone"))
            throw new ArgumentException("仅 helical 与 herringbone 支持 helix_angle_deg。");
        if (hand is not null && type != "helical")
            throw new ArgumentException("仅 helical 支持 hand（right / left）。");
        if (mateTeeth is not null && type != "bevel")
            throw new ArgumentException("仅 bevel 直齿锥齿轮支持 mate_teeth。");
        if (outerDiameterMm is not null && type != "internal")
            throw new ArgumentException("仅 internal 内齿圈支持 outer_diameter_mm。");
        if (heightMm is not null && type != "rack")
            throw new ArgumentException("仅 rack 直齿条支持 height_mm。");

        if (type == "rack")
            return ResolveRack(mn, teeth, widthMm, heightMm, normStructure, normHub, boreMm, keyway);
        if (type == "internal")
            return ResolveInternal(mn, teeth, widthMm, outerDiameterMm, profileShift, normStructure, normHub, boreMm, keyway);
        if (type == "bevel")
            return ResolveBevel(mn, teeth, widthMm, mateTeeth, normStructure, normHub, boreMm, keyway);

        return ResolveExternalCylindrical(type, mn, teeth, widthMm, helixAngleDeg, hand, profileShift,
            normStructure, normHub, boreMm, keyway);
    }

    private static GearSpec ResolveExternalCylindrical(
        string type,
        double mn,
        int teeth,
        double? widthMm,
        double? helixAngleDeg,
        string? hand,
        double profileShift,
        string structure,
        string hubType,
        double? boreMm,
        bool keyway)
    {
        if (teeth is < 10 or > 150)
            throw new ArgumentException("圆柱齿轮 teeth 可选 10–150。");

        double betaDeg = 0.0;
        string? resolvedHand = null;
        if (type == "helical")
        {
            betaDeg = helixAngleDeg ?? DefaultHelicalAngleDeg;
            if (!double.IsFinite(betaDeg) || betaDeg < 5.0 || betaDeg > 35.0)
                throw new ArgumentException("斜齿轮 helix_angle_deg 可选 5°–35°。");
            resolvedHand = (hand ?? "right").Trim().ToLowerInvariant();
            if (!AllowedHands.Contains(resolvedHand, StringComparer.Ordinal))
                throw new ArgumentException("hand 可选 right（右旋）或 left（左旋）。");
        }
        else if (type == "herringbone")
        {
            betaDeg = helixAngleDeg ?? DefaultHerringboneAngleDeg;
            if (!double.IsFinite(betaDeg) || betaDeg < 10.0 || betaDeg > 35.0)
                throw new ArgumentException("人字齿轮 helix_angle_deg 可选 10°–35°。");
        }

        var betaRad = betaDeg * Math.PI / 180.0;
        var cosBeta = Math.Cos(betaRad);
        var alphaNRad = PressureAngleDeg * Math.PI / 180.0;
        var alphaTRad = Math.Atan(Math.Tan(alphaNRad) / cosBeta);
        var alphaTDeg = alphaTRad * 180.0 / Math.PI;

        var mt = mn / cosBeta;
        var pitchDia = mt * teeth;
        var baseDia = pitchDia * Math.Cos(alphaTRad);
        var tipDia = pitchDia + 2.0 * (AddendumFactor + profileShift) * mn;
        var rootDia = pitchDia - 2.0 * (AddendumFactor + CylindricalClearanceFactor - profileShift) * mn;

        // 校核齿顶变尖与最小齿根空间
        var tipHalfAngle = (Math.PI / 2.0 + 2.0 * profileShift * Math.Tan(alphaNRad)) / teeth
            + Involute(alphaTRad) - Involute(Math.Acos(Math.Clamp(baseDia / tipDia, -1.0, 1.0)));
        if (tipHalfAngle < 0.004)
            throw new ArgumentException("当前齿数与变位系数导致齿顶过尖，请增大 teeth 或减小 profile_shift。");
        if (rootDia <= 2.0 * mn)
            throw new ArgumentException("当前齿数与模数组合齿根圆过小。");

        double? grooveWidth = null;
        double? grooveDepth = null;
        double faceWidth;
        if (type == "herringbone")
        {
            grooveWidth = Round2(Math.Max(2.0, 1.4 * mn));
            grooveDepth = Round2(0.35 * mn);
            var minFace = Round2(grooveWidth.Value + Math.Max(6.0, 5.0 * mn));
            faceWidth = widthMm ?? Round2(Math.Max(minFace, Math.Min(16.0 * mn, 0.9 * pitchDia)));
            if (!double.IsFinite(faceWidth) || faceWidth < minFace || faceWidth > 400.0)
                throw new ArgumentException($"人字齿轮 width_mm 可选 {minFace:0.##}–400 mm。");
        }
        else
        {
            var minFace = Round2(Math.Max(3.0, 2.0 * mn));
            faceWidth = widthMm ?? Round2(Math.Max(minFace, Math.Min(10.0 * mn, 0.85 * pitchDia)));
            if (!double.IsFinite(faceWidth) || faceWidth < minFace || faceWidth > 400.0)
                throw new ArgumentException($"齿轮 width_mm 可选 {minFace:0.##}–400 mm。");
        }

        var resolvedHub = hubType == "auto" ? "b" : hubType;
        var minRimThickness = Round2(Math.Max(2.2, 2.2 * mn));
        var rimRootBase = rootDia - 2.0 * (grooveDepth ?? 0.0);
        var maxOuterBoundary = rimRootBase - 2.0 * minRimThickness;

        double bore;
        if (boreMm is { } reqBore)
        {
            if (!double.IsFinite(reqBore) || reqBore <= 0)
                throw new ArgumentException("bore_mm 必须是有限正数。");
            bore = reqBore;
        }
        else
        {
            bore = PickPreferredBore(Math.Min(0.45 * rimRootBase, maxOuterBoundary));
        }

        var keywaySpec = ResolveKeyway(bore, keyway);
        var minWall = Math.Max(2.0, 1.2 * mn);
        var requiredRadius = bore / 2.0 + (keywaySpec?.HubDepthMm ?? 0.0) + minWall;
        var maxAllowedBore = rimRootBase - 2.0 * ((keywaySpec?.HubDepthMm ?? 0.0) + minWall);
        if (2.0 * requiredRadius > rimRootBase - 1e-6)
        {
            var hint = maxAllowedBore >= 3
                ? $"当前最大允许 bore_mm 约为 {Math.Floor(maxAllowedBore * 10) / 10:0.#} mm。"
                : "当前齿数与模数空间不足以开设所选轴孔或键槽。";
            throw new ArgumentException($"bore_mm={bore:0.##} 超出齿轮最小壁厚限制。{hint}");
        }

        var rimThickness = Round2(Math.Max(minRimThickness, 0.025 * tipDia + 2.0 * mn));
        var rawRimInnerDia = Round2(rimRootBase - 2.0 * rimThickness);
        var targetHubDia = Round2(Math.Min(rimRootBase - 1.0, Math.Max(2.0 * requiredRadius + 1.0, 1.65 * bore)));
        var radialSpan = (rawRimInnerDia - targetHubDia) / 2.0;

        string chosenStructure;
        if (structure == "auto")
        {
            if (faceWidth < 8.0 || radialSpan < 10.0 || tipDia <= 2.4 * bore + 14.0)
                chosenStructure = "solid";
            else if (radialSpan < 22.0 || tipDia < 150.0)
                chosenStructure = "web";
            else if (tipDia <= 320.0)
                chosenStructure = "holed";
            else
                chosenStructure = "spoked";
        }
        else
        {
            chosenStructure = structure;
            if (chosenStructure != "solid" && faceWidth < 8.0)
                throw new ArgumentException($"当前齿宽 {faceWidth:0.##} mm 小于 8 mm，请选用 solid 实心结构。");
            if (chosenStructure == "web" && radialSpan < 6.0)
                throw new ArgumentException("当前径向环宽不足以形成腹板凹槽，请增加齿数或选用 solid。");
            if (chosenStructure == "holed" && radialSpan < 14.0)
                throw new ArgumentException("当前径向环宽不足以在腹板上布置减重孔，请增加齿数或选用 web/solid。");
            if (chosenStructure == "spoked" && radialSpan < 18.0)
                throw new ArgumentException("当前径向环宽不足以布置轮辐，请增加齿数或选用 holed/web。");
        }

        var hubDia = chosenStructure == "solid" && resolvedHub == "a"
            ? Round4(rimRootBase)
            : targetHubDia;

        var webThickness = chosenStructure is "web" or "holed"
            ? Round2(Math.Min(faceWidth - 3.0, Math.Max(3.5, Math.Min(0.45 * faceWidth, 0.28 * faceWidth + 2.0))))
            : 0.0;
        var radialWebSpan = (rawRimInnerDia - hubDia) / 2.0;
        var recessDepth = (faceWidth - webThickness) / 2.0;
        var webFillet = chosenStructure is "web" or "holed"
            ? ClampChamfer(2.0, 0.28 * radialWebSpan, 0.38 * recessDepth)
            : 0.0;
        if (webFillet > 0 && webFillet < 0.3)
            webFillet = 0.0;

        int featureCount = 0;
        double featureSize = 0.0;
        double featureSecondary = 0.0;
        double? holePitchDia = null;
        double holeChamfer = 0.0;

        if (chosenStructure == "holed")
        {
            featureCount = tipDia >= 220.0 ? 6 : 4;
            var pitchRadius = (hubDia + rawRimInnerDia) / 4.0;
            holePitchDia = Round2(2.0 * pitchRadius);
            var maxCircumferentialHole = 0.45 * (Math.Tau * pitchRadius / featureCount);
            featureSize = RoundHalf(Math.Min(0.55 * radialWebSpan, maxCircumferentialHole));
            if (featureSize < 5.5)
                throw new ArgumentException("当前孔径过小，不足以开设工艺减重孔，请增加齿数或改用 web。");
            holeChamfer = ClampChamfer(StandardChamferMm(featureSize), 0.12 * featureSize, 0.22 * webThickness);
        }
        else if (chosenStructure == "spoked")
        {
            featureCount = tipDia >= 420.0 ? 8 : (tipDia >= 280.0 ? 6 : 4);
            var maxAxial = Math.Max(4.0, 0.85 * faceWidth);
            var majorAxial = Round2(Math.Min(maxAxial, Math.Max(10.0, 0.68 * faceWidth)));
            var minorTangential = Round2(Math.Min(majorAxial * 0.85,
                Math.Min(0.55 * radialWebSpan,
                Math.Min(0.65 * Math.PI * hubDia / featureCount, Math.Max(6.0, 0.035 * tipDia + 5.0)))));
            if (minorTangential < 5.0)
                minorTangential = Math.Min(majorAxial, 5.0);
            featureSize = majorAxial;
            featureSecondary = minorTangential;
        }

        double overallLength;
        double rimStartZ;
        if (resolvedHub == "a")
        {
            overallLength = faceWidth;
            rimStartZ = 0.0;
        }
        else if (resolvedHub == "b")
        {
            var ext = RoundHalf(Math.Max(4.0, Math.Max(0.35 * faceWidth, 0.55 * bore)));
            overallLength = Round2(faceWidth + ext);
            rimStartZ = 0.0;
        }
        else
        {
            var side = RoundHalf(Math.Max(3.0, Math.Max(0.22 * faceWidth, 0.35 * bore)));
            overallLength = Round2(faceWidth + 2.0 * side);
            rimStartZ = side;
        }

        var boreWallMm = ((chosenStructure == "solid" && resolvedHub == "a" ? rimRootBase : hubDia) - bore) / 2.0;
        var boreChamfer = ClampChamfer(StandardChamferMm(bore), boreWallMm * 0.38, overallLength * 0.22);

        double hubChamfer = 0.0;
        double bottomHubChamfer = 0.0;
        var nominalHubC = StandardChamferMm(hubDia);
        var radialHubLimit = (hubDia - bore) / 2.0 - boreChamfer;
        if (resolvedHub == "c")
        {
            var c = ClampChamfer(nominalHubC, radialHubLimit * 0.55, rimStartZ * 0.40);
            hubChamfer = c;
            bottomHubChamfer = c;
        }
        else if (resolvedHub == "b")
        {
            hubChamfer = ClampChamfer(nominalHubC, radialHubLimit * 0.55, (overallLength - faceWidth) * 0.40);
            if (chosenStructure != "solid")
            {
                var bottomLimit = chosenStructure == "spoked"
                    ? overallLength * 0.20
                    : ((rimStartZ + faceWidth / 2.0) - webThickness / 2.0 - webFillet) * 0.40;
                bottomHubChamfer = ClampChamfer(nominalHubC, radialHubLimit * 0.50, Math.Max(0, bottomLimit));
            }
        }
        else if (chosenStructure != "solid")
        {
            var spanLimit = chosenStructure == "spoked" ? faceWidth * 0.20 : (recessDepth - webFillet) * 0.40;
            var c = ClampChamfer(nominalHubC, radialHubLimit * 0.50, Math.Max(0, spanLimit));
            hubChamfer = c;
            bottomHubChamfer = c;
        }

        var toothEndChamfer = ClampChamfer(0.25 * mn, 0.5 * mn, faceWidth * 0.10);
        if (type == "herringbone")
            toothEndChamfer = ClampChamfer(0.25 * mn, 0.5 * mn, (faceWidth - grooveWidth!.Value) * 0.08);

        var (familyLabel, standard) = type switch
        {
            "helical" => ("斜齿圆柱齿轮", "GB/T 1356-2001 / GB/T 1357-2008"),
            "herringbone" => ("人字齿轮", "GB/T 1356-2001 / GB/T 1357-2008"),
            _ => ("直齿圆柱齿轮", "GB/T 1356-2001 / GB/T 1357-2008"),
        };

        return new GearSpec(
            GearType: type,
            FamilyLabel: familyLabel,
            Standard: standard,
            NormalModuleMm: mn,
            TransverseModuleMm: Round4(mt),
            Teeth: teeth,
            MateTeeth: null,
            NormalPressureAngleDeg: PressureAngleDeg,
            TransversePressureAngleDeg: Round4(alphaTDeg),
            HelixAngleDeg: betaDeg,
            Hand: resolvedHand,
            ProfileShift: profileShift,
            PitchDiameterMm: Round4(pitchDia),
            BaseDiameterMm: Round4(baseDia),
            TipDiameterMm: Round4(tipDia),
            RootDiameterMm: Round4(rootDia),
            OuterDiameterMm: Round4(tipDia),
            FaceWidthMm: faceWidth,
            OverallLengthMm: overallLength,
            TotalHeightMm: 0,
            PitchLengthMm: 0,
            PitchConeAngleDeg: null,
            FaceConeAngleDeg: null,
            RootConeAngleDeg: null,
            OuterConeDistanceMm: null,
            GrooveWidthMm: grooveWidth,
            GrooveDepthMm: grooveDepth,
            Structure: chosenStructure,
            RimInnerDiameterMm: rawRimInnerDia,
            WebThicknessMm: webThickness,
            WebFilletMm: webFillet,
            FeatureCount: featureCount,
            FeatureSizeMm: featureSize,
            FeatureSecondarySizeMm: featureSecondary,
            HolePitchDiameterMm: holePitchDia,
            HoleChamferMm: holeChamfer,
            HubType: resolvedHub,
            HubDiameterMm: hubDia,
            HubChamferMm: hubChamfer,
            BottomHubChamferMm: bottomHubChamfer,
            RimStartZMm: rimStartZ,
            ToothStartZMm: rimStartZ,
            ToothEndChamferMm: toothEndChamfer,
            BoreDiameterMm: Round4(bore),
            BoreChamferMm: boreChamfer,
            Keyway: keywaySpec);
    }

    private static GearSpec ResolveInternal(
        double mn,
        int teeth,
        double? widthMm,
        double? outerDiameterMm,
        double profileShift,
        string structure,
        string hubType,
        double? boreMm,
        bool keyway)
    {
        if (teeth is < 24 or > 160)
            throw new ArgumentException("内齿圈 teeth 可选 24–160。");
        if (structure != "auto")
            throw new ArgumentException("internal 内齿圈不支持 structure，请使用 auto。");
        if (hubType != "auto")
            throw new ArgumentException("internal 内齿圈不支持 hub_type，请使用 auto。");
        if (boreMm is not null)
            throw new ArgumentException("internal 内齿圈由内齿节圆决定内孔空间，请省略 bore_mm。");
        if (keyway)
            throw new ArgumentException("internal 内齿圈不支持中心平键键槽（keyway=true）。");

        var alphaRad = PressureAngleDeg * Math.PI / 180.0;
        var pitchDia = mn * teeth;
        var baseDia = pitchDia * Math.Cos(alphaRad);
        var tipDia = pitchDia - 2.0 * (AddendumFactor - profileShift) * mn;
        var rootDia = pitchDia + 2.0 * (AddendumFactor + CylindricalClearanceFactor + profileShift) * mn;

        var minRim = Math.Max(3.0, 2.5 * mn);
        var minOuter = Round2(rootDia + 2.0 * minRim);
        var outerDia = outerDiameterMm ?? Round2(rootDia + Math.Max(8.0, 5.0 * mn));
        if (!double.IsFinite(outerDia) || outerDia < minOuter - 1e-6 || outerDia > 1500.0)
            throw new ArgumentException($"internal 外径 outer_diameter_mm 须在 {minOuter:0.##}–1500 mm（最小壁厚 {minRim:0.##} mm）。");

        var minFace = Round2(Math.Max(3.0, 2.0 * mn));
        var faceWidth = widthMm ?? Round2(Math.Max(minFace, Math.Min(8.0 * mn, 0.5 * pitchDia)));
        if (!double.IsFinite(faceWidth) || faceWidth < minFace || faceWidth > 300.0)
            throw new ArgumentException($"internal 齿宽 width_mm 可选 {minFace:0.##}–300 mm。");

        var rimChamfer = ClampChamfer(StandardChamferMm(outerDia), (outerDia - rootDia) * 0.22, faceWidth * 0.20);
        var tipChamfer = ClampChamfer(0.2 * mn, 0.4 * mn, faceWidth * 0.10);

        return new GearSpec(
            GearType: "internal",
            FamilyLabel: "内啮合直齿圆柱齿轮",
            Standard: "GB/T 1356-2001 / GB/T 1357-2008",
            NormalModuleMm: mn,
            TransverseModuleMm: mn,
            Teeth: teeth,
            MateTeeth: null,
            NormalPressureAngleDeg: PressureAngleDeg,
            TransversePressureAngleDeg: PressureAngleDeg,
            HelixAngleDeg: 0,
            Hand: null,
            ProfileShift: profileShift,
            PitchDiameterMm: Round4(pitchDia),
            BaseDiameterMm: Round4(baseDia),
            TipDiameterMm: Round4(tipDia),
            RootDiameterMm: Round4(rootDia),
            OuterDiameterMm: Round4(outerDia),
            FaceWidthMm: faceWidth,
            OverallLengthMm: faceWidth,
            TotalHeightMm: 0,
            PitchLengthMm: 0,
            PitchConeAngleDeg: null,
            FaceConeAngleDeg: null,
            RootConeAngleDeg: null,
            OuterConeDistanceMm: null,
            GrooveWidthMm: null,
            GrooveDepthMm: null,
            Structure: "solid",
            RimInnerDiameterMm: rootDia,
            WebThicknessMm: 0,
            WebFilletMm: 0,
            FeatureCount: 0,
            FeatureSizeMm: 0,
            FeatureSecondarySizeMm: 0,
            HolePitchDiameterMm: null,
            HoleChamferMm: 0,
            HubType: "none",
            HubDiameterMm: 0,
            HubChamferMm: rimChamfer,
            BottomHubChamferMm: rimChamfer,
            RimStartZMm: 0,
            ToothStartZMm: 0,
            ToothEndChamferMm: tipChamfer,
            BoreDiameterMm: null,
            BoreChamferMm: 0,
            Keyway: null);
    }

    private static GearSpec ResolveBevel(
        double mn,
        int teeth,
        double? widthMm,
        int? mateTeeth,
        string structure,
        string hubType,
        double? boreMm,
        bool keyway)
    {
        if (mn < 1.0 - 1e-6)
            throw new ArgumentException("直齿锥齿轮（GB/T 12368）module_mm 最小支持 1 mm。");
        if (teeth is < 12 or > 80)
            throw new ArgumentException("直齿锥齿轮 teeth 可选 12–80。");
        if (structure != "auto")
            throw new ArgumentException("bevel 直齿锥齿轮不支持轮体 structure，请使用 auto。");
        if (hubType is not ("auto" or "a" or "b"))
            throw new ArgumentException("bevel 直齿锥齿轮 hub_type 可选 auto、a（平背）或 b（带后轮毂）。");

        var z2 = mateTeeth ?? teeth;
        if (z2 is < 12 or > 120)
            throw new ArgumentException("bevel mate_teeth 可选 12–120。");

        var deltaRad = Math.Atan2(teeth, z2);
        var deltaDeg = deltaRad * 180.0 / Math.PI;
        var pitchDia = mn * teeth;
        var outerConeDist = pitchDia / (2.0 * Math.Sin(deltaRad));

        var ha = AddendumFactor * mn;
        var hf = (AddendumFactor + BevelClearanceFactor) * mn;
        var thetaARad = Math.Atan(ha / outerConeDist);
        var thetaFRad = Math.Atan(hf / outerConeDist);
        var faceConeDeg = (deltaRad + thetaARad) * 180.0 / Math.PI;
        var rootConeDeg = (deltaRad - thetaFRad) * 180.0 / Math.PI;
        if (rootConeDeg < 5.0)
            throw new ArgumentException("当前齿数比过大导致锥齿轮根锥角过小，请增大 teeth 或减小 mate_teeth。");

        var cosDelta = Math.Cos(deltaRad);
        var sinDelta = Math.Sin(deltaRad);
        var tipDia = pitchDia + 2.0 * ha * cosDelta;
        var rootDia = pitchDia - 2.0 * hf * cosDelta;

        var maxFace = Round2(Math.Min(0.32 * outerConeDist, 12.0 * mn));
        var minFace = Round2(Math.Max(3.0, 2.0 * mn));
        if (maxFace < minFace)
            throw new ArgumentException("当前锥距不足以形成标准齿宽。");
        var faceWidth = widthMm ?? Round2(Math.Clamp(0.28 * outerConeDist, minFace, Math.Min(maxFace, 10.0 * mn)));
        if (!double.IsFinite(faceWidth) || faceWidth < minFace || faceWidth > maxFace + 1e-6)
            throw new ArgumentException($"bevel 齿宽 width_mm 可选 {minFace:0.##}–{maxFace:0.##} mm（不超过外锥距 0.32R）。");

        var innerConeDist = outerConeDist - faceWidth;
        var innerRootDia = 2.0 * innerConeDist * Math.Sin(deltaRad - thetaFRad);
        var resolvedHub = hubType == "auto" ? "b" : hubType;
        var minWall = Math.Max(2.0, 1.2 * mn);
        var maxBoreBound = innerRootDia - 2.0 * minWall;

        double bore;
        if (boreMm is { } reqBore)
        {
            if (!double.IsFinite(reqBore) || reqBore <= 0)
                throw new ArgumentException("bore_mm 必须是有限正数。");
            bore = reqBore;
        }
        else
        {
            bore = PickPreferredBore(Math.Min(0.45 * innerRootDia, maxBoreBound));
        }

        var keywaySpec = ResolveKeyway(bore, keyway);
        var requiredDia = bore + 2.0 * ((keywaySpec?.HubDepthMm ?? 0.0) + minWall);
        var maxAllowedBore = innerRootDia - 2.0 * ((keywaySpec?.HubDepthMm ?? 0.0) + minWall);
        if (requiredDia > innerRootDia - 1e-6)
        {
            var hint = maxAllowedBore >= 3
                ? $"当前小端根锥限制最大允许 bore_mm 约为 {Math.Floor(maxAllowedBore * 10) / 10:0.#} mm。"
                : "当前锥齿轮小端空间不足以开设所选轴孔或键槽。";
            throw new ArgumentException($"bore_mm={bore:0.##} 超出直齿锥齿轮最小壁厚限制。{hint}");
        }

        // 轴向尺寸：Z=0 为安装端面，向 +Z 延伸至大端齿顶、轮齿与小端
        var backExtension = resolvedHub == "b"
            ? RoundHalf(Math.Max(4.0, Math.Max(0.40 * faceWidth, 0.65 * bore)))
            : Round2(Math.Max(2.5, 1.2 * mn));
        var backTipZ = backExtension;
        var outerPitchZ = backTipZ + ha * sinDelta;
        var apexZ = outerPitchZ + (pitchDia / 2.0) / Math.Tan(deltaRad);
        var innerRootZ = apexZ - innerConeDist * Math.Cos(deltaRad - thetaFRad);
        var innerTipZ = apexZ - innerConeDist * Math.Cos(deltaRad + thetaARad);
        var overallLength = Round4(Math.Max(innerRootZ, innerTipZ));

        var backRootR = rootDia / 2.0;
        var hubDia = resolvedHub == "b"
            ? Round2(Math.Min(rootDia - 0.8, Math.Max(requiredDia + 1.5, Math.Min(0.82 * rootDia, 1.75 * bore))))
            : Round4(rootDia);
        if (hubDia < requiredDia + 0.5)
            hubDia = Round2(Math.Min(tipDia - 0.5, requiredDia + 1.0));

        var boreChamfer = ClampChamfer(StandardChamferMm(bore), (hubDia - bore) * 0.30, overallLength * 0.15);
        var hubChamfer = resolvedHub == "b"
            ? ClampChamfer(StandardChamferMm(hubDia), (hubDia - bore) * 0.25, backExtension * 0.35)
            : 0.0;

        return new GearSpec(
            GearType: "bevel",
            FamilyLabel: "直齿锥齿轮",
            Standard: "GB/T 12368-1990 / GB/T 12369-1990",
            NormalModuleMm: mn,
            TransverseModuleMm: mn,
            Teeth: teeth,
            MateTeeth: z2,
            NormalPressureAngleDeg: PressureAngleDeg,
            TransversePressureAngleDeg: PressureAngleDeg,
            HelixAngleDeg: 0,
            Hand: null,
            ProfileShift: 0,
            PitchDiameterMm: Round4(pitchDia),
            BaseDiameterMm: Round4(pitchDia * Math.Cos(PressureAngleDeg * Math.PI / 180.0)),
            TipDiameterMm: Round4(tipDia),
            RootDiameterMm: Round4(rootDia),
            OuterDiameterMm: Round4(tipDia),
            FaceWidthMm: faceWidth,
            OverallLengthMm: overallLength,
            TotalHeightMm: 0,
            PitchLengthMm: 0,
            PitchConeAngleDeg: Round4(deltaDeg),
            FaceConeAngleDeg: Round4(faceConeDeg),
            RootConeAngleDeg: Round4(rootConeDeg),
            OuterConeDistanceMm: Round4(outerConeDist),
            GrooveWidthMm: null,
            GrooveDepthMm: null,
            Structure: "solid",
            RimInnerDiameterMm: innerRootDia,
            WebThicknessMm: 0,
            WebFilletMm: 0,
            FeatureCount: 0,
            FeatureSizeMm: 0,
            FeatureSecondarySizeMm: 0,
            HolePitchDiameterMm: null,
            HoleChamferMm: 0,
            HubType: resolvedHub,
            HubDiameterMm: hubDia,
            HubChamferMm: hubChamfer,
            BottomHubChamferMm: hubChamfer,
            RimStartZMm: backTipZ,
            ToothStartZMm: backTipZ,
            ToothEndChamferMm: 0,
            BoreDiameterMm: Round4(bore),
            BoreChamferMm: boreChamfer,
            Keyway: keywaySpec);
    }

    private static GearSpec ResolveRack(
        double mn,
        int teeth,
        double? widthMm,
        double? heightMm,
        string structure,
        string hubType,
        double? boreMm,
        bool keyway)
    {
        if (teeth is < 5 or > 100)
            throw new ArgumentException("直齿条 teeth 可选 5–100。");
        if (structure != "auto")
            throw new ArgumentException("rack 直齿条不支持 structure，请使用 auto。");
        if (hubType != "auto")
            throw new ArgumentException("rack 直齿条不支持 hub_type，请使用 auto。");
        if (boreMm is not null)
            throw new ArgumentException("rack 直齿条无中心轴孔，请省略 bore_mm。");
        if (keyway)
            throw new ArgumentException("rack 直齿条不支持平键键槽（keyway=true）。");

        var pitch = Math.PI * mn;
        var length = Round4(teeth * pitch);
        var toothHeight = (2.0 * AddendumFactor + CylindricalClearanceFactor) * mn;
        var minHeight = Round2(toothHeight + Math.Max(3.0, 1.5 * mn));
        var totalHeight = heightMm ?? Round2(Math.Max(minHeight, toothHeight + Math.Max(6.0, 4.0 * mn)));
        if (!double.IsFinite(totalHeight) || totalHeight < minHeight - 1e-6 || totalHeight > 300.0)
            throw new ArgumentException($"rack 总高 height_mm 可选 {minHeight:0.##}–300 mm。");

        var minFace = Round2(Math.Max(4.0, 2.0 * mn));
        var faceWidth = widthMm ?? Round2(Math.Max(minFace, 10.0 * mn));
        if (!double.IsFinite(faceWidth) || faceWidth < minFace || faceWidth > 300.0)
            throw new ArgumentException($"rack 齿宽 width_mm 可选 {minFace:0.##}–300 mm。");

        return new GearSpec(
            GearType: "rack",
            FamilyLabel: "直齿条",
            Standard: "GB/T 1356-2001 / GB/T 1357-2008",
            NormalModuleMm: mn,
            TransverseModuleMm: mn,
            Teeth: teeth,
            MateTeeth: null,
            NormalPressureAngleDeg: PressureAngleDeg,
            TransversePressureAngleDeg: PressureAngleDeg,
            HelixAngleDeg: 0,
            Hand: null,
            ProfileShift: 0,
            PitchDiameterMm: 0,
            BaseDiameterMm: 0,
            TipDiameterMm: 0,
            RootDiameterMm: 0,
            OuterDiameterMm: 0,
            FaceWidthMm: faceWidth,
            OverallLengthMm: length,
            TotalHeightMm: totalHeight,
            PitchLengthMm: Round4(pitch),
            PitchConeAngleDeg: null,
            FaceConeAngleDeg: null,
            RootConeAngleDeg: null,
            OuterConeDistanceMm: null,
            GrooveWidthMm: null,
            GrooveDepthMm: null,
            Structure: "solid",
            RimInnerDiameterMm: 0,
            WebThicknessMm: 0,
            WebFilletMm: 0,
            FeatureCount: 0,
            FeatureSizeMm: 0,
            FeatureSecondarySizeMm: 0,
            HolePitchDiameterMm: null,
            HoleChamferMm: 0,
            HubType: "none",
            HubDiameterMm: 0,
            HubChamferMm: 0,
            BottomHubChamferMm: 0,
            RimStartZMm: 0,
            ToothStartZMm: 0,
            ToothEndChamferMm: 0,
            BoreDiameterMm: null,
            BoreChamferMm: 0,
            Keyway: null);
    }

    internal static Shape Build(Geometry geometry, GearSpec spec) => spec.GearType switch
    {
        "spur" => BuildSpur(geometry, spec),
        "helical" => BuildHelical(geometry, spec),
        "herringbone" => BuildHerringbone(geometry, spec),
        "internal" => BuildInternal(geometry, spec),
        "bevel" => BuildBevel(geometry, spec),
        "rack" => BuildRack(geometry, spec),
        _ => throw new ArgumentOutOfRangeException(nameof(spec)),
    };

    private static Shape BuildSpur(Geometry geometry, GearSpec spec)
    {
        var boreRadius = spec.BoreDiameterMm!.Value / 2.0;
        var rootRadius = spec.RootDiameterMm / 2.0;
        var rimInnerRadius = spec.RimInnerDiameterMm / 2.0;
        var coreBody = BuildShaftGearCore(geometry, spec, rootRadius, rimInnerRadius, grooveDepth: 0);

        var outerToothed = BuildExternalInvoluteOutline(spec);
        var ringInnerR = ComputeToothRingInnerRadius(spec, boreRadius, rootRadius, rimInnerRadius);
        var innerHole = CircleLoopCw(0, 0, ringInnerR);
        var toothRing = geometry.RingPlate([outerToothed, innerHole], spec.FaceWidthMm);
        if (spec.ToothEndChamferMm >= 0.2)
            toothRing = ApplyExternalToothEndChamfers(geometry, toothRing, spec.TipDiameterMm / 2.0,
                spec.FaceWidthMm, spec.ToothEndChamferMm);

        toothRing = geometry.Reorient(toothRing, 0, 0, 1, 0, z: spec.ToothStartZMm);
        var body = geometry.Fuse(coreBody, toothRing);
        return CutGearKeywayAndUnify(geometry, body, spec);
    }

    private static Shape BuildHelical(Geometry geometry, GearSpec spec)
    {
        var boreRadius = spec.BoreDiameterMm!.Value / 2.0;
        var rootRadius = spec.RootDiameterMm / 2.0;
        var rimInnerRadius = spec.RimInnerDiameterMm / 2.0;
        var coreBody = BuildShaftGearCore(geometry, spec, rootRadius, rimInnerRadius, grooveDepth: 0);

        var outerToothed = BuildExternalInvoluteOutline(spec);
        var pitchRadius = spec.PitchDiameterMm / 2.0;
        var lead = Math.PI * spec.PitchDiameterMm / Math.Tan(spec.HelixAngleDeg * Math.PI / 180.0);
        var signedLead = spec.Hand == "left" ? -lead : lead;

        var toothSolid = SketchFromEdges(outerToothed).TwistExtrude(geometry, pitchRadius, spec.FaceWidthMm, signedLead);
        if (spec.ToothEndChamferMm >= 0.2)
            toothSolid = ApplyExternalToothEndChamfers(geometry, toothSolid, spec.TipDiameterMm / 2.0,
                spec.FaceWidthMm, spec.ToothEndChamferMm);

        var ringInnerR = ComputeToothRingInnerRadius(spec, boreRadius, rootRadius, rimInnerRadius);
        var hollowCut = geometry.Cylinder(2.0 * ringInnerR, -1.0, spec.FaceWidthMm + 2.0);
        var toothRing = geometry.Cut(toothSolid, hollowCut);
        toothRing = geometry.Reorient(toothRing, 0, 0, 1, 0, z: spec.ToothStartZMm);

        var body = geometry.Fuse(coreBody, toothRing);
        return CutGearKeywayAndUnify(geometry, body, spec);
    }

    private static Shape BuildHerringbone(Geometry geometry, GearSpec spec)
    {
        var boreRadius = spec.BoreDiameterMm!.Value / 2.0;
        var rootRadius = spec.RootDiameterMm / 2.0;
        var rimInnerRadius = spec.RimInnerDiameterMm / 2.0;
        var grooveWidth = spec.GrooveWidthMm!.Value;
        var grooveDepth = spec.GrooveDepthMm!.Value;
        var halfWidth = (spec.FaceWidthMm - grooveWidth) / 2.0;

        var coreBody = BuildShaftGearCore(geometry, spec, rootRadius, rimInnerRadius, grooveDepth,
            halfWidth, grooveWidth);

        var outerToothed = BuildExternalInvoluteOutline(spec);
        var pitchRadius = spec.PitchDiameterMm / 2.0;
        var lead = Math.PI * spec.PitchDiameterMm / Math.Tan(spec.HelixAngleDeg * Math.PI / 180.0);
        var twistAngle = Math.Tau * halfWidth / lead;

        var sketch = SketchFromEdges(outerToothed);
        var ringInnerR = ComputeToothRingInnerRadius(spec, boreRadius, rootRadius - grooveDepth, rimInnerRadius);
        var hollowCut = geometry.Cylinder(2.0 * ringInnerR, -1.0, halfWidth + 2.0);

        var lowerHalf = sketch.TwistExtrude(geometry, pitchRadius, halfWidth, lead);
        if (spec.ToothEndChamferMm >= 0.2)
            lowerHalf = ApplyExternalToothEndChamfers(geometry, lowerHalf, spec.TipDiameterMm / 2.0,
                halfWidth, spec.ToothEndChamferMm, applyTop: false, applyBottom: true);
        lowerHalf = geometry.Cut(lowerHalf, hollowCut);
        lowerHalf = geometry.Reorient(lowerHalf, 0, 0, 1, 0, z: spec.ToothStartZMm);

        // 上半段从半段末端螺旋角出发反向扭转至顶部回正，使左右人字齿峰对称对齐
        var upperHalf = sketch.TwistExtrude(geometry, pitchRadius, halfWidth, -lead);
        if (spec.ToothEndChamferMm >= 0.2)
            upperHalf = ApplyExternalToothEndChamfers(geometry, upperHalf, spec.TipDiameterMm / 2.0,
                halfWidth, spec.ToothEndChamferMm, applyTop: true, applyBottom: false);
        upperHalf = geometry.Cut(upperHalf, hollowCut);
        upperHalf = geometry.Reorient(upperHalf, 0, 0, 1, twistAngle, z: spec.ToothStartZMm + halfWidth + grooveWidth);

        var body = geometry.Fuse(geometry.Fuse(coreBody, lowerHalf), upperHalf);
        return CutGearKeywayAndUnify(geometry, body, spec);
    }

    private static Shape BuildInternal(Geometry geometry, GearSpec spec)
    {
        var outerR = spec.OuterDiameterMm / 2.0;
        var outerLoop = CircleLoopCcw(0, 0, outerR);
        var innerToothLoop = BuildInternalInvoluteOutline(spec);

        var sketch = new SectionSketch();
        AppendEdgesToSketch(sketch, outerLoop);
        AppendEdgesToSketch(sketch, innerToothLoop);
        var ring = sketch.Extrude(geometry, spec.FaceWidthMm);

        var cOut = spec.HubChamferMm;
        if (cOut >= 0.2)
        {
            var outerChamferCut = geometry.RevolveMeridian(0,
            [
                LineAt(outerR - cOut, 0),
                LineAt(outerR + 0.5, 0),
                LineAt(outerR + 0.5, cOut + 0.5),
                LineAt(outerR, cOut),
            ]);
            var topOuterCut = geometry.Reorient(outerChamferCut, 1, 0, 0, Math.PI, z: spec.FaceWidthMm);
            ring = geometry.Cut(geometry.Cut(ring, outerChamferCut), topOuterCut);
        }

        var cTip = spec.ToothEndChamferMm;
        if (cTip >= 0.2)
        {
            var tipR = spec.TipDiameterMm / 2.0;
            var minR = Math.Max(0.5, tipR - 1.0);
            var innerChamferCut = geometry.RevolveMeridian(0,
            [
                LineAt(minR, -0.5),
                LineAt(tipR + cTip + 0.5, -0.5),
                LineAt(tipR + cTip, 0),
                LineAt(tipR, cTip),
                LineAt(minR, cTip),
            ]);
            var topInnerCut = geometry.Reorient(innerChamferCut, 1, 0, 0, Math.PI, z: spec.FaceWidthMm);
            ring = geometry.Cut(geometry.Cut(ring, innerChamferCut), topInnerCut);
        }

        return geometry.UnifyFaces(ring);
    }

    private static Shape BuildBevel(Geometry geometry, GearSpec spec)
    {
        var boreR = spec.BoreDiameterMm!.Value / 2.0;
        var boreC = spec.BoreChamferMm;
        var hubR = spec.HubDiameterMm / 2.0;
        var hubC = spec.HubChamferMm;
        var deltaRad = spec.PitchConeAngleDeg!.Value * Math.PI / 180.0;
        var faceRad = spec.FaceConeAngleDeg!.Value * Math.PI / 180.0;
        var rootRad = spec.RootConeAngleDeg!.Value * Math.PI / 180.0;
        var outerR = spec.OuterConeDistanceMm!.Value;
        var innerR = outerR - spec.FaceWidthMm;

        var ha = AddendumFactor * spec.NormalModuleMm;
        var sinD = Math.Sin(deltaRad);
        var cosD = Math.Cos(deltaRad);
        var outerPitchR = spec.PitchDiameterMm / 2.0;
        var backTipZ = spec.RimStartZMm;
        var outerPitchZ = backTipZ + ha * sinD;
        var apexZ = outerPitchZ + outerPitchR / Math.Tan(deltaRad);

        var outerTipR = spec.TipDiameterMm / 2.0;
        var innerTipR = innerR * Math.Sin(faceRad);
        var innerTipZ = apexZ - innerR * Math.Cos(faceRad);
        var innerRootR = innerR * Math.Sin(rootRad);
        var innerRootZ = apexZ - innerR * Math.Cos(rootRad);
        var frontZ = spec.OverallLengthMm;

        // 1. 构造含后轮毂、外背锥、顶锥与中心轴孔的锥齿轮坯体
        var blankContour = new List<SketchEdge>
        {
            LineAt(boreR + boreC, 0),
            hubC > 0 ? LineAt(hubR - hubC, 0) : LineAt(hubR, 0),
        };
        if (hubC > 0)
            blankContour.Add(LineAt(hubR, hubC));

        if (spec.HubType == "b" && hubR < outerTipR - 0.5 && backTipZ > 2.0)
        {
            blankContour.Add(LineAt(hubR, backTipZ));
            blankContour.Add(LineAt(outerTipR, backTipZ));
        }
        else
        {
            blankContour.Add(LineAt(outerTipR, 0));
            blankContour.Add(LineAt(outerTipR, backTipZ));
        }

        blankContour.Add(LineAt(innerTipR, innerTipZ));
        if (Math.Abs(innerRootR - innerTipR) > 1e-4 || Math.Abs(frontZ - innerTipZ) > 1e-4)
            blankContour.Add(LineAt(innerRootR, frontZ));
        blankContour.Add(LineAt(boreR + boreC, frontZ));
        if (boreC > 0)
        {
            blankContour.Add(LineAt(boreR, frontZ - boreC));
            blankContour.Add(LineAt(boreR, boreC));
        }

        var blank = geometry.RevolveMeridian(0, blankContour.ToArray());

        // 2. 构造共锥顶的直齿槽切刀（两片过锥顶的 20° 压力角齿面与精确根锥环求交）
        var outerExtend = Math.Max(outerR + 2.0 * spec.NormalModuleMm,
            (apexZ - backTipZ + 2.0 * spec.NormalModuleMm) / Math.Cos(rootRad));
        var innerExtend = Math.Max(0.5,
            (innerR * Math.Cos(faceRad) - 2.0 * spec.NormalModuleMm) / Math.Cos(rootRad));
        var rRootOut = outerExtend * Math.Sin(rootRad);
        var zRootOut = apexZ - outerExtend * Math.Cos(rootRad);
        var rRootIn = innerExtend * Math.Sin(rootRad);
        var zRootIn = apexZ - innerExtend * Math.Cos(rootRad);

        var tipAngleExtend = faceRad + 0.08;
        var rTopOut = outerExtend * Math.Sin(tipAngleExtend);
        var zTopOut = apexZ - outerExtend * Math.Cos(tipAngleExtend);
        var rTopIn = innerExtend * Math.Sin(tipAngleExtend);
        var zTopIn = apexZ - innerExtend * Math.Cos(tipAngleExtend);

        var rootBand = geometry.RevolveMeridian(0,
        [
            LineAt(rRootOut, zRootOut),
            LineAt(rTopOut, zTopOut),
            LineAt(rTopIn, zTopIn),
            LineAt(rRootIn, zRootIn),
        ]);

        // 局部锥顶坐标系：+X 为分度锥母线方向（离开锥顶），+Z 为分度锥外法线方向（指向齿顶）
        var alphaRad = PressureAngleDeg * Math.PI / 180.0;
        var halfSpaceGearAngle = Math.PI / (2.0 * spec.Teeth);
        var halfSpacePitchAngle = Math.Atan2(
            sinD * Math.Sin(halfSpaceGearAngle),
            sinD * sinD * Math.Cos(halfSpaceGearAngle) + cosD * cosD);
        var boxLen = outerExtend * 1.4;
        var boxHalfW = outerExtend;
        var boxHalfH = Math.Max(4.0 * spec.NormalModuleMm,
            outerExtend * Math.Sin(tipAngleExtend - deltaRad) + 2.5 * spec.NormalModuleMm);

        var posWall = geometry.Box(0, -boxHalfW, -boxHalfH, boxLen, boxHalfW, 2.0 * boxHalfH);
        posWall = geometry.Reorient(posWall, 1, 0, 0, -alphaRad);
        posWall = geometry.Reorient(posWall, 0, 0, 1, halfSpacePitchAngle);

        var negWall = geometry.Box(0, 0, -boxHalfH, boxLen, boxHalfW, 2.0 * boxHalfH);
        negWall = geometry.Reorient(negWall, 1, 0, 0, alphaRad);
        negWall = geometry.Reorient(negWall, 0, 0, 1, -halfSpacePitchAngle);

        var wedge = geometry.Intersect(posWall, negWall);
        // 绕 Y 轴旋转 (90° - delta) 使局部 +X 映射到分度锥母线 (+sin(delta), 0, -cos(delta))，+Z 映射到外法线 (+cos(delta), 0, +sin(delta))
        wedge = geometry.Reorient(wedge, 0, 1, 0, Math.PI / 2.0 - deltaRad, z: apexZ);
        var toothSpaceCutter = geometry.Intersect(wedge, rootBand);

        var step = Math.Tau / spec.Teeth;
        var body = blank;
        for (var k = 0; k < spec.Teeth; k++)
        {
            var rotatedCutter = k == 0
                ? toothSpaceCutter
                : geometry.Reorient(toothSpaceCutter, 0, 0, 1, k * step);
            body = geometry.Cut(body, rotatedCutter);
        }

        return CutGearKeywayAndUnify(geometry, body, spec);
    }

    private static Shape BuildRack(Geometry geometry, GearSpec spec)
    {
        var m = spec.NormalModuleMm;
        var p = Math.PI * m;
        var ha = AddendumFactor * m;
        var hf = (AddendumFactor + CylindricalClearanceFactor) * m;
        var tanA = Math.Tan(PressureAngleDeg * Math.PI / 180.0);
        var yTip = spec.TotalHeightMm;
        var yPitch = yTip - ha;
        var yRoot = yPitch - hf;

        // 齿顶宽与齿根圆角（GB/T 1356-2001 基本齿条齿廓）
        var alphaRad = PressureAngleDeg * Math.PI / 180.0;
        var halfTipWidth = p / 4.0 - ha * tanA;
        var halfRootWidthAtSharp = p / 4.0 + hf * tanA;
        var halfRootFilletTan = Math.Tan((Math.PI / 2.0 - alphaRad) / 2.0);
        var maxFilletR = (p / 2.0 - halfRootWidthAtSharp - 0.02 * m) / halfRootFilletTan;
        var filletR = Math.Max(0.10 * m, Math.Min(CylindricalRootFilletFactor * m, maxFilletR));

        // 齿根圆弧切点位于齿槽底部 (yRoot) 与斜齿面 (角度 alpha) 之间
        var tanOffset = filletR * halfRootFilletTan;
        var dxFilletOnFlank = tanOffset * Math.Sin(alphaRad);
        var dyFilletOnFlank = tanOffset * Math.Cos(alphaRad);
        var xRootTouch = halfRootWidthAtSharp + tanOffset;
        var xFlankTouch = halfRootWidthAtSharp - dxFilletOnFlank;
        var yFlankTouch = yRoot + dyFilletOnFlank;
        var cxFillet = xRootTouch;
        var cyFillet = yRoot + filletR;
        var angRoot = -Math.PI / 2.0;
        var angFlank = Math.Atan2(yFlankTouch - cyFillet, xFlankTouch - cxFillet);
        var midAngle = angRoot + 0.5 * UnwrapSigned(angFlank - angRoot);
        var mxFillet = cxFillet + filletR * Math.Cos(midAngle);
        var myFillet = cyFillet + filletR * Math.Sin(midAngle);

        var sketch = new SectionSketch().BeginLoop(0, 0);
        sketch.LineTo(spec.OverallLengthMm, 0);
        sketch.LineTo(spec.OverallLengthMm, yRoot);

        // 从右端 (X = L) 向左端 (X = 0) 逐齿描边，保持逆时针闭合
        for (var k = spec.Teeth - 1; k >= 0; k--)
        {
            var toothCenter = (k + 0.5) * p;
            var rRootTouch = toothCenter + xRootTouch;
            var rFlankTouch = toothCenter + xFlankTouch;
            var rMid = (X: toothCenter + mxFillet, Y: myFillet);
            var rTip = toothCenter + halfTipWidth;
            var lTip = toothCenter - halfTipWidth;
            var lFlankTouch = toothCenter - xFlankTouch;
            var lMid = (X: toothCenter - mxFillet, Y: myFillet);
            var lRootTouch = toothCenter - xRootTouch;

            sketch.LineTo(rRootTouch, yRoot);
            sketch.ArcTo(rMid.X, rMid.Y, rFlankTouch, yFlankTouch);
            sketch.LineTo(rTip, yTip);
            sketch.LineTo(lTip, yTip);
            sketch.LineTo(lFlankTouch, yFlankTouch);
            sketch.ArcTo(lMid.X, lMid.Y, lRootTouch, yRoot);
        }

        sketch.LineTo(0, yRoot);
        sketch.CloseLoop();

        var prism = sketch.Extrude(geometry, spec.FaceWidthMm);
        // 绕 X 轴旋转 +90° 使齿面朝 +Z、长边沿 +X、齿宽居中于 Y=[-w/2, +w/2]
        var oriented = geometry.Reorient(prism, 1, 0, 0, Math.PI / 2.0, y: spec.FaceWidthMm / 2.0);
        return geometry.UnifyFaces(oriented);
    }

    private static Shape BuildShaftGearCore(
        Geometry geometry,
        GearSpec spec,
        double rootRadius,
        double rimInnerRadius,
        double grooveDepth,
        double? herringboneHalfWidth = null,
        double? herringboneGrooveWidth = null)
    {
        var boreRadius = spec.BoreDiameterMm!.Value / 2.0;
        var boreC = spec.BoreChamferMm;
        var hubRadius = spec.HubDiameterMm / 2.0;
        var hubC = spec.HubChamferMm;
        var bottomHubC = spec.BottomHubChamferMm;
        var rimStart = spec.RimStartZMm;
        var rimEnd = rimStart + spec.FaceWidthMm;
        var totalLen = spec.OverallLengthMm;
        var effectiveRimOuter = rootRadius - grooveDepth;

        void AppendOuterRim(List<SketchEdge> contour)
        {
            if (grooveDepth > 0 && herringboneHalfWidth is { } halfW && herringboneGrooveWidth is { } gw)
            {
                var g1 = rimStart + halfW;
                var g2 = g1 + gw;
                contour.Add(LineAt(rootRadius, rimStart));
                contour.Add(LineAt(rootRadius, g1));
                contour.Add(LineAt(effectiveRimOuter, g1));
                contour.Add(LineAt(effectiveRimOuter, g2));
                contour.Add(LineAt(rootRadius, g2));
                contour.Add(LineAt(rootRadius, rimEnd));
            }
            else
            {
                contour.Add(LineAt(rootRadius, rimStart));
                contour.Add(LineAt(rootRadius, rimEnd));
            }
        }

        if (spec.Structure == "spoked")
        {
            var rimContour = new List<SketchEdge> { LineAt(rimInnerRadius, rimStart) };
            AppendOuterRim(rimContour);
            rimContour.Add(LineAt(rimInnerRadius, rimEnd));
            var rimShape = geometry.RevolveMeridian(0, rimContour.ToArray());

            var hubContour = new List<SketchEdge>
            {
                LineAt(boreRadius + boreC, 0),
                bottomHubC > 0 ? LineAt(hubRadius - bottomHubC, 0) : LineAt(hubRadius, 0),
            };
            if (bottomHubC > 0)
                hubContour.Add(LineAt(hubRadius, bottomHubC));
            hubContour.Add(LineAt(hubRadius, hubC > 0 ? totalLen - hubC : totalLen));
            if (hubC > 0)
                hubContour.Add(LineAt(hubRadius - hubC, totalLen));
            hubContour.Add(LineAt(boreRadius + boreC, totalLen));
            if (boreC > 0)
            {
                hubContour.Add(LineAt(boreRadius, totalLen - boreC));
                hubContour.Add(LineAt(boreRadius, boreC));
            }
            var hubShape = geometry.RevolveMeridian(0, hubContour.ToArray());
            var coreBody = geometry.Fuse(rimShape, hubShape);

            var innerOverlap = Math.Min(2.0, (hubRadius - boreRadius) * 0.45);
            var outerOverlap = Math.Min(2.0, (effectiveRimOuter - rimInnerRadius) * 0.45);
            var spokeStartR = hubRadius - innerOverlap;
            var spokeLength = (rimInnerRadius + outerOverlap) - spokeStartR;
            var protoSpoke = BuildEllipticalSpoke(geometry, spec.FeatureSizeMm, spec.FeatureSecondarySizeMm, spokeLength);
            return AttachSpokes(geometry, coreBody, protoSpoke, spec.FeatureCount, spokeStartR, (rimStart + rimEnd) / 2.0);
        }

        var bodyContour = new List<SketchEdge>();
        if (spec.Structure == "solid")
        {
            bodyContour.Add(LineAt(boreRadius + boreC, 0));
            if (spec.HubType == "c")
            {
                bodyContour.Add(bottomHubC > 0 ? LineAt(hubRadius - bottomHubC, 0) : LineAt(hubRadius, 0));
                if (bottomHubC > 0)
                    bodyContour.Add(LineAt(hubRadius, bottomHubC));
                bodyContour.Add(LineAt(hubRadius, rimStart));
            }

            AppendOuterRim(bodyContour);

            if (spec.HubType is "b" or "c")
            {
                bodyContour.Add(LineAt(hubRadius, rimEnd));
                bodyContour.Add(LineAt(hubRadius, hubC > 0 ? totalLen - hubC : totalLen));
                if (hubC > 0)
                    bodyContour.Add(LineAt(hubRadius - hubC, totalLen));
            }
            bodyContour.Add(LineAt(boreRadius + boreC, totalLen));
            if (boreC > 0)
            {
                bodyContour.Add(LineAt(boreRadius, totalLen - boreC));
                bodyContour.Add(LineAt(boreRadius, boreC));
            }
        }
        else
        {
            var webMid = (rimStart + rimEnd) / 2.0;
            var webStart = webMid - spec.WebThicknessMm / 2.0;
            var webEnd = webMid + spec.WebThicknessMm / 2.0;
            var wf = spec.WebFilletMm;
            var filOffset = wf * (1.0 - Math.Sqrt(0.5));

            bodyContour.Add(LineAt(boreRadius + boreC, 0));
            bodyContour.Add(bottomHubC > 0 ? LineAt(hubRadius - bottomHubC, 0) : LineAt(hubRadius, 0));
            if (bottomHubC > 0)
                bodyContour.Add(LineAt(hubRadius, bottomHubC));

            if (wf > 0)
            {
                bodyContour.Add(ArcAt(hubRadius, webStart - wf, hubRadius + filOffset, webStart - filOffset));
                bodyContour.Add(LineAt(hubRadius + wf, webStart));
                bodyContour.Add(ArcAt(rimInnerRadius - wf, webStart, rimInnerRadius - filOffset, webStart - filOffset));
                bodyContour.Add(LineAt(rimInnerRadius, webStart - wf));
            }
            else
            {
                bodyContour.Add(LineAt(hubRadius, webStart));
                bodyContour.Add(LineAt(rimInnerRadius, webStart));
            }
            bodyContour.Add(LineAt(rimInnerRadius, rimStart));

            AppendOuterRim(bodyContour);

            bodyContour.Add(LineAt(rimInnerRadius, rimEnd));
            if (wf > 0)
            {
                bodyContour.Add(ArcAt(rimInnerRadius, webEnd + wf, rimInnerRadius - filOffset, webEnd + filOffset));
                bodyContour.Add(LineAt(rimInnerRadius - wf, webEnd));
                bodyContour.Add(ArcAt(hubRadius + wf, webEnd, hubRadius + filOffset, webEnd + filOffset));
                bodyContour.Add(LineAt(hubRadius, webEnd + wf));
            }
            else
            {
                bodyContour.Add(LineAt(rimInnerRadius, webEnd));
                bodyContour.Add(LineAt(hubRadius, webEnd));
            }
            bodyContour.Add(LineAt(hubRadius, hubC > 0 ? totalLen - hubC : totalLen));
            if (hubC > 0)
                bodyContour.Add(LineAt(hubRadius - hubC, totalLen));
            bodyContour.Add(LineAt(boreRadius + boreC, totalLen));
            if (boreC > 0)
            {
                bodyContour.Add(LineAt(boreRadius, totalLen - boreC));
                bodyContour.Add(LineAt(boreRadius, boreC));
            }
        }

        var solidCore = geometry.RevolveMeridian(0, bodyContour.ToArray());
        if (spec.Structure == "holed" && spec.HolePitchDiameterMm is { } holePitchDia)
        {
            var webMid = (rimStart + rimEnd) / 2.0;
            var webStart = webMid - spec.WebThicknessMm / 2.0;
            var pitchRadius = holePitchDia / 2.0;
            for (var k = 0; k < spec.FeatureCount; k++)
            {
                var angle = k * Math.Tau / spec.FeatureCount;
                solidCore = CutChamferedHole(geometry, solidCore, spec.FeatureSizeMm, webStart, spec.WebThicknessMm,
                    spec.HoleChamferMm, spec.HoleChamferMm,
                    pitchRadius * Math.Cos(angle), pitchRadius * Math.Sin(angle));
            }
        }
        return solidCore;
    }

    private static double ComputeToothRingInnerRadius(GearSpec spec, double boreRadius, double rootRadius, double rimInnerRadius)
    {
        var ringMargin = Math.Min(1.2, Math.Max(0.35, (rootRadius - Math.Max(boreRadius, spec.HubDiameterMm / 2.0)) * 0.45));
        if (spec.Structure != "solid")
            return Math.Max(rimInnerRadius + 0.35, rootRadius - Math.Min(1.2, (rootRadius - rimInnerRadius) * 0.45));
        return Math.Max(boreRadius + 0.4, rootRadius - ringMargin);
    }

    private static Shape ApplyExternalToothEndChamfers(Geometry geometry, Shape ring, double tipRadius,
        double faceWidth, double chamferMm, bool applyBottom = true, bool applyTop = true)
    {
        var outer = tipRadius + 1.0;
        var inner = Math.Max(0.5, tipRadius - chamferMm);
        var result = ring;
        if (applyBottom)
        {
            var bottomCut = geometry.RevolveMeridian(0,
            [
                LineAt(inner, -0.5),
                LineAt(outer, -0.5),
                LineAt(outer, chamferMm + 0.5),
                LineAt(tipRadius, chamferMm),
                LineAt(inner, 0),
            ]);
            result = geometry.Cut(result, bottomCut);
        }
        if (applyTop)
        {
            var topCut = geometry.RevolveMeridian(0,
            [
                LineAt(inner, faceWidth + 0.5),
                LineAt(inner, faceWidth),
                LineAt(tipRadius, faceWidth - chamferMm),
                LineAt(outer, faceWidth - chamferMm - 0.5),
                LineAt(outer, faceWidth + 0.5),
            ]);
            result = geometry.Cut(result, topCut);
        }
        return result;
    }

    private static Shape CutGearKeywayAndUnify(Geometry geometry, Shape body, GearSpec spec)
    {
        if (spec.Keyway is { } keyway && spec.BoreDiameterMm is { } boreDia)
        {
            var topY = boreDia / 2.0 + keyway.HubDepthMm;
            var keywayTool = geometry.Box(-keyway.WidthMm / 2.0, 0, -1.0, keyway.WidthMm, topY, spec.OverallLengthMm + 2.0);
            body = geometry.Cut(body, keywayTool);
        }
        return geometry.UnifyFaces(body);
    }

    private static Shape BuildEllipticalSpoke(Geometry geometry, double majorAxial, double minorTangential, double spokeLength)
    {
        var a = minorTangential / 2.0;
        var b = majorAxial / 2.0;
        var d = a / Math.Sqrt(2.0);
        var e = b / Math.Sqrt(2.0);
        var sketch = new SectionSketch()
            .BeginLoop(a, 0)
            .ArcTo(d, e, 0, b)
            .ArcTo(-d, e, -a, 0)
            .ArcTo(-d, -e, 0, -b)
            .ArcTo(d, -e, a, 0);
        sketch.CloseLoop();
        var raw = sketch.Extrude(geometry, spokeLength);
        return geometry.Reorient(raw, 0, 1, 0, Math.PI / 2.0);
    }

    private static Shape AttachSpokes(Geometry geometry, Shape coreBody, Shape protoSpoke, int count, double startR, double midZ)
    {
        var body = coreBody;
        for (var k = 0; k < count; k++)
        {
            var angle = k * Math.Tau / count;
            var placed = geometry.Reorient(protoSpoke, 0, 0, 1, angle,
                x: startR * Math.Cos(angle), y: startR * Math.Sin(angle), z: midZ);
            body = geometry.Fuse(body, placed);
        }
        return body;
    }

    /// <summary>
    /// 构造外啮合渐开线齿轮的封闭端面轮廓（CCW），含 GB/T 1356 标准齿根过渡圆角、基圆段（当 rf < rb 时）与 5 段圆弧渐开线齿廓。
    /// 角度 0 位于齿槽中心，(k + 0.5) * 2π/z 位于第 k 齿中心。
    /// </summary>
    internal static SketchEdge[] BuildExternalInvoluteOutline(GearSpec spec)
    {
        var z = spec.Teeth;
        var mn = spec.NormalModuleMm;
        var alphaTRad = spec.TransversePressureAngleDeg * Math.PI / 180.0;
        var alphaNRad = spec.NormalPressureAngleDeg * Math.PI / 180.0;
        var rp = spec.PitchDiameterMm / 2.0;
        var rb = spec.BaseDiameterMm / 2.0;
        var ra = spec.TipDiameterMm / 2.0;
        var rf = spec.RootDiameterMm / 2.0;
        var psiPitch = (Math.PI / 2.0 + 2.0 * spec.ProfileShift * Math.Tan(alphaNRad)) / z;
        var invAlphaT = Involute(alphaTRad);

        double InvoluteHalfAngle(double r)
        {
            if (r <= rb + 1e-12)
                return psiPitch + invAlphaT;
            var phi = Math.Acos(Math.Clamp(rb / r, -1.0, 1.0));
            return psiPitch + invAlphaT - Involute(phi);
        }

        // 齿根过渡圆角半径（受限于相邻齿间可用齿槽弧宽）
        var baseHalfSpaceAngle = Math.PI / z - InvoluteHalfAngle(Math.Max(rb, rf));
        var sinSpace = Math.Max(0.02, Math.Sin(Math.Max(0.01, baseHalfSpaceAngle)));
        var maxFilletBySpace = rf * (0.78 * sinSpace) / Math.Max(0.1, 1.0 - 0.78 * sinSpace);
        var filletR = Math.Min(CylindricalRootFilletFactor * mn, maxFilletBySpace);
        filletR = Math.Max(0.08 * mn, filletR);

        // 在第 0 齿局部坐标系（X 轴为齿中心线，Y > 0 为逆时针方向）求右半齿廓点列
        // 注：在轮廓 CCW 走线中，先经过齿槽 0 到右（负角度）齿根，沿右侧齿廓上行到齿顶，再从左侧齿廓下行到下一齿槽
        var rTangencyRadial = Math.Sqrt((rf + filletR) * (rf + filletR) - filletR * filletR);
        bool hasRadialRoot = rb > rTangencyRadial + 1e-5;

        double rInvStart;
        double rootTouchAngle; // 相对齿中心的正角偏移（右侧位于 -rootTouchAngle）
        (double X, double Y) filletCenterLocal;
        (double X, double Y) filletStartLocal; // 位于齿根圆 rf 上
        (double X, double Y) filletEndLocal;   // 切点位于基圆段或渐开线上

        if (hasRadialRoot)
        {
            var psiB = InvoluteHalfAngle(rb);
            var deltaFillet = Math.Asin(Math.Clamp(filletR / (rf + filletR), 0.0, 0.99));
            rootTouchAngle = psiB + deltaFillet;
            rInvStart = rb;
            filletCenterLocal = Polar(rf + filletR, -rootTouchAngle);
            filletStartLocal = Polar(rf, -rootTouchAngle);
            filletEndLocal = Polar(rTangencyRadial, -psiB);
        }
        else
        {
            // 用二分法求精确的 G1 切点半径 r_s ∈ [max(rb, rf), rf + 1.5*filletR]，使圆角同时相切于渐开线与齿根圆
            var lo = Math.Max(rb, rf);
            var hi = rf + 1.6 * filletR;
            double EvalCenterRadius(double rs, out (double X, double Y) pS, out (double X, double Y) center)
            {
                var phiS = rs <= rb + 1e-12 ? 0.0 : Math.Acos(Math.Clamp(rb / rs, -1.0, 1.0));
                var ang = -InvoluteHalfAngle(rs); // 负角度：右侧齿廓
                pS = Polar(rs, ang);
                // 渐开线向外切线与径向夹角为 phiS，指向齿槽（更负角度）的单位法线在极坐标径向为 +sin(phiS)、切向为 -cos(phiS)
                var (sinA, cosA) = Math.SinCos(ang);
                var (sinP, cosP) = Math.SinCos(phiS);
                var nx = sinP * cosA + cosP * sinA;
                var ny = sinP * sinA - cosP * cosA;
                center = (pS.X + filletR * nx, pS.Y + filletR * ny);
                return Math.Sqrt(center.X * center.X + center.Y * center.Y);
            }

            for (var it = 0; it < 24; it++)
            {
                var mid = 0.5 * (lo + hi);
                var dist = EvalCenterRadius(mid, out _, out _);
                if (dist < rf + filletR) lo = mid;
                else hi = mid;
            }
            rInvStart = 0.5 * (lo + hi);
            EvalCenterRadius(rInvStart, out filletEndLocal, out filletCenterLocal);
            rootTouchAngle = -Math.Atan2(filletCenterLocal.Y, filletCenterLocal.X);
            filletStartLocal = Polar(rf, -rootTouchAngle);
        }

        // 将齿顶以下超过有效齿根的部分采样 3 段圆弧（在曲率半径上偏差 < 0.002 mm）
        const int InvoluteSegments = 3;
        var involutePts = new (double X, double Y)[InvoluteSegments + 1];
        var involuteMids = new (double X, double Y)[InvoluteSegments];
        for (var i = 0; i <= InvoluteSegments; i++)
        {
            var r = rInvStart + (ra - rInvStart) * i / InvoluteSegments;
            involutePts[i] = Polar(r, -InvoluteHalfAngle(r));
            if (i < InvoluteSegments)
            {
                var rMid = rInvStart + (ra - rInvStart) * (i + 0.5) / InvoluteSegments;
                involuteMids[i] = Polar(rMid, -InvoluteHalfAngle(rMid));
            }
        }

        // 计算圆角圆弧中点（在圆角圆周上从 filletStart 到 filletEnd 的最短角中点）
        var aF1 = Math.Atan2(filletStartLocal.Y - filletCenterLocal.Y, filletStartLocal.X - filletCenterLocal.X);
        var aF2 = Math.Atan2(filletEndLocal.Y - filletCenterLocal.Y, filletEndLocal.X - filletCenterLocal.X);
        var aFMid = aF1 + 0.5 * UnwrapSigned(aF2 - aF1);
        var filletMidLocal = (
            X: filletCenterLocal.X + filletR * Math.Cos(aFMid),
            Y: filletCenterLocal.Y + filletR * Math.Sin(aFMid));

        var tipHalfAngle = InvoluteHalfAngle(ra);
        var step = Math.Tau / z;
        var halfStep = Math.PI / z;
        var hasRootLand = halfStep - rootTouchAngle > 1e-4;

        var steps = new List<((double X, double Y) End, (double X, double Y)? Mid)>(z * 16);
        for (var k = 0; k < z; k++)
        {
            var toothAngle = (k + 0.5) * step;
            var spaceStartAngle = k * step;

            // 从第 k 齿槽底（k * step）到第 k 齿右侧齿根切点（toothAngle - rootTouchAngle）
            if (hasRootLand)
            {
                var pSpaceMid = Polar(rf, 0.5 * (spaceStartAngle + (toothAngle - rootTouchAngle)));
                var pRootR = RotatePt(filletStartLocal, toothAngle);
                steps.Add((pRootR, pSpaceMid));
            }

            // 右侧过渡圆角
            var pFilletMidR = RotatePt(filletMidLocal, toothAngle);
            var pFilletEndR = RotatePt(filletEndLocal, toothAngle);
            steps.Add((pFilletEndR, pFilletMidR));

            if (hasRadialRoot && rb > rTangencyRadial + 1e-5)
            {
                var pBaseR = RotatePt(involutePts[0], toothAngle);
                steps.Add((pBaseR, null));
            }

            // 右侧渐开线（5 段圆弧）
            for (var i = 0; i < InvoluteSegments; i++)
            {
                var mPt = RotatePt(involuteMids[i], toothAngle);
                var ePt = RotatePt(involutePts[i + 1], toothAngle);
                steps.Add((ePt, mPt));
            }

            // 齿顶圆弧
            var pTipMid = Polar(ra, toothAngle);
            var pTipLeft = RotatePt((involutePts[^1].X, -involutePts[^1].Y), toothAngle);
            steps.Add((pTipLeft, pTipMid));

            // 左侧渐开线（从齿顶下行至左侧渐开线起点）
            for (var i = InvoluteSegments - 1; i >= 0; i--)
            {
                var mPt = RotatePt((involuteMids[i].X, -involuteMids[i].Y), toothAngle);
                var ePt = RotatePt((involutePts[i].X, -involutePts[i].Y), toothAngle);
                steps.Add((ePt, mPt));
            }

            if (hasRadialRoot && rb > rTangencyRadial + 1e-5)
            {
                var pFilletEndL = RotatePt((filletEndLocal.X, -filletEndLocal.Y), toothAngle);
                steps.Add((pFilletEndL, null));
            }

            // 左侧过渡圆角到左侧齿根圆切点
            var pFilletMidL = RotatePt((filletMidLocal.X, -filletMidLocal.Y), toothAngle);
            var pRootL = RotatePt((filletStartLocal.X, -filletStartLocal.Y), toothAngle);
            steps.Add((pRootL, pFilletMidL));

            if (hasRootLand)
            {
                var nextSpaceAngle = (k + 1) * step;
                var pNextSpaceMid = Polar(rf, 0.5 * ((toothAngle + rootTouchAngle) + nextSpaceAngle));
                var pNextSpace = Polar(rf, nextSpaceAngle);
                steps.Add((pNextSpace, pNextSpaceMid));
            }
        }

        var startPt = Polar(rf, 0);
        return BuildClosedLoopFromNextEdges(startPt, steps);
    }

    /// <summary>
    /// 构造内啮合直齿圆柱齿轮的内齿廓闭合环（CW，用作 SectionPrism 的内孔环）。
    /// 角度 0 位于齿槽底（最大半径 rf），(k + 0.5) * 2π/z 位于内齿顶中心（最小半径 ra）。
    /// </summary>
    internal static SketchEdge[] BuildInternalInvoluteOutline(GearSpec spec)
    {
        var z = spec.Teeth;
        var alphaRad = spec.TransversePressureAngleDeg * Math.PI / 180.0;
        var rp = spec.PitchDiameterMm / 2.0;
        var rb = spec.BaseDiameterMm / 2.0;
        var ra = spec.TipDiameterMm / 2.0; // 内齿顶圆（较小）
        var rf = spec.RootDiameterMm / 2.0; // 内齿根圆（较大）

        var psiToothPitch = (Math.PI / 2.0 - 2.0 * spec.ProfileShift * Math.Tan(alphaRad)) / z;
        var invAlpha = Involute(alphaRad);

        double InternalToothHalfAngle(double r)
        {
            if (r <= rb + 1e-12)
                return Math.Max(0.002, psiToothPitch - invAlpha);
            var phi = Math.Acos(Math.Clamp(rb / r, -1.0, 1.0));
            return psiToothPitch - invAlpha + Involute(phi);
        }

        var rInvStart = Math.Max(ra, rb);
        var rootHalfAngle = InternalToothHalfAngle(rf);
        var tipHalfAngle = InternalToothHalfAngle(rInvStart);
        var step = Math.Tau / z;
        var halfStep = Math.PI / z;

        const int InvoluteSegments = 4;
        var invPts = new (double X, double Y)[InvoluteSegments + 1];
        var invMids = new (double X, double Y)[InvoluteSegments];
        for (var i = 0; i <= InvoluteSegments; i++)
        {
            var r = rInvStart + (rf - rInvStart) * i / InvoluteSegments;
            invPts[i] = Polar(r, InternalToothHalfAngle(r));
            if (i < InvoluteSegments)
            {
                var rMid = rInvStart + (rf - rInvStart) * (i + 0.5) / InvoluteSegments;
                invMids[i] = Polar(rMid, InternalToothHalfAngle(rMid));
            }
        }

        // CW 方向：角度从 0 递减（-step/2, -step, ...）
        var steps = new List<((double X, double Y) End, (double X, double Y)? Mid)>(z * 12);
        for (var k = 0; k < z; k++)
        {
            var spaceAngle = -k * step;
            var toothAngle = -(k + 0.5) * step;
            var nextSpaceAngle = -(k + 1) * step;

            // 从槽底中心到当前内齿（k+0.5 处）的左侧（较高角度）齿根
            if (halfStep - rootHalfAngle > 1e-4)
            {
                var midRoot1 = Polar(rf, 0.5 * (spaceAngle + (toothAngle + rootHalfAngle)));
                var pRootHi = RotatePt(invPts[^1], toothAngle);
                steps.Add((pRootHi, midRoot1));
            }

            // 从齿根到内齿顶（较高角度侧渐开线）
            for (var i = InvoluteSegments - 1; i >= 0; i--)
            {
                var mPt = RotatePt(invMids[i], toothAngle);
                var ePt = RotatePt(invPts[i], toothAngle);
                steps.Add((ePt, mPt));
            }

            if (ra < rb - 1e-5)
            {
                var pTipInnerHi = Polar(ra, toothAngle + tipHalfAngle);
                steps.Add((pTipInnerHi, null));
            }

            // 内齿顶圆弧
            var pTipMid = Polar(ra, toothAngle);
            var pTipLo = Polar(ra, toothAngle - tipHalfAngle);
            steps.Add((pTipLo, pTipMid));

            if (ra < rb - 1e-5)
            {
                var pBaseLo = RotatePt((invPts[0].X, -invPts[0].Y), toothAngle);
                steps.Add((pBaseLo, null));
            }

            // 从内齿顶回退至较低角度侧齿根
            for (var i = 0; i < InvoluteSegments; i++)
            {
                var mPt = RotatePt((invMids[i].X, -invMids[i].Y), toothAngle);
                var ePt = RotatePt((invPts[i + 1].X, -invPts[i + 1].Y), toothAngle);
                steps.Add((ePt, mPt));
            }

            // 回到下一槽底中心
            if (halfStep - rootHalfAngle > 1e-4)
            {
                var midRoot2 = Polar(rf, 0.5 * ((toothAngle - rootHalfAngle) + nextSpaceAngle));
                var pNextSpace = Polar(rf, nextSpaceAngle);
                steps.Add((pNextSpace, midRoot2));
            }
        }

        return BuildClosedLoopFromNextEdges(Polar(rf, 0), steps);
    }

    private static SketchEdge[] BuildClosedLoopFromNextEdges(
        (double X, double Y) start,
        List<((double X, double Y) End, (double X, double Y)? Mid)> nextSteps)
    {
        var count = nextSteps.Count;
        var loop = new SketchEdge[count];
        var current = start;
        for (var i = 0; i < count; i++)
        {
            var step = nextSteps[i];
            loop[i] = step.Mid is { } mid
                ? ArcAt(current.X, current.Y, mid.X, mid.Y)
                : LineAt(current.X, current.Y);
            current = step.End;
        }
        return loop;
    }

    private static SectionSketch SketchFromEdges(SketchEdge[] loop)
    {
        var sketch = new SectionSketch();
        AppendEdgesToSketch(sketch, loop);
        return sketch;
    }

    private static void AppendEdgesToSketch(SectionSketch sketch, SketchEdge[] loop)
    {
        sketch.BeginLoop(loop[0].X, loop[0].Y);
        for (var i = 0; i < loop.Length; i++)
        {
            var next = loop[(i + 1) % loop.Length];
            if (loop[i].Through is { } through)
                sketch.ArcTo(through.X, through.Y, next.X, next.Y);
            else if (i < loop.Length - 1)
                sketch.LineTo(next.X, next.Y);
        }
        sketch.CloseLoop();
    }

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

    private static double Involute(double angleRad) => Math.Tan(angleRad) - angleRad;

    private static (double X, double Y) Polar(double r, double angle)
    {
        var (sin, cos) = Math.SinCos(angle);
        return (r * cos, r * sin);
    }

    private static (double X, double Y) RotatePt((double X, double Y) pt, double angle)
    {
        var (sin, cos) = Math.SinCos(angle);
        return (pt.X * cos - pt.Y * sin, pt.X * sin + pt.Y * cos);
    }

    private static double UnwrapSigned(double angle)
    {
        while (angle <= -Math.PI) angle += Math.Tau;
        while (angle > Math.PI) angle -= Math.Tau;
        return angle;
    }

    private static double Round2(double value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
    private static double Round4(double value) => Math.Round(value, 4, MidpointRounding.AwayFromZero);
    private static double RoundHalf(double value) => Math.Round(value * 2.0, MidpointRounding.AwayFromZero) / 2.0;
}
