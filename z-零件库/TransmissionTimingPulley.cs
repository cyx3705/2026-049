using System.Globalization;
using static Compago.SketchEdge;
using static Compago.TransmissionSprocket;

namespace Compago;

/// <summary>
/// 依据国家标准构建同步带轮（同步轮）：
/// 英制梯形齿（GB/T 11361-2018 / ISO 5294：MXL/XXL/XL/L/H/XH/XXH）、
/// 圆弧齿 HTD（GB/T 24619-2021 / ISO 13050 H：3M/5M/8M/14M/20M）及
/// 公制梯形齿（GB/T 13487-2025 / ISO 17396：T2.5/T5/T10/T20/AT5/AT10/AT20），
/// 含标准挡边法兰（双边/单边/无挡边）、轮体结构（实心/腹板/孔板/轮辐）、轮毂、GB/T 6403.4 倒角及 GB/T 1095 键槽。
/// </summary>
internal static class TransmissionTimingPulley
{
    internal const string DefaultFlangeMode = "auto";
    internal const string DefaultStructure = "auto";
    internal const string DefaultHubType = "b";
    internal const int MaxPulleyTeeth = 150;

    internal enum ProfileKind
    {
        TrapezoidalImperial,
        CurvilinearHtd,
        TrapezoidalMetric,
    }

    internal sealed record ProfileSpec(
        string Designation,
        ProfileKind Kind,
        string FamilyLabel,
        string BeltStandard,
        string PulleyStandard,
        double PitchMm,
        double PitchDiff2aMm,
        double BeltHeightMm,
        double BeltToothHeightMm,
        double BeltToothRootWidthMm,
        double BeltToothHalfAngleDeg,
        double BeltRootRadiusMm,
        double BeltTipRadiusMm,
        double PulleyGrooveDepthMm,
        double PulleyGrooveBottomWidthMm,
        double PulleyGrooveHalfAngleDeg,
        double PulleyRootRadiusMm,
        double PulleyTipRadiusMm,
        double MinBeltWidthMm,
        double DefaultBeltWidthMm,
        double MaxBeltWidthMm,
        double FlangedClearanceMm,
        double UnflangedClearanceMm,
        double FlangeHeightMm,
        double FlangeThicknessMm,
        int MinTeeth,
        double MinRimThicknessMm);

    internal sealed record TimingPulleySpec(
        ProfileSpec Profile,
        int Teeth,
        double BeltWidthMm,
        double ToothFaceWidthMm,
        string FlangeMode,
        double FlangeDiameterMm,
        double FlangeThicknessMm,
        double FlangeChamferMm,
        double ToothEndChamferMm,
        double PitchDiameterMm,
        double OuterDiameterMm,
        double RootDiameterMm,
        double RimWidthMm,
        double RimInnerDiameterMm,
        double WebThicknessMm,
        double WebFilletMm,
        string Structure,
        int FeatureCount,
        double FeatureSizeMm,
        double FeatureSecondarySizeMm,
        double? HolePitchDiameterMm,
        double HoleChamferMm,
        string HubType,
        double HubDiameterMm,
        double HubChamferMm,
        double BottomHubChamferMm,
        double OverallLengthMm,
        double RimStartZMm,
        double ToothStartZMm,
        double BoreDiameterMm,
        double BoreChamferMm,
        KeywaySpec? Keyway)
    {
        internal string ProductName => FormattableString.Invariant(
            $"TimingPulley-{Profile.Designation}-z{Teeth}-w{BeltWidthMm:0.##}-{FlangeTag}-{HubType.ToUpperInvariant()}");

        internal string FlangeTag => FlangeMode switch
        {
            "double" => "2F",
            "single" => "1F",
            _ => "0F",
        };
    }

