namespace Compago;

internal static class BearingSpecs
{
    internal const string DeepGrooveBall = "deep_groove_ball";
    internal const string AngularContactBall = "angular_contact_ball";
    internal const string CylindricalRoller = "cylindrical_roller";
    internal const string TaperedRoller = "tapered_roller";
    internal const string ThrustBall = "thrust_ball";
    internal const string NeedleRoller = "needle_roller";
    internal const string NeedleRollerRna = "needle_roller_rna";
    internal const string NeedleRollerHk = "needle_roller_hk";
    internal const string NeedleRollerK = "needle_roller_k";
    internal const string SelfAligningBall = "self_aligning_ball";
    internal const string SphericalRoller = "spherical_roller";
    internal const string DoubleRowAngularContactBall = "double_row_angular_contact_ball";
    internal const string ThrustCylindricalRoller = "thrust_cylindrical_roller";
    internal const string ThrustNeedleRoller = "thrust_needle_roller";
    internal const string ThrustSphericalRoller = "thrust_spherical_roller";
    internal const string DoubleRowDeepGrooveBall = "double_row_deep_groove_ball";
    internal const string CylindricalRollerNn = "cylindrical_roller_nn";
    internal const string CylindricalRollerNnu = "cylindrical_roller_nnu";
    internal const string FlangedMiniatureBall = "flanged_miniature_ball";
    internal const string InstrumentPrecisionBall = "instrument_precision_ball";
    internal const string InstrumentPrecisionRoller = "instrument_precision_roller";
    internal const string MagnetoE = "magneto_e";
    internal const string MagnetoEn = "magneto_en";
    private const string NskEngineering = "https://www.nsk.com/engineering/";
    private const string IsoInstrument = "https://www.iso.org/standard/43723.html";
    private const string NskMagnetoTable = "https://www.nsk.com/content/dam/nsk/common/catalogs/ctrgPdf/bearings/e1103c_partc.pdf#page=26";
    private const string NtnPrecisionCatalog = "https://www.ntn-snr.com/sites/default/files/2023-04/2260E-all.pdf#page=139";
    private const string SkfAxkCatalog = "https://cdn.skfmediahub.skf.com/api/public/"
        + "09468794f5d8f85a/pdf_preview_medium/09468794f5d8f85a_pdf_preview_medium.pdf#page=912";
    private const string SkfThrustSpherical = "https://cdn.skfmediahub.skf.com/api/public/"
        + "0901d196807026e8/pdf_preview_medium/0901d196807026e8_pdf_preview_medium.pdf#page=127";
    private const string SkfRollingCatalog = "https://cdn.skfmediahub.skf.com/api/public/"
        + "0901d196802809de/pdf_preview_medium/0901d196802809de_pdf_preview_medium.pdf";
    private const string SkfSphericalRoller = "https://cdn.skfmediahub.skf.com/api/public/"
        + "0901d196807026e8/pdf_preview_medium/0901d196807026e8_pdf_preview_medium.pdf#page=164";
    private const string TimkenTapered = "https://cad.timken.com/item/tapered-roller-bearings-ts-tapered-single-/"
        + "tapered-roller-bearings-ts-tapered-single-metric/";
    private const string NskThrust = "https://www.nsk.com/engineering/";
    private const string SkfNeedle = "https://www.skf.com/binaries/pub12/Images/"
        + "0901d196803e7d9e-Catalogue---Needle-roller-bearings-06003-EN_tcm_12-271146.pdf#page=126";
    private const string ProductPages = "https://www.nsk.com/engineering/products/bearings/ball-bearings/"
        + "deep-groove-ball-bearings/single-row-deep-groove-ball-bearings/";

    internal sealed record SizeRow(string BasicDesignation, double Bore, int Outside, double Width, double Chamfer,
        int ElementCount, double ElementDiameter, string? Reference = null,
        double? ContactAngle = null, NuSection? Nu = null, TaperSection? Taper = null,
        ThrustSection? Thrust = null, NeedleSection? Needle = null, double? BarrelLength = null,
        FlatThrustSection? FlatThrust = null, SphericalThrustSection? SphericalThrust = null,
        DoubleCylinderSection? DoubleCylinder = null, OuterFlangeSection? OuterFlange = null,
        MagnetoSection? Magneto = null)
    {
        internal string Size => FormattableString.Invariant($"{Bore}x{Outside}x{Width}");
        internal string ProductReference => Reference ?? $"{ProductPages}{BasicDesignation}-apn.html";
    }

