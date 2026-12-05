using System.Text.Json;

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

    private sealed record SizeGroup(double CrossSection, double[] InsideDiameters);
    private static readonly Row[] Rows = ReadCatalog();

    internal static string[] Series() => Rows.Select(row => row.Series).Distinct().ToArray();

    internal static Row Resolve(string series, string size)
    {
        var row = Rows.FirstOrDefault(row =>
            string.Equals(row.Series, series, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(row.Size, size, StringComparison.OrdinalIgnoreCase));
        return row ?? throw new ArgumentException($"O 型圈 {series} 系列未收录 {size}。请选择该系列的目录规格。");
    }

    private static Row[] ReadCatalog()
    {
        using var stream = typeof(ORingSpecs).Assembly.GetManifestResourceStream("Compago.ORingCatalog.json")
            ?? throw new InvalidDataException("Missing O-ring catalog.");
        var catalog = JsonSerializer.Deserialize<Dictionary<string, SizeGroup[]>>(stream)
            ?? throw new InvalidDataException("Empty O-ring catalog.");
        return catalog.SelectMany(series => series.Value.SelectMany(group => group.InsideDiameters
            .Select(diameter => new Row(series.Key, diameter, group.CrossSection)))).ToArray();
    }
}
