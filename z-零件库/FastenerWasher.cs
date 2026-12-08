using System.Globalization;

namespace Compago;

internal static class FastenerWasher
{
    internal static readonly double SlitRadians = 8 * Math.PI / 180;

    internal static Shape BuildFlat(Geometry geometry, double boreMm, double outsideMm, double thicknessMm,
        double chamferMm = 0)
    {
        if (chamferMm > 0)
        {
            var bore = boreMm / 2;
            var outside = outsideMm / 2;
            return geometry.RevolveProfile([bore, 0, outside, 0, outside, thicknessMm - chamferMm,
                outside - chamferMm, thicknessMm, bore, thicknessMm]);
        }
        return geometry.Cut(geometry.Cylinder(outsideMm, 0, thicknessMm),
            geometry.Cylinder(boreMm, -1, thicknessMm + 2));
    }

    internal static Shape BuildSpring(Geometry geometry, double boreMm, double sectionWidthMm,
        double thicknessMm, double freeHeightMm) =>
        geometry.HelicalRing(boreMm / 2, boreMm / 2 + sectionWidthMm, thicknessMm, freeHeightMm - thicknessMm, SlitRadians);
}

internal static class ToolboxWasher
{
    internal static Shape Build(Geometry g, double outside, double bore, double height,
        int slitSide, double slitAngleDeg, double slitOffsetMm, double slitWidthMm)
    {
        var washer = FastenerWasher.BuildFlat(g, boreMm: bore, outsideMm: outside, thicknessMm: height);
        double angle = slitAngleDeg * Math.PI / 180;
        if (slitSide != 0)
        {
            // SlotOffset is measured normal to the cut plane at the top face.
            double reach = outside + height;
            var cutter = g.Box(slitOffsetMm, slitSide > 0 ? 0 : -reach, -reach,
                slitWidthMm, reach, 2 * reach);
            washer = g.Cut(washer, g.Reorient(cutter, 0, 1, 0, angle, 0, 0, height));
        }
        return washer;
    }
}

internal static class WasherSpecs
{
    internal sealed record Family(string Id, string Title, string Standard, string Reference);
    internal sealed record Spec(Family Family, decimal Nominal, decimal Bore, decimal Outside, decimal Thickness,
        decimal? FreeHeight = null, ToolboxGeometry? Toolbox = null, FlatLockRow? FlatLock = null)
    {
        internal string Size => SizeName(Nominal);
        internal string ProductName => $"Washer-{Family.Id}-{Size}";
    }

    internal sealed record ToolboxForm(string Template, int SlotSide, double SlotAngleDeg, double SlotOffset);
    internal sealed record ToolboxGeometry(ToolboxForm Form, double SlotWidth)
    {
        internal double ExpectedDepth(double outside, double height)
        {
            if (Form.SlotSide == 0) return outside;
            double angle = Form.SlotAngleDeg * Math.PI / 180;
            double cos = Math.Cos(angle), sin = Math.Sin(angle);
            double gapLeft = Form.SlotOffset / cos;
            double gapRight = (Form.SlotOffset + SlotWidth - height * sin) / cos;
            if (gapLeft > 0 || gapRight < 0 || gapLeft >= gapRight) return outside;
            double x = Math.Min(-gapLeft, gapRight);
            double r = outside / 2;
            return r + Math.Sqrt(r * r - x * x);
        }
    }

    internal sealed record FlatLockRow(double Bore, double Outside, double Thickness,
        double Chamfer = 0, int Teeth = 0, double TabWidth = 0, double TabHeight = 0,
        double BendRadius = 0, double TabDrop = 0, double? TabLength = null,
        double? SecondTabLength = null, double? BodyWidth = null, double? CornerRadius = null,
        double? PitchDiameter = null, double? HoleToTab = null);

    internal static string[] Types() => Specs.Select(spec => spec.Family.Id).Distinct().ToArray();