    internal sealed record NuSection(double InnerRaceDiameter, double OuterFlangeBore, double RollerLength);
    internal sealed record TaperSection(double ConeWidth, double CupWidth);
    internal sealed record ThrustSection(double HousingWasherBore, double ShaftWasherOutside);
    internal sealed record NeedleSection(double InnerRaceDiameter, double RollerLength);
    internal sealed record FlatThrustSection(double WasherThickness, double HousingBore, double ShaftOutside,
        double RollerTrackInside, double RollerTrackOutside, string? UniversalWasher = null);
    internal sealed record SphericalThrustSection(double HousingShoulder, double HousingHeight,
        double ShaftOutside, double ShaftHeight, double RollerLength);
    internal sealed record DoubleCylinderSection(double Fw, double Ew, bool InnerFlanges);
    internal sealed record OuterFlangeSection(double Diameter, double Width);
    internal sealed record MagnetoSection(double ReliefChamfer, int OutsideToleranceUm);
    internal sealed record Closure(string Id, string Suffix, string? PartName, string? Material);
    internal sealed record Family(string Type, string Title, string ProductStem, string Catalog,
        SizeRow[] Sizes, Closure[] Closures);

    internal sealed record Spec(Family Family, SizeRow Dimensions, Closure Closure)
    {
        internal string Type => Family.Type;
        internal string Designation => Dimensions.BasicDesignation + Closure.Suffix;
        internal string FileToken => Designation.Replace(' ', '-');
        internal string ProductName => $"{Family.ProductStem}-{FileToken}";
    }

    private static readonly Closure Open = new("open", "", null, null);
    private static readonly Closure[] Closures =
    [
        Open,
        new("shield", "ZZ", "MetalShield", "steel"),
        new("seal", "DDU", "RubberSeal", "rubber"),
    ];

    // NSK product data: d, D, B, minimum chamfer, number of balls and ball diameter.
    private static readonly SizeRow[] DeepGrooveSizes =
    [
        new("6000", 10, 26, 8, 0.3, 7, 4.762),
        new("6200", 10, 30, 9, 0.6, 8, 4.762),
        new("6201", 12, 32, 10, 0.6, 7, 5.953),
        new("6202", 15, 35, 11, 0.6, 8, 5.953, "https://www.nsk.com/eu-en/engineering/6202zz-apn.html"),
        new("6203", 17, 40, 12, 0.6, 8, 6.747),
        new("6204", 20, 47, 14, 1.0, 8, 7.938),
        new("6005", 25, 47, 12, 0.6, 10, 6.350, "https://www.nsk.com/my-en/engineering/6005ddu-apn.html"),
        new("6205", 25, 52, 15, 1.0, 9, 7.938),
        new("6305", 25, 62, 17, 1.1, 8, 10.319),
        new("6206", 30, 62, 16, 1.0, 9, 9.525),
    ];

    // SKF envelope and nominal contact angle. Rolling-element sizes and counts are reference geometry.
    private static readonly SizeRow[] AngularSizes =
    [
        new("7204 BECBP", 20, 47, 14, 1.0, 9, 7.0,
            "https://www.skf.com/uk/products/rolling-bearings/ball-bearings/angular-contact-ball-bearings/single-row-angular-contact-ball-bearings/productid-7204%20BECBP",
            ContactAngle: 40),
        new("7205 BECBP", 25, 52, 15, 1.0, 10, 7.5,
            "https://www.skf.com/kr/productinfo/productid-7205%20BECBP", ContactAngle: 40),
        new("7206 BECBP", 30, 62, 16, 1.0, 10, 9.0,
            "https://www.emarketplace.in.skf.com/angular-contact-ball-bearing/7206-becbp", ContactAngle: 40),
    ];

    private static readonly SizeRow[] NuSizes =
    [
        new("NU 204 ECP", 20, 47, 14, 1.0, 12, 7.25,
            "https://www.emarketplace.in.skf.com/cylindrical-roller-bearing/nu-204-ecp",
            Nu: new(26.5, 38.6, 9.2)),
        new("NU 205 ECP", 25, 52, 15, 1.0, 12, 7.5,
            "https://www.emarketplace.in.skf.com/cylindrical-roller-bearing/nu-205-ecp",
            Nu: new(31.5, 43.3, 10)),
        new("NU 206 ECP", 30, 62, 16, 1.0, 12, 8.75,
            "https://www.emarketplace.in.skf.com/cylindrical-roller-bearing/nu-206-ecp",
            Nu: new(37.5, 51.5, 10.6)),
    ];

