using System.Globalization;

namespace Compago;

internal static class ProfileTNutSpecs
{
    internal const string Drawing = "https://www.qiyu999.com/uploadfiles/pictures/product/20160831110437_4687.png";
    internal const string SupplierPage = "https://www.qiyu999.com/products/qytxlmk.html";

    // X is the long dimension across the slot in the locked position. Y is along the slot.
    internal sealed record Family(string Type, int Series, double Slot, string? SupplierCode,
        double Length, double Width, double Height, double BodyHeight, double NeckLength,
        double CornerRadius, double NeckRadius, double EndChamfer, int[] Threads, string[] Examples);

    internal sealed record Model(Family Family, int Thread)
    {
        internal string ThreadName => FormattableString.Invariant($"M{Thread}");
        internal string Id => FormattableString.Invariant($"t-nut-{Family.Type}-{Family.Series}-slot{Family.Slot}-{ThreadName}");
        internal string? SupplierModel => Family.SupplierCode is { } code ? $"{code}-{ThreadName}" : null;
    }

    private static readonly Family[] Rows =
    [
        new("gb", 30, 6, "QY30-6", 10, 6, 6.5, 5, 5.3, 1.2, 0, 0.85, [4, 5], ["3030", "3060", "6060"]),
        new("gb", 40, 8, "QY40G-8", 14, 8, 8.5, 5.5, 8, 1.8, 2.5, 1.25, [5, 6], ["4040", "4080", "8080"]),
        new("eu", 20, 6, "QY20-6", 10.5, 6, 4.3, 3.3, 6, 1.5, 1.5, 2.1, [4, 5], ["2020", "2040", "2060", "2080"]),
        new("eu", 30, 8, "QY30-8", 16, 8, 6.5, 5, 8, 2.1, 2.2, 2.1, [4, 5, 6], ["3030", "3060", "6060"]),
        new("eu", 40, 8, "QY40-8", 19.5, 8, 8, 5.5, 8, 2.0, 2.0, 2.4, [4, 5, 6], ["4040", "4080", "8080"]),
        new("eu", 40, 10, null, 19, 10, 7, 5.8, 10, 2.5, 2.5, 3.0, [8], ["4040", "4080", "8080"]),
        new("eu", 45, 10, "QY45-10", 19, 10, 8.5, 5.5, 10, 2.6, 2.2, 2.8, [4, 5, 6, 8], ["4545", "4590", "9090"]),
    ];

    internal static string[] Types() => Rows.Select(row => row.Type).Distinct().ToArray();

    internal static Model Resolve(string type, double series, double? slot, double thread)
    {
        var families = Rows.Where(row => row.Type.Equals(type, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (families.Length == 0) throw new ArgumentException("type 可选 gb 或 eu。");
        var seriesRows = families.Where(row => row.Series == series).ToArray();
        if (seriesRows.Length == 0)
            throw new ArgumentException($"{type} 的 series 可选 {string.Join("、", families.Select(r => r.Series).Distinct())}。");
        if (slot is null && seriesRows.Length > 1)
            throw new ArgumentException($"{type} {series} 有两种槽型，请填写 slot_mm=8 或 slot_mm=10。");
        var family = slot is null ? seriesRows[0] : seriesRows.SingleOrDefault(row => row.Slot == slot);
        if (family is null)
            throw new ArgumentException($"{type} {series} 的目录槽宽 slot_mm 可选 {string.Join("、", seriesRows.Select(r => r.Slot.ToString(CultureInfo.InvariantCulture)))}。");
        var threadIndex = Array.FindIndex(family.Threads, diameter => diameter == thread);
        if (threadIndex < 0)
            throw new ArgumentException($"{type} {series} 槽 {family.Slot} 的 thread_mm 可选 {string.Join("、", family.Threads)}。");
        return new(family, family.Threads[threadIndex]);
    }
}
