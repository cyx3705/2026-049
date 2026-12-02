using System.Text.Json;

namespace Compago;

internal static class SealSpecs
{
    internal sealed record Row(string Type, string Size, double GrooveRadius, int Section,
        Dictionary<string, double> Dimensions)
    {
        internal string Name => $"seal-{Type}-{Size}";
        internal string Standard => Type switch
        {
            "FA" or "FB" or "FC" => "GB/T 10708.3-2000",
            "Y_piston" or "Y_rod" => "GB/T 10708.1-2000",
            "G" or "S" => "GB/T 10708.2-2000",
            _ => throw new InvalidDataException(Type)
        };
    }

    private sealed record Catalog(double[][][] Sections, Row[] Rows);
    private static readonly Catalog Data = Read();
    private static Catalog Read()
    {
        using var stream = typeof(SealSpecs).Assembly.GetManifestResourceStream("Compago.SealCatalog.json")
            ?? throw new InvalidDataException("Missing seal catalog");
        return JsonSerializer.Deserialize<Catalog>(stream) ?? throw new InvalidDataException("Empty seal catalog");
    }

    internal static string[] Types() => Data.Rows.Select(r => r.Type).Distinct().ToArray();
    internal static string[] Sizes() => Data.Rows.Select(r => r.Size).Distinct().ToArray();

    internal static Row Resolve(string type, string size)
    {
        var family = Data.Rows.Where(r => string.Equals(r.Type, type, StringComparison.OrdinalIgnoreCase)).ToArray();
        return family.FirstOrDefault(r => string.Equals(r.Size, size, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException(family.Length == 0 ? $"密封型式可选 {string.Join("、", Types())}"
                : $"{type} 未收录 {size}。规格可选 {string.Join("、", family.Select(r => r.Size))}");
    }

    // Each start vertex is followed by an optional point on the circular arc to the next vertex.
    internal static double[][] Meridian(Row row) => Data.Sections[row.Section];
}
