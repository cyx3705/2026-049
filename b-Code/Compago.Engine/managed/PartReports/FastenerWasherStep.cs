using System.Text.Json;
using static Compago.FastenerWasher;

namespace Compago;

internal static class FastenerWasherStep
{
    internal static void VerifyAll(string outputDirectory)
    {
        var output = Directory.CreateDirectory(Path.Combine(outputDirectory, Guid.NewGuid().ToString("N"))).FullName;
        foreach (var family in WasherSpecs.Specs.GroupBy(spec => spec.Family.Id))
        {
            foreach (var spec in family)
            {
                var stem = Path.Combine(output, spec.ProductName);
                try
                {
                    var report = WriteVerifiedStep(spec, stem + ".step");
                    File.WriteAllText(stem + ".json", JsonSerializer.Serialize(report));
                }
                catch (Exception error)
                {
                    throw new InvalidOperationException($"{spec.ProductName} STEP 回读失败。{error.Message}", error);
                }
            }
            Console.WriteLine($"PASS {family.Key} {family.Count()}");
        }
        Console.WriteLine($"PASS {WasherSpecs.Specs.Length} 个垫圈规格 {output}");
    }

    internal static object WriteVerifiedStep(WasherSpecs.Spec spec, string path)
    {
        if (spec.FlatLock != null) return FlatLockWasherStep.WriteVerifiedStep(spec, path);
        if (spec.Toolbox != null) return ToolboxWasherStep.WriteVerifiedStep(spec, path);
        using var geometry = new OcctGeometry();
        using var document = new StepDocument();
        var bore = (double)spec.Bore;
        var outside = (double)spec.Outside;
        var thickness = (double)spec.Thickness;
        var height = (double)(spec.FreeHeight ?? spec.Thickness);
        var split = spec.FreeHeight.HasValue;
        var washer = split
            ? BuildSpring(geometry, boreMm: bore, sectionWidthMm: (outside - bore) / 2,
                thicknessMm: thickness, freeHeightMm: height)
            : BuildFlat(geometry, boreMm: bore, outsideMm: outside, thicknessMm: thickness);
        Native.Check(Native.DefinePart(document, spec.ProductName, washer));
        Native.Check(Native.Write(document, path));

        using var readback = new StepTree(path);
        var nodes = readback.ReadNodes();
        if (nodes is not [{ IsAssembly: false } product] || product.Path != spec.ProductName)
            throw new InvalidOperationException("The washer STEP product identity did not survive export.");
        using var shape = readback.ShapeAt(product.Index);
        var (volume, bottom, top) = shape.Measure();
        Native.Check(Native.WidthY(shape, out var diameter));
        var actualHeight = top - bottom;
        Match(actualHeight, height, "height");
        Match(diameter, outside, "outside diameter");

        var (actualBore, actualThickness) = split
            ? MeasureSpring(shape, bore, outside, actualHeight, bottom)
            : (shape.DiameterAt(bottom + actualHeight / 2), actualHeight);
        Match(actualBore, bore, "inside diameter");
        Match(actualThickness, thickness, "section thickness");
        return new
        {
            type = spec.Family.Id, type_name = spec.Family.Title, standard = spec.Family.Standard,
            dimensions_reference = spec.Family.Reference, size = spec.Size, nominal_diameter_mm = spec.Nominal,
            inside_diameter_mm = spec.Bore, outside_diameter_mm = spec.Outside, thickness_mm = spec.Thickness,
            free_height_mm = spec.FreeHeight, outside_diameter_derived = split,
            readback = new
            {
                inside_diameter_mm = Round(actualBore), outside_diameter_mm = Round(diameter),
                thickness_mm = Round(actualThickness), overall_height_mm = Round(actualHeight),
                split_verified = split, solid_count = 1, volume_mm3 = Round(volume),
            },
        };
    }

    private static (double Bore, double Thickness) MeasureSpring(Shape shape, double bore, double outside,
        double height, double bottom)
    {
        // The section opposite the slit lies midway up the helix.
        var radius = (bore + outside) / 4;
        var midZ = bottom + height / 2;
        var boreRadius = Boundary(0, radius, r => Contains(shape, -r, 0, midZ), true);
        var lower = Boundary(bottom, midZ, z => Contains(shape, -radius, 0, z), true);
        var upper = Boundary(midZ, bottom + height, z => Contains(shape, -radius, 0, z), false);

        var angle = SlitRadians / 2 + 0.03;
        var x = radius * Math.Cos(angle);
        var y = radius * Math.Sin(angle);
        var lowEnd = bottom + height / 4;
        var highEnd = bottom + 3 * height / 4;
        if (Contains(shape, radius, 0, lowEnd) || Contains(shape, radius, 0, highEnd)
            || !Contains(shape, x, y, lowEnd) || Contains(shape, x, y, highEnd)
            || Contains(shape, x, -y, lowEnd) || !Contains(shape, x, -y, highEnd))
            throw new InvalidOperationException("The STEP spring washer lost its slit or raised ends.");
        return (2 * boreRadius, upper - lower);
    }

    private static bool Contains(Shape shape, double x, double y, double z) =>
        Native.Check(Native.Contains(shape, x, y, z)) == 1;

    private static double Boundary(double low, double high, Func<double, bool> inside, bool entersSolid)
    {
        if (inside(low) == entersSolid || inside(high) != entersSolid)
            throw new InvalidOperationException("Cannot bracket the STEP washer section.");
        for (int step = 0; step < 24; step++)
        {
            var middle = (low + high) / 2;
            if (inside(middle) == entersSolid)
                high = middle;
            else
                low = middle;
        }
        return (low + high) / 2;
    }

    private static double Round(double value) => Math.Round(value, 4);

    private static void Match(double actual, double expected, string dimension)
    {
        // The lofted spring surface and STEP import are tolerance-based.
        if (Math.Abs(actual - expected) > 0.002)
            throw new InvalidOperationException($"STEP washer {dimension}: expected {expected}, read {actual}.");
    }
}
