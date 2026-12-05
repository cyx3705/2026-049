using static Compago.SealORing;

namespace Compago;

internal static class SealORingStep
{
    internal static object WriteVerifiedStep(ORingSpecs.Row row, string path)
    {
        var minorRadius = row.CrossSection / 2;
        var majorRadius = row.InsideDiameter / 2 + minorRadius;
        using var geometry = new OcctGeometry();
        var solid = Build(geometry, insideDiameterMm: row.InsideDiameter, crossSectionMm: row.CrossSection);
        using (var doc = new StepDocument())
        {
            Native.Check(Native.DefinePart(doc, row.Name, solid));
            Native.Check(Native.Write(doc, path));
        }

        using var tree = new StepTree(path);
        var node = tree.ReadNodes().Single();
        if (node.IsAssembly || node.Path != row.Name)
            throw new InvalidDataException("O 型圈 STEP 实体名称或层级不符。");

        using var imported = tree.ShapeAt(node.Index);
        var (volume, bottom, top) = imported.Measure();
        Native.Check(Native.BoundsXY(imported, out var width, out var depth));
        Native.Check(Native.MinimumBore(imported, bottom, top, out var bore));

        Check(bore, row.InsideDiameter, "内径");
        Check(width, row.OutsideDiameter, "X 向外径");
        Check(depth, row.OutsideDiameter, "Y 向外径");
        Check(bottom, 0, "起始端面");
        Check(top, row.CrossSection, "截面线径");
        var expectedVolume = Math.Tau * majorRadius * Math.PI * minorRadius * minorRadius;
        if (!(volume > 0) || Math.Abs(volume - expectedVolume) > expectedVolume * 1e-6)
            throw new InvalidDataException($"O 型圈 STEP 体积 {volume:G8} 与圆环体积 {expectedVolume:G8} 不符。");

        return new
        {
            series = row.Series, size = row.Size, standard = ORingSpecs.Standard,
            designation = $"{ORingSpecs.Standard} {row.Size}-{row.Series}",
            inside_diameter_mm = row.InsideDiameter, cross_section_mm = row.CrossSection,
            outside_diameter_mm = Math.Round(row.OutsideDiameter, 6), state = "free", solid_count = 1,
            readback = new
            {
                inside_diameter_mm = Math.Round(bore, 6), cross_section_mm = Math.Round(top - bottom, 6),
                outside_diameter_mm = Math.Round(width, 6), volume_mm3 = Math.Round(volume, 6),
            },
        };
    }

    private static void Check(double actual, double expected, string dimension)
    {
        if (Math.Abs(actual - expected) > 1e-5)
            throw new InvalidDataException($"O 型圈 STEP {dimension}回读 {actual:G8}，预期 {expected:G8}。");
    }
}
