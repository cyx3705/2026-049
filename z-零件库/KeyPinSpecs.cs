using System.Globalization;

namespace Compago;

internal static class KeyPinSpecs
{
    internal sealed record Row(double[] Dimensions, string[] Lengths, double[][]? Values = null);
    internal sealed record Family(string Kind, string[] Types, string Template, string Standard,
        string[] Fields, string[] LengthFields, Dictionary<string, Row> Rows);
    internal sealed record Spec(Family Family, string Type, string Size, string? LengthOption,
        Dictionary<string, double> Dimensions)
    {
        internal double this[string field] => Dimensions[field];
        internal double Length => LengthOption == null ? this["length"] : double.Parse(LengthOption, CultureInfo.InvariantCulture);
        internal string Name => string.Join("-", new[] { Family.Kind, Type, Size, LengthOption }.OfType<string>());
    }

    internal static Spec Resolve(string kind, string type, string size, string? length)
    {
        var families = Families.Where(f => f.Kind == kind);
        var family = families.SingleOrDefault(f => f.Types.Contains(type))
            ?? throw new ArgumentException($"可选型式 {string.Join(", ", families.SelectMany(f => f.Types))}");
        if (!family.Rows.TryGetValue(size, out var row))
            throw new ArgumentException($"{type} 可选规格 {string.Join(", ", family.Rows.Keys)}");
        var index = Array.IndexOf(row.Lengths, length);
        if (row.Lengths.Length == 0 && length != null)
            throw new ArgumentException($"{type} 的轴向尺寸随规格确定，请省略 length。");
        if (row.Lengths.Length != 0 && index < 0)
            throw new ArgumentException($"{type} {size} 可选 length={string.Join(", ", row.Lengths)} mm");
        var dimensions = family.Fields.Zip(row.Dimensions).ToDictionary();
        if (row.Values != null)
            foreach (var (field, value) in family.LengthFields.Zip(row.Values[index]))
                dimensions["length_" + field] = value;
        return new(family, type, size, length, dimensions);
    }

    // Shared standard length progressions (mm).
    private static readonly int[] PinLengths =
    [
        2, 3, 4, 5, 6, 8, 10, 12, 14, 16, 18, 20, 22, 24, 26, 28, 30, 32, 35, 40,
        45, 50, 55, 60, 65, 70, 75, 80, 85, 90, 95, 100, 120, 140, 160, 180, 200,
    ];

    private static readonly int[] ClevisLengths =
    [
        6, 8, 10, 12, 14, 16, 18, 20, 22, 24, 26, 28, 30, 32, 35, 40, 45, 48, 50, 55,
        60, 65, 70, 75, 80, 85, 90, 95, 100, 120, 140, 160, 180, 200,
    ];

    private static readonly int[] ThreadedPinLengths =
        [10, 12, 14, 18, 20, 22, 24, 26, 28, 30, 32, 35, 40, 45, 50, 55, 60];

    private static readonly int[] TaperThreadedLengths =
        [40, 45, 50, 55, 60, 65, 75, 85, 100, 120, 140, 160, 190, 220, 250, 280, 320, 360, 400];

    private static readonly int[] GrooveRoundLengths =
        [3, 4, 5, 6, 8, 10, 12, 16, 20, 25, 30, 35, 40];

    private static readonly int[] SplitLengths =
    [
        4, 5, 6, 8, 10, 12, 14, 16, 18, 20, 22, 25, 28, 32, 36, 40, 45, 50, 56, 63,
        71, 80, 90, 100, 112, 125, 140, 160, 180, 200, 224, 250, 280,
    ];

    private static readonly int[] KeyLengths =
    [
        6, 8, 10, 12, 14, 16, 18, 20, 22, 25, 28, 32, 36, 40, 45, 50, 56, 63, 70, 80,
        90, 100, 110, 125, 140, 160, 180, 200, 220, 250, 280, 320, 360, 400, 450, 500,
    ];

    private static readonly int[] SplineLengths =
    [
        10, 12, 15, 18, 22, 25, 28, 30, 32, 36, 38, 42, 45, 48, 50, 56, 60, 63, 71, 75,
        80, 85, 90, 95, 100, 110, 120, 130, 140, 160, 180, 200,
    ];

    internal static readonly Family[] Families = BuildFamilies();

    private static string[] Slice(int[] ladder, int min, int max, int skip = -1) =>
        ladder.Where(l => l >= min && l <= max && l != skip)
            .Select(l => l.ToString(CultureInfo.InvariantCulture))
            .ToArray();

    private static string KeyStr(double value) => value.ToString("G29", CultureInfo.InvariantCulture);

    private static double[] ParsePair(string size)
    {
        var p = size.Split('x');
        return [double.Parse(p[0], CultureInfo.InvariantCulture), double.Parse(p[1], CultureInfo.InvariantCulture)];
    }

