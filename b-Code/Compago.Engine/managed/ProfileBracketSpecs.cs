namespace Compago;

internal static class ProfileBracketSpecs
{
    // All coordinates are in mm. Along a leg, distance starts at the opposite mounting plane.
    internal record Opening(double X, double FirstCenter, double LastCenter, double Width)
    {
        internal double Center => (FirstCenter + LastCenter) / 2;
        internal double Length => LastCenter - FirstCenter + Width;
    }

    internal record Leg(double Length, double LocatorWidth, Opening[] Openings);
    internal record Hardware(string Type, int Series, int Slot, int Thread, double LipDepth, string Head = "cap");
    internal record Mount(string Series, double Slot, string Screw, string Nut, string Washer, Hardware Fasteners);
    internal record Catalog(string Drawing, Mount[] Mounts);
    internal record Model(string Id, Catalog Catalog, double Width, Leg Foot, Leg Upright,
        double Web, double Rib, double Rim, double LocatorDepth, int RibSide = 0);

    // Lip depths are nominal seating references for the generated assembly.
    private static readonly Mount Eu20 = new("eu_20", 6.2, "EDLA-S1-M5-L10", "TPAA-N-6-M5", "EPDA-S1W-B-5",
        new("eu", 20, 6, 5, 2));
    private static readonly Mount Gb30 = new("gb_30", 6.3, "EDLA-S1-M6-L12", "TPPB-6-M6", "EPDA-S1W-B-6",
        new("gb", 30, 6, 5, 2.5, "round"));
    private static readonly Mount Eu30 = new("eu_30", 8.2, "EDLA-S1-M6-L12", "TPAH-N-8-M6", "EPDA-S1W-B-6",
        new("eu", 30, 8, 6, 1.8));
    private static readonly Mount Gb40 = new("gb_40", 8, "EDLA-S1-M8-L16", "TPAU-D-G408-M8", "EPDA-S1W-B-8",
        new("gb", 40, 8, 6, 3.5));
    private static readonly Mount Eu40 = new("eu_40", 8.2, "EDLA-S1-M6-L16", "TPAS-N-8-M6", "EPDA-S1W-B-6",
        new("eu", 40, 8, 6, 4.5));
    private static readonly Mount Eu40Wide = new("eu_40_slot10", 10.2, "EDLA-S1-M8-L16", "TPBB-N-10-M8", "EPDA-S1W-B-8",
        new("eu", 40, 10, 8, 3.8));
    private static readonly Catalog Tpdb = Family("TPDE/570861840547811329", Eu20);
    private static readonly Catalog Tppc = Family("TPPC/251860945414447106", Gb30);
    private static readonly Catalog Tpea = Family("TPEA/487055952371499009", Gb30, Eu30);
    private static readonly Catalog Tpfe = Family("TPFE/433430796695605249", Gb40, Eu40);
    private static readonly Catalog Tpgk = Family("TPGK/448668494821617665", Eu40Wide);
    private static readonly Catalog Tpgy = Family("TPGY/416849313649053697",
        Eu40Wide with { Series = "eu_45", Fasteners = new("eu", 45, 10, 8, 4) });

    private static readonly Leg Slot8Long = new(78, 8.2, [new(0, 21, 36, 8.8), new(0, 60, 64, 8.8)]);
    private static readonly Opening[] Tpfe8080Holes = TwinColumns(20, 17, 40, 8.5, 60, 8.5);

    private static readonly Model[] Rows =
    [
        EqualLegs("TPDB-206-2020", Tpdb, 20, new(28, 5.4, [new(0, 12, 18, 6.5)]), 3.8, 3, 6.5, 1.5),
        EqualLegs("TPPC-306-3030", Tppc, 29, new(35, 5.2, [new(0, 12.8, 21.8, 7.2)]), 3.5, 3, 6.8, 1.5),
        new("TPEA-308-3030", Tpea, 28, new(35, 6.7, [new(0, 15, 22, 6.5)]),
            new(35, 6.7, [new(0, 15, 22, 8)]), 4.5, 3, 7, 1.5),
        new("TPEA-308-3060", Tpea, 29.5, new(55.9, 5.8, [new(0, 18, 28, 6.5), new(0, 42.5, 42.5, 8.8)]),
            new(56, 5.8, [new(0, 18, 28, 6.5), new(0, 45, 45, 8.8)]), 5, 3.6, 7, 1.5, -1),
        EqualLegs("TPEA-308-6060", Tpea, 59, new(57, 4.7, TwinColumns(15, 16, 30, 6.5, 45, 8.5)),
            5, 3.1, 10.5, 1.5),
        new("TPFE-408-4040", Tpfe, 35, new(38.5, 8, [new(0, 12, 28, 8.7)]),
            new(38.5, 8, [new(0, 12, 28, 9)]), 4.3, 3, 7.5, 2),
        EqualLegs("TPFE-408-4080", Tpfe, 40, Slot8Long, 6.1, 3.1, 7.5, 2.5, -1),
        new("TPFE-408-8080", Tpfe, 78, new(78, 7.4, Tpfe8080Holes), new(78, 7.8, Tpfe8080Holes), 6.1, 3.4, 8, 2),
        EqualLegs("TPGK-4010-4040", Tpgk, 34.5, new(38.5, 7.5, [new(0, 12, 28, 8.7)]), 4.3, 3.8, 7.5, 2),
        EqualLegs("TPGK-4010-4080", Tpgk, 40, Slot8Long, 6.1, 3.1, 7.5, 2.5, -1),
        EqualLegs("TPGK-4010-8080", Tpgk, 78, new(78, 10, TwinColumns(20, 20, 35, 8.5, 60, 8.5)), 8, 5, 8, 2),
        EqualLegs("TPGY-4510-4545", Tpgy, 43, new(42, 9.8, [new(0, 14, 31.5, 8.4)]), 6, 3.5, 8, 2.5),
        EqualLegs("TPGY-4510-4590", Tpgy, 42, new(88, 7.5, [new(0, 20, 43, 10), new(0, 63, 63, 10)]),
            8, 4.5, 15, 2, 1),
    ];

    internal static string[] Models() => Rows.Select(row => row.Id).ToArray();

    internal static Model Resolve(string id) =>
        Rows.SingleOrDefault(row => row.Id.Equals(id, StringComparison.OrdinalIgnoreCase))
        ?? throw new ArgumentException($"角码型号可选 {string.Join("、", Models())}。");

    internal static Mount ResolveHardware(Model model, string type) =>
        model.Catalog.Mounts.SingleOrDefault(m => m.Fasteners.Type.Equals(type, StringComparison.OrdinalIgnoreCase))
        ?? throw new ArgumentException($"{model.Id} 的 hardware 可选 {string.Join("、", model.Catalog.Mounts.Select(m => m.Fasteners.Type))}。");

    private static Catalog Family(string drawing, params Mount[] mounts) =>
        new($"https://static.jlcfa.com/Serial/T02/{drawing}.pdf#page=1", mounts);

    private static Model EqualLegs(string id, Catalog catalog, double width, Leg leg,
        double web, double rib, double rim, double locatorDepth, int ribSide = 0) =>
        new(id, catalog, width, leg, leg, web, rib, rim, locatorDepth, ribSide);

    private static Opening[] TwinColumns(double x, double start, double end, double width, double roundCenter, double diameter) =>
        [new(-x, start, end, width), new(-x, roundCenter, roundCenter, diameter),
            new(x, start, end, width), new(x, roundCenter, roundCenter, diameter)];
}
