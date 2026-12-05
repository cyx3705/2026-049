using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Compago;

internal static class KeyPinSpecs
{
    internal sealed record Row([property: JsonPropertyName("d")] double[] Dimensions,
        [property: JsonPropertyName("l")] string[] Lengths, [property: JsonPropertyName("v")] double[][]? Values);
    internal sealed record Family(string Kind, string[] Types, string Template, string Standard,
        string[] Fields, string[] LengthFields, Dictionary<string, Row> Rows);
    internal sealed record Spec(Family Family, string Type, string Size, string? LengthOption,
        Dictionary<string, double> Dimensions)
    {
        internal double this[string field] => Dimensions[field];
        internal double Length => LengthOption == null ? this["length"] : double.Parse(LengthOption, CultureInfo.InvariantCulture);
        internal string Name => string.Join("-", new[] { Family.Kind, Type, Size, LengthOption }.OfType<string>());
    }

    internal static readonly Family[] Families = Load();
    private static Family[] Load()
    {
        using var stream = typeof(KeyPinSpecs).Assembly.GetManifestResourceStream("Compago.KeyPinCatalog.json")
            ?? throw new InvalidOperationException("缺少键销规格表。");
        return JsonSerializer.Deserialize<Family[]>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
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
}