    private static Family[] BuildFamilies()
    {
        // 1. Tapped / hardened tapped / taper tapped pins share 10 diameters, L ranges and base geometry.
        (double d, double c1, double c2Un, double c2Hard, double hd, double cbd,
            double cd2, double cd, double pitch, double tl, double td,
            double tcd2, double tcd, double tpitch, double ttd, int lmin, int lmax)[] tappedRows =
        [
            (6, 0.8, 1.2, 2.1, 10, 1.0, 4.3, 3.3, 0.7, 6, 4, 4.3, 3.3, 0.7, 4, 16, 60),
            (8, 1.0, 1.6, 2.6, 12, 1.2, 5.3, 4.2, 0.8, 8, 5, 5.3, 4.2, 0.8, 5, 18, 80),
            (10, 1.2, 2.0, 3.0, 16, 1.2, 6.4, 5.0, 1.0, 10, 6, 6.4, 5.0, 1.0, 6, 22, 100),
            (12, 1.6, 2.5, 3.8, 20, 1.2, 6.4, 5.0, 1.0, 12, 6, 8.4, 6.75, 1.25, 8, 26, 120),
            (16, 2.0, 3.0, 4.6, 25, 1.5, 8.4, 6.75, 1.25, 16, 8, 10.5, 8.5, 1.5, 10, 32, 160),
            (20, 2.5, 3.5, 6.0, 28, 1.5, 10.5, 8.5, 1.5, 18, 10, 13.0, 10.25, 1.75, 12, 40, 200),
            (25, 3.0, 4.0, 6.0, 35, 2.0, 17.0, 14.0, 2.0, 24, 16, 17.0, 14.0, 2.0, 16, 50, 200),
            (30, 4.0, 5.0, 7.0, 40, 2.0, 21.0, 17.5, 2.5, 30, 20, 21.0, 17.5, 2.5, 20, 60, 200),
            (40, 5.0, 6.3, 8.0, 40, 2.5, 21.0, 17.5, 2.5, 30, 20, 21.0, 17.5, 2.5, 20, 80, 200),
            (50, 6.3, 8.0, 10.0, 50, 2.5, 25.0, 21.0, 3.0, 36, 24, 25.0, 21.0, 3.0, 24, 100, 200),
        ];

        // 2. Grooved c/d/taper_c share 13 diameters, radius_distance and (parallel_c/d) diameter2 breakpoints.
        (double d, double rad, int minC, int maxC, int minTc, int maxTc, (double d2, int maxL)[] parRuns, (double d2, int maxL)[] tapRuns)[] groovedCd =
        [
            (1.5, 0.2, 8, 20, 8, 20, [(1.6, 12), (1.63, 20)], [(1.6, 10), (1.63, 20)]),
            (2, 0.25, 12, 30, 8, 30, [(2.1, 20), (2.15, 30)], [(2.1, 16), (2.15, 30)]),
            (2.5, 0.3, 12, 30, 8, 30, [(2.6, 16), (2.65, 30)], [(2.6, 12), (2.65, 20), (2.7, 30)]),
            (3, 0.4, 12, 40, 8, 40, [(3.1, 16), (3.15, 24), (3.2, 40)], [(3.1, 12), (3.15, 16), (3.2, 24), (3.25, 40)]),
            (4, 0.5, 18, 60, 10, 60, [(4.15, 20), (4.2, 30), (4.25, 45), (4.3, 60)], [(4.15, 12), (4.2, 20), (4.25, 35), (4.3, 60)]),
            (5, 0.63, 18, 60, 10, 60, [(5.15, 20), (5.2, 30), (5.25, 55), (5.3, 60)], [(5.15, 12), (5.2, 20), (5.25, 35), (5.3, 60)]),
            (6, 0.8, 22, 80, 12, 80, [(6.15, 24), (6.25, 35), (6.3, 60), (6.35, 80)], [(6.15, 16), (6.25, 24), (6.3, 40), (6.35, 80)]),
            (8, 1.0, 26, 100, 14, 100, [(8.2, 30), (8.25, 40), (8.3, 50), (8.35, 70), (8.4, 100)], [(8.2, 20), (8.25, 24), (8.3, 30), (8.35, 45), (8.4, 75), (8.35, 100)]),
            (10, 1.2, 32, 160, 18, 160, [(10.2, 40), (10.3, 55), (10.4, 75), (10.45, 100), (10.4, 160)], [(10.2, 24), (10.3, 35), (10.4, 50), (10.45, 90), (10.4, 160)]),
            (12, 1.6, 40, 200, 26, 200, [(12.25, 45), (12.3, 60), (12.4, 80), (12.5, 200)], [(12.25, 30), (12.3, 40), (12.4, 55), (12.5, 100), (12.45, 200)]),
            (16, 2.0, 45, 200, 26, 200, [(16.25, 45), (16.3, 60), (16.4, 80), (16.5, 200)], [(16.25, 30), (16.3, 40), (16.4, 55), (16.5, 100), (16.45, 200)]),
            (20, 2.5, 45, 200, 26, 200, [(20.25, 50), (20.3, 65), (20.4, 90), (20.5, 200)], [(20.25, 35), (20.3, 45), (20.4, 55), (20.5, 120), (20.45, 200)]),
            (25, 3.0, 45, 200, 26, 200, [(25.25, 50), (25.3, 65), (25.4, 90), (25.5, 200)], [(25.25, 35), (25.3, 45), (25.4, 55), (25.5, 120), (25.45, 200)]),
        ];
        static double PickRun((double d2, int maxL)[] runs, int length) =>
            runs.First(r => length <= r.maxL).d2;

        // 3. Parallel / Wedge / Gib-head keys share the exact 26 cross-sections (w x h) and chamfer progression.
        (string sz, double c, int pmin, int pmax, double? headH, double? gibC, int gmin, int gmax)[] keySizes =
        [
            ("2x2", 0.25, 6, 20, null, null, 0, 0), ("3x3", 0.25, 6, 36, null, null, 0, 0),
            ("4x4", 0.25, 8, 45, 7, 0.16, 14, 45), ("5x5", 0.4, 10, 56, 8, 0.25, 14, 56),
            ("6x6", 0.4, 14, 70, 10, 0.25, 14, 70), ("8x7", 0.4, 18, 90, 11, 0.25, 18, 90),
            ("10x8", 0.6, 22, 110, 12, 0.4, 22, 110), ("12x8", 0.6, 28, 140, 12, 0.4, 28, 140),
            ("14x9", 0.6, 36, 160, 14, 0.4, 36, 160), ("16x10", 0.6, 45, 180, 16, 0.4, 45, 180),
            ("18x11", 0.6, 50, 200, 18, 0.4, 50, 200), ("20x12", 0.8, 56, 220, 20, 0.6, 56, 220),
            ("22x14", 0.8, 63, 250, 22, 0.6, 63, 250), ("25x14", 0.8, 70, 280, 22, 0.6, 70, 280),
            ("28x16", 0.8, 80, 320, 25, 0.6, 80, 320), ("32x18", 0.8, 90, 360, 28, 0.6, 90, 360),
            ("36x20", 1.2, 100, 400, 32, 1.0, 100, 400), ("40x22", 1.2, 100, 400, 36, 1.0, 100, 400),
            ("45x25", 1.2, 110, 450, 40, 1.0, 110, 400), ("50x28", 1.2, 125, 500, 45, 1.0, 125, 500),
            ("56x32", 2.0, 140, 500, 50, 1.6, 140, 500), ("63x32", 2.0, 160, 500, 50, 1.6, 160, 500),
            ("70x36", 2.0, 180, 500, 56, 1.6, 180, 500), ("80x40", 3.0, 200, 500, 63, 2.5, 200, 500),
            ("90x45", 3.0, 220, 500, 70, 2.5, 220, 500), ("100x50", 3.0, 250, 500, 80, 2.5, 250, 500),
        ];

        // 4. Thin keys & thin_fillet keys share identical 14 (sz, lmin, lmax) rows.
        (string sz, double c, double r, int lmin, int lmax)[] thinRows =
        [
            ("5x3", 0.4, 0.16, 10, 56), ("6x4", 0.4, 0.16, 14, 70), ("8x5", 0.4, 0.16, 18, 90),
            ("10x6", 0.6, 0.25, 22, 110), ("12x6", 0.6, 0.25, 28, 140), ("14x6", 0.6, 0.25, 36, 160),
            ("16x7", 0.6, 0.25, 45, 180), ("18x7", 0.6, 0.25, 50, 200), ("20x8", 0.8, 0.4, 56, 220),
            ("22x9", 0.8, 0.4, 63, 250), ("25x9", 0.8, 0.4, 70, 280), ("28x10", 0.8, 0.4, 80, 320),
            ("32x11", 0.8, 0.4, 90, 360), ("36x12", 1.2, 0.7, 100, 400),
        ];

        Dictionary<int, double> featherEndOffset = new()
        {
            [25] = 6, [28] = 7, [32] = 8, [36] = 9, [40] = 10, [45] = 11, [50] = 12, [56] = 13,
            [63] = 14, [70] = 15, [80] = 16, [90] = 18, [100] = 20, [110] = 22, [125] = 25,
            [140] = 30, [160] = 35, [180] = 40, [200] = 45, [220] = 50, [250] = 55, [280] = 65,
            [320] = 75, [360] = 85, [400] = 95, [450] = 105,
        };

        return
        [
            new("pin", ["cylindrical"], "Parallel pins Unhardening Steel GB", "GB/T 119.1-2000", ["diameter", "head_diameter"], [],
                new (double d, double hd, int min, int max)[]
                {
                    (0.6, 0.12, 2, 6), (0.8, 0.16, 2, 8), (1, 0.2, 4, 10), (1.2, 0.25, 4, 12),
                    (1.5, 0.3, 4, 16), (2, 0.35, 6, 20), (2.5, 0.4, 6, 24), (3, 0.5, 8, 30),
                    (4, 0.63, 8, 40), (5, 0.8, 10, 50), (6, 1.2, 12, 60), (8, 1.6, 14, 80),
                    (10, 2, 18, 95), (12, 2.5, 22, 140), (16, 3, 26, 180), (20, 3.5, 35, 200),
                    (25, 4, 50, 200), (30, 5, 60, 200), (40, 6.3, 80, 200), (50, 8, 95, 200),
                }.ToDictionary(x => KeyStr(x.d), x => new Row([x.d, x.hd], Slice(PinLengths, x.min, x.max)))),

            new("pin", ["cylindrical_hardened"], "Parallel pins Hardening Steel GB", "GB/T 119.2-2000", ["diameter", "head_diameter"], [],
                new (double d, double hd, int min, int max)[]
                {
                    (1, 0.2, 3, 10), (1.5, 0.3, 4, 16), (2, 0.35, 5, 20), (2.5, 0.4, 6, 24),
                    (3, 0.5, 8, 30), (4, 0.63, 10, 40), (5, 0.8, 12, 50), (6, 1.2, 14, 60),
                    (8, 1.6, 18, 80), (10, 2, 22, 100), (12, 2.5, 26, 100), (16, 3, 40, 100), (20, 3.5, 50, 100),
                }.ToDictionary(x => KeyStr(x.d), x => new Row([x.d, x.hd], Slice(PinLengths, x.min, x.max)))),

            new("pin", ["tapped"], "Pins with external thread unhardening GB", "GB/T 120.1-2000",
                ["nominal_diameter", "chamfer_distance1", "chamfer_distance2", "hole_depth", "cbore_depth", "chamfer_diameter2", "chamfer_diameter", "pitch", "thread_length", "thread_diameter"], [],
                tappedRows.ToDictionary(x => KeyStr(x.d), x => new Row([x.d, x.c1, x.c2Un, x.hd, x.cbd, x.cd2, x.cd, x.pitch, x.tl, x.td], Slice(PinLengths, x.lmin, x.lmax)))),

            new("pin", ["tapped_hardened_a", "tapped_hardened_b"], "Pins with external thread hardening GB", "GB/T 120.2-2000",
                ["nominal_diameter", "chamfer_distance", "chamfer_distance2", "hole_depth", "chamfer_distance3", "chamfer_diameter2", "chamfer_diameter", "pitch", "thread_length", "thread_diameter"], [],
                tappedRows.ToDictionary(x => KeyStr(x.d), x => new Row([x.d, x.c1, x.c2Hard, x.hd, x.cbd, x.cd2, x.cd, x.pitch, x.tl, x.td], Slice(PinLengths, x.lmin, x.lmax)))),

            // head_length = round(1.1 * d, 4) across all GB/T 878 threaded pins.
            new("pin", ["threaded"], "Pins with external thread GB", "GB/T 878-1986",
                ["diameter", "hole_diameter", "pitch", "head_length", "split_pin_width", "diameter2", "slot_depth", "chamfer"], [],
                new (double d, double p, double spw, double d2, double sd, double ch, int min, int max)[]
                {
                    (4, 0.7, 0.6, 3.3, 2.05, 0.6, 10, 14), (6, 1.0, 1.0, 5.0, 2.9, 1.0, 12, 20),
                    (8, 1.25, 1.2, 6.75, 3.6, 1.2, 14, 28), (10, 1.5, 1.6, 8.5, 4.25, 1.5, 18, 35),
                    (12, 1.75, 2.0, 10.25, 4.8, 2.0, 22, 40), (16, 2.0, 2.5, 14.0, 5.5, 2.0, 24, 50),
                    (20, 2.5, 3.0, 17.5, 6.8, 2.5, 30, 60),
                }.ToDictionary(x => KeyStr(x.d), x => new Row([x.d, x.d, x.p, Math.Round(1.1 * x.d, 4), x.spw, x.d2, x.sd, x.ch], Slice(ThreadedPinLengths, x.min, x.max)))),

            new("pin", ["spring_heavy"], "spring pin slotted heavy duty1 GB", "GB/T 879.1-2000", ["nominal_diameter", "chamfer_distance", "wall_thickness"], [],
                new (double d, double c, double w, int min, int max)[]
                {
                    (1, 0.35, 0.2, 4, 20), (1.5, 0.45, 0.3, 4, 20), (2, 0.55, 0.4, 4, 30), (2.5, 0.6, 0.5, 4, 30),
                    (3, 0.7, 0.6, 4, 40), (3.5, 0.8, 0.75, 4, 40), (4, 0.85, 0.8, 4, 50), (4.5, 1.0, 1.0, 5, 50),
                    (5, 1.1, 1.0, 5, 80), (6, 1.4, 1.2, 10, 100), (8, 2.0, 1.5, 10, 120), (10, 2.4, 2.0, 10, 160),
                    (12, 2.4, 2.5, 10, 180), (13, 2.4, 2.5, 10, 180), (14, 2.4, 3.0, 10, 200), (16, 2.4, 3.0, 10, 200),
                    (18, 2.4, 3.5, 10, 200), (20, 3.4, 4.0, 10, 200), (21, 3.4, 4.0, 14, 200), (25, 3.4, 5.0, 14, 200),
                    (28, 3.4, 5.5, 14, 200), (30, 3.4, 6.0, 14, 200), (32, 3.6, 6.0, 20, 200), (35, 3.6, 7.0, 20, 200),
                    (38, 4.6, 7.5, 20, 200), (40, 4.6, 7.5, 20, 200), (45, 4.6, 8.5, 20, 200), (50, 4.6, 9.5, 20, 200),
                }.ToDictionary(x => KeyStr(x.d), x => new Row([x.d, x.c, x.w], Slice(PinLengths, x.min, x.max)))),

            new("pin", ["spring_light"], "spring pin slotted light duty1 GB", "GB/T 879.2-2000", ["nominal_diameter", "chamfer_distance", "wall_thickness"], [],
                new (double d, double c, double w, int min, int max)[]
                {
                    (2, 0.4, 0.2, 4, 30), (2.5, 0.45, 0.25, 4, 30), (3, 0.45, 0.3, 4, 40), (3.5, 0.5, 0.35, 4, 40),
                    (4, 0.7, 0.5, 4, 50), (4.5, 0.7, 0.5, 6, 50), (5, 0.7, 0.5, 6, 80), (6, 0.9, 0.75, 10, 100),
                    (8, 1.8, 0.75, 10, 120), (10, 2.4, 1.0, 10, 160), (12, 2.4, 1.0, 10, 180), (13, 2.4, 1.2, 10, 180),
                    (14, 2.4, 1.5, 10, 200), (16, 2.4, 1.5, 10, 200), (18, 2.4, 1.7, 10, 200), (20, 2.4, 2.0, 10, 200),
                    (21, 2.4, 2.0, 14, 200), (25, 3.4, 2.0, 14, 200), (28, 3.4, 2.5, 14, 200), (30, 3.4, 2.5, 14, 200),
                    (35, 3.6, 3.5, 20, 200), (40, 4.6, 4.0, 20, 200), (45, 4.6, 4.0, 20, 200), (50, 4.6, 5.0, 20, 200),
                }.ToDictionary(x => KeyStr(x.d), x => new Row([x.d, x.c, x.w], Slice(PinLengths, x.min, x.max)))),

            new("pin", ["taper_a", "taper_b"], "Taper pins GB", "GB/T 117-2000", ["diameter", "extension_length"], [],
                new (double d, double ext, int min, int max)[]
                {
                    (0.6, 0.08, 4, 8), (0.8, 0.1, 5, 12), (1, 0.12, 6, 16), (1.2, 0.16, 6, 20),
                    (1.5, 0.2, 8, 24), (2, 0.25, 10, 35), (2.5, 0.3, 10, 35), (3, 0.4, 12, 45),
                    (4, 0.5, 14, 55), (5, 0.63, 18, 60), (6, 0.8, 22, 90), (8, 1.0, 22, 120),
                    (10, 1.2, 26, 160), (12, 1.6, 32, 180), (16, 2.0, 40, 200), (20, 2.5, 45, 200),
                    (25, 3.0, 50, 200), (30, 4.0, 55, 200), (40, 5.0, 60, 200), (50, 6.3, 65, 200),
                }.ToDictionary(x => KeyStr(x.d), x => new Row([x.d, x.ext], Slice(PinLengths, x.min, x.max)))),

            new("pin", ["taper_tapped_a", "taper_tapped_b"], "Taper pins with internal thread GB", "GB/T 118-2000",
                ["diameter", "chamfer_distance", "hole_depth", "cbore_depth", "inner_diameter2", "diameter2", "pitch", "thread_length", "inner_diameter1"], [],
                tappedRows.ToDictionary(x => KeyStr(x.d), x => new Row([x.d, x.c1, x.hd, x.cbd, x.tcd2, x.tcd, x.tpitch, x.tl, x.ttd], Slice(PinLengths, x.lmin, x.lmax)))),

            new("pin", ["taper_split"], "Taper pins with split GB", "GB/T 877-1986", ["diameter", "length_1", "split_pin_width", "chamfer"], [],
                new (double d, double l1, double spw, double ch, int min, int max)[]
                {
                    (3, 10, 0.8, 0.5, 30, 55), (4, 10, 0.8, 0.5, 35, 60), (5, 12, 1.0, 1.0, 40, 80),
                    (6, 15, 1.0, 1.0, 50, 100), (8, 20, 1.6, 1.0, 60, 120), (10, 25, 1.6, 1.5, 70, 160),
                    (12, 30, 2.0, 1.5, 80, 200), (16, 40, 2.0, 1.5, 100, 200),
                }.ToDictionary(x => KeyStr(x.d), x => new Row([x.d, x.l1, x.spw, x.ch], Slice(PinLengths, x.min, x.max)))),

            new("pin", ["taper_threaded"], "Taper pins with external thread GB", "GB/T 881-2000",
                ["inner_diameter1", "width", "inner_diameter2", "diameter3", "thread_length", "chamfer_distance"], [],
                new (double id1, double w, double id2, double d3, double tl, double c, int min, int max)[]
                {
                    (5, 15.6, 5, 3.5, 1.5, 2.4, 40, 50), (6, 20, 6, 4, 1.75, 3, 45, 60),
                    (8, 24.5, 8, 5.5, 2.25, 4, 55, 75), (10, 27, 10, 7, 2.75, 4.5, 65, 100),
                    (12, 30.5, 12, 8.5, 3.25, 5.3, 85, 120), (16, 39, 16, 12, 4.3, 6, 100, 160),
                    (20, 39, 16, 12, 4.3, 6, 120, 190), (25, 45, 20, 15, 5.3, 7.5, 140, 250),
                    (30, 52, 24, 18, 6.3, 9, 160, 280), (40, 65, 30, 23, 7.5, 10.5, 190, 320),
                    (50, 78, 36, 28, 9.4, 12, 220, 400),
                }.ToDictionary(x => KeyStr(x.id1), x => new Row([x.id1, x.w, x.id2, x.d3, x.tl, x.c], Slice(TaperThreadedLengths, x.min, x.max)))),

            new("pin", ["groove_parallel_a", "groove_parallel_b"], "Grooved pins--Parallel type a and b GB", "GB/T 13829.1-1992",
                ["diameter", "length_1"], ["diameter2"],
                new (double d, double l1, double d2, int min, int max)[]
                {
                    (1.5, 2, 1.6, 8, 20), (2, 2, 2.15, 8, 30), (2.5, 2.5, 2.65, 10, 30), (3, 2.5, 3.2, 10, 40),
                    (4, 3, 4.25, 10, 60), (5, 3, 5.25, 14, 60), (6, 4, 6.3, 14, 80), (8, 4, 8.3, 14, 100),
                    (10, 5, 10.35, 14, 100), (12, 5, 12.35, 18, 100), (16, 5, 16.4, 22, 100),
                    (20, 7, 20.5, 26, 100), (25, 7, 25.5, 26, 100),
                }.ToDictionary(x => KeyStr(x.d), x =>
                {
                    var ls = Slice(PinLengths, x.min, x.max);
                    return new Row([x.d, x.l1], ls, ls.Select(_ => new[] { x.d2 }).ToArray());
                })),

            // length_1 = L and length_2 = L / 2 across all GB/T 13829.2 Type A/B rows.
            new("pin", ["groove_taper_a", "groove_taper_b"], "Grooved pins--Taper grooved type a and b GB", "GB/T 13829.2-1992",
                ["diameter"], ["length_1", "length_2"],
                new (double d, int min, int max)[]
                {
                    (1.5, 8, 20), (2, 8, 30), (2.5, 8, 30), (3, 8, 40), (4, 8, 60), (5, 8, 60), (6, 10, 80),
                    (8, 12, 100), (10, 14, 120), (12, 14, 120), (16, 24, 120), (20, 26, 120), (25, 26, 120),
                }.ToDictionary(x => KeyStr(x.d), x =>
                {
                    var ls = Slice(PinLengths, x.min, x.max);
                    return new Row([x.d], ls, ls.Select(s => { var l = double.Parse(s, CultureInfo.InvariantCulture); return new[] { l, l / 2 }; }).ToArray());
                })),

            // chamfer_distance = round(0.3 * d, 4) across GB/T 13829.3 grooved pins.
            new("pin", ["groove_round", "groove_countersunk"], "Grooved pins-With round head or CTSK GB", "GB/T 13829.3-1992",
                ["diameter", "chamfer_distance", "base_head_thickness", "head_diameter"], [],
                new (double d, double bht, double hd, int min, int max)[]
                {
                    (1.4, 0.9, 2.6, 3, 6), (1.6, 1.1, 3.0, 3, 8), (2, 1.3, 3.7, 3, 10), (2.5, 1.6, 4.6, 3, 12),
                    (3, 1.95, 5.45, 4, 16), (4, 2.55, 7.25, 5, 20), (5, 3.15, 9.1, 6, 25), (6, 3.75, 10.8, 8, 30),
                    (8, 5.0, 14.4, 10, 40), (10, 7.4, 16.0, 12, 40), (12, 8.4, 19.0, 16, 40),
                    (16, 10.9, 25.0, 20, 40), (20, 13.9, 32.0, 25, 40),
                }.ToDictionary(x => KeyStr(x.d), x => new Row([x.d, Math.Round(0.3 * x.d, 4), x.bht, x.hd], Slice(GrooveRoundLengths, x.min, x.max)))),

            // groove_parallel_c (length2 = L/3) & groove_parallel_d (length2 = L/2) share diameters, lengths and diameter2.
            new("pin", ["groove_parallel_c"], "Grooved pins--Parallel type c and d-2 GB", "GB/T 13829.1-1992",
                ["diameter", "radius_distance"], ["diameter2", "length2"],
                groovedCd.ToDictionary(x => KeyStr(x.d), x =>
                {
                    var ls = Slice(PinLengths, x.minC, x.maxC);
                    return new Row([x.d, x.rad], ls, ls.Select(s => { var l = int.Parse(s, CultureInfo.InvariantCulture); return new[] { PickRun(x.parRuns, l), Math.Round(l / 3.0, 2) }; }).ToArray());
                })),

            new("pin", ["groove_parallel_d"], "Grooved pins--Parallel type c and d-2 GB", "GB/T 13829.1-1992",
                ["diameter", "radius_distance"], ["diameter2", "length2"],
                groovedCd.ToDictionary(x => KeyStr(x.d), x =>
                {
                    var ls = Slice(PinLengths, x.minC, x.maxC);
                    return new Row([x.d, x.rad], ls, ls.Select(s => { var l = int.Parse(s, CultureInfo.InvariantCulture); return new[] { PickRun(x.parRuns, l), l / 2.0 }; }).ToArray());
                })),

            new("pin", ["groove_taper_c"], "Grooved pins--Taper grooved type c-2 GB", "GB/T 13829.2-1992",
                ["diameter", "radius_distance"], ["diameter2"],
                groovedCd.ToDictionary(x => KeyStr(x.d), x =>
                {
                    var ls = Slice(PinLengths, x.minTc, x.maxTc);
                    return new Row([x.d, x.rad], ls, ls.Select(s => new[] { PickRun(x.tapRuns, int.Parse(s, CultureInfo.InvariantCulture)) }).ToArray());
                })),

            // hole_spacing = L - 2 * hole_edge_offset (single exception: size=6, length=26 -> 20).
            new("pin", ["cross_drilled"], "Pins with split pin hole GB", "GB/T 880-1986",
                ["diameter", "hole_edge_offset", "hole_diameter", "head_diameter"], ["hole_spacing"],
                new (double d, double heo, double hd, double hhd, int min, int max)[]
                {
                    (3, 1.5, 0.94, 1, 8, 50), (4, 2.0, 1.14, 1, 8, 50), (5, 2.0, 1.74, 2, 12, 60),
                    (6, 2.5, 1.74, 2, 12, 60), (8, 3.0, 2.14, 2, 16, 80), (10, 4.0, 3.38, 2, 20, 100),
                    (12, 5.0, 4.18, 3, 30, 120), (14, 5.0, 4.18, 3, 30, 120), (16, 5.0, 4.18, 3, 30, 120),
                    (18, 6.5, 5.18, 3, 40, 160), (20, 6.5, 5.18, 4, 40, 200), (22, 6.5, 5.18, 4, 40, 200),
                    (25, 8.0, 6.52, 4, 50, 200),
                }.ToDictionary(x => KeyStr(x.d), x =>
                {
                    var ls = Slice(PinLengths, x.min, x.max);
                    return new Row([x.d, x.heo, x.hd, x.hhd], ls, ls.Select(s =>
                    {
                        var l = int.Parse(s, CultureInfo.InvariantCulture);
                        return new[] { x.d == 6 && l == 26 ? 20.0 : l - 2 * x.heo };
                    }).ToArray());
                })),

            new("pin", ["split"], "Split pins", "GB/T 91-2000", ["diameter", "extension_length", "head_length", "head_diameter"], [],
                new (string sz, double d, double ext, double hl, double hd, int min, int max, int skip)[]
                {
                    ("0.6", 0.5, 1.6, 2.0, 1.0, 4, 12, -1), ("0.8", 0.7, 1.6, 2.4, 1.4, 5, 16, -1),
                    ("1", 0.9, 1.6, 3.0, 1.8, 6, 20, -1), ("1.2", 1.0, 2.5, 3.0, 2.0, 8, 25, -1),
                    ("1.6", 1.4, 2.5, 3.2, 2.8, 8, 32, -1), ("2", 1.8, 2.5, 4.0, 3.6, 10, 40, -1),
                    ("2.5", 2.3, 2.5, 5.0, 4.6, 12, 50, -1), ("3.2", 2.9, 3.2, 6.4, 5.8, 14, 63, 20),
                    ("4", 3.7, 4.0, 8.0, 7.4, 18, 80, -1), ("5", 4.6, 4.0, 10.0, 9.2, 22, 100, -1),
                    ("6.3", 5.9, 4.0, 12.6, 11.8, 32, 125, -1), ("8", 7.5, 4.0, 16.0, 15.0, 40, 160, -1),
                    ("10", 9.5, 6.3, 20.0, 19.0, 45, 200, -1), ("13", 12.4, 6.3, 26.0, 24.8, 71, 250, -1),
                    ("16", 15.4, 6.3, 32.0, 30.8, 112, 280, -1), ("20", 19.3, 6.3, 40.0, 38.5, 160, 280, -1),
                }.ToDictionary(x => x.sz, x => new Row([x.d, x.ext, x.hl, x.hd], Slice(SplitLengths, x.min, x.max, x.skip)))),

            // hole_spacing + len_diameter == L across all clevis pins (size 18 omits 48? no, size 18 at L=48 uses len_diameter=6).
            new("pin", ["clevis_a", "clevis_b"], "Clevis pins with head GB", "GB/T 882-1986",
                ["diameter", "head_diameter", "head_height", "hole_diameter", "radius", "chamfer_length"], ["hole_spacing", "diameter"],
                new (double d, double hdia, double hh, double hd, double r, double cl, double ld, int min, int max)[]
                {
                    (3, 5, 1.5, 1.74, 0.2, 0.5, 2, 6, 22), (4, 6, 1.5, 1.74, 0.5, 0.5, 3, 6, 30),
                    (5, 8, 2.0, 2.14, 0.5, 1.0, 3, 8, 40), (6, 10, 2.0, 2.14, 0.5, 1.0, 3, 12, 60),
                    (8, 12, 2.5, 3.38, 0.5, 1.0, 4, 12, 80), (10, 14, 2.5, 3.38, 0.5, 1.5, 4, 14, 120),
                    (12, 16, 3.0, 4.18, 0.5, 1.5, 5, 20, 120), (14, 18, 3.0, 4.18, 0.5, 1.5, 5, 20, 120),
                    (16, 20, 3.5, 4.18, 0.5, 1.5, 5, 20, 140), (18, 22, 3.5, 5.18, 0.5, 3.0, 5, 24, 140),
                    (20, 25, 4.0, 5.18, 0.5, 3.0, 6, 24, 160), (22, 28, 4.0, 5.18, 1.0, 3.0, 6, 24, 160),
                    (25, 32, 5.0, 6.52, 1.0, 3.0, 6, 40, 180), (28, 36, 5.0, 6.52, 1.0, 3.0, 8, 40, 180),
                    (30, 38, 5.0, 6.52, 1.0, 3.0, 8, 50, 200), (32, 40, 6.0, 6.52, 1.0, 3.0, 8, 50, 200),
                    (36, 45, 6.0, 8.22, 1.5, 3.0, 10, 60, 200), (40, 50, 6.0, 8.22, 1.5, 5.0, 10, 70, 200),
                    (45, 55, 7.0, 8.22, 1.5, 5.0, 10, 70, 200), (50, 60, 7.0, 10.22, 1.5, 5.0, 12, 70, 200),
                    (55, 65, 8.0, 10.22, 1.5, 5.0, 12, 80, 200), (60, 70, 8.0, 10.22, 1.5, 5.0, 12, 90, 200),
                }.ToDictionary(x => KeyStr(x.d), x =>
                {
                    var ls = Slice(ClevisLengths, x.min, x.max).Where(s => x.d == 18 || s != "48").ToArray();
                    return new Row([x.d, x.hdia, x.hh, x.hd, x.r, x.cl], ls, ls.Select(s =>
                    {
                        var l = int.Parse(s, CultureInfo.InvariantCulture);
                        var d2 = x.d == 18 && l == 48 ? 6.0 : x.ld;
                        return new[] { l - d2, d2 };
                    }).ToArray());
                })),

            new("key", ["parallel_a", "parallel_b", "parallel_c"], "Plain parallel keys", "GB1096-79", ["chamfer_distance", "width", "thickness"], [],
                keySizes.ToDictionary(x => x.sz, x =>
                {
                    var wh = ParsePair(x.sz);
                    return new Row([x.c, wh[0], wh[1]], Slice(KeyLengths, x.pmin, x.pmax));
                })),

            // feather lengthFields depend only on nominal L (single exception: 8x7 at L=90 uses endOffset=10).
            new("key", ["feather_a", "feather_b"], "Feather keys GB", "GB1097-79",
                ["chamfer_distance", "bore_diameter", "width", "thickness", "hole_depth1", "inner_hole_diameter", "outer_hole_diameter", "chamfer_distance1"],
                ["outer_hole_distance", "inner_hole_distance", "outer_hole_to_end_length"],
                new (string sz, double bore, double hd, double ihd, double ohd, double c1, int min, int max)[]
                {
                    ("8x7", 6, 2.4, 3, 3.4, 0.3, 25, 90), ("10x8", 6, 2.4, 3, 3.4, 0.3, 25, 110),
                    ("12x8", 8.5, 3, 4, 4.5, 0.5, 28, 140), ("14x9", 10, 3.5, 5, 5.5, 0.5, 36, 160),
                    ("16x10", 10, 3.5, 5, 5.5, 0.5, 45, 180), ("18x11", 12, 4.5, 6, 6.6, 0.5, 50, 200),
                    ("20x12", 12, 4.5, 6, 6.6, 0.5, 56, 220), ("22x14", 12, 4.5, 6, 6.6, 0.5, 63, 250),
                    ("25x14", 15, 6, 8, 9, 0.5, 70, 280), ("28x16", 15, 6, 8, 9, 0.5, 80, 320),
                    ("32x18", 18, 7, 10, 11, 0.5, 90, 360), ("36x20", 22, 8, 12, 14, 1.0, 100, 400),
                    ("40x22", 22, 8, 12, 14, 1.0, 100, 400), ("45x25", 22, 8, 12, 14, 1.0, 110, 450),
                }.ToDictionary(x => x.sz, x =>
                {
                    var wh = ParsePair(x.sz);
                    var ch = keySizes.First(k => k.sz == x.sz).c;
                    var ls = Slice(KeyLengths, x.min, x.max);
                    return new Row([ch, x.bore, wh[0], wh[1], x.hd, x.ihd, x.ohd, x.c1], ls, ls.Select(s =>
                    {
                        var l = int.Parse(s, CultureInfo.InvariantCulture);
                        var endOff = x.sz == "8x7" && l == 90 ? 10.0 : featherEndOffset[l];
                        var innerDist = l == 125 ? 62.0 : l / 2.0;
                        var outerDist = x.sz == "8x7" && l == 90 ? 54.0 : l - 2 * endOff;
                        return new[] { outerDist, innerDist, endOff };
                    }).ToArray());
                })),

            new("key", ["thin_a", "thin_b", "thin_c"], "Thin flat keys GB", "GB1567-79", ["width", "thickness", "chamfer_distance"], [],
                thinRows.ToDictionary(x => x.sz, x =>
                {
                    var wh = ParsePair(x.sz);
                    return new Row([wh[0], wh[1], x.c], Slice(KeyLengths, x.lmin, x.lmax));
                })),

            new("key", ["thin_fillet_b", "thin_fillet_c"], "Thin key_GB", "GB1566-2003", ["radius", "width", "height"], [],
                thinRows.ToDictionary(x => x.sz, x =>
                {
                    var wh = ParsePair(x.sz);
                    return new Row([x.r, wh[0], wh[1]], Slice(KeyLengths, x.lmin, x.lmax));
                })),

            new("key", ["wedge_a", "wedge_b", "wedge_c"], "Taper keys for general use GB", "GB1564-79", ["chamfer_distance", "width", "thickness"], [],
                keySizes.ToDictionary(x => x.sz, x =>
                {
                    var wh = ParsePair(x.sz);
                    return new Row([x.c, wh[0], wh[1]], Slice(KeyLengths, x.sz == "28x16" ? 90 : x.pmin, x.pmax));
                })),

            new("key", ["gib_head"], "Gib-head taper keys GB", "GB1565-79", ["width", "thickness", "head_height", "chamfer_distance"], [],
                keySizes.Where(x => x.headH.HasValue).ToDictionary(x => x.sz, x =>
                {
                    var wh = ParsePair(x.sz);
                    return new Row([wh[0], wh[1], x.headH!.Value, x.gibC!.Value],
                        Slice(KeyLengths, x.gmin, x.gmax, x.sz == "6x6" ? 20 : -1));
                })),

            new("key", ["tangential"], "chip key GB", "GB 1974-80", ["width", "length", "thickness", "chamfer_distance"], [],
                new (int d, double w, double t, double c)[]
                {
                    (60, 19.3, 7, 0.6), (65, 20.1, 7, 0.6), (70, 21.0, 7, 0.6), (75, 23.2, 8, 0.6),
                    (80, 24.0, 8, 0.6), (85, 24.8, 8, 0.6), (90, 25.6, 8, 0.6), (95, 27.8, 9, 0.6),
                    (100, 28.6, 9, 0.6), (110, 30.1, 9, 0.6), (120, 33.2, 10, 1), (130, 34.6, 10, 1),
                    (140, 37.7, 11, 1), (150, 39.1, 11, 1), (160, 42.1, 12, 1), (170, 43.5, 12, 1),
                    (180, 44.9, 12, 1), (190, 49.6, 14, 1), (200, 51.0, 14, 1), (220, 57.1, 16, 1.6),
                    (240, 59.9, 16, 1.6), (250, 64.6, 18, 1.6), (260, 66.0, 18, 1.6), (280, 72.1, 20, 2.5),
                    (300, 74.8, 20, 2.5), (320, 81.0, 22, 2.5), (340, 83.6, 22, 2.5), (360, 93.2, 26, 2.5),
                    (380, 95.9, 26, 2.5), (400, 98.6, 26, 2.5), (420, 108.2, 30, 3), (450, 112.3, 30, 3),
                    (480, 123.1, 34, 3), (500, 125.9, 34, 3), (530, 136.7, 38, 3), (560, 140.8, 38, 3),
                    (600, 153.1, 42, 3), (630, 157.1, 42, 3),
                }.ToDictionary(x => x.d.ToString(CultureInfo.InvariantCulture), x => new Row([x.w, 100, x.t, x.c], []))),

            // Reinforced tangential keys follow w = 0.3*d, l = 100, t = 0.1*d across all 34 shaft diameters.
            new("key", ["tangential_reinforced"], "press chip key GB", "GB 1974-80", ["width", "length", "thickness", "chamfer_distance"], [],
                new[]
                {
                    100, 110, 120, 130, 140, 150, 160, 170, 180, 190, 200, 220, 240, 250, 260, 280, 300,
                    320, 340, 360, 380, 400, 420, 450, 480, 500, 530, 560, 600, 630, 710, 800, 900, 1000,
                }.ToDictionary(d => d.ToString(CultureInfo.InvariantCulture), d =>
                {
                    double c = d <= 140 ? 1 : d <= 180 ? 1.6 : d <= 260 ? 2.5 : d <= 420 ? 3 : d <= 560 ? 4 : d <= 800 ? 5 : 7;
                    return new Row([Math.Round(0.3 * d, 4), 100, Math.Round(0.1 * d, 4), c], []);
                })),

            new("key", ["woodruff"], "Woodruff keys GB", "GB1099-79", ["chamfer_distance", "width", "thickness", "diameter"], [],
                new[]
                {
                    "1x1.4x4", "1.5x2.6x7", "2x2.6x7", "2x3.7x10", "2.5x3.7x10", "3x5x13", "3x6.5x16",
                    "4x6.5x16", "4x7.5x19", "5x6.5x16", "5x7.5x19", "5x9x22", "6x9x22", "6x10x25",
                    "8x11x28", "10x13x32",
                }.ToDictionary(sz => sz, sz =>
                {
                    var p = sz.Split('x').Select(v => double.Parse(v, CultureInfo.InvariantCulture)).ToArray();
                    var c = p[0] <= 3 ? 0.25 : p[0] <= 6 ? 0.4 : 0.6;
                    return new Row([c, p[0], p[1], p[2]], []);
                })),

            new("key", ["spline"], "Straight-sided spline GB", "GB1144-87",
                ["tooth_qty", "inside_diameter", "outside_diameter", "spline_width"], [],
                new (string sz, int min, int max)[]
                {
                    ("6x23x26x6", 10, 80), ("6x26x30x6", 10, 80), ("6x28x32x7", 10, 80), ("8x32x36x6", 10, 80),
                    ("8x36x40x7", 22, 120), ("8x42x46x8", 22, 120), ("8x46x50x9", 22, 120), ("8x52x58x10", 22, 120),
                    ("8x56x62x10", 22, 120), ("8x62x68x12", 22, 120), ("10x72x78x12", 32, 120),
                    ("10x82x88x12", 32, 200), ("10x92x98x14", 32, 200), ("10x102x108x16", 32, 200), ("10x112x120x18", 32, 200),
                }.ToDictionary(x => x.sz, x =>
                {
                    var p = x.sz.Split('x').Select(v => double.Parse(v, CultureInfo.InvariantCulture)).ToArray();
                    return new Row(p, Slice(SplineLengths, x.min, x.max));
                })),
        ];
    }
}