    internal static readonly ProfileSpec[] Catalog =
    [
        // 1. 英制梯形齿同步带与带轮（GB/T 11616-2013 / GB/T 11361-2018 / ISO 5296 & ISO 5294）
        Imp("MXL", 2.032, 0.508, 1.14, 0.51, 1.14, 20.0, 0.13, 0.13, 0.69, 0.84, 20.0, 0.35, 0.13,  2.5,  6.4,  25.0, 2.3, 0.5, 1.0, 1.0, 10, 2.0),
        Imp("XXL", 3.175, 0.508, 1.52, 0.76, 1.73, 25.0, 0.20, 0.30, 0.84, 1.14, 25.0, 0.35, 0.30,  3.0,  6.4,  25.0, 2.4, 0.5, 1.2, 1.0, 10, 2.5),
        Imp("XL",  5.080, 0.508, 2.30, 1.27, 2.57, 25.0, 0.38, 0.38, 1.65, 1.32, 25.0, 0.41, 0.64,  4.5,  9.5,  38.1, 3.2, 1.2, 1.8, 1.5, 10, 3.0),
        Imp("L",   9.525, 0.762, 3.60, 1.91, 4.65, 20.0, 0.51, 0.51, 2.67, 3.05, 20.0, 1.19, 1.17,  9.5, 19.1,  63.5, 5.8, 3.3, 2.5, 2.0, 12, 4.5),
        Imp("H",  12.700, 1.372, 4.30, 2.29, 6.12, 20.0, 1.02, 1.02, 3.05, 4.19, 20.0, 1.60, 1.60, 12.7, 25.4, 101.6, 6.4, 3.2, 3.5, 2.5, 14, 6.0),
        Imp("XH", 22.225, 2.794,11.20, 6.35,12.57, 20.0, 1.57, 1.19, 7.14, 7.90, 20.0, 1.98, 2.39, 38.1, 50.8, 152.4,11.8, 5.8, 5.5, 3.2, 18, 9.0),
        Imp("XXH",31.750, 3.048,15.70, 9.53,19.05, 20.0, 2.29, 1.52,10.31,12.17, 20.0, 3.96, 3.18, 38.1, 76.2, 177.8,13.3, 5.8, 7.0, 4.0, 20,12.0),

        // 2. 圆弧齿 HTD（GB/T 24619-2021 / ISO 13050 H 齿型）
        Htd("3M",  3.0, 0.762,  2.40, 1.17, 1.82, 0.30, 0.84, 1.28, 0.91, 0.30,  4.0,  9.0,  30.0, 2.5, 1.0, 1.2, 1.0, 10, 2.5),
        Htd("5M",  5.0, 1.144,  3.80, 2.06, 3.10, 0.45, 1.44, 2.16, 1.56, 0.50,  6.0, 15.0,  50.0, 3.2, 1.5, 2.0, 1.5, 12, 3.5),
        Htd("8M",  8.0, 1.372,  6.00, 3.36, 5.10, 0.72, 2.36, 3.54, 2.57, 0.81, 15.0, 20.0, 100.0, 5.5, 2.5, 3.2, 2.0, 20, 5.0),
        Htd("14M",14.0, 2.794, 10.00, 6.02, 9.30, 1.25, 4.28, 6.20, 4.65, 1.43, 30.0, 40.0, 200.0, 8.0, 4.0, 5.0, 3.0, 28, 8.0),
        Htd("20M",20.0, 4.318, 13.20, 8.40,13.80, 1.80, 6.25, 8.60, 6.84, 2.10, 80.0,115.0, 360.0,12.0, 6.0, 7.0, 4.0, 34,11.0),

        // 3. 公制梯形齿（GB/T 13487-2025 / ISO 17396：T 与 AT 系列）
        Met("T2.5", 2.5, 0.60, 1.30, 0.70, 1.50, 20.0, 0.18, 0.18, 0.85, 1.05, 20.0, 0.20, 0.20,  3.0,  6.0,  20.0, 2.2, 0.8, 1.2, 1.0, 10, 2.2),
        Met("T5",   5.0, 1.00, 2.20, 1.20, 2.65, 20.0, 0.30, 0.30, 1.40, 1.88, 20.0, 0.35, 0.35,  6.0, 10.0,  50.0, 3.0, 1.2, 1.8, 1.5, 10, 3.0),
        Met("T10", 10.0, 2.00, 4.50, 2.50, 5.30, 20.0, 0.55, 0.55, 2.80, 3.65, 20.0, 0.60, 0.60, 10.0, 25.0, 100.0, 5.0, 2.0, 3.0, 2.0, 12, 4.5),
        Met("T20", 20.0, 4.00, 8.00, 5.00,10.15, 20.0, 0.90, 0.90, 5.50, 6.80, 20.0, 1.00, 1.00, 20.0, 50.0, 150.0, 8.0, 4.0, 5.0, 3.0, 15, 7.5),
        Met("AT5",  5.0, 1.23, 2.70, 1.20, 3.62, 25.0, 0.30, 0.30, 1.40, 2.55, 25.0, 0.35, 0.35,  6.0, 10.0,  50.0, 3.0, 1.2, 2.0, 1.5, 15, 3.5),
        Met("AT10",10.0, 1.85, 5.00, 2.50, 7.33, 25.0, 0.55, 0.55, 2.80, 5.10, 25.0, 0.60, 0.60, 10.0, 25.0, 100.0, 5.0, 2.0, 3.2, 2.0, 15, 5.0),
        Met("AT20",20.0, 3.70, 8.00, 5.00,14.66, 25.0, 0.90, 0.90, 5.50,10.20, 25.0, 1.00, 1.00, 20.0, 50.0, 150.0, 8.0, 4.0, 5.2, 3.0, 18, 8.0),
    ];

    internal static readonly string[] AllowedSections = Catalog.Select(item => item.Designation).ToArray();
    internal static readonly string[] AllowedFlangeModes = ["auto", "double", "single", "none"];
    internal static readonly string[] AllowedStructures = ["auto", "solid", "web", "holed", "spoked"];
    internal static readonly string[] AllowedHubTypes = ["a", "b", "c"];

    private static ProfileSpec Imp(string code, double p, double twoA, double hs, double ht, double bs, double beta,
        double br1, double br2, double hg, double bw, double pBeta, double prf, double pra,
        double minW, double defW, double maxW, double fClr, double uClr, double fH, double fT, int minZ, double minRim) =>
        new(code, ProfileKind.TrapezoidalImperial, "英制梯形齿", "GB/T 11616-2013", "GB/T 11361-2018",
            p, twoA, hs, ht, bs, beta, br1, br2, hg, bw, pBeta, prf, pra, minW, defW, maxW, fClr, uClr, fH, fT, minZ, minRim);

    private static ProfileSpec Htd(string code, double p, double twoA, double hs, double ht, double bs,
        double br1, double brTip, double hg, double rootR, double tipR,
        double minW, double defW, double maxW, double fClr, double uClr, double fH, double fT, int minZ, double minRim) =>
        new(code, ProfileKind.CurvilinearHtd, "圆弧齿 HTD", "GB/T 24619-2021", "GB/T 24619-2021",
            p, twoA, hs, ht, bs, 14.0, br1, brTip, hg, 0.0, 14.0, rootR, tipR, minW, defW, maxW, fClr, uClr, fH, fT, minZ, minRim);

    private static ProfileSpec Met(string code, double p, double twoA, double hs, double ht, double bs, double beta,
        double br1, double br2, double hg, double bw, double pBeta, double prf, double pra,
        double minW, double defW, double maxW, double fClr, double uClr, double fH, double fT, int minZ, double minRim) =>
        new(code, ProfileKind.TrapezoidalMetric, "公制梯形齿", "GB/T 13487-2025", "ISO 17396",
            p, twoA, hs, ht, bs, beta, br1, br2, hg, bw, pBeta, prf, pra, minW, defW, maxW, fClr, uClr, fH, fT, minZ, minRim);

