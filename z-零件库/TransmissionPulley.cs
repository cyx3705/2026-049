using System.Globalization;
using static Compago.SketchEdge;
using static Compago.TransmissionSprocket;

namespace Compago;

/// <summary>
/// 依据国家标准构建非同步带类带轮：
/// 普通 V 带轮（GB/T 13575.1：Y/Z/A/B/C/D/E）、窄 V 带轮（GB/T 13575.1：SPZ/SPA/SPB/SPC）、
/// 多楔带轮（GB/T 16588 / ISO 9982：PH/PJ/PK/PL/PM）、平带轮（GB/T 11358：FLAT）及
/// 工业圆带 U 型槽带轮（R3–R12），含 GB/T 13575.1 槽顶/槽底圆角与 GB/T 6403.4 轮缘/轮毂/轴孔倒角。
/// </summary>
internal static class TransmissionPulley
{
    internal const string DefaultStructure = "auto";
    internal const string DefaultHubType = "c";
    internal const string DefaultCrowned = "auto";
    internal const double MaxDiameterMm = 2000.0;

    internal enum PulleyKind
    {
        ClassicalV,
        NarrowV,
        PolyV,
        Flat,
        Round,
    }

    internal sealed record SectionSpec(
        string Designation,
        PulleyKind Kind,
        string FamilyLabel,
        string Standard,
        double DatumWidthMm,
        double AboveDatumMm,
        double BelowDatumMm,
        double PitchSpacingMm,
        double EdgeDistanceMm,
        double MinDiameterMm,
        double GrooveAngleDeg,
        double TipRadiusMm,
        double BottomRadiusMm,
        double MinRimThicknessMm)
    {
        internal int MaxGrooves => Kind switch
        {
            PulleyKind.ClassicalV or PulleyKind.NarrowV => 12,
            PulleyKind.PolyV => 24,
            PulleyKind.Round => 8,
            _ => 1,
        };
    }

    internal sealed record PulleySpec(
        SectionSpec Section,
        double NominalDiameterMm,
        double OuterDiameterMm,
        double RootDiameterMm,
        double? GrooveAngleDeg,
        double GrooveTopRadiusMm,
        double GrooveBottomRadiusMm,
        double RimChamferMm,
        double? CrownHeightMm,
        bool IsCrowned,
        int Grooves,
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
        double BoreDiameterMm,
        double BoreChamferMm,
        KeywaySpec? Keyway)
    {
        internal string ProductName
        {
            get
            {
                var sizeToken = Section.Kind == PulleyKind.Flat
                    ? FormattableString.Invariant($"d{NominalDiameterMm:0.##}-B{RimWidthMm:0.##}")
                    : FormattableString.Invariant($"d{NominalDiameterMm:0.##}-g{Grooves}");
                return FormattableString.Invariant(
                    $"Pulley-{Section.Designation}-{sizeToken}-{Structure}-{HubType.ToUpperInvariant()}");
            }
        }
    }