    // ISO 355 boundary and ring widths from Timken. Roller geometry is representative.
    private static readonly SizeRow[] TaperedSizes =
    [
        new("30204", 20, 47, 15.25, 1, 15, 4.8, TimkenTapered + "30204", Taper: new(14, 12)),
        new("30205", 25, 52, 16.25, 1, 17, 5.0, TimkenTapered + "30205", Taper: new(15, 13)),
        new("30206", 30, 62, 17.25, 1, 18, 5.5, TimkenTapered + "30206", Taper: new(16, 14)),
    ];

    // ISO 104 boundary dimensions and washer diameters from NSK. Balls are representative.
    private static readonly SizeRow[] ThrustSizes =
    [
        new("51104", 20, 35, 10, 0.3, 14, 4.5, NskThrust + "51104-tb-sd.html", Thrust: new(21, 35)),
        new("51105", 25, 42, 11, 0.6, 16, 5.0, NskThrust + "51105-tb-sd.html", Thrust: new(26, 42)),
        new("51106", 30, 47, 11, 0.6, 18, 5.0, NskThrust + "51106-tb-sd.html", Thrust: new(32, 47)),
    ];

    // ISO 1206, SKF NA 49 open bearings with machined rings and an inner ring.
    private static readonly SizeRow[] NeedleSizes =
    [
        new("NA 4904", 20, 37, 17, 0.3, 21, 3, SkfNeedle, Needle: new(25, 12)),
        new("NA 4905", 25, 42, 17, 0.3, 25, 3, SkfNeedle, Needle: new(30, 12)),
        new("NA 4906", 30, 47, 17, 0.3, 29, 3, SkfNeedle, Needle: new(35, 12)),
    ];

    // RNA uses Fw rather than a ring bore. The three SKF RNA 49 envelopes and reference rollers.
    private static readonly SizeRow[] RnaSizes =
    [
        RadialNeedle("RNA 4903", 22, 30, 13, 0.3, 24, 2.5, 9.2, SkfRna),
        RadialNeedle("RNA 4904", 25, 37, 17, 0.3, 25, 3, 12, SkfRna),
        RadialNeedle("RNA 4905", 30, 42, 17, 0.3, 29, 3, 12, SkfRna),
    ];

    private static readonly SizeRow[] HkSizes =
    [
        RadialNeedle("HK 2012", 20, 26, 12, 0, 24, 2.25, 9.2, SkfHk),
        RadialNeedle("HK 2512", 25, 32, 12, 0, 26, 2.7, 9.2, SkfHk),
        RadialNeedle("HK 3012", 30, 37, 12, 0, 30, 2.7, 9.2, SkfHk),
    ];

    private static readonly SizeRow[] KSizes =
    [
        RadialNeedle("K 20X24X13", 20, 24, 13, 0, 26, 2, 10, SkfK),
        RadialNeedle("K 25X30X17", 25, 30, 17, 0, 26, 2.5, 14, SkfK),
        RadialNeedle("K 30X35X17", 30, 35, 17, 0, 30, 2.5, 14, SkfK),
    ];

    private const string SkfRna = "https://cdn.skfmediahub.skf.com/api/public/0901d196807026e8/pdf_preview_medium/0901d196807026e8_pdf_preview_medium.pdf#page=224";
    private const string SkfHk = "https://cdn.skfmediahub.skf.com/api/public/0901d196807026e8/pdf_preview_medium/0901d196807026e8_pdf_preview_medium.pdf#page=209";
    private const string SkfK = "https://www.skf.com/binaries/pub12/Images/0901d196803e7d9e-Catalogue---Needle-roller-bearings-06003-EN_tcm_12-271146.pdf#page=68";

    private static SizeRow RadialNeedle(string designation, double fw, int outside, double width, double chamfer,
        int count, double diameter, double length, string reference) =>
        new(designation, fw, outside, width, chamfer, count, diameter, reference, Needle: new(fw, length));