    internal static ProfileSpec ResolveProfile(string section)
    {
        var normalized = section.Trim().ToUpperInvariant();
        if (normalized is "H3M" or "H5M" or "H8M" or "H14M" or "H20M")
            normalized = normalized[1..];
        return Catalog.FirstOrDefault(item => item.Designation.Equals(normalized, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"section 可选 {string.Join("、", AllowedSections)}。");
    }

    internal static TimingPulleySpec Resolve(string section, int teeth, double? widthMm = null,
        string flange = DefaultFlangeMode, string structure = DefaultStructure,
        string hubType = DefaultHubType, double? boreMm = null, bool keyway = false)
    {
        var profile = ResolveProfile(section);
        if (teeth < profile.MinTeeth || teeth > MaxPulleyTeeth)
            throw new ArgumentException($"{profile.Designation} 的齿数 teeth 可选 {profile.MinTeeth}–{MaxPulleyTeeth}。");

        var normalizedFlange = (string.IsNullOrWhiteSpace(flange) ? DefaultFlangeMode : flange.Trim()).ToLowerInvariant();
        if (!AllowedFlangeModes.Contains(normalizedFlange))
            throw new ArgumentException("flange 可选 auto、double、single 或 none。");

        var normalizedStructure = (string.IsNullOrWhiteSpace(structure) ? DefaultStructure : structure.Trim()).ToLowerInvariant();
        if (!AllowedStructures.Contains(normalizedStructure))
            throw new ArgumentException("structure 可选 auto、solid、web、holed 或 spoked。");

        var normalizedHub = (string.IsNullOrWhiteSpace(hubType) ? DefaultHubType : hubType.Trim()).ToLowerInvariant();
        if (!AllowedHubTypes.Contains(normalizedHub))
            throw new ArgumentException("hub_type 可选 a（平齐型）、b（单侧凸台）或 c（双侧对称凸台）。");

        double beltWidth;
        if (widthMm is { } requestedWidth)
        {
            if (!double.IsFinite(requestedWidth) || requestedWidth < profile.MinBeltWidthMm || requestedWidth > profile.MaxBeltWidthMm)
                throw new ArgumentException(
                    $"{profile.Designation} 的配套带宽 width_mm 须在 {profile.MinBeltWidthMm:0.##}–{profile.MaxBeltWidthMm:0.##} mm。");
            beltWidth = Round2(requestedWidth);
        }
        else
        {
            beltWidth = profile.DefaultBeltWidthMm;
        }

        var pitchDiameter = teeth * profile.PitchMm / Math.PI;
        var outerDiameter = pitchDiameter - profile.PitchDiff2aMm;
        var rootDiameter = outerDiameter - 2.0 * profile.PulleyGrooveDepthMm;
        if (rootDiameter <= 3.0)
            throw new ArgumentException($"{profile.Designation} 在齿数 {teeth} 下齿根圆过小，无法成形。");

        var resolvedFlange = normalizedFlange == "auto"
            ? (outerDiameter <= 200.0 ? "double" : "none")
            : normalizedFlange;

        var toothFaceWidth = Round2(beltWidth + (resolvedFlange == "none"
            ? profile.UnflangedClearanceMm
            : profile.FlangedClearanceMm));

        var flangeCount = resolvedFlange switch
        {
            "double" => 2,
            "single" => 1,
            _ => 0,
        };
        var flangeThickness = flangeCount > 0 ? profile.FlangeThicknessMm : 0.0;
        var flangeDiameter = flangeCount > 0 ? Round2(outerDiameter + 2.0 * profile.FlangeHeightMm) : 0.0;
        var flangeChamfer = flangeCount > 0
            ? ClampChamfer(StandardChamferMm(flangeDiameter), profile.FlangeHeightMm * 0.40, flangeThickness * 0.35)
            : 0.0;

        var toothEndChamfer = flangeCount == 0
            ? ClampChamfer(StandardChamferMm(outerDiameter), profile.PulleyGrooveDepthMm * 0.45, toothFaceWidth * 0.15)
            : 0.0;

        var rimWidth = Round2(toothFaceWidth + flangeCount * flangeThickness);

        var grooveDepth = profile.PulleyGrooveDepthMm;
        var minWall = Math.Max(1.2, Math.Min(4.0, 0.08 * rootDiameter));
        var rimInnerMinThickness = Math.Max(1.8, Math.Min(profile.MinRimThicknessMm, 0.25 * rootDiameter));

        double bore;
        if (boreMm is { } requestedBore)
        {
            if (!double.IsFinite(requestedBore) || requestedBore <= 0)
                throw new ArgumentException("bore_mm 必须是有限正数。");
            bore = requestedBore;
        }
        else
        {
            var autoBoundary = Math.Max(3.0, rootDiameter - 2.0 * rimInnerMinThickness);
            bore = PickPreferredBore(Math.Min(0.45 * autoBoundary, Math.Max(3.0, 0.30 * outerDiameter)));
        }

        var keywaySpec = ResolveKeyway(bore, keyway);
        var requiredBoreRadius = bore / 2.0 + (keywaySpec?.HubDepthMm ?? 0) + minWall;
        var maxAllowedBore = rootDiameter - 2.0 * ((keywaySpec?.HubDepthMm ?? 0) + minWall);
        if (2.0 * requiredBoreRadius > rootDiameter - 1e-6)
        {
            var hint = maxAllowedBore >= 3.0
                ? $"当前最大允许 bore_mm 约为 {Math.Floor(maxAllowedBore * 10) / 10:0.#} mm。"
                : "当前齿数与齿根空间不足以开设所选轴孔或键槽。";
            throw new ArgumentException($"bore_mm={bore:0.##} 超出同步轮轮缘最小壁厚限制。{hint}");
        }

        var rimThickness = Round2(Math.Max(rimInnerMinThickness, Math.Max(0.45 * grooveDepth + 1.8, 0.025 * outerDiameter + 2.2)));
        var rawRimInnerDia = Round2(rootDiameter - 2.0 * rimThickness);
        var targetHubDia = Round2(Math.Min(rootDiameter - 1.0, Math.Max(2.0 * requiredBoreRadius + 1.0, 1.7 * bore)));
        var radialSpanCandidate = (rawRimInnerDia - targetHubDia) / 2.0;

        string chosenStructure;
        if (normalizedStructure == "auto")
        {
            if (toothFaceWidth < 6.0 || radialSpanCandidate < 10.0 || outerDiameter <= 2.5 * bore + 16.0)
                chosenStructure = "solid";
            else if (radialSpanCandidate < 20.0 || outerDiameter < 160.0)
                chosenStructure = "web";
            else if (outerDiameter <= 315.0)
                chosenStructure = "holed";
            else
                chosenStructure = "spoked";
        }
        else
        {
            chosenStructure = normalizedStructure;
            if (chosenStructure != "solid" && toothFaceWidth < 6.0)
                throw new ArgumentException($"当前齿宽 {toothFaceWidth:0.##} mm 小于 6 mm，请选用 solid 实心结构。");
            if (chosenStructure == "web" && radialSpanCandidate < 6.0)
                throw new ArgumentException("当前径向环宽不足以形成腹板凹槽，请增加齿数或选用 solid。");
            if (chosenStructure == "holed" && radialSpanCandidate < 14.0)
                throw new ArgumentException("当前径向环宽不足以在腹板上布置减重孔，请增加齿数或选用 web/solid。");
            if (chosenStructure == "spoked" && radialSpanCandidate < 18.0)
                throw new ArgumentException("当前径向环宽不足以布置轮辐，请增加齿数或选用 holed/web。");
        }

        double hubDiameter;
        double rimInnerDiameter = rawRimInnerDia;
        if (chosenStructure == "solid")
        {
            hubDiameter = normalizedHub == "a"
                ? Round4(rootDiameter)
                : targetHubDia;
        }
        else
        {
            hubDiameter = targetHubDia;
        }

        var webThickness = chosenStructure is "web" or "holed"
            ? Round2(Math.Min(toothFaceWidth - 2.0, Math.Max(3.2, Math.Min(0.45 * toothFaceWidth, 0.25 * toothFaceWidth + 2.0))))
            : 0.0;

        var radialWebSpan = (rimInnerDiameter - hubDiameter) / 2.0;
        var recessDepth = (rimWidth - webThickness) / 2.0;
        var webFillet = chosenStructure is "web" or "holed"
            ? ClampChamfer(2.0, 0.28 * radialWebSpan, 0.38 * recessDepth)
            : 0.0;
        if (webFillet > 0 && webFillet < 0.3)
            webFillet = 0.0;

        int featureCount = 0;
        double featureSize = 0.0;
        double featureSecondary = 0.0;
        double? holePitchDiameter = null;
        double holeChamfer = 0.0;

        if (chosenStructure == "holed")
        {
            featureCount = outerDiameter >= 220.0 ? 6 : 4;
            var pitchRadius = (hubDiameter + rimInnerDiameter) / 4.0;
            holePitchDiameter = Round2(2.0 * pitchRadius);
            var maxCircumferentialHole = 0.45 * (Math.Tau * pitchRadius / featureCount);
            featureSize = RoundHalf(Math.Min(0.55 * radialWebSpan, maxCircumferentialHole));
            if (featureSize < 5.5)
                throw new ArgumentException("当前孔径过小，不足以开设工艺减重孔，请增加齿数或改用 web。");
            holeChamfer = ClampChamfer(StandardChamferMm(featureSize), 0.12 * featureSize, 0.22 * webThickness);
        }
        else if (chosenStructure == "spoked")
        {
            featureCount = outerDiameter >= 450.0 ? 8 : (outerDiameter >= 300.0 ? 6 : 4);
            var maxAxial = Math.Max(4.0, 0.85 * toothFaceWidth);
            var majorAxial = Round2(Math.Min(maxAxial, Math.Max(10.0, 0.68 * toothFaceWidth)));
            var minorTangential = Round2(Math.Min(majorAxial * 0.85,
                Math.Min(0.55 * radialWebSpan,
                Math.Min(0.65 * Math.PI * hubDiameter / featureCount, Math.Max(6.0, 0.035 * outerDiameter + 5.0)))));
            if (minorTangential < 5.0)
                minorTangential = Math.Min(majorAxial, 5.0);
            featureSize = majorAxial;
            featureSecondary = minorTangential;
        }

        double overallLength;
        double rimStartZ;
        if (normalizedHub == "a")
        {
            overallLength = rimWidth;
            rimStartZ = 0.0;
        }
        else if (normalizedHub == "b")
        {
            var ext = RoundHalf(Math.Max(4.0, Math.Max(0.35 * rimWidth, 0.55 * bore)));
            overallLength = Round2(rimWidth + ext);
            rimStartZ = 0.0;
        }
        else
        {
            var side = RoundHalf(Math.Max(3.0, Math.Max(0.22 * rimWidth, 0.35 * bore)));
            overallLength = Round2(rimWidth + 2.0 * side);
            rimStartZ = side;
        }

        var toothStartZ = Round4(rimStartZ + (resolvedFlange is "double" or "single" ? flangeThickness : 0.0));
        var boreWallMm = ((chosenStructure == "solid" && normalizedHub == "a" ? rootDiameter : hubDiameter) - bore) / 2.0;
        var boreChamfer = ClampChamfer(StandardChamferMm(bore), boreWallMm * 0.38, overallLength * 0.22);

        double hubChamfer = 0.0;
        double bottomHubChamfer = 0.0;
        var nominalHubC = StandardChamferMm(hubDiameter);
        var radialHubLimit = (hubDiameter - bore) / 2.0 - boreChamfer;
        if (normalizedHub == "c")
        {
            var c = ClampChamfer(nominalHubC, radialHubLimit * 0.55, rimStartZ * 0.40);
            hubChamfer = c;
            bottomHubChamfer = c;
        }
        else if (normalizedHub == "b")
        {
            hubChamfer = ClampChamfer(nominalHubC, radialHubLimit * 0.55, (overallLength - rimWidth) * 0.40);
            if (chosenStructure != "solid")
            {
                var bottomLimit = chosenStructure == "spoked"
                    ? overallLength * 0.20
                    : ((rimStartZ + rimWidth / 2.0) - webThickness / 2.0 - webFillet) * 0.40;
                bottomHubChamfer = ClampChamfer(nominalHubC, radialHubLimit * 0.50, Math.Max(0, bottomLimit));
            }
        }
        else if (chosenStructure != "solid")
        {
            var spanLimit = chosenStructure == "spoked"
                ? toothFaceWidth * 0.20
                : (recessDepth - webFillet) * 0.40;
            var c = ClampChamfer(nominalHubC, radialHubLimit * 0.50, Math.Max(0, spanLimit));
            hubChamfer = c;
            bottomHubChamfer = c;
        }

        return new(profile, teeth, beltWidth, toothFaceWidth, resolvedFlange, flangeDiameter, flangeThickness,
            flangeChamfer, toothEndChamfer, Round4(pitchDiameter), Round4(outerDiameter), Round4(rootDiameter),
            rimWidth, rimInnerDiameter, webThickness, webFillet, chosenStructure, featureCount, featureSize,
            featureSecondary, holePitchDiameter, holeChamfer, normalizedHub, hubDiameter, hubChamfer,
            bottomHubChamfer, overallLength, rimStartZ, toothStartZ, Round4(bore), boreChamfer, keywaySpec);
    }

    internal static Shape Build(Geometry geometry, TimingPulleySpec spec)
    {
        var boreRadius = spec.BoreDiameterMm / 2.0;
        var boreC = spec.BoreChamferMm;
        var hubRadius = spec.HubDiameterMm / 2.0;
        var hubC = spec.HubChamferMm;
        var bottomHubC = spec.BottomHubChamferMm;
        var rootRadius = spec.RootDiameterMm / 2.0;
        var rimInnerRadius = spec.RimInnerDiameterMm / 2.0;
        var rimStart = spec.RimStartZMm;
        var rimEnd = rimStart + spec.RimWidthMm;
        var toothStart = spec.ToothStartZMm;
        var toothEnd = toothStart + spec.ToothFaceWidthMm;
        var totalLen = spec.OverallLengthMm;

        Shape coreBody;
        if (spec.Structure == "spoked")
        {
            var rimContour = new List<SketchEdge> { LineAt(rimInnerRadius, rimStart) };
            AppendRimProfile(rimContour, spec, rootRadius, rimStart, toothStart, toothEnd, rimEnd);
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
            coreBody = geometry.Fuse(rimShape, hubShape);

            var innerOverlap = Math.Min(2.0, (hubRadius - boreRadius) * 0.45);
            var outerOverlap = Math.Min(2.0, (rootRadius - rimInnerRadius) * 0.45);
            var spokeStartR = hubRadius - innerOverlap;
            var spokeLength = (rimInnerRadius + outerOverlap) - spokeStartR;
            var protoSpoke = BuildEllipticalSpoke(geometry, spec.FeatureSizeMm, spec.FeatureSecondarySizeMm, spokeLength);
            coreBody = AttachSpokes(geometry, coreBody, protoSpoke, spec.FeatureCount, spokeStartR, (rimStart + rimEnd) / 2.0);
        }
        else
        {
            var contour = new List<SketchEdge>();
            if (spec.Structure == "solid")
            {
                contour.Add(LineAt(boreRadius + boreC, 0));
                if (spec.HubType == "c")
                {
                    contour.Add(bottomHubC > 0 ? LineAt(hubRadius - bottomHubC, 0) : LineAt(hubRadius, 0));
                    if (bottomHubC > 0)
                        contour.Add(LineAt(hubRadius, bottomHubC));
                    contour.Add(LineAt(hubRadius, rimStart));
                }

                AppendRimProfile(contour, spec, rootRadius, rimStart, toothStart, toothEnd, rimEnd);

                if (spec.HubType is "b" or "c")
                {
                    contour.Add(LineAt(hubRadius, rimEnd));
                    contour.Add(LineAt(hubRadius, hubC > 0 ? totalLen - hubC : totalLen));
                    if (hubC > 0)
                        contour.Add(LineAt(hubRadius - hubC, totalLen));
                }
                contour.Add(LineAt(boreRadius + boreC, totalLen));
                if (boreC > 0)
                {
                    contour.Add(LineAt(boreRadius, totalLen - boreC));
                    contour.Add(LineAt(boreRadius, boreC));
                }
            }
            else
            {
                var webMid = (rimStart + rimEnd) / 2.0;
                var webStart = webMid - spec.WebThicknessMm / 2.0;
                var webEnd = webMid + spec.WebThicknessMm / 2.0;
                var wf = spec.WebFilletMm;
                var filOffset = wf * (1.0 - Math.Sqrt(0.5));

                contour.Add(LineAt(boreRadius + boreC, 0));
                contour.Add(bottomHubC > 0 ? LineAt(hubRadius - bottomHubC, 0) : LineAt(hubRadius, 0));
                if (bottomHubC > 0)
                    contour.Add(LineAt(hubRadius, bottomHubC));

                if (wf > 0)
                {
                    contour.Add(ArcAt(hubRadius, webStart - wf, hubRadius + filOffset, webStart - filOffset));
                    contour.Add(LineAt(hubRadius + wf, webStart));
                    contour.Add(ArcAt(rimInnerRadius - wf, webStart, rimInnerRadius - filOffset, webStart - filOffset));
                    contour.Add(LineAt(rimInnerRadius, webStart - wf));
                }
                else
                {
                    contour.Add(LineAt(hubRadius, webStart));
                    contour.Add(LineAt(rimInnerRadius, webStart));
                }
                contour.Add(LineAt(rimInnerRadius, rimStart));

                AppendRimProfile(contour, spec, rootRadius, rimStart, toothStart, toothEnd, rimEnd);

                contour.Add(LineAt(rimInnerRadius, rimEnd));
                if (wf > 0)
                {
                    contour.Add(ArcAt(rimInnerRadius, webEnd + wf, rimInnerRadius - filOffset, webEnd + filOffset));
                    contour.Add(LineAt(rimInnerRadius - wf, webEnd));
                    contour.Add(ArcAt(hubRadius + wf, webEnd, hubRadius + filOffset, webEnd + filOffset));
                    contour.Add(LineAt(hubRadius, webEnd + wf));
                }
                else
                {
                    contour.Add(LineAt(rimInnerRadius, webEnd));
                    contour.Add(LineAt(hubRadius, webEnd));
                }
                contour.Add(LineAt(hubRadius, hubC > 0 ? totalLen - hubC : totalLen));
                if (hubC > 0)
                    contour.Add(LineAt(hubRadius - hubC, totalLen));
                contour.Add(LineAt(boreRadius + boreC, totalLen));
                if (boreC > 0)
                {
                    contour.Add(LineAt(boreRadius, totalLen - boreC));
                    contour.Add(LineAt(boreRadius, boreC));
                }
            }

            coreBody = geometry.RevolveMeridian(0, contour.ToArray());

            if (spec.Structure == "holed" && spec.HolePitchDiameterMm is { } holePitchDia)
            {
                var webMid = (rimStart + rimEnd) / 2.0;
                var webStart = webMid - spec.WebThicknessMm / 2.0;
                var pitchRadius = holePitchDia / 2.0;
                for (var k = 0; k < spec.FeatureCount; k++)
                {
                    var angle = k * Math.Tau / spec.FeatureCount;
                    coreBody = CutChamferedHole(geometry, coreBody, spec.FeatureSizeMm, webStart, spec.WebThicknessMm,
                        spec.HoleChamferMm, spec.HoleChamferMm,
                        pitchRadius * Math.Cos(angle), pitchRadius * Math.Sin(angle));
                }
            }
        }

        // 构造精密同步带轮齿环（齿根内部重叠至实心轮缘以内），再与主轮体融合
        var outerToothed = ToothProfileOutline(spec);
        var ringMargin = Math.Min(1.2, Math.Max(0.35, (rootRadius - Math.Max(boreRadius, hubRadius)) * 0.45));
        var ringInnerR = Math.Max(boreRadius + 0.5, rootRadius - ringMargin);
        if (spec.Structure != "solid")
            ringInnerR = Math.Max(rimInnerRadius + 0.35, rootRadius - Math.Min(1.2, (rootRadius - rimInnerRadius) * 0.45));
        SketchEdge[] innerHole =
        [
            ArcAt(ringInnerR, 0, 0, -ringInnerR),
            ArcAt(-ringInnerR, 0, 0, ringInnerR),
        ];
        var toothRing = geometry.RingPlate([outerToothed, innerHole], spec.ToothFaceWidthMm);
        if (spec.ToothEndChamferMm >= 0.2)
            toothRing = ApplyToothEndChamfers(geometry, toothRing, spec.OuterDiameterMm / 2.0,
                spec.ToothFaceWidthMm, spec.ToothEndChamferMm);

        toothRing = geometry.Reorient(toothRing, 0, 0, 1, 0, z: toothStart);
        var body = geometry.Fuse(coreBody, toothRing);

        if (spec.Keyway is { } keyway)
        {
            var topY = boreRadius + keyway.HubDepthMm;
            var keywayTool = geometry.Box(-keyway.WidthMm / 2.0, 0, -1.0, keyway.WidthMm, topY, totalLen + 2.0);
            body = geometry.Cut(body, keywayTool);
        }

        return geometry.UnifyFaces(body);
    }

    private static void AppendRimProfile(List<SketchEdge> contour, TimingPulleySpec spec,
        double rootRadius, double rimStart, double toothStart, double toothEnd, double rimEnd)
    {
        var hasBottomFlange = spec.FlangeMode is "double" or "single";
        var hasTopFlange = spec.FlangeMode == "double";
        var flangeRadius = spec.FlangeDiameterMm / 2.0;
        var fc = spec.FlangeChamferMm;

        if (hasBottomFlange)
        {
            var fEnd = toothStart;
            contour.Add(fc > 0 ? LineAt(flangeRadius - fc, rimStart) : LineAt(flangeRadius, rimStart));
            if (fc > 0)
            {
                contour.Add(LineAt(flangeRadius, rimStart + fc));
                contour.Add(LineAt(flangeRadius, fEnd - fc));
                contour.Add(LineAt(flangeRadius - fc, fEnd));
            }
            else
            {
                contour.Add(LineAt(flangeRadius, fEnd));
            }
            contour.Add(LineAt(rootRadius, fEnd));
        }
        else
        {
            contour.Add(LineAt(rootRadius, toothStart));
        }

        contour.Add(LineAt(rootRadius, toothEnd));

        if (hasTopFlange)
        {
            var fStart = toothEnd;
            contour.Add(fc > 0 ? LineAt(flangeRadius - fc, fStart) : LineAt(flangeRadius, fStart));
            if (fc > 0)
            {
                contour.Add(LineAt(flangeRadius, fStart + fc));
                contour.Add(LineAt(flangeRadius, rimEnd - fc));
                contour.Add(LineAt(flangeRadius - fc, rimEnd));
            }
            else
            {
                contour.Add(LineAt(flangeRadius, rimEnd));
            }
        }
    }

    private static Shape ApplyToothEndChamfers(Geometry geometry, Shape ring, double tipRadius,
        double toothFaceWidth, double chamferMm)
    {
        var outer = tipRadius + 1.0;
        var inner = Math.Max(0.4, tipRadius - chamferMm);
        var bottomCut = geometry.RevolveMeridian(0,
        [
            LineAt(inner, -0.5),
            LineAt(outer, -0.5),
            LineAt(outer, chamferMm),
            LineAt(tipRadius, chamferMm),
            LineAt(inner, 0),
        ]);
        var topCut = geometry.Reorient(bottomCut, 1, 0, 0, Math.PI, z: toothFaceWidth);
        return geometry.Cut(geometry.Cut(ring, bottomCut), topCut);
    }

    private static SketchEdge[] ToothProfileOutline(TimingPulleySpec spec)
    {
        var p = spec.Profile;
        var teeth = spec.Teeth;
        var rOut = spec.OuterDiameterMm / 2.0;
        var rRoot = spec.RootDiameterMm / 2.0;
        var phi = Math.PI / teeth;
        var step = Math.Tau / teeth;

        return p.Kind == ProfileKind.CurvilinearHtd
            ? BuildHtdOutline(teeth, step, phi, rOut, rRoot, p)
            : BuildTrapezoidalOutline(teeth, step, phi, rOut, rRoot, p);
    }

    private static SketchEdge[] BuildTrapezoidalOutline(int teeth, double step, double phi,
        double rOut, double rRoot, ProfileSpec p)
    {
        var beta = p.PulleyGrooveHalfAngleDeg * Math.PI / 180.0;
        var (sinB, cosB) = Math.SinCos(beta);
        var kTan = Math.Tan(Math.PI / 4.0 - beta / 2.0);

        var halfBottom = p.PulleyGrooveBottomWidthMm / 2.0;
        var rf = Math.Min(p.PulleyRootRadiusMm, Math.Min(0.45 * (halfBottom / kTan), 0.35 * p.PulleyGrooveDepthMm));
        var yFc = halfBottom - rf * kTan;
        var pRootFlank = (X: rRoot + rf * (1.0 - sinB), Y: yFc + rf * cosB);

        // 根角圆弧中点：从 (-rf, 0) 到 (-rf*sinB, rf*cosB) 经中间方向
        var botMidAng = 0.75 * Math.PI + beta / 2.0;
        var mBot = (X: rRoot + rf + rf * Math.Cos(botMidAng), Y: yFc + rf * Math.Sin(botMidAng));

        // 求解齿顶过渡圆角 ra：与斜齿面相切且内切于外圆 rOut
        var ra = p.PulleyTipRadiusMm;
        (double X, double Y) cTip = default;
        (double X, double Y) pTipFlank = default;
        (double X, double Y) pOdTan = default;
        var tipFound = false;
        for (var attempt = 0; attempt < 8; attempt++)
        {
            if (TrySolveFlankOuterFillet(rRoot, halfBottom, beta, rOut, ra, pRootFlank, phi - 2e-4,
                out cTip, out pTipFlank, out pOdTan))
            {
                tipFound = true;
                break;
            }
            ra *= 0.65;
        }
        if (!tipFound)
            throw new InvalidOperationException($"{p.Designation} z={teeth} 无法解析有效梯形齿槽过渡圆弧。");

        var tipMid = ArcMidpointAroundCenter(cTip, ra, pTipFlank, pOdTan);
        var hasFlankLine = Hypot(pTipFlank.X - pRootFlank.X, pTipFlank.Y - pRootFlank.Y) > 1e-4;
        var odAngle = Math.Atan2(pOdTan.Y, pOdTan.X);
        var hasLand = phi - odAngle > 1e-4;

        var edges = new List<SketchEdge>(teeth * 8);
        for (var k = 0; k < teeth; k++)
        {
            var baseAng = k * step;
            var nextAng = (k + 1) * step;

            var pBotDown = Rotate(rRoot, -yFc, baseAng);
            var pBotUp = Rotate(rRoot, yFc, baseAng);
            var mRootUp = Rotate(mBot.X, mBot.Y, baseAng);
            var pRootUp = Rotate(pRootFlank.X, pRootFlank.Y, baseAng);
            var pTipUp = Rotate(pTipFlank.X, pTipFlank.Y, baseAng);
            var mTipUp = Rotate(tipMid.X, tipMid.Y, baseAng);
            var pOdUp = Rotate(pOdTan.X, pOdTan.Y, baseAng);

            var pOdDownNext = Rotate(pOdTan.X, -pOdTan.Y, nextAng);
            var mTipDownNext = Rotate(tipMid.X, -tipMid.Y, nextAng);
            var pTipDownNext = Rotate(pTipFlank.X, -pTipFlank.Y, nextAng);
            var pRootDownNext = Rotate(pRootFlank.X, -pRootFlank.Y, nextAng);
            var mRootDownNext = Rotate(mBot.X, -mBot.Y, nextAng);

            edges.Add(LineAt(pBotDown.X, pBotDown.Y));
            edges.Add(ArcAt(pBotUp.X, pBotUp.Y, mRootUp.X, mRootUp.Y));
            if (hasFlankLine)
                edges.Add(LineAt(pRootUp.X, pRootUp.Y));
            edges.Add(ArcAt(pTipUp.X, pTipUp.Y, mTipUp.X, mTipUp.Y));
            if (hasLand)
            {
                var landMid = Rotate(rOut, 0, baseAng + phi);
                edges.Add(ArcAt(pOdUp.X, pOdUp.Y, landMid.X, landMid.Y));
            }
            edges.Add(ArcAt(pOdDownNext.X, pOdDownNext.Y, mTipDownNext.X, mTipDownNext.Y));
            if (hasFlankLine)
                edges.Add(LineAt(pTipDownNext.X, pTipDownNext.Y));
            edges.Add(ArcAt(pRootDownNext.X, pRootDownNext.Y, mRootDownNext.X, mRootDownNext.Y));
        }

        return edges.ToArray();
    }

    private static SketchEdge[] BuildHtdOutline(int teeth, double step, double phi,
        double rOut, double rRoot, ProfileSpec p)
    {
        var beta = p.PulleyGrooveHalfAngleDeg * Math.PI / 180.0;
        var (sinB, cosB) = Math.SinCos(beta);
        var rootR = p.PulleyRootRadiusMm;

        // 槽底全圆弧中心在 (rRoot + rootR, 0)，切点在 (-sinB, ±cosB) 方向
        var pBotTan = (X: rRoot + rootR * (1.0 - sinB), Y: rootR * cosB);
        var virtualOffset = pBotTan.Y - (pBotTan.X - rRoot) * Math.Tan(beta);

        var ra = p.PulleyTipRadiusMm;
        (double X, double Y) cTip = default;
        (double X, double Y) pTipFlank = default;
        (double X, double Y) pOdTan = default;
        var tipFound = false;
        for (var attempt = 0; attempt < 8; attempt++)
        {
            if (TrySolveFlankOuterFillet(rRoot, virtualOffset, beta, rOut, ra, pBotTan, phi - 2e-4,
                out cTip, out pTipFlank, out pOdTan))
            {
                tipFound = true;
                break;
            }
            ra *= 0.65;
        }
        if (!tipFound)
            throw new InvalidOperationException($"{p.Designation} z={teeth} 无法解析有效圆弧齿槽过渡。");

        var tipMid = ArcMidpointAroundCenter(cTip, ra, pTipFlank, pOdTan);
        var hasFlankLine = Hypot(pTipFlank.X - pBotTan.X, pTipFlank.Y - pBotTan.Y) > 1e-4;
        var odAngle = Math.Atan2(pOdTan.Y, pOdTan.X);
        var hasLand = phi - odAngle > 1e-4;

        var edges = new List<SketchEdge>(teeth * 6);
        for (var k = 0; k < teeth; k++)
        {
            var baseAng = k * step;
            var nextAng = (k + 1) * step;

            var pBotDown = Rotate(pBotTan.X, -pBotTan.Y, baseAng);
            var mRoot = Rotate(rRoot, 0, baseAng);
            var pBotUp = Rotate(pBotTan.X, pBotTan.Y, baseAng);
            var pTipUp = Rotate(pTipFlank.X, pTipFlank.Y, baseAng);
            var mTipUp = Rotate(tipMid.X, tipMid.Y, baseAng);
            var pOdUp = Rotate(pOdTan.X, pOdTan.Y, baseAng);

            var pOdDownNext = Rotate(pOdTan.X, -pOdTan.Y, nextAng);
            var mTipDownNext = Rotate(tipMid.X, -tipMid.Y, nextAng);
            var pTipDownNext = Rotate(pTipFlank.X, -pTipFlank.Y, nextAng);

            edges.Add(ArcAt(pBotDown.X, pBotDown.Y, mRoot.X, mRoot.Y));
            if (hasFlankLine)
                edges.Add(LineAt(pBotUp.X, pBotUp.Y));
            edges.Add(ArcAt(pTipUp.X, pTipUp.Y, mTipUp.X, mTipUp.Y));
            if (hasLand)
            {
                var landMid = Rotate(rOut, 0, baseAng + phi);
                edges.Add(ArcAt(pOdUp.X, pOdUp.Y, landMid.X, landMid.Y));
            }
            edges.Add(ArcAt(pOdDownNext.X, pOdDownNext.Y, mTipDownNext.X, mTipDownNext.Y));
            if (hasFlankLine)
                edges.Add(LineAt(pTipDownNext.X, pTipDownNext.Y));
        }

        return edges.ToArray();
    }

    private static bool TrySolveFlankOuterFillet(double rRoot, double halfBottomAtRoot, double beta,
        double rOut, double ra, (double X, double Y) rootFlankTan, double maxPolarAngle,
        out (double X, double Y) center, out (double X, double Y) flankTan, out (double X, double Y) odTan)
    {
        center = default;
        flankTan = default;
        odTan = default;
        if (ra <= 0.02 || ra >= rOut - rRoot)
            return false;

        var (sinB, cosB) = Math.SinCos(beta);
        var ox = rRoot - ra * sinB;
        var oy = halfBottomAtRoot + ra * cosB;
        var targetR = rOut - ra;
        var bCoef = 2.0 * (ox * cosB + oy * sinB);
        var cCoef = ox * ox + oy * oy - targetR * targetR;
        var disc = bCoef * bCoef - 4.0 * cCoef;
        if (disc < 0)
            return false;

        var t = (-bCoef + Math.Sqrt(disc)) / 2.0;
        var cx = ox + t * cosB;
        var cy = oy + t * sinB;
        var fx = cx + ra * sinB;
        var fy = cy - ra * cosB;

        if ((fx - rootFlankTan.X) * cosB + (fy - rootFlankTan.Y) * sinB <= 0.01)
            return false;

        var scale = rOut / targetR;
        var tx = cx * scale;
        var ty = cy * scale;
        if (Math.Atan2(ty, tx) >= maxPolarAngle)
            return false;

        center = (cx, cy);
        flankTan = (fx, fy);
        odTan = (tx, ty);
        return true;
    }

    private static (double X, double Y) ArcMidpointAroundCenter((double X, double Y) center, double radius,
        (double X, double Y) a, (double X, double Y) b)
    {
        var ux = a.X - center.X;
        var uy = a.Y - center.Y;
        var vx = b.X - center.X;
        var vy = b.Y - center.Y;
        var mx = ux + vx;
        var my = uy + vy;
        var len = Hypot(mx, my);
        if (len < 1e-9)
        {
            mx = -uy;
            my = ux;
            len = Hypot(mx, my);
        }
        return (center.X + radius * mx / len, center.Y + radius * my / len);
    }

    private static Shape BuildEllipticalSpoke(Geometry geometry, double majorAxialMm, double minorTangentialMm, double radialLengthMm)
    {
        var a = majorAxialMm / 2.0;
        var b = minorTangentialMm / 2.0;
        var diagX = a * Math.Sqrt(0.5);
        var diagY = b * Math.Sqrt(0.5);
        SketchEdge[] loop =
        [
            ArcAt(a, 0, diagX, diagY),
            ArcAt(0, b, -diagX, diagY),
            ArcAt(-a, 0, -diagX, -diagY),
            ArcAt(0, -b, diagX, -diagY),
        ];
        return geometry.RingPlate([loop], radialLengthMm);
    }

    private static Shape AttachSpokes(Geometry geometry, Shape target, Shape protoSpoke, int count,
        double startRadius, double midZ)
    {
        var angleOffset = count > 0 ? Math.PI / count : 0.0;
        for (var i = 0; i < count; i++)
        {
            var angle = i * Math.Tau / count + angleOffset;
            var spoke = geometry.Reorient(protoSpoke, 0, 1, 0, Math.PI / 2.0);
            spoke = geometry.Reorient(spoke, 0, 0, 1, angle,
                x: startRadius * Math.Cos(angle), y: startRadius * Math.Sin(angle), z: midZ);
            target = geometry.Fuse(target, spoke);
        }
        return target;
    }

    private static (double X, double Y) Rotate(double x, double y, double angle)
    {
        var (sin, cos) = Math.SinCos(angle);
        return (x * cos - y * sin, x * sin + y * cos);
    }

    private static double Hypot(double x, double y) => Math.Sqrt(x * x + y * y);
    private static double Round2(double value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
    private static double Round4(double value) => Math.Round(value, 4, MidpointRounding.AwayFromZero);
    private static double RoundHalf(double value) => Math.Round(value * 2.0, MidpointRounding.AwayFromZero) / 2.0;
}
