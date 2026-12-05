using System.Globalization;
using System.Text.Json;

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

    internal static readonly Spec[] Specs = [.. SeriesSpecs(), .. FlatLockSpecs()];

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

    internal sealed record ToolboxForm(string Template, int SlotSide, double SlotAngleDeg, double SlotOffset);
    internal sealed record ToolboxGeometry(ToolboxForm Form, double SlotWidth, double ReferenceDepth, double ReferenceVolume);
    private sealed record SeriesFamily(string Id, string Title, string Standard, string Reference,
        SeriesRow[] Rows, int SlitSide = 0, double SlitAngleDeg = 0, double SlitOffsetMm = 0,
        decimal SlitWidthPerThickness = 0);
    private sealed record SeriesRow(decimal Nominal, decimal Bore, decimal Thickness, decimal? Outside = null,
        decimal? FreeHeight = null, decimal? SlitWidth = null, double? ReferenceDepth = null, double? ReferenceVolume = null);

    private static IEnumerable<Spec> SeriesSpecs()
    {
        using var stream = typeof(WasherSpecs).Assembly.GetManifestResourceStream("Compago.WasherSeriesCatalog.json")
            ?? throw new InvalidDataException("缺少平垫和弹性垫圈规格表。");
        var families = JsonSerializer.Deserialize<SeriesFamily[]>(stream)
            ?? throw new InvalidDataException("平垫和弹性垫圈规格表为空。");
        foreach (var family in families)
        {
            var descriptor = new Family(family.Id, family.Title, family.Standard, family.Reference);
            foreach (var row in family.Rows)
            {
                // GB/T 93-2025 sets the bore and section width. Both radial sides contribute to OD.
                var outside = row.Outside ?? row.Bore + 2 * row.Thickness;
                ToolboxGeometry? toolbox = null;
                if (row.ReferenceVolume is { } volume)
                {
                    var width = row.SlitWidth ?? family.SlitWidthPerThickness * row.Thickness;
                    var angle = row.SlitWidth.HasValue
                        ? Math.Asin((double)(width / row.Thickness)) * 180 / Math.PI
                        : family.SlitAngleDeg;
                    var form = new ToolboxForm(family.Reference, family.SlitSide, angle, family.SlitOffsetMm);
                    toolbox = new(form, (double)width, row.ReferenceDepth ?? (double)outside, volume);
                }
                yield return new(descriptor, row.Nominal, row.Bore, outside, row.Thickness, row.FreeHeight, toolbox);
            }
        }
    }

    internal sealed record FlatLockRow(string Size, double Bore, double Outside, double Thickness,
        double Volume, double[] Extents,
        double Chamfer = 0, int Teeth = 0, double TabWidth = 0, double TabHeight = 0,
        double BendRadius = 0, double TabDrop = 0, double? TabLength = null,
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