    // SKF ISO 15 catalogue dimensions. The element count and diameter are per-row reference geometry.
    private static readonly SizeRow[] SelfAligningBallSizes =
    [
        new("1204 ETN9", 20, 47, 14, 1, 19, 4.5, SkfRollingCatalog + "#page=453"),
        new("1205 ETN9", 25, 52, 15, 1, 20, 4.8, SkfRollingCatalog + "#page=454"),
        new("1206 ETN9", 30, 62, 16, 1, 21, 5.3, SkfRollingCatalog + "#page=454"),
    ];

    private static readonly SizeRow[] SphericalRollerSizes =
    [
        new("22205 E", 25, 52, 18, 1, 17, 5.3, SkfSphericalRoller, BarrelLength: 6.3),
        new("22206 E", 30, 62, 20, 1, 18, 6.2, SkfSphericalRoller, BarrelLength: 7.2),
        new("22207 E", 35, 72, 23, 1.1, 18, 7.3, SkfSphericalRoller, BarrelLength: 8.2),
    ];

    private static readonly SizeRow[] DoubleAngularSizes =
    [
        new("3204 A", 20, 47, 20.6, 1, 15, 5.8, SkfRollingCatalog + "#page=426", ContactAngle: 30),
        new("3205 A", 25, 52, 20.6, 1, 16, 6.2, SkfRollingCatalog + "#page=426", ContactAngle: 30),
        new("3206 A", 30, 62, 23.8, 1, 17, 7.1, SkfRollingCatalog + "#page=426", ContactAngle: 30),
    ];

    // 811 catalogue envelope, washer faces and K-series roller height. Track layout is a reference.
    private static readonly SizeRow[] ThrustCylindricalSizes =
    [
        new("81104 TN", 20, 35, 10, 0.3, 14, 4.5, SkfRollingCatalog + "#page=890",
            FlatThrust: new(2.75, 21, 34, 22.5, 32.5)),
        new("81105 TN", 25, 42, 11, 0.6, 16, 5, SkfRollingCatalog + "#page=890",
            FlatThrust: new(3, 26, 41, 27.5, 39.5)),
        new("81106 TN", 30, 47, 11, 0.6, 19, 5, SkfRollingCatalog + "#page=890",
            FlatThrust: new(3, 31, 46, 32.5, 44.5)),
    ];

    // The complete AXK + 2 x AS option is 1 + 2 + 1 mm. Ea/Eb guide the modelled needle track.
    private static readonly SizeRow[] ThrustNeedleSizes =
    [
        new("AXK 2035", 20, 35, 4, 0, 28, 2, SkfAxkCatalog, FlatThrust: new(1, 20, 35, 22, 34, "AS 2035")),
        new("AXK 2542", 25, 42, 4, 0, 34, 2, SkfAxkCatalog, FlatThrust: new(1, 25, 42, 29, 41, "AS 2542")),
        new("AXK 3047", 30, 47, 4, 0, 40, 2, SkfAxkCatalog, FlatThrust: new(1, 30, 47, 34, 46, "AS 3047")),
    ];

    // SKF boundary table; the E-design washer profile and barrel details are representative.
    private static readonly SizeRow[] ThrustSphericalSizes =
    [
        new("29412 E", 60, 130, 42, 1.5, 20, 11, SkfThrustSpherical,
            SphericalThrust: new(85.5, 21, 112, 27, 17)),
        new("29413 E", 65, 140, 45, 2, 21, 11.7, SkfThrustSpherical,
            SphericalThrust: new(91.5, 22, 120, 29.5, 18.2)),
        new("29414 E", 70, 150, 48, 2, 22, 12.5, SkfThrustSpherical,
            SphericalThrust: new(99, 23.8, 129, 31, 19.4)),
    ];

    // SKF catalogue boundary dimensions. Ball rows use reference geometry.
    private static readonly SizeRow[] DoubleDeepGrooveSizes =
    [
        new("4204 ATN9", 20, 47, 18, 1, 15, 5.8, SkfRollingCatalog + "#page=336"),
        new("4205 ATN9", 25, 52, 18, 1, 16, 6.2, SkfRollingCatalog + "#page=336"),
        new("4206 ATN9", 30, 62, 20, 1, 17, 7.0, SkfRollingCatalog + "#page=336"),
    ];