    internal static readonly SectionSpec[] Catalog =
    [
        // 普通 V 带轮（GB/T 13575.1-2008 / ISO 4183，含槽顶倒圆 r2 与槽底圆角 r1）
        V("Y",   PulleyKind.ClassicalV, "普通 V 带轮", "GB/T 13575.1-2008", 5.3,  1.60,  4.7,  8.0,  6.0,  20, 5.0, 0.4, 0.3),
        V("Z",   PulleyKind.ClassicalV, "普通 V 带轮", "GB/T 13575.1-2008", 8.5,  2.00,  7.0, 12.0,  8.0,  50, 6.0, 0.5, 0.5),
        V("A",   PulleyKind.ClassicalV, "普通 V 带轮", "GB/T 13575.1-2008", 11.0, 2.75,  8.7, 15.0, 10.0,  75, 7.0, 1.0, 0.65),
        V("B",   PulleyKind.ClassicalV, "普通 V 带轮", "GB/T 13575.1-2008", 14.0, 3.50, 10.8, 19.0, 12.5, 125, 8.0, 1.5, 0.8),
        V("C",   PulleyKind.ClassicalV, "普通 V 带轮", "GB/T 13575.1-2008", 19.0, 4.80, 14.3, 25.5, 17.0, 200, 10.0, 2.0, 1.2),
        V("D",   PulleyKind.ClassicalV, "普通 V 带轮", "GB/T 13575.1-2008", 27.0, 8.10, 19.9, 37.0, 24.0, 355, 14.0, 2.0, 1.6),
        V("E",   PulleyKind.ClassicalV, "普通 V 带轮", "GB/T 13575.1-2008", 32.0, 9.60, 23.4, 44.5, 29.0, 500, 16.0, 2.5, 2.0),

        // 窄 V 带轮（GB/T 13575.1-2008 / ISO 4183 / DIN 2211）
        V("SPZ", PulleyKind.NarrowV,    "窄 V 带轮",   "GB/T 13575.1-2008",  8.5, 2.00,  9.0, 12.0,  8.0,  63, 6.0, 0.5, 0.5),
        V("SPA", PulleyKind.NarrowV,    "窄 V 带轮",   "GB/T 13575.1-2008", 11.0, 2.75, 11.0, 15.0, 10.0,  90, 7.0, 1.0, 0.65),
        V("SPB", PulleyKind.NarrowV,    "窄 V 带轮",   "GB/T 13575.1-2008", 14.0, 3.50, 14.0, 19.0, 12.5, 140, 8.0, 1.5, 0.8),
        V("SPC", PulleyKind.NarrowV,    "窄 V 带轮",   "GB/T 13575.1-2008", 19.0, 4.80, 19.0, 25.5, 17.0, 224, 10.0, 2.0, 1.2),

        // 多楔带轮（GB/T 16588-2009 / ISO 9982）
        PolyV("PH", 1.60, 1.3, 13,  0.15, 0.30, 3.0),
        PolyV("PJ", 2.34, 1.8, 20,  0.20, 0.40, 3.5),
        PolyV("PK", 3.56, 2.5, 45,  0.25, 0.50, 4.5),
        PolyV("PL", 4.70, 3.3, 75,  0.40, 0.40, 6.0),
        PolyV("PM", 9.40, 6.4, 180, 0.75, 0.75, 8.0),

        // 平带轮（GB/T 11358-1999 / ISO 22）
        new("FLAT", PulleyKind.Flat, "平带轮", "GB/T 11358-1999", 0, 0, 0, 0, 0, 20, 0, 0, 0, 4.0),

        // 工业圆带 U 型槽带轮（对应 φ3–φ12 mm 圆带）
        Round(3,  7.0,  5.0, 16, 3.5),
        Round(4,  8.5,  6.0, 20, 4.0),
        Round(5, 10.0,  7.0, 25, 4.5),
        Round(6, 11.5,  8.0, 30, 5.0),
        Round(8, 15.0, 10.5, 40, 6.0),
        Round(10, 18.0, 12.5, 50, 7.0),
        Round(12, 21.0, 15.0, 60, 8.0),
    ];

    internal static readonly string[] AllowedSections = Catalog.Select(item => item.Designation).ToArray();
    internal static readonly string[] AllowedStructures = ["auto", "solid", "web", "holed", "spoked"];
    internal static readonly string[] AllowedHubTypes = ["a", "b", "c"];
    internal static readonly string[] AllowedCrowned = ["auto", "true", "false"];

    // GB/T 11358-1999 平带轮推荐标准宽度系列（mm）
    private static readonly double[] FlatStandardWidthsMm =
    [
        20, 25, 32, 40, 50, 63, 71, 80, 90, 100, 112, 125, 140, 160, 180, 200, 224, 250, 280, 315, 355, 400, 450, 500, 560
    ];

    private static SectionSpec V(string designation, PulleyKind kind, string label, string standard,
        double bd, double ha, double hf, double e, double f, double minD, double minRim, double tipR, double bottomR) =>
        new(designation, kind, label, standard, bd, ha, hf, e, f, minD, 38, tipR, bottomR, minRim);

    private static SectionSpec PolyV(string designation, double e, double f, double minD, double rt, double rb, double minRim)
    {
        const double halfRad = 20.0 * Math.PI / 180.0;
        var grooveDepth = e / (2.0 * Math.Tan(halfRad)) - (rt + rb) * (1.0 / Math.Sin(halfRad) - 1.0);
        return new(designation, PulleyKind.PolyV, "多楔带轮", "GB/T 16588-2009", 0, 0, Round4(grooveDepth), e, f, minD,
            40.0, rt, rb, minRim);
    }

    private static SectionSpec Round(double beltDiameterMm, double e, double f, double minD, double minRim) =>
        new(FormattableString.Invariant($"R{beltDiameterMm:0}"), PulleyKind.Round, "圆带轮", "工业圆带 U 型槽",
            beltDiameterMm, Round4(0.35 * beltDiameterMm), Round4(0.52 * beltDiameterMm), e, f, minD, 30.0,
            Round2(Math.Min(1.5, Math.Max(0.4, 0.2 * beltDiameterMm))), Round4(0.52 * beltDiameterMm), minRim);

