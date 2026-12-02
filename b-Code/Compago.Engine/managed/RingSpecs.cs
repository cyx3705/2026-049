using System.Text.Json;

namespace Compago;

internal static class RingSpecs
{
    internal sealed record Family(string Type, string Title, string Standard, string Template, Row[] Sizes);
    internal sealed record Row(string Size, Dictionary<string, double> Dimensions, double[][][]? Loops,
        double ReferenceVolume, int RadialHoles, double[] ReferenceExtents);
    internal sealed record Spec(Family Family, Row Row)
    {
        internal string Name => $"ring-{Family.Type}-{Row.Size}";
        internal double Get(string field) => Row.Dimensions[field];
    }

    internal static readonly Family[] Families = Load();
    private static Family[] Load()
    {
        using var stream = typeof(RingSpecs).Assembly.GetManifestResourceStream("Compago.RingCatalog.json")
            ?? throw new InvalidDataException("Missing retaining-ring catalog.");
        return JsonSerializer.Deserialize<Family[]>(stream) ?? throw new InvalidDataException("Empty ring catalog.");
    }

    internal static string[] Types() => Families.Select(f => f.Type).Distinct().ToArray();
    internal static string[] Sizes() => Families.SelectMany(f => f.Sizes).Select(r => r.Size).Distinct().ToArray();
    internal static Spec Resolve(string type, string size)
    {
        var family = Families.Where(f => f.Type.Equals(type, StringComparison.OrdinalIgnoreCase)).ToArray();
        foreach (var f in family)
        {
            var row = Array.Find(f.Sizes, r => r.Size == size);
            if (row != null) return new(f, row);
        }
        throw new ArgumentException(family.Length == 0 ? $"挡圈型式可选 {string.Join("、", Types())}"
            : $"{type} 未收录 {size}，规格可选 {string.Join("、", family.SelectMany(f => f.Sizes).Select(r => r.Size))}");
    }
}