    // The paired cylindrical-bore NTN 49 variants share the published boundary and Fw/Ew envelopes.
    private static readonly SizeRow[] NnSizes = DoubleCylinderSizes(innerFlanges: true);
    private static readonly SizeRow[] NnuSizes = DoubleCylinderSizes(innerFlanges: false);

    private static SizeRow[] DoubleCylinderSizes(bool innerFlanges)
    {
        var prefix = innerFlanges ? "NN" : "NNU";
        return
        [
            Size("4920", 100, 140, 113, 129, 36),
            Size("4921", 105, 145, 118, 134, 40),
            Size("4922", 110, 150, 123, 139, 40),
        ];

        SizeRow Size(string series, int bore, int outside, double fw, double ew, int count) =>
            new(prefix + series, bore, outside, 40, 1.1, count, (ew - fw) / 2 - 0.08, NtnPrecisionCatalog,
                DoubleCylinder: new(fw, ew, innerFlanges));
    }

    // NSK open metric models with the GB/T 7218-series cylindrical-body and flange dimensions.
    private static readonly SizeRow[] FlangedMiniatureSizes =
    [
        new("F682X", 2.5, 6, 1.8, 0.08, 8, 0.8, NskEngineering + "f682x-esm-md-wf.html", OuterFlange: new(7.1, 0.5)),
        new("F684", 4, 9, 2.5, 0.1, 7, 1.588, NskEngineering + "f684-esm-md-wf.html", OuterFlange: new(10.3, 0.6)),
        new("F685", 5, 11, 3, 0.15, 8, 1.588, NskEngineering + "f685-esm-md-wf.html", OuterFlange: new(12.5, 0.8)),
    ];

    // ISO 1224-1 Table 1, open metric non-flanged ball bearings. The labels include the Toolbox size key.
    private static readonly SizeRow[] InstrumentBallSizes =
    [
        new("ISO1224-170602", 0.6, 2, 0.8, 0.05, 8, 0.42, IsoInstrument),
        new("ISO1224-182506", 2.5, 6, 1.8, 0.08, 10, 1.05, IsoInstrument),
        new("ISO1224-180409", 4, 9, 2.5, 0.1, 10, 1.50, IsoInstrument),
    ];

    // Toolbox ISO Instrument Roller size rows. ISO 1224-1 ball-bearing compliance is not implied.
    private static readonly SizeRow[] InstrumentRollerSizes =
    [
        InstrumentRollerSize("170602", 0.6, 2, 0.8, 0.05, 8, 0.35, 0.64),
        InstrumentRollerSize("182506", 2.5, 6, 1.8, 0.08, 10, 0.87, 1.44),
        InstrumentRollerSize("180409", 4, 9, 2.5, 0.1, 12, 1.25, 2.0),
    ];

    private static SizeRow InstrumentRollerSize(string key, double bore, int outside, double width,
        double chamfer, int count, double diameter, double length)
    {
        var pitch = (bore + outside) / 4;
        var radius = diameter / 2;
        return new("TB-IR-" + key, bore, outside, width, chamfer, count, diameter,
            Nu: new(2 * (pitch - 1.012 * radius), 2 * (pitch + 0.40 * radius), length));
    }

    private static readonly SizeRow[] MagnetoESizes = MagnetoSizes("E");
    private static readonly SizeRow[] MagnetoEnSizes = MagnetoSizes("EN");

    private static SizeRow[] MagnetoSizes(string series) =>
    [
        new(series + "4", 4, 16, 5, 0.15, 10, 2.70, NskMagnetoTable, Magneto: new(0.10, 8)),
        new(series + "8", 8, 24, 7, 0.30, 12, 3.55, NskMagnetoTable, Magneto: new(0.15, 9)),
        new(series + "10", 10, 28, 8, 0.30, 12, 4.00, NskMagnetoTable, Magneto: new(0.15, 9)),
    ];