    internal static PulleySpec Resolve(string section, double diameterMm, int grooves = 1, double? widthMm = null,
        string structure = DefaultStructure, string crowned = DefaultCrowned, string hubType = DefaultHubType,
        double? boreMm = null, bool keyway = false)
    {
        var normalizedSection = section.Trim().ToUpperInvariant();
        var sec = Catalog.FirstOrDefault(item => item.Designation == normalizedSection)
            ?? throw new ArgumentException($"section 可选 {string.Join("、", AllowedSections)}。");

        if (!double.IsFinite(diameterMm) || diameterMm < sec.MinDiameterMm || diameterMm > MaxDiameterMm)
            throw new ArgumentException($"{sec.Designation} 的 diameter_mm 须在 {sec.MinDiameterMm:0.##}–{MaxDiameterMm:0.##} mm。");

        var normalizedStructure = structure.Trim().ToLowerInvariant();
        if (normalizedStructure is not ("auto" or "solid" or "web" or "holed" or "spoked"))
            throw new ArgumentException("structure 可选 auto、solid、web、holed 或 spoked。");

        var normalizedHub = hubType.Trim().ToLowerInvariant();
        if (normalizedHub is not ("a" or "b" or "c"))
            throw new ArgumentException("hub_type 可选 a（平齐型）、b（单侧凸台）或 c（双侧对称凸台）。");

        var normalizedCrown = crowned.Trim().ToLowerInvariant();
        if (normalizedCrown is not ("auto" or "true" or "false"))
            throw new ArgumentException("crowned 可选 auto、true 或 false。");

        double rimWidth;
        bool isCrowned = false;
        double? crownHeight = null;
        double? grooveAngle = null;
        double outerDiameter;
        double rootDiameter;
        double grooveTopRadius = 0;
        double grooveBottomRadius = 0;
        double shoulderAvailableMm;

        if (sec.Kind == PulleyKind.Flat)
        {
            if (grooves != 1)
                throw new ArgumentException("平带轮 (FLAT) 不使用多槽，grooves 必须为 1。");
            if (widthMm is { } requestedWidth)
            {
                if (!double.IsFinite(requestedWidth) || requestedWidth < 8.0 || requestedWidth > 600.0)
                    throw new ArgumentException("FLAT 平带轮的 width_mm 须在 8–600 mm。");
                rimWidth = Round2(requestedWidth);
            }
            else
            {
                rimWidth = PickFlatDefaultWidth(diameterMm);
            }

            isCrowned = normalizedCrown != "false";
            if (isCrowned)
            {
                crownHeight = FlatCrownHeight(diameterMm);
                outerDiameter = Round4(diameterMm);
                rootDiameter = Round4(diameterMm - 2.0 * crownHeight.Value);
            }
            else
            {
                outerDiameter = Round4(diameterMm);
                rootDiameter = Round4(diameterMm);
            }
            shoulderAvailableMm = 0.25 * rimWidth;
        }
        else
        {
            if (widthMm.HasValue)
                throw new ArgumentException($"width_mm 仅适用于平带轮 (FLAT)，{sec.Designation} 轮宽由槽型和 grooves 自动确定。");
            if (normalizedCrown == "true")
                throw new ArgumentException($"crowned=true 仅适用于平带轮 (FLAT)，{sec.Designation} 为有槽带轮。");
            if (grooves < 1 || grooves > sec.MaxGrooves)
                throw new ArgumentException($"{sec.Designation} 的 grooves 可选 1–{sec.MaxGrooves}。");

            rimWidth = Round2((grooves - 1) * sec.PitchSpacingMm + 2.0 * sec.EdgeDistanceMm);
            grooveAngle = sec.Kind switch
            {
                PulleyKind.ClassicalV or PulleyKind.NarrowV => VGrooveAngleDeg(sec.Designation, diameterMm),
                _ => sec.GrooveAngleDeg,
            };
            outerDiameter = Round4(diameterMm + 2.0 * sec.AboveDatumMm);
            rootDiameter = Round4(diameterMm - 2.0 * sec.BelowDatumMm);

            if (sec.Kind is PulleyKind.ClassicalV or PulleyKind.NarrowV)
            {
                var beta = (grooveAngle.Value / 2.0) * Math.PI / 180.0;
                var tanB = Math.Tan(beta);
                var kTan = Math.Tan(Math.PI / 4.0 - beta / 2.0);
                var wTop = sec.DatumWidthMm / 2.0 + sec.AboveDatumMm * tanB;
                var wBot = sec.DatumWidthMm / 2.0 - sec.BelowDatumMm * tanB;
                var maxT2 = Math.Min((sec.PitchSpacingMm - 2.0 * wTop) * 0.42, (sec.EdgeDistanceMm - wTop) * 0.45);
                var t2 = Math.Min(sec.TipRadiusMm * kTan, maxT2);
                grooveTopRadius = Round2(t2 / kTan);
                var t1 = Math.Min(sec.BottomRadiusMm * kTan, wBot * 0.45);
                grooveBottomRadius = Round2(t1 / kTan);
                shoulderAvailableMm = Math.Max(0, sec.EdgeDistanceMm - wTop - grooveTopRadius * kTan);
            }
            else if (sec.Kind == PulleyKind.PolyV)
            {
                grooveTopRadius = sec.TipRadiusMm;
                grooveBottomRadius = sec.BottomRadiusMm;
                shoulderAvailableMm = Math.Max(0, sec.EdgeDistanceMm - sec.PitchSpacingMm / 2.0);
            }
            else
            {
                const double gamma = 15.0 * Math.PI / 180.0;
                var kTan = Math.Tan(Math.PI / 4.0 - gamma / 2.0);
                var ru = sec.BelowDatumMm;
                var wTop = ru * Math.Cos(gamma) + (sec.AboveDatumMm + ru * Math.Sin(gamma)) * Math.Tan(gamma);
                var maxT2 = Math.Min((sec.PitchSpacingMm - 2.0 * wTop) * 0.42, (sec.EdgeDistanceMm - wTop) * 0.45);
                var t2 = Math.Min(sec.TipRadiusMm * kTan, maxT2);
                grooveTopRadius = Round2(t2 / kTan);
                grooveBottomRadius = ru;
                shoulderAvailableMm = Math.Max(0, sec.EdgeDistanceMm - wTop - grooveTopRadius * kTan);
            }
        }

        var grooveDepth = (outerDiameter - rootDiameter) / 2.0;
        var minWall = Math.Max(1.5, Math.Min(4.0, 0.08 * rootDiameter));
        var rimInnerMinThickness = Math.Max(2.0, Math.Min(sec.MinRimThicknessMm, 0.25 * rootDiameter));

        double bore;
        if (boreMm is { } requestedBore)
        {
            if (!double.IsFinite(requestedBore) || requestedBore <= 0)
                throw new ArgumentException("bore_mm 必须是有限正数。");
            bore = requestedBore;
        }
        else
        {
            var autoBoundary = Math.Max(4.0, rootDiameter - 2.0 * rimInnerMinThickness);
            bore = PickPreferredBore(Math.Min(0.45 * autoBoundary, Math.Max(4.0, 0.28 * diameterMm)));
        }

        var keywaySpec = ResolveKeyway(bore, keyway);
        var requiredBoreRadius = bore / 2.0 + (keywaySpec?.HubDepthMm ?? 0) + minWall;
        var maxAllowedBore = rootDiameter - 2.0 * ((keywaySpec?.HubDepthMm ?? 0) + minWall);
        if (2.0 * requiredBoreRadius > rootDiameter - 1e-6)
        {
            var hint = maxAllowedBore >= 3.0
                ? $"当前最大允许 bore_mm 约为 {Math.Floor(maxAllowedBore * 10) / 10:0.#} mm。"
                : "当前直径与槽底空间不足以开设所选轴孔或键槽。";
            throw new ArgumentException($"bore_mm={bore:0.##} 超出带轮轮缘最小壁厚限制。{hint}");
        }

        var rimThickness = Round2(Math.Max(rimInnerMinThickness, Math.Max(0.45 * grooveDepth + 2.0, 0.025 * diameterMm + 2.5)));
        var rawRimInnerDia = Round2(rootDiameter - 2.0 * rimThickness);

        var targetHubDia = Round2(Math.Max(2.0 * requiredBoreRadius + 1.2, 1.7 * bore));
        var radialSpanCandidate = (rawRimInnerDia - targetHubDia) / 2.0;

        string chosenStructure;
        if (normalizedStructure == "auto")
        {
            if (rimWidth < 6.0 || radialSpanCandidate < 10.0 || diameterMm <= 2.5 * bore + 16.0)
                chosenStructure = "solid";
            else if (radialSpanCandidate < 20.0 || diameterMm < 160.0)
                chosenStructure = "web";
            else if (diameterMm <= 315.0)
                chosenStructure = "holed";
            else
                chosenStructure = "spoked";
        }
        else
        {
            chosenStructure = normalizedStructure;
            if (chosenStructure != "solid" && rimWidth < 6.0)
                throw new ArgumentException($"当前轮宽 {rimWidth:0.##} mm 小于 6 mm，请选用 solid 实心结构。");
            if (chosenStructure == "web" && radialSpanCandidate < 6.0)
                throw new ArgumentException("当前径向环宽不足以形成腹板凹槽，请增大带轮直径或选用 solid。");
            if (chosenStructure == "holed" && radialSpanCandidate < 14.0)
                throw new ArgumentException("当前径向环宽不足以在腹板上布置减重孔，请增大带轮直径或选用 web/solid。");
            if (chosenStructure == "spoked" && radialSpanCandidate < 18.0)
                throw new ArgumentException("当前径向环宽不足以布置轮辐，请增大带轮直径或选用 holed/web。");
        }

        double hubDiameter;
        double rimInnerDiameter;
        if (chosenStructure == "solid")
        {
            rimInnerDiameter = rawRimInnerDia;
            hubDiameter = normalizedHub == "a"
                ? rootDiameter
                : Round2(Math.Min(rootDiameter - 1.2, targetHubDia));
        }
        else
        {
            rimInnerDiameter = rawRimInnerDia;
            hubDiameter = targetHubDia;
        }

        var rimChamferLimitR = chosenStructure == "solid"
            ? (rootDiameter - bore) / 2.0 * 0.35
            : Math.Max(rimThickness, (rootDiameter - rimInnerDiameter) / 2.0) * 0.35;
        var rimChamfer = ClampChamfer(
            StandardChamferMm(outerDiameter),
            Math.Min(rimChamferLimitR, 2.0),
            Math.Min(shoulderAvailableMm * 0.55, 0.25 * rimWidth));
        if (sec.Kind == PulleyKind.Flat && isCrowned)
            rimChamfer = Math.Min(rimChamfer, Math.Round(rimThickness * 0.35, 1, MidpointRounding.AwayFromZero));

        var webThickness = chosenStructure is "web" or "holed"
            ? Round2(Math.Min(rimWidth - 2.0, Math.Max(3.5, Math.Min(0.45 * rimWidth, 0.25 * rimWidth + 2.0))))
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
            featureCount = diameterMm >= 220.0 ? 6 : 4;
            var pitchRadius = (hubDiameter + rimInnerDiameter) / 4.0;
            holePitchDiameter = Round2(2.0 * pitchRadius);
            var maxCircumferentialHole = 0.45 * (Math.Tau * pitchRadius / featureCount);
            featureSize = RoundHalf(Math.Min(0.55 * radialWebSpan, maxCircumferentialHole));
            if (featureSize < 6.0)
                throw new ArgumentException("当前孔径过小，不足以开设工艺减重孔，请增大带轮直径或改用 web。");
            holeChamfer = ClampChamfer(StandardChamferMm(featureSize), 0.12 * featureSize, 0.22 * webThickness);
        }
        else if (chosenStructure == "spoked")
        {
            featureCount = diameterMm >= 450.0 ? 8 : (diameterMm >= 300.0 ? 6 : 4);
            var maxAxial = Math.Max(4.0, 0.85 * rimWidth);
            var majorAxial = Round2(Math.Min(maxAxial, Math.Max(10.0, 0.68 * rimWidth)));
            var minorTangential = Round2(Math.Min(majorAxial * 0.85,
                Math.Min(0.55 * radialWebSpan,
                Math.Min(0.65 * Math.PI * hubDiameter / featureCount, Math.Max(6.0, 0.035 * diameterMm + 5.0)))));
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
            var ext = RoundHalf(Math.Max(4.0, Math.Max(0.35 * rimWidth, 0.50 * bore)));
            overallLength = Round2(rimWidth + ext);
            rimStartZ = 0.0;
        }
        else
        {
            var side = RoundHalf(Math.Max(3.0, Math.Max(0.22 * rimWidth, 0.30 * bore)));
            overallLength = Round2(rimWidth + 2.0 * side);
            rimStartZ = side;
        }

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
                ? rimWidth * 0.20
                : (recessDepth - webFillet) * 0.40;
            var c = ClampChamfer(nominalHubC, radialHubLimit * 0.50, Math.Max(0, spanLimit));
            hubChamfer = c;
            bottomHubChamfer = c;
        }

        return new(sec, Round4(diameterMm), outerDiameter, rootDiameter, grooveAngle,
            grooveTopRadius, grooveBottomRadius, rimChamfer, crownHeight, isCrowned,
            grooves, rimWidth, rimInnerDiameter, webThickness, webFillet,
            chosenStructure, featureCount, featureSize, featureSecondary, holePitchDiameter, holeChamfer,
            normalizedHub, hubDiameter, hubChamfer, bottomHubChamfer,
            overallLength, rimStartZ, Round4(bore), boreChamfer, keywaySpec);
    }

    internal static Shape Build(Geometry geometry, PulleySpec spec)
    {
        var boreRadius = spec.BoreDiameterMm / 2.0;
        var boreC = spec.BoreChamferMm;
        var hubRadius = spec.HubDiameterMm / 2.0;
        var hubC = spec.HubChamferMm;
        var bottomHubC = spec.BottomHubChamferMm;
        var rimInnerRadius = spec.RimInnerDiameterMm / 2.0;
        var rimStart = spec.RimStartZMm;
        var rimEnd = rimStart + spec.RimWidthMm;
        var totalLen = spec.OverallLengthMm;

        Shape body;
        if (spec.Structure == "spoked")
        {
            var rimContour = new List<SketchEdge>();
            rimContour.Add(LineAt(rimInnerRadius, rimStart));
            AppendOuterProfile(rimContour, spec);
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
            body = geometry.Fuse(rimShape, hubShape);

            var innerOverlap = Math.Min(2.0, (hubRadius - boreRadius) * 0.45);
            var outerOverlap = Math.Min(2.0, (spec.RootDiameterMm / 2.0 - rimInnerRadius) * 0.45);
            var spokeStartR = hubRadius - innerOverlap;
            var spokeLength = (rimInnerRadius + outerOverlap) - spokeStartR;
            var protoSpoke = BuildEllipticalSpoke(geometry, spec.FeatureSizeMm, spec.FeatureSecondarySizeMm, spokeLength);
            body = AttachSpokes(geometry, body, protoSpoke, spec.FeatureCount, spokeStartR, (rimStart + rimEnd) / 2.0);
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

                AppendOuterProfile(contour, spec);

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

                AppendOuterProfile(contour, spec);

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

            body = geometry.RevolveMeridian(0, contour.ToArray());

            if (spec.Structure == "holed" && spec.HolePitchDiameterMm is { } holePitchDia)
            {
                var webMid = (rimStart + rimEnd) / 2.0;
                var webStart = webMid - spec.WebThicknessMm / 2.0;
                var pitchRadius = holePitchDia / 2.0;
                for (var k = 0; k < spec.FeatureCount; k++)
                {
                    var angle = k * Math.Tau / spec.FeatureCount;
                    body = CutChamferedHole(geometry, body, spec.FeatureSizeMm, webStart, spec.WebThicknessMm,
                        spec.HoleChamferMm, spec.HoleChamferMm,
                        pitchRadius * Math.Cos(angle), pitchRadius * Math.Sin(angle));
                }
            }
        }

        if (spec.Keyway is { } keyway)
        {
            var topY = boreRadius + keyway.HubDepthMm;
            var keywayTool = geometry.Box(-keyway.WidthMm / 2.0, 0, -1.0, keyway.WidthMm, topY, totalLen + 2.0);
            body = geometry.Cut(body, keywayTool);
        }

        return geometry.UnifyFaces(body);
    }

    private static Shape AttachSpokes(Geometry geometry, Shape baseShape, Shape protoSpoke,
        int count, double startRadius, double centerZ)
    {
        var alignedAlongX = geometry.Reorient(protoSpoke, 0, 1, 0, Math.PI / 2.0, x: startRadius, z: centerZ);
        var result = baseShape;
        for (var k = 0; k < count; k++)
        {
            var placed = k == 0
                ? alignedAlongX
                : geometry.Reorient(alignedAlongX, 0, 0, 1, k * Math.Tau / count);
            result = geometry.Fuse(result, placed);
        }
        return result;
    }

    private static Shape BuildEllipticalSpoke(Geometry geometry, double axialMajorMm, double tangentialMinorMm, double lengthMm)
    {
        var rx = axialMajorMm / 2.0;
        var ry = tangentialMinorMm / 2.0;
        var d45 = Math.Sqrt(0.5);
        var sketch = new SectionSketch()
            .BeginLoop(rx, 0)
            .ArcTo(rx * d45, ry * d45, 0, ry)
            .ArcTo(-rx * d45, ry * d45, -rx, 0)
            .ArcTo(-rx * d45, -ry * d45, 0, -ry)
            .ArcTo(rx * d45, -ry * d45, rx, 0);
        sketch.CloseLoop();
        return sketch.Extrude(geometry, lengthMm);
    }

    private static void AppendOuterProfile(List<SketchEdge> contour, PulleySpec spec)
    {
        var sec = spec.Section;
        var rimStart = spec.RimStartZMm;
        var rimEnd = rimStart + spec.RimWidthMm;
        var outerR = spec.OuterDiameterMm / 2.0;
        var rootR = spec.RootDiameterMm / 2.0;
        var rimC = spec.RimChamferMm;

        switch (sec.Kind)
        {
            case PulleyKind.Flat:
                if (spec.IsCrowned && spec.CrownHeightMm is { } h)
                {
                    var edgeR = outerR - h;
                    var w = 0.35 * spec.RimWidthMm - rimC;
                    var rc = (w * w + h * h) / (2.0 * h);
                    var arcCenterR = outerR - rc;
                    var thetaSpan = Math.Asin(w / rc);
                    var midPhi = thetaSpan / 2.0;
                    var midR = arcCenterR + rc * Math.Cos(midPhi);
                    var midZLeft = (rimStart + rimC + w) - rc * Math.Sin(midPhi);
                    var midZRight = (rimEnd - rimC - w) + rc * Math.Sin(midPhi);

                    if (rimC > 0)
                        contour.Add(LineAt(edgeR - rimC, rimStart));
                    contour.Add(ArcAt(edgeR, rimStart + rimC, midR, midZLeft));
                    contour.Add(LineAt(outerR, rimStart + rimC + w));
                    contour.Add(ArcAt(outerR, rimEnd - rimC - w, midR, midZRight));
                    contour.Add(LineAt(edgeR, rimEnd - rimC));
                    if (rimC > 0)
                        contour.Add(LineAt(edgeR - rimC, rimEnd));
                }
                else
                {
                    AppendFlatRimEnd(contour, outerR, rimStart, rimC, isStart: true);
                    AppendFlatRimEnd(contour, outerR, rimEnd, rimC, isStart: false);
                }
                break;

            case PulleyKind.ClassicalV or PulleyKind.NarrowV:
            {
                var beta = (spec.GrooveAngleDeg!.Value / 2.0) * Math.PI / 180.0;
                var sinB = Math.Sin(beta);
                var tanB = Math.Tan(beta);
                var phi = Math.PI / 2.0 - beta;
                var halfPhi = phi / 2.0;
                var (sinHalf, cosHalf) = Math.SinCos(halfPhi);
                var kTan = Math.Tan(Math.PI / 4.0 - beta / 2.0);

                var wTop = sec.DatumWidthMm / 2.0 + sec.AboveDatumMm * tanB;
                var wBot = sec.DatumWidthMm / 2.0 - sec.BelowDatumMm * tanB;
                var r2 = spec.GrooveTopRadiusMm;
                var r1 = spec.GrooveBottomRadiusMm;
                var t2 = r2 * kTan;
                var t1 = r1 * kTan;

                AppendFlatRimEnd(contour, outerR, rimStart, rimC, isStart: true);
                for (var i = 0; i < spec.Grooves; i++)
                {
                    var zc = rimStart + sec.EdgeDistanceMm + i * sec.PitchSpacingMm;
                    var zTopLeft = zc - wTop - t2;
                    var zTopRight = zc + wTop + t2;

                    if (r2 > 0)
                    {
                        contour.Add(ArcAt(outerR, zTopLeft, outerR - r2 + r2 * cosHalf, zTopLeft + r2 * sinHalf));
                        contour.Add(LineAt(outerR - r2 * (1.0 - sinB), zc - wTop + t2 * sinB));
                    }
                    else
                    {
                        contour.Add(LineAt(outerR, zTopLeft));
                    }

                    if (r1 > 0)
                    {
                        contour.Add(ArcAt(rootR + r1 * (1.0 - sinB), zc - wBot - t1 * sinB,
                            rootR + r1 - r1 * cosHalf, (zc - wBot + t1) - r1 * sinHalf));
                        contour.Add(LineAt(rootR, zc - wBot + t1));
                        contour.Add(ArcAt(rootR, zc + wBot - t1,
                            rootR + r1 - r1 * cosHalf, (zc + wBot - t1) + r1 * sinHalf));
                        contour.Add(LineAt(rootR + r1 * (1.0 - sinB), zc + wBot + t1 * sinB));
                    }
                    else
                    {
                        contour.Add(LineAt(rootR, zc - wBot));
                        contour.Add(LineAt(rootR, zc + wBot));
                    }

                    if (r2 > 0)
                    {
                        contour.Add(ArcAt(outerR - r2 * (1.0 - sinB), zc + wTop - t2 * sinB,
                            outerR - r2 + r2 * cosHalf, zTopRight - r2 * sinHalf));
                    }
                    contour.Add(LineAt(outerR, zTopRight));
                }
                AppendFlatRimEnd(contour, outerR, rimEnd, rimC, isStart: false);
                break;
            }

            case PulleyKind.PolyV:
            {
                const double beta = 20.0 * Math.PI / 180.0;
                var sinB = Math.Sin(beta);
                var cosB = Math.Cos(beta);
                var rt = sec.TipRadiusMm;
                var rb = sec.BottomRadiusMm;
                var rCrestCenter = outerR - rt;
                var rRootCenter = rootR + rb;
                var halfTheta = (Math.PI / 2.0 - beta) / 2.0;

                var rTipTan = rCrestCenter + rt * sinB;
                var zTipDelta = rt * cosB;
                var rBotTan = rRootCenter - rb * sinB;
                var zBotDelta = rb * cosB;
                var rMidCrest = rCrestCenter + rt * Math.Cos(halfTheta);
                var zMidCrestDelta = rt * Math.Sin(halfTheta);

                AppendFlatRimEnd(contour, outerR, rimStart, rimC, isStart: true);
                for (var i = 0; i < spec.Grooves; i++)
                {
                    var zc = rimStart + sec.EdgeDistanceMm + i * sec.PitchSpacingMm;
                    var zLeftCrest = zc - sec.PitchSpacingMm / 2.0;
                    var zRightCrest = zc + sec.PitchSpacingMm / 2.0;

                    contour.Add(ArcAt(outerR, zLeftCrest, rMidCrest, zLeftCrest + zMidCrestDelta));
                    contour.Add(LineAt(rTipTan, zLeftCrest + zTipDelta));
                    contour.Add(ArcAt(rBotTan, zc - zBotDelta, rootR, zc));
                    contour.Add(LineAt(rBotTan, zc + zBotDelta));
                    contour.Add(ArcAt(rTipTan, zRightCrest - zTipDelta, rMidCrest, zRightCrest - zMidCrestDelta));
                }
                var lastRightCrest = rimStart + sec.EdgeDistanceMm + (spec.Grooves - 1) * sec.PitchSpacingMm + sec.PitchSpacingMm / 2.0;
                contour.Add(LineAt(outerR, lastRightCrest));
                AppendFlatRimEnd(contour, outerR, rimEnd, rimC, isStart: false);
                break;
            }

            case PulleyKind.Round:
            {
                const double gamma = 15.0 * Math.PI / 180.0;
                var rCenter = spec.NominalDiameterMm / 2.0;
                var ru = sec.BelowDatumMm;
                var sinG = Math.Sin(gamma);
                var cosG = Math.Cos(gamma);
                var tanG = Math.Tan(gamma);
                var phi = Math.PI / 2.0 - gamma;
                var halfPhi = phi / 2.0;
                var (sinHalf, cosHalf) = Math.SinCos(halfPhi);
                var kTan = Math.Tan(Math.PI / 4.0 - gamma / 2.0);
                var r2 = spec.GrooveTopRadiusMm;
                var t2 = r2 * kTan;

                var rTan = rCenter - ru * sinG;
                var zTan = ru * cosG;
                var wTop = zTan + (outerR - rTan) * tanG;

                AppendFlatRimEnd(contour, outerR, rimStart, rimC, isStart: true);
                for (var i = 0; i < spec.Grooves; i++)
                {
                    var zc = rimStart + sec.EdgeDistanceMm + i * sec.PitchSpacingMm;
                    var zTopLeft = zc - wTop - t2;
                    var zTopRight = zc + wTop + t2;

                    if (r2 > 0)
                    {
                        contour.Add(ArcAt(outerR, zTopLeft, outerR - r2 + r2 * cosHalf, zTopLeft + r2 * sinHalf));
                        contour.Add(LineAt(outerR - r2 * (1.0 - sinG), zc - wTop + t2 * sinG));
                    }
                    else
                    {
                        contour.Add(LineAt(outerR, zTopLeft));
                    }
                    contour.Add(ArcAt(rTan, zc - zTan, rootR, zc));
                    contour.Add(LineAt(rTan, zc + zTan));
                    if (r2 > 0)
                    {
                        contour.Add(ArcAt(outerR - r2 * (1.0 - sinG), zc + wTop - t2 * sinG,
                            outerR - r2 + r2 * cosHalf, zTopRight - r2 * sinHalf));
                    }
                    contour.Add(LineAt(outerR, zTopRight));
                }
                AppendFlatRimEnd(contour, outerR, rimEnd, rimC, isStart: false);
                break;
            }
        }
    }

    private static void AppendFlatRimEnd(List<SketchEdge> contour, double outerR, double zEnd, double rimC, bool isStart)
    {
        if (rimC > 0)
        {
            if (isStart)
            {
                contour.Add(LineAt(outerR - rimC, zEnd));
                contour.Add(LineAt(outerR, zEnd + rimC));
            }
            else
            {
                contour.Add(LineAt(outerR, zEnd - rimC));
                contour.Add(LineAt(outerR - rimC, zEnd));
            }
        }
        else
        {
            contour.Add(LineAt(outerR, zEnd));
        }
    }

    private static double VGrooveAngleDeg(string designation, double datumDiameterMm) => designation switch
    {
        "Y" => datumDiameterMm <= 60.0 ? 32.0 : (datumDiameterMm <= 80.0 ? 34.0 : 36.0),
        "Z" or "SPZ" => datumDiameterMm <= 80.0 ? 34.0 : 38.0,
        "A" or "SPA" => datumDiameterMm <= 118.0 ? 34.0 : 38.0,
        "B" or "SPB" => datumDiameterMm <= 190.0 ? 34.0 : 38.0,
        "C" or "SPC" => datumDiameterMm <= 315.0 ? 34.0 : 38.0,
        "D" => datumDiameterMm <= 475.0 ? 36.0 : 38.0,
        "E" => datumDiameterMm <= 600.0 ? 36.0 : 38.0,
        _ => 38.0,
    };

    private static double FlatCrownHeight(double diameterMm) => diameterMm switch
    {
        <= 112.0 => 0.3,
        <= 140.0 => 0.4,
        <= 180.0 => 0.5,
        <= 224.0 => 0.6,
        <= 280.0 => 0.8,
        <= 355.0 => 1.0,
        <= 500.0 => 1.2,
        _ => 1.6,
    };

    private static double PickFlatDefaultWidth(double diameterMm)
    {
        var target = Math.Clamp(0.35 * diameterMm, 25.0, 200.0);
        return FlatStandardWidthsMm.MinBy(w => Math.Abs(w - target));
    }

    private static double Round2(double value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
    private static double Round4(double value) => Math.Round(value, 4, MidpointRounding.AwayFromZero);
    private static double RoundHalf(double value) => Math.Round(value * 2.0, MidpointRounding.AwayFromZero) / 2.0;
}
