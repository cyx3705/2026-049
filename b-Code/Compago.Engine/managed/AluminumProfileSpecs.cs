using System.Globalization;

namespace Compago;

internal static class AluminumProfileSpecs
{
    internal const string GbSection = "gb_4040";
    internal const string EuSection = "eu_j4040ge";

    internal sealed record Section(string Id, string Series, string Model, string Drawing,
        double SlotMm, double ThroatDepthMm, double BoreMm, double CornerRadiusMm, double CatalogAreaMm2);

    private static readonly Section[] Catalog =
    [
        new(GbSection, "国标40系列", "TXCQ-4040",
            "https://static.jlcfa.com/Serial/T01/TXCQ/455532316537556993.pdf#page=1", 8.5, 2, 8.8, 3, 681.84),
        new(EuSection, "欧标40槽8系列", "TXCL-J4040GE",
            "https://static.jlcfa.com/Serial/T01/TXCL/567242223730212866.pdf#page=2", 8.2, 2, 6.8, 0.5, 494.47),
    ];

    internal static string[] Sections() => Catalog.Select(section => section.Id).ToArray();

    internal static Section Resolve(string section, double lengthMm)
    {
        if (!(lengthMm is >= 50 and <= 6000))
            throw new ArgumentException("length_mm 须为 50–6000 mm 的有限数值。");
        return Catalog.FirstOrDefault(row => row.Id.Equals(section, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"截面可选 {string.Join("、", Sections())}。");
    }

    internal static string LengthToken(double lengthMm) => lengthMm.ToString("R", CultureInfo.InvariantCulture);
}