    internal static string FromNominal(string value)
    {
        if (!decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var nominal) || nominal <= 0)
            throw new ArgumentException("nominal_mm 应为正数，例如 2.5 或 10。");
        return SizeName(nominal);
    }

    internal static Spec Resolve(string size, string type)
    {
        var options = ForType(type);
        return options.FirstOrDefault(spec => string.Equals(spec.Size, size, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"{options[0].Family.Title}未收录 {size}，可选 {string.Join("、", options.Select(spec => spec.Size))}。");
    }

    internal static Spec[] ForType(string type)
    {
        var options = Specs.Where(spec => string.Equals(spec.Family.Id, type, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (options.Length == 0)
            throw new ArgumentException($"垫圈类型 {type} 未收录，可选 {string.Join("、", Types())}。");
        return options;
    }

    internal static string SizeName(decimal diameter) => "M" + diameter.ToString("G29", CultureInfo.InvariantCulture);

    private static readonly (decimal Nom, decimal Bore, decimal Out, decimal Thk)[] Flat2002 =
    [
        (1.6m, 1.7m, 4m, 0.3m), (2m, 2.2m, 5m, 0.3m), (2.5m, 2.7m, 6m, 0.5m), (3m, 3.2m, 7m, 0.5m),
        (3.5m, 3.7m, 8m, 0.5m), (4m, 4.3m, 9m, 0.8m), (5m, 5.3m, 10m, 1m), (6m, 6.4m, 12m, 1.6m),
        (8m, 8.4m, 16m, 1.6m), (10m, 10.5m, 20m, 2m), (12m, 13m, 24m, 2.5m), (14m, 15m, 28m, 2.5m),
        (16m, 17m, 30m, 3m), (18m, 19m, 34m, 3m), (20m, 21m, 37m, 3m), (22m, 23m, 39m, 3m),
        (24m, 25m, 44m, 4m), (27m, 28m, 50m, 4m), (30m, 31m, 56m, 4m), (33m, 34m, 60m, 5m),
        (36m, 37m, 66m, 5m), (39m, 42m, 72m, 6m), (42m, 45m, 78m, 8m), (45m, 48m, 85m, 8m),
        (48m, 52m, 92m, 8m), (52m, 56m, 98m, 8m), (56m, 62m, 105m, 10m), (60m, 66m, 110m, 10m),
        (64m, 70m, 115m, 10m),
    ];

    private static readonly (decimal Nom, decimal Bore, decimal Out, decimal Thk)[] Large2002 =
    [
        (3m, 3.2m, 9m, 0.8m), (3.5m, 3.7m, 11m, 0.8m), (4m, 4.3m, 12m, 1m), (5m, 5.3m, 15m, 1m),
        (6m, 6.4m, 18m, 1.6m), (8m, 8.4m, 24m, 2m), (10m, 10.5m, 30m, 2.5m), (12m, 13m, 37m, 3m),
        (14m, 15m, 44m, 3m), (16m, 17m, 50m, 3m), (18m, 19m, 56m, 4m), (20m, 21m, 60m, 4m),
        (22m, 23m, 66m, 5m), (24m, 25m, 72m, 5m), (27m, 30m, 85m, 6m), (30m, 33m, 92m, 6m),
        (33m, 36m, 105m, 6m), (36m, 39m, 110m, 8m),
    ];

    private static readonly (decimal Nom, decimal Bore, decimal Thk)[] Spring2025 =
    [
        (1.6m, 1.7m, 0.5m), (2m, 2.1m, 0.5m), (2.5m, 2.6m, 0.65m), (3m, 3.1m, 0.8m), (4m, 4.1m, 1.1m),
        (5m, 5.1m, 1.3m), (6m, 6.1m, 1.6m), (8m, 8.1m, 2.1m), (10m, 10.2m, 2.6m), (12m, 12.2m, 3.1m),
        (14m, 14.2m, 3.6m), (16m, 16.2m, 4.1m), (18m, 18.2m, 4.5m), (20m, 20.2m, 5m), (22m, 22.3m, 5.5m),
        (24m, 24.3m, 6m), (27m, 27.3m, 6.8m), (30m, 30.3m, 7.5m), (33m, 33.3m, 8.5m), (36m, 36.3m, 9m),
        (39m, 39.3m, 10m), (42m, 42.3m, 10.5m), (45m, 45.3m, 11m), (48m, 48.3m, 12m),
    ];

    // Bore lookup shared by spring_standard_1987, spring_light, saddle_spring and spring_heavy.
    private static readonly Dictionary<decimal, decimal> ToolboxSpringBore = new()
    {
        [2m] = 2.35m, [2.5m] = 2.85m, [3m] = 3.4m, [4m] = 4.4m, [5m] = 5.4m, [6m] = 6.68m, [8m] = 8.68m,
        [10m] = 10.9m, [12m] = 12.9m, [14m] = 14.9m, [16m] = 16.9m, [18m] = 19.04m, [20m] = 21.04m,
        [22m] = 23.34m, [24m] = 25.5m, [27m] = 28.5m, [30m] = 31.5m, [33m] = 34.7m, [36m] = 37.7m,
        [39m] = 40.7m, [42m] = 43.7m, [45m] = 46.7m, [48m] = 49.7m,
    };

    internal static readonly Spec[] Specs = [.. BuildSeriesSpecs(), .. BuildFlatLockSpecs()];

    private static IEnumerable<Spec> BuildSeriesSpecs()
    {
        Family flatFamily = new("flat", "平垫", "GB/T 97.1-2002", "https://openstd.samr.gov.cn/bzgk/std/newGbInfo?hcno=199E0585386FDF8B9CACF6225BA5F924");
        foreach (var row in Flat2002)
            yield return new(flatFamily, row.Nom, row.Bore, row.Out, row.Thk);

        Family largeFamily = new("large", "大平垫", "GB/T 96.1-2002", "https://std.samr.gov.cn/gb/search/gbDetailedCNF?id=71F772D7A507D3A7E05397BE0A0AB82A");
        foreach (var row in Large2002)
            yield return new(largeFamily, row.Nom, row.Bore, row.Out, row.Thk);

        Family springFamily = new("spring", "标准型开口弹垫", "GB/T 93-2025", "https://openstd.samr.gov.cn/bzgk/std/newGbInfo?hcno=1695AAD378704E588819B9F77D874992");
        foreach (var row in Spring2025)
            yield return new(springFamily, row.Nom, row.Bore, row.Bore + 2 * row.Thk, row.Thk, 2 * row.Thk);

        // GB/T 93-1987 shares thickness progression with GB/T 93-2025, OD = bore + 2*t, and H = round(2.5*t, 2).
        Family ss87Family = new("spring_standard_1987", "标准型弹簧垫圈", "GB/T 93-1987", "Spring lock washers--Normal type GB");
        foreach (var row in Spring2025.Skip(1))
        {
            var bore = ToolboxSpringBore[row.Nom];
            decimal? slit = row.Nom == 2.5m ? 0.33m : null;
            var width = slit ?? 0.5m * row.Thk;
            var angle = slit.HasValue ? Math.Asin((double)(width / row.Thk)) * 180 / Math.PI : 30d;
            yield return new(ss87Family, row.Nom, bore, bore + 2 * row.Thk, row.Thk,
                Math.Round(2.5m * row.Thk, 2, MidpointRounding.AwayFromZero),
                new(new(ss87Family.Reference, 1, angle, 0), (double)width));
        }

        // Light, saddle_spring, and wave_spring share section width and thickness across M3-M30.
        (decimal Nom, decimal Out, decimal Thk, decimal SaddleFH, decimal WaveBore, decimal WaveFH)[] lightFamilyRows =
        [
            (3m, 5.4m, 0.6m, 1.3m, 3.1m, 1.1m), (4m, 6.8m, 0.8m, 1.4m, 4.1m, 1.2m),
            (5m, 8.4m, 1.1m, 1.7m, 5.1m, 1.5m), (6m, 10.68m, 1.3m, 2.2m, 6.1m, 2m),
            (8m, 13.68m, 1.6m, 2.75m, 8.1m, 2.45m), (10m, 16.9m, 2m, 3.15m, 10.2m, 2.85m),
            (12m, 19.9m, 2.5m, 3.65m, 12.2m, 3.35m), (14m, 22.9m, 3m, 4.3m, 14.2m, 3.9m),
            (16m, 25.9m, 3.2m, 5.1m, 16.2m, 4.5m), (18m, 29.04m, 3.6m, 5.1m, 18.2m, 4.5m),
            (20m, 32.04m, 4m, 5.9m, 20.2m, 5.1m), (22m, 35.34m, 4.5m, 5.9m, 22.5m, 5.1m),
            (24m, 39.5m, 5m, 7.5m, 24.5m, 6.5m), (27m, 44.5m, 5.5m, 7.5m, 27.5m, 6.5m),
            (30m, 49.5m, 6m, 10.5m, 30.5m, 9.5m),
        ];
        Family lightFamily = new("spring_light", "轻型弹簧垫圈", "GB/T 859-1987", "Single coil lock washers Light type GB");
        foreach (var r in lightFamilyRows)
            yield return new(lightFamily, r.Nom, ToolboxSpringBore[r.Nom], r.Out, r.Thk, 2.5m * r.Thk,
                new(new(lightFamily.Reference, 1, 30, 0), (double)(0.5m * r.Thk)));

        Family saddleElastic = new("saddle_elastic", "鞍形弹性垫圈", "GB/T 860-1987", "Curved spring washers GB");
        foreach (var (nom, bore, outside, thk) in new (decimal, decimal, decimal, decimal)[]
        {
            (2m, 2.45m, 4.5m, 1m), (2.5m, 2.95m, 5.5m, 1.1m), (3m, 3.5m, 6m, 1.3m), (4m, 4.6m, 8m, 1.6m),
            (5m, 5.6m, 10m, 1.8m), (6m, 6.76m, 11m, 2.2m), (8m, 8.76m, 15m, 3.4m), (10m, 10.93m, 18m, 4m),
        })
            yield return new(saddleElastic, nom, bore, outside, thk, Toolbox: new(new(saddleElastic.Reference, 0, 0, 0), 0));

        Family waveElastic = new("wave_elastic", "波形弹性垫圈", "GB/T 955-1987", "Wave spring washers GB");
        foreach (var (nom, bore, outside, thk) in new (decimal, decimal, decimal, decimal)[]
        {
            (3m, 3.5m, 8m, 1.6m), (4m, 4.6m, 9m, 2m), (5m, 5.6m, 11m, 2.2m), (6m, 6.76m, 12m, 2.6m),
            (8m, 8.76m, 15m, 3m), (10m, 10.93m, 21m, 4.2m), (12m, 13.43m, 24m, 5m), (14m, 15.43m, 28m, 5.9m),
            (16m, 17.43m, 30m, 6.3m), (18m, 19.52m, 34m, 6.5m), (20m, 21.52m, 36m, 7.4m), (22m, 23.52m, 40m, 7.8m),
            (24m, 25.52m, 44m, 8.2m), (27m, 28.52m, 50m, 9.4m), (30m, 31.62m, 56m, 10m),
        })
            yield return new(waveElastic, nom, bore, outside, thk, Toolbox: new(new(waveElastic.Reference, 0, 0, 0), 0));

        Family saddleSpring = new("saddle_spring", "鞍形弹簧垫圈", "GB/T 7245-1987", "Curved single coil spring lock washers GB");
        foreach (var r in lightFamilyRows)
            yield return new(saddleSpring, r.Nom, ToolboxSpringBore[r.Nom], r.Out, r.Thk, r.SaddleFH,
                new(new(saddleSpring.Reference, -1, 0, -0.15), (double)(0.8m * r.Thk)));

        Family waveSpring = new("wave_spring", "波形弹簧垫圈", "GB/T 7246-1987", "Wave single coil spring lock washers GB");
        foreach (var r in lightFamilyRows)
        {
            var radialSpan = r.Out - ToolboxSpringBore[r.Nom];
            yield return new(waveSpring, r.Nom, r.WaveBore, r.WaveBore + radialSpan, r.Thk, r.WaveFH,
                new(new(waveSpring.Reference, -1, 0, -0.15), (double)(0.8m * r.Thk)));
        }

        Family heavyFamily = new("spring_heavy", "重型弹簧垫圈", "GB/T 7244-1987", "Heavy single coil spring lock washers GB");
        foreach (var (nom, outside, thk) in new (decimal, decimal, decimal)[]
        {
            (6m, 11.88m, 1.8m), (8m, 15.08m, 2.4m), (10m, 18.5m, 3m), (12m, 21.5m, 3.5m),
            (14m, 24.5m, 4.1m), (16m, 27.5m, 4.8m), (18m, 30.64m, 5.3m), (20m, 33.84m, 6m),
            (22m, 37.74m, 6.6m), (24m, 40.5m, 7.1m), (27m, 45.5m, 8m), (30m, 50.1m, 9m),
            (33m, 55.1m, 9.9m), (36m, 59.7m, 10.8m),
        })
            yield return new(heavyFamily, nom, ToolboxSpringBore[nom], outside, thk, 2.5m * thk,
                new(new(heavyFamily.Reference, 1, 20, -1.2), (double)(0.5m * thk)));
    }

    private static IEnumerable<Spec> BuildFlatLockSpecs()
    {
        Spec PlainSpec(Family family, decimal nom, decimal bore, decimal outside, decimal thk, double chamfer = 0) =>
            new(family, nom, bore, outside, thk, FlatLock: new((double)bore, (double)outside, (double)thk, Chamfer: chamfer));

        Family plainC = new("plain_c", "平垫圈 C 级", "GB/T 95-1985", "Plain washers--Product grade C GB");
        foreach (var (nom, bore, outside, thk) in new (decimal, decimal, decimal, decimal)[]
        {
            (5m, 5.5m, 10m, 1m), (6m, 6.6m, 12m, 1.6m), (8m, 9m, 16m, 1.6m), (10m, 11m, 20m, 2m),
            (12m, 13.5m, 24m, 2.5m), (16m, 17.5m, 30m, 3m), (20m, 22m, 37m, 3m), (24m, 26m, 44m, 4m),
            (30m, 33m, 56m, 4m), (36m, 39m, 66m, 5m), (42m, 45m, 78m, 8m), (48m, 52m, 92m, 8m),
            (56m, 62m, 105m, 10m), (64m, 70m, 115m, 10m), (1.6m, 1.8m, 4m, 0.3m), (2m, 2.4m, 5m, 0.3m),
            (2.5m, 2.9m, 6m, 0.5m), (3m, 3.4m, 7m, 0.5m), (4m, 4.5m, 9m, 0.8m),
        })
            yield return PlainSpec(plainC, nom, bore, outside, thk);

        // plain_chamfer_a shares Flat2002 M1.6-M36 (excluding 3.5, 18, 22, 27, 33) with Chamfer = 0.25 * Thickness.
        Family plainChamferA = new("plain_chamfer_a", "倒角型平垫圈 A 级", "GB/T 97.2-1985", "Plain washers-Chamfered--Normal series-A GB");
        decimal[] normalASizes = [1.6m, 2m, 2.5m, 3m, 4m, 5m, 6m, 8m, 10m, 12m, 14m, 16m, 20m, 24m, 30m, 36m, 42m, 48m, 56m, 64m];
        var flatByNom = Flat2002.ToDictionary(row => row.Nom);
        foreach (var nom in normalASizes[2..16].Concat(normalASizes[..2]))
        {
            var r = flatByNom[nom];
            yield return PlainSpec(plainChamferA, nom, r.Bore, r.Out, r.Thk, (double)r.Thk * 0.25);
        }

        // lock_round_nut: Bore = nominal + (<=52 ? 0.5 : 1), HoleToTab = nominal == 10 ? 8 : nominal - (<=72 ? 3 : 4).
        Family roundNut = new("lock_round_nut", "圆螺母用止动垫圈", "GB/T 858-1988", "Tab washers for round nut GB");
        foreach (var (nom, outside, thk, pd, tw, th) in new (decimal, double, double, double, double, double)[]
        {
            (10m,25,1,16,3.8,3), (12m,28,1,19,3.8,3), (14m,32,1,20,3.8,3), (16m,34,1,22,4.8,3),
            (18m,35,1,24,4.8,4), (20m,38,1,27,4.8,4), (22m,42,1,30,4.8,4), (24m,45,1,34,4.8,4),
            (25m,45,1,34,4.8,4), (27m,48,1,37,4.8,5), (30m,52,1,40,4.8,5), (33m,56,1.5,43,5.7,5),
            (35m,56,1.5,43,5.7,5), (36m,60,1.5,46,5.7,5), (39m,62,1.5,49,5.7,5), (40m,62,1.5,49,5.7,5),
            (42m,66,1.5,53,5.7,5), (45m,72,1.5,59,5.7,5), (48m,76,1.5,61,7.7,5), (50m,76,1.5,61,7.7,5),
            (52m,82,1.5,67,7.7,6), (55m,82,1.5,67,7.7,6), (56m,90,1.5,74,7.7,6), (60m,94,1.5,79,7.7,6),
            (64m,100,1.5,84,7.7,6), (65m,100,1.5,84,7.7,6), (68m,105,1.5,88,9.6,6), (72m,110,1.5,93,9.6,7),
            (75m,110,1.5,93,9.6,7), (76m,115,1.5,98,9.6,7), (80m,120,1.5,103,9.6,7), (85m,125,1.5,108,9.6,7),
            (90m,130,2,112,11.6,7), (95m,135,2,117,11.6,7), (100m,140,2,122,11.6,7), (105m,145,2,127,11.6,7),
            (110m,156,2,135,13.5,7), (115m,160,2,140,13.5,7), (120m,166,2,145,13.5,7), (125m,170,2,150,13.5,7),
            (130m,176,2,155,13.5,7), (140m,186,2,165,13.5,7), (150m,206,2.5,180,15.5,7), (160m,216,2.5,190,15.5,8),
            (170m,226,2.5,200,15.5,8), (180m,236,2.5,210,15.5,8), (190m,246,2.5,220,15.5,8), (200m,256,2.5,230,15.5,8),
        })
        {
            var bore = (double)nom + (nom <= 52m ? 0.5 : 1.0);
            var h2t = nom == 10m ? 8.0 : (double)nom - (nom <= 72m ? 3.0 : 4.0);
            yield return new(roundNut, nom, (decimal)bore, (decimal)outside, (decimal)thk,
                FlatLock: new(bore, outside, thk, TabWidth: tw, TabHeight: th, PitchDiameter: pd, HoleToTab: h2t));
        }

        Family plainLargeAC = new("plain_large_ac", "大垫圈 A 和 C 级", "GB/T 96-1985", "Plain washers--Large series--Grades A and C GB");
        foreach (var (nom, bore, outside, thk) in new (decimal, decimal, decimal, decimal)[]
        {
            (3m, 3.2m, 9m, 0.8m), (4m, 4.3m, 12m, 1m), (5m, 5.3m, 15m, 1.2m), (6m, 6.4m, 18m, 1.6m),
            (8m, 8.4m, 24m, 2m), (10m, 10.5m, 30m, 2.5m), (12m, 13m, 37m, 3m), (14m, 15m, 44m, 3m),
            (16m, 17m, 50m, 3m), (20m, 22m, 60m, 4m), (24m, 26m, 72m, 5m), (30m, 33m, 92m, 6m), (36m, 39m, 110m, 8m),
        })
            yield return PlainSpec(plainLargeAC, nom, bore, outside, thk);

        Family plainNormalA = new("plain_normal_a", "平垫圈 A 级", "GB/T 97.1-1985", "Plain washers--Normal series-A GB");
        foreach (var nom in normalASizes)
        {
            var r = flatByNom[nom];
            yield return PlainSpec(plainNormalA, nom, r.Bore, r.Out, r.Thk);
        }

        Family plainSmallA = new("plain_small_a", "小垫圈 A 级", "GB/T 848-1985", "Plain washers--Small series--Product grade A GB");
        foreach (var (nom, bore, outside, thk) in new (decimal, decimal, decimal, decimal)[]
        {
            (1.6m, 1.7m, 3.5m, 0.3m), (2m, 2.2m, 4.5m, 0.3m), (2.5m, 2.7m, 5m, 0.5m), (3m, 3.2m, 6m, 0.5m),
            (4m, 4.3m, 8m, 0.5m), (5m, 5.3m, 9m, 1m), (6m, 6.4m, 11m, 1.6m), (8m, 8.4m, 15m, 1.6m),
            (10m, 10.5m, 18m, 1.6m), (12m, 13m, 20m, 2m), (14m, 15m, 24m, 2.5m), (16m, 17m, 28m, 2.5m),
            (20m, 21m, 34m, 3m), (24m, 25m, 39m, 4m), (30m, 31m, 50m, 4m), (36m, 37m, 60m, 5m),
        })
            yield return PlainSpec(plainSmallA, nom, bore, outside, thk);

        // Three tab lock washers share Bore and Thickness progression across M2.5-M48; long & double share TabWidth & TabLength.
        (decimal Nom, double Bore, double OutL, double Thk, double TW, double TL, double BodyW, double LCR,
            double OutD, double TL2, double DCR, double OutE, double TWE, double TLE, double Drop)[] tabRows =
        [
            (2.5m, 2.95, 8, 0.4, 3, 10, 6, 2.5, 5, 4, 1, 10, 2, 3.5, 1.1),
            (3m, 3.5, 10, 0.4, 4, 12, 7, 2.5, 5, 5, 1, 12, 2.5, 4.5, 1.1),
            (4m, 4.5, 14, 0.4, 5, 14, 9, 2.5, 8, 7, 1, 14, 2.5, 5.5, 1.1),
            (5m, 5.6, 17, 0.5, 6, 16, 11, 2.5, 9, 8, 1, 17, 3.5, 7, 1.0),
            (6m, 6.76, 19, 0.5, 7, 18, 12, 4, 11, 9, 1, 19, 3.5, 7.5, 1.5),
            (8m, 8.76, 22, 0.5, 8, 20, 16, 4, 14, 11, 2, 22, 3.5, 8.5, 2.0),
            (10m, 10.93, 26, 0.5, 10, 22, 19, 6, 17, 13, 2, 26, 4.5, 10, 2.5),
            (12m, 13.43, 32, 1, 12, 28, 21, 10, 22, 16, 2, 32, 4.5, 12, 3.0),
            (14m, 15.43, 32, 1, 12, 28, 25, 10, 22, 16, 2, 32, 4.5, 12, 3.0),
            (16m, 17.43, 40, 1, 15, 32, 32, 10, 27, 20, 2, 40, 5.5, 15, 4.0),
            (18m, 19.52, 45, 1, 18, 36, 38, 10, 32, 22, 3, 45, 6, 18, 3.5),
            (20m, 21.52, 45, 1, 18, 36, 38, 10, 32, 22, 3, 45, 6, 18, 3.5),
            (22m, 23.52, 50, 1, 20, 42, 39, 10, 36, 25, 3, 50, 7, 20, 4.0),
            (24m, 25.52, 50, 1, 20, 42, 42, 10, 36, 25, 3, 50, 7, 20, 4.0),
            (27m, 28.52, 58, 1.5, 24, 48, 48, 16, 41, 30, 3, 58, 8, 23, 4.5),
            (30m, 31.62, 63, 1.5, 26, 52, 55, 16, 46, 32, 3, 63, 8, 25, 5.0),
            (36m, 37.62, 75, 1.5, 30, 62, 65, 16, 55, 38, 3, 75, 11, 31, 5.0),
            (42m, 43.62, 88, 1.5, 35, 70, 78, 16, 65, 44, 4, 88, 11, 36, 6.5),
            (48m, 50.62, 100, 1.5, 40, 80, 90, 16, 75, 50, 4, 100, 13, 40, 8.5),
        ];

        Family longTab = new("lock_long_tab", "单耳止动垫圈", "GB/T 854-1988", "Tab washers--Long tab GB");
        foreach (var r in tabRows)
            yield return new(longTab, r.Nom, (decimal)r.Bore, (decimal)r.OutL, (decimal)r.Thk,
                FlatLock: new(r.Bore, r.OutL, r.Thk, TabWidth: r.TW, TabLength: r.TL, BodyWidth: r.BodyW, CornerRadius: r.LCR));

        Family doubleTab = new("lock_double_tab", "双耳止动垫圈", "GB/T 855-1988", "Double tab washers GB");
        foreach (var r in tabRows)
            yield return new(doubleTab, r.Nom, (decimal)r.Bore, (decimal)r.OutD, (decimal)r.Thk,
                FlatLock: new(r.Bore, r.OutD, r.Thk, TabWidth: r.TW, TabLength: r.TL, SecondTabLength: r.TL2, CornerRadius: r.DCR));

        Family externalTab = new("lock_external_tab", "外舌止动垫圈", "GB/T 856-1988", "External tab washers GB");
        foreach (var r in tabRows)
            yield return new(externalTab, r.Nom, (decimal)r.Bore, (decimal)r.OutE, (decimal)r.Thk,
                FlatLock: new(r.Bore, r.OutE, r.Thk, TabWidth: r.TWE, BendRadius: 0.5, TabDrop: r.Drop, TabLength: r.TLE));

        Family plainExtraLarge = new("plain_extra_large_c", "特大垫圈 C 级", "GB/T 5286-2001", "Plain washers Extra large series Product grade C GB");
        foreach (var (nom, bore, outside, thk) in new (decimal, decimal, decimal, decimal)[]
        {
            (5m, 5.5m, 18m, 2m), (6m, 6.6m, 22m, 2m), (8m, 9m, 28m, 3m), (10m, 11m, 34m, 3m),
            (12m, 13.5m, 44m, 4m), (14m, 15.5m, 50m, 4m), (16m, 17.5m, 56m, 5m), (20m, 22m, 72m, 6m),
            (24m, 26m, 85m, 6m), (30m, 33m, 105m, 6m), (36m, 39m, 125m, 8m),
        })
            yield return PlainSpec(plainExtraLarge, nom, bore, outside, thk);

        Family plainPin = new("plain_pin", "销轴用平垫圈", "GB/T 848-2002", "Plain washers for clevis pins GB");
        foreach (var (nom, bore, outside, thk) in new (decimal, decimal, decimal, decimal)[]
        {
            (3m, 3.14m, 6m, 0.8m), (4m, 4.18m, 8m, 0.8m), (5m, 5.18m, 10m, 1m), (6m, 6.18m, 12m, 1.6m),
            (8m, 8.22m, 15m, 2m), (10m, 10.22m, 18m, 2.5m), (12m, 12.27m, 20m, 3m), (14m, 14.27m, 22m, 3m),
            (16m, 16.27m, 24m, 3m), (18m, 18.27m, 28m, 4m), (20m, 20.33m, 30m, 4m), (22m, 22.33m, 34m, 4m),
            (24m, 24.33m, 37m, 4m), (25m, 25.33m, 38m, 4m), (27m, 27.52m, 39m, 5m), (28m, 28.52m, 40m, 5m),
            (30m, 30.52m, 44m, 5m), (32m, 32.62m, 46m, 5m), (33m, 33.62m, 47m, 5m), (36m, 36.62m, 50m, 6m),
            (40m, 40.62m, 56m, 6m), (45m, 45.62m, 60m, 6m), (50m, 50.62m, 66m, 8m), (55m, 55.74m, 72m, 8m),
            (60m, 60.74m, 78m, 10m), (70m, 70.74m, 92m, 10m), (80m, 80.74m, 98m, 12m), (90m, 90.87m, 110m, 12m),
            (100m, 100.87m, 120m, 12m),
        })
            yield return PlainSpec(plainPin, nom, bore, outside, thk);

        // Four toothed/serrated lock washer families share the exact same 13 (Nom, Bore, Out, Thk) rows.
        (decimal Nom, double Bore, double Out, double Thk)[] toothedBase =
        [
            (2m, 2.45, 4.5, 0.3), (2.5m, 2.95, 5.5, 0.3), (3m, 3.5, 6, 0.4), (4m, 4.6, 8, 0.5),
            (5m, 5.6, 10, 0.6), (6m, 6.76, 11, 0.6), (8m, 8.76, 15, 0.8), (10m, 10.93, 18, 1),
            (12m, 12.93, 20.5, 1), (14m, 14.93, 24, 1.2), (16m, 16.93, 26, 1.2), (18m, 19.52, 30, 1.5),
            (20m, 21.52, 33, 1.5),
        ];
        int[] radialTeeth = [6, 6, 6, 8, 8, 8, 8, 9, 10, 10, 12, 12, 12];
        int[] internalSerratedTeeth = [7, 7, 7, 8, 8, 9, 10, 12, 12, 14, 14, 14, 16];
        int[] externalSerratedTeeth = [9, 9, 9, 11, 11, 12, 14, 16, 16, 18, 18, 18, 20];
        foreach (var (family, teethList) in new (Family, int[])[]
        {
            (new("lock_internal_tooth", "内齿锁紧垫圈", "GB/T 861.1-1987", "Toothed lock washers--Internal teeth GB"), radialTeeth),
            (new("lock_internal_serrated", "内锯齿锁紧垫圈", "GB/T 861.2-1987", "Toothed lock washers--Internal serrated GB"), internalSerratedTeeth),
            (new("lock_external_tooth", "外齿锁紧垫圈", "GB/T 862.1-1987", "Toothed lock washers--External teeth GB"), radialTeeth),
            (new("lock_external_serrated", "外锯齿锁紧垫圈", "GB/T 862.2-1987", "Toothed lock washers--External serrated GB"), externalSerratedTeeth),
        })
            for (int i = 0; i < toothedBase.Length; i++)
            {
                var r = toothedBase[i];
                yield return new(family, r.Nom, (decimal)r.Bore, (decimal)r.Out, (decimal)r.Thk,
                    FlatLock: new(r.Bore, r.Out, r.Thk, Teeth: teethList[i]));
            }

        // Two countersunk lock washer families share the exact same 7 (Nom, Bore, Out, Thk) rows.
        (decimal Nom, double Bore, double Out, double Thk)[] countersunkBase =
        [
            (3m, 3.5, 6, 0.4), (4m, 4.6, 8, 0.5), (5m, 5.6, 9.8, 0.6), (6m, 6.76, 11.8, 0.6),
            (8m, 8.76, 15.3, 0.8), (10m, 10.93, 19, 1), (12m, 12.93, 23, 1),
        ];
        int[] countersunkToothTeeth = [6, 8, 8, 10, 10, 10, 10];
        int[] countersunkSerratedTeeth = [12, 14, 14, 16, 18, 20, 26];
        foreach (var (family, teethList) in new (Family, int[])[]
        {
            (new("lock_countersunk_tooth", "锥形齿锁紧垫圈", "GB/T 956.1-1987", "Countersunk toothed lock washers GB"), countersunkToothTeeth),
            (new("lock_countersunk_serrated", "锥形锯齿锁紧垫圈", "GB/T 956.2-1987", "Countersunk serrated lock washers GB"), countersunkSerratedTeeth),
        })
            for (int i = 0; i < countersunkBase.Length; i++)
            {
                var r = countersunkBase[i];
                yield return new(family, r.Nom, (decimal)r.Bore, (decimal)r.Out, (decimal)r.Thk,
                    FlatLock: new(r.Bore, r.Out, r.Thk, Teeth: teethList[i]));
            }
    }
}
