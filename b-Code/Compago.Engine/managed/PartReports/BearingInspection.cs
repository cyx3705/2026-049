namespace Compago;

internal static class BearingInspection
{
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
}
