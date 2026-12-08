namespace Compago;

internal static class SealORing
{
    internal static Shape Build(Geometry geometry, double insideDiameterMm, double crossSectionMm)
    {
        var minorRadius = crossSectionMm / 2;
        return geometry.Torus(minorRadius, insideDiameterMm / 2 + minorRadius, minorRadius);
    }
}

internal static class ORingSpecs
{
    internal const string Standard = "GB/T 3452.1-2005";

    internal sealed record Row(string Series, double InsideDiameter, double CrossSection)
    {
        internal string Size => FormattableString.Invariant($"{InsideDiameter}x{CrossSection}");
        internal string Name => $"o-ring-{Series}-{Size}";
        internal double OutsideDiameter => InsideDiameter + 2 * CrossSection;
    }

    // GB/T 3452.1 shares preferred R-series inside diameters across cross sections; A omits finer steps on small rings.
    private static readonly double[] AerospaceDiameters =
    [
        1.8, 2, 2.24, 2.5, 2.8, 3.15, 3.55, 3.75, 4, 4.5, 4.87, 5, 5.15, 5.3, 5.6, 6, 6.3, 6.7, 6.9, 7.1, 7.5,
        8, 8.5, 8.75, 9, 9.5, 10, 10.6, 11.2, 11.8, 12.5, 13.2, 14, 15, 16, 17, 18, 19, 20, 21.2, 22.4, 23.6,
        25, 25.8, 26.5, 28, 30, 31.5, 32.5, 33.5, 34.5, 35.5, 36.5, 37.5, 38.7, 40, 41.2, 42.5, 43.7, 45, 46.2,
        47.5, 48.7, 50, 51.5, 53, 54.5, 56, 58, 60, 61.5, 63, 65, 67, 69, 71, 73, 75, 77.5, 80, 82.5, 85, 87.5,
        90, 92.5, 95, 97.5, 100, 103, 106, 109, 112, 115, 118, 122, 125, 128, 132, 136, 140, 145, 150, 155, 160,
        165, 170, 175, 180, 185, 190, 195, 200, 206, 212, 218, 224, 230, 236, 243, 250, 258, 265, 272, 280, 290,
        300, 307, 315, 325, 335, 345, 355, 365, 375, 387, 400,
    ];

    private static readonly double[] GeneralOnlyDiameters =
    [
        4.75, 9.75, 11.6, 12.1, 12.8, 14.5, 15.5, 20.6, 23, 24.3, 27.3, 29, 142.5, 147.5, 152.5, 157.5, 162.5,
        167.5, 172.5, 177.5, 182.5, 187.5, 203, 214, 227, 239, 254, 261, 268, 276, 283, 286, 295, 303, 311, 320,
        330, 340, 350, 360, 370, 379, 383, 391, 395, 406, 412, 415, 418, 419, 433, 437, 443, 450, 456, 462, 466,
        470, 475, 479, 483, 487, 493, 500, 508, 515, 523, 530, 538, 545, 553, 560, 570, 580, 590, 600, 608, 615,
        623, 630, 640, 650, 660, 670,
    ];

    private static readonly double[] GeneralDiameters = AerospaceDiameters
        .Where(diameter => diameter != 224)
        .Concat(GeneralOnlyDiameters)
        .Order()
        .ToArray();

    private static readonly double[] IntermediateR40 = [77.5, 82.5, 87.5, 92.5, 97.5, 103, 109, 115, 122];

    private sealed record SeriesRule(string Series, double CrossSection, double[] Pool, double Min, double Max, double[] Skip);

    private static readonly SeriesRule[] Rules =
    [
        new("A", 1.8, AerospaceDiameters, 1.8, 125, [25.8, 46.2, 48.7, 51.5, 54.5, 58, 61.5, 65, 69, 73, .. IntermediateR40]),
        new("A", 2.65, AerospaceDiameters, 4.5, 355, [4.87, 5, 5.15, 5.6, 6.3, 6.7, 7.1, 7.5, 8.5, 8.75, .. IntermediateR40, 128, 136, 206, 243, 272, 325, 345]),
        new("A", 3.55, AerospaceDiameters, 14, 200, []),
        new("A", 5.3, AerospaceDiameters, 37.5, 400, []),
        new("A", 7.0, AerospaceDiameters, 109, 400, []),
        new("G", 1.8, GeneralDiameters, 1.8, 50, []),
        new("G", 2.65, GeneralDiameters, 10.6, 150, []),
        new("G", 3.55, GeneralDiameters, 18, 200, []),
        new("G", 5.3, GeneralDiameters, 40, 400, []),
        new("G", 7.0, GeneralDiameters, 109, 670, [160]),
    ];

    private static readonly Row[] Rows = Rules.SelectMany(rule => rule.Pool
        .Where(diameter => diameter >= rule.Min && diameter <= rule.Max && !rule.Skip.Contains(diameter))
        .Select(diameter => new Row(rule.Series, diameter, rule.CrossSection))).ToArray();

    internal static string[] Series() => Rules.Select(rule => rule.Series).Distinct().ToArray();

    internal static Row Resolve(string series, string size)
    {
        var row = Rows.FirstOrDefault(row =>
            string.Equals(row.Series, series, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(row.Size, size, StringComparison.OrdinalIgnoreCase));
        return row ?? throw new ArgumentException($"O 型圈 {series} 系列未收录 {size}。请选择该系列的目录规格。");
    }
}
