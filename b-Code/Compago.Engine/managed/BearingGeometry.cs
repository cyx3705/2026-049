namespace Compago;

internal static class BearingGeometry
{
    internal static Shape Annulus(Geometry geometry, double inner, double outer, double z, double width) =>
        geometry.Cut(geometry.Cylinder(2 * outer, z, width), geometry.Cylinder(2 * inner, z - 1, width + 2));

    internal static Assembly RollingRow(Part element, int count, double pitch, double middle) =>
        new("RollingSet", Enumerable.Range(0, count)
            .Select(index => new Occurrence(element, Around(pitch, middle, index * Math.Tau / count)))
            .ToArray());

    internal static Part WindowCage(Geometry geometry, int count, double pitch, double middle,
        double elementRadius, double cageHalf, double rimWidth)
    {
        var inner = pitch - 0.19 * elementRadius;
        var outer = pitch + 0.19 * elementRadius;
        var bottom = middle - cageHalf;
        var cage = Annulus(geometry, inner, outer, bottom, rimWidth);
        for (int index = 0; index < count; index++)
        {
            var center = Around(pitch, bottom + rimWidth / 2, (index + 0.5) * Math.Tau / count);
            var bridge = geometry.Cylinder(0.24 * elementRadius, center.Z, 2 * cageHalf - rimWidth, center.X, center.Y);
            cage = geometry.Fuse(cage, bridge);
        }
        cage = geometry.Fuse(cage, Annulus(geometry, inner, outer, middle + cageHalf - rimWidth, rimWidth));
        return new("Cage", cage);
    }

    internal static (double Bore, double Outside, double Width) VerifyEnvelope(Shape inner, Shape outer,
        BearingSpecs.SizeRow specification)
    {
        var innerBounds = inner.Measure();
        var outerBounds = outer.Measure();
        var bore = inner.DiameterAt(specification.Width / 2.0);
        Native.Check(Native.WidthY(outer, out var outside));
        var width = outerBounds.ZMax - outerBounds.ZMin;
        CheckDimension(bore, specification.Bore, "bore");
        CheckDimension(outside, specification.Outside, "outside diameter");
        CheckDimension(width, specification.Width, "overall width");
        CheckDimension(innerBounds.ZMin, outerBounds.ZMin, "first ring face");
        CheckDimension(innerBounds.ZMax, outerBounds.ZMax, "second ring face");
        return (Math.Round(bore, 6), Math.Round(outside, 6), Math.Round(width, 6));
    }

    internal static void CheckDimension(double actual, double expected, string name)
    {
        if (Math.Abs(actual - expected) > 1e-5)
            throw new InvalidOperationException($"STEP bearing {name}: expected {expected}, read {actual}.");
    }

    private static Position Around(double pitch, double z, double angle) =>
        new(pitch * Math.Cos(angle), pitch * Math.Sin(angle), z);
}
