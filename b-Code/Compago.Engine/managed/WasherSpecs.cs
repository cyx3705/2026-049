using System.Globalization;

namespace Compago;

internal static partial class WasherSpecs
{
    internal sealed record Family(string Id, string Title, string Standard, string Reference);
    internal sealed record Spec(Family Family, decimal Nominal, decimal Bore, decimal Outside, decimal Thickness,
        decimal? FreeHeight = null, ToolboxGeometry? Toolbox = null, FlatLockRow? FlatLock = null)
    {
        internal string Size => SizeName(Nominal);
        internal string ProductName => $"Washer-{Family.Id}-{Size}";
    }

    private static readonly Family Flat = new("flat", "平垫", "GB/T 97.1-2002",
        "https://openstd.samr.gov.cn/bzgk/std/newGbInfo?hcno=199E0585386FDF8B9CACF6225BA5F924");
    private static readonly Family Large = new("large", "大平垫", "GB/T 96.1-2002",
        "https://std.samr.gov.cn/gb/search/gbDetailedCNF?id=71F772D7A507D3A7E05397BE0A0AB82A");
    private static readonly Family Spring = new("spring", "标准型开口弹垫", "GB/T 93-2025",
        "https://openstd.samr.gov.cn/bzgk/std/newGbInfo?hcno=1695AAD378704E588819B9F77D874992");

    // GB/T 97.1 and 96.1 Tables 1 and 2: nominal d1, d2 and h.
    private static readonly Spec[] Specs =
    [
        new(Flat, 1.6m, 1.7m, 4, .3m),
        new(Flat, 2, 2.2m, 5, .3m),
        new(Flat, 2.5m, 2.7m, 6, .5m),
        new(Flat, 3, 3.2m, 7, .5m),
        new(Flat, 3.5m, 3.7m, 8, .5m),
        new(Flat, 4, 4.3m, 9, .8m),
        new(Flat, 5, 5.3m, 10, 1),
        new(Flat, 6, 6.4m, 12, 1.6m),
        new(Flat, 8, 8.4m, 16, 1.6m),
        new(Flat, 10, 10.5m, 20, 2),
        new(Flat, 12, 13, 24, 2.5m),
        new(Flat, 14, 15, 28, 2.5m),
        new(Flat, 16, 17, 30, 3),
        new(Flat, 18, 19, 34, 3),
        new(Flat, 20, 21, 37, 3),
        new(Flat, 22, 23, 39, 3),
        new(Flat, 24, 25, 44, 4),
        new(Flat, 27, 28, 50, 4),
        new(Flat, 30, 31, 56, 4),
        new(Flat, 33, 34, 60, 5),
        new(Flat, 36, 37, 66, 5),
        new(Flat, 39, 42, 72, 6),
        new(Flat, 42, 45, 78, 8),
        new(Flat, 45, 48, 85, 8),
        new(Flat, 48, 52, 92, 8),
        new(Flat, 52, 56, 98, 8),
        new(Flat, 56, 62, 105, 10),
        new(Flat, 60, 66, 110, 10),
        new(Flat, 64, 70, 115, 10),

        new(Large, 3, 3.2m, 9, .8m),
        new(Large, 3.5m, 3.7m, 11, .8m),
        new(Large, 4, 4.3m, 12, 1),
        new(Large, 5, 5.3m, 15, 1),
        new(Large, 6, 6.4m, 18, 1.6m),
        new(Large, 8, 8.4m, 24, 2),
        new(Large, 10, 10.5m, 30, 2.5m),
        new(Large, 12, 13, 37, 3),
        new(Large, 14, 15, 44, 3),
        new(Large, 16, 17, 50, 3),
        new(Large, 18, 19, 56, 4),
        new(Large, 20, 21, 60, 4),
        new(Large, 22, 23, 66, 5),
        new(Large, 24, 25, 72, 5),
        new(Large, 27, 30, 85, 6),
        new(Large, 30, 33, 92, 6),
        new(Large, 33, 36, 105, 6),
        new(Large, 36, 39, 110, 8),

        // GB/T 93-2025 Table 1: d min, nominal section and H min.
        Split(1.6m, 1.7m, .5m, 1),
        Split(2, 2.1m, .5m, 1),
        Split(2.5m, 2.6m, .65m, 1.3m),
        Split(3, 3.1m, .8m, 1.6m),
        Split(4, 4.1m, 1.1m, 2.2m),
        Split(5, 5.1m, 1.3m, 2.6m),
        Split(6, 6.1m, 1.6m, 3.2m),
        Split(8, 8.1m, 2.1m, 4.2m),
        Split(10, 10.2m, 2.6m, 5.2m),
        Split(12, 12.2m, 3.1m, 6.2m),
        Split(14, 14.2m, 3.6m, 7.2m),
        Split(16, 16.2m, 4.1m, 8.2m),
        Split(18, 18.2m, 4.5m, 9),
        Split(20, 20.2m, 5, 10),
        Split(22, 22.3m, 5.5m, 11),
        Split(24, 24.3m, 6, 12),
        Split(27, 27.3m, 6.8m, 13.6m),
        Split(30, 30.3m, 7.5m, 15),
        Split(33, 33.3m, 8.5m, 17),
        Split(36, 36.3m, 9, 18),
        Split(39, 39.3m, 10, 20),
        Split(42, 42.3m, 10.5m, 21),
        Split(45, 45.3m, 11, 22),
        Split(48, 48.3m, 12, 24),
        .. ToolboxSpecs(),
        .. FlatLockSpecs(),
    ];

    internal static string[] Types() => Specs.Select(spec => spec.Family.Id).Distinct().ToArray();
    internal static string FromNominal(string value)
    {
        if (!decimal.TryParse(value, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture, out var nominal) || nominal <= 0)
            throw new ArgumentException("nominal_mm 应为正数，例如 2.5 或 10。");
        return SizeName(nominal);
    }

    internal static Spec Resolve(string size, string type)
    {
        var options = Specs.Where(spec => string.Equals(spec.Family.Id, type, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (options.Length == 0)
            throw new ArgumentException($"垫圈类型 {type} 未收录，可选 {string.Join("、", Types())}。");
        return options.FirstOrDefault(spec => string.Equals(spec.Size, size, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"{options[0].Family.Title}未收录 {size}，可选 {string.Join("、", options.Select(spec => spec.Size))}。");
    }

    private static string SizeName(decimal diameter) => "M" + diameter.ToString("G29", CultureInfo.InvariantCulture);

    // Table 1 sets the section width and bore, so the ideal ring OD is derived.
    private static Spec Split(decimal size, decimal bore, decimal section, decimal height) =>
        new(Spring, size, bore, bore + 2 * section, section, height);
}