    private static readonly Family[] Families =
    [
        new(DeepGrooveBall, "深沟球轴承", "DeepGrooveBallBearing", "NSK", DeepGrooveSizes, Closures),
        new(AngularContactBall, "单列角接触球轴承", "AngularContactBallBearing", "SKF", AngularSizes, [Open]),
        new(CylindricalRoller, "NU 型圆柱滚子轴承", "NuCylindricalRollerBearing", "SKF", NuSizes, [Open]),
        new(TaperedRoller, "单列圆锥滚子轴承", "TaperedRollerBearing", "Timken", TaperedSizes, [Open]),
        new(ThrustBall, "单向推力球轴承", "ThrustBallBearing", "NSK", ThrustSizes, [Open]),
        new(NeedleRoller, "带内圈单列滚针轴承", "NeedleRollerBearing", "SKF", NeedleSizes, [Open]),
        new(NeedleRollerRna, "RNA 无内圈滚针轴承", "RnaNeedleRollerBearing", "SKF", RnaSizes, [Open]),
        new(NeedleRollerHk, "HK 冲压外圈滚针轴承", "HkNeedleRollerBearing", "SKF", HkSizes, [Open]),
        new(NeedleRollerK, "K 向心滚针与保持架组件", "KNeedleRollerAndCage", "SKF", KSizes, [Open]),
        new(SelfAligningBall, "调心球轴承", "SelfAligningBallBearing", "SKF", SelfAligningBallSizes, [Open]),
        new(SphericalRoller, "调心滚子轴承", "SphericalRollerBearing", "SKF", SphericalRollerSizes, [Open]),
        new(DoubleRowAngularContactBall, "双列角接触球轴承", "DoubleRowAngularContactBallBearing", "SKF", DoubleAngularSizes, [Open]),
        new(ThrustCylindricalRoller, "推力圆柱滚子轴承", "CylindricalRollerThrustBearing", "SKF", ThrustCylindricalSizes, [Open]),
        new(ThrustNeedleRoller, "推力滚针轴承（双 AS 垫圈）", "NeedleRollerThrustBearing", "SKF", ThrustNeedleSizes, [Open]),
        new(ThrustSphericalRoller, "推力调心滚子轴承", "SphericalRollerThrustBearing", "SKF", ThrustSphericalSizes, [Open]),
        new(DoubleRowDeepGrooveBall, "双列向心球轴承", "DoubleRowDeepGrooveBallBearing", "SKF", DoubleDeepGrooveSizes, [Open]),
        new(CylindricalRollerNn, "NN 型双列圆柱滚子轴承", "NnDoubleRowCylindricalRollerBearing", "NTN", NnSizes, [Open]),
        new(CylindricalRollerNnu, "NNU 型双列圆柱滚子轴承", "NnuDoubleRowCylindricalRollerBearing", "NTN", NnuSizes, [Open]),
        new(FlangedMiniatureBall, "凸缘外圈微型向心球轴承", "FlangedMiniatureBallBearing", "NSK", FlangedMiniatureSizes, [Open]),
        new(InstrumentPrecisionBall, "公制仪表精密球轴承", "InstrumentPrecisionBallBearing", "ISO 1224-1", InstrumentBallSizes, [Open]),
        new(InstrumentPrecisionRoller, "仪表精密圆柱滚子轴承", "InstrumentPrecisionRollerBearing", "SOLIDWORKS Toolbox · ISO", InstrumentRollerSizes, [Open]),
        new(MagnetoE, "Magneto E 可分离球轴承", "MagnetoBallBearing", "NSK", MagnetoESizes, [Open]),
        new(MagnetoEn, "Magneto EN 可分离球轴承", "MagnetoBallBearing", "NSK", MagnetoEnSizes, [Open]),
    ];

    internal static string[] Types() => Families.Select(family => family.Type).ToArray();
    internal static string[] Sizes() => Families.SelectMany(family => family.Sizes).Select(row => row.Size).Distinct().ToArray();
    internal static string[] ClosureIds() => Families.SelectMany(family => family.Closures).Select(closure => closure.Id).Distinct().ToArray();

    internal static Spec Resolve(string type, string size, string closure)
    {
        var family = Families.SingleOrDefault(candidate => string.Equals(candidate.Type, type, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"轴承截面 {type} 未收录，可选 {string.Join("、", Types())}。");
        var row = family.Sizes.SingleOrDefault(candidate => string.Equals(candidate.Size, size, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"{family.Title}未收录 {size}，可选 {string.Join("、", family.Sizes.Select(row => row.Size))}。");
        var selected = family.Closures.SingleOrDefault(candidate => string.Equals(candidate.Id, closure, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"{family.Title}端部未收录 {closure}，可选 {string.Join("、", family.Closures.Select(item => item.Id))}。");
        return new(family, row, selected);
    }
}
