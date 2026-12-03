using System.Text.Json;

namespace Compago;

internal static partial class WasherSpecs
{
    internal sealed record FlatLockRow(string Size, double Bore, double Outside, double Thickness,
        double Volume, double[] Extents, double[][][]? Loops = null, double[]? Profile = null,
        double Chamfer = 0, int Teeth = 0, double TabWidth = 0, double TabX = 0, double TabHeight = 0,
        double BendX = 0, double BendRadius = 0, double Bottom = 0, double? TabLength = null,
        double? SecondTabLength = null, double? BodyWidth = null, double? CornerRadius = null,
        double? PitchDiameter = null, double? HoleToTab = null);
    private sealed record FlatLockFamily(string Id, string Title, string Standard, string Template, FlatLockRow[] Rows);

    private static IEnumerable<Spec> FlatLockSpecs()
    {
        using var stream = typeof(WasherSpecs).Assembly.GetManifestResourceStream("Compago.FlatLockWasherCatalog.json")
            ?? throw new InvalidDataException("缺少平垫圈与锁紧垫圈规格表。");
        var families = JsonSerializer.Deserialize<FlatLockFamily[]>(stream) ?? throw new InvalidDataException("垫圈规格表为空。");
        foreach (var family in families)
        {
            var descriptor = new Family(family.Id, family.Title, family.Standard, family.Template);
            foreach (var row in family.Rows)
                yield return new(descriptor, decimal.Parse(row.Size, System.Globalization.CultureInfo.InvariantCulture),
                    (decimal)row.Bore, (decimal)row.Outside, (decimal)row.Thickness, FlatLock: row);
        }
    }
}
