using static Compago.ThrustRollerBearing;

namespace Compago;

internal static class ThrustRollerBearingStep
{
    internal static object WriteVerifiedStep(BearingSpecs.Spec spec, string path)
    {
        var row = spec.Dimensions;
        using var g = new OcctGeometry();
        var (model, section) = BuildFromSpec(g, spec);
        StepWriter.Write(model, path);

        using var tree = new StepTree(path);
        var nodes = Verification.MatchStep(model, tree);
        var root = model.Name;
        using var shaft = tree.ShapeAt(nodes.Single(n => n.Path == $"{root}/ShaftWasher").Index);
        using var housing = tree.ShapeAt(nodes.Single(n => n.Path == $"{root}/HousingWasher").Index);
        var shaftBounds = shaft.Measure();
        var housingBounds = housing.Measure();
        var bore = shaft.DiameterAt((shaftBounds.ZMin + shaftBounds.ZMax) / 2);
        Native.Check(Native.WidthY(housing, out var outside));
        var height = shaftBounds.ZMax - housingBounds.ZMin;
        BearingInspection.CheckDimension(bore, row.Bore, "shaft washer bore");
        BearingInspection.CheckDimension(outside, row.Outside, "housing washer outside diameter");
        BearingInspection.CheckDimension(housingBounds.ZMin, 0, "housing back face");
        BearingInspection.CheckDimension(height, row.Width, "assembled height");
        VerifyWashers(section, row, shaft, housing);

        var rollers = nodes.Where(n => n.Path == $"{root}/RollingSet/{section.Element.Name}").ToArray();
        BearingInspection.CheckDimension(rollers.Length, row.ElementCount, "roller count");
        using var sample = tree.ShapeAt(rollers[0].Index);
        Native.Check(Native.WidthY(sample, out var diameter));
        BearingInspection.CheckDimension(diameter, row.ElementDiameter, "roller maximum diameter");
        VerifyRoller(sample, section, row.ElementDiameter / 2);

        var spherical = row.SphericalThrust;
        var needle = row.FlatThrust?.UniversalWasher;
        return new
        {
            type = spec.Type, size = row.Size, closure = spec.Closure.Id, catalog = spec.Family.Catalog,
            designation = spec.Designation, base_designation = row.BasicDesignation, base_catalog_reference = row.ProductReference,
            boundary_standard = needle is null ? "ISO 104:2015" : "ISO 3031:2021 (component envelopes)",
            bore_mm = row.Bore, outside_diameter_mm = row.Outside, width_mm = row.Width, height_mm = row.Width,
            washer_catalog_designation = needle, universal_washer_count = needle is null ? 0 : 2,
            washer_thickness_mm = row.FlatThrust?.WasherThickness,
            cage_and_roller_assembly_height_mm = row.FlatThrust is null ? (double?)null : row.ElementDiameter,
            rolling_element_type = section.Element.Name, rolling_element_count = rollers.Length,
            rolling_element_diameter_mm = row.ElementDiameter, roller_length_mm = section.Length,
            spherical_housing_race = spherical is not null, axis = "+Z",
            mounting_face_z_mm = new[] { 0, row.Width }, profile = "reference-geometry",
            readback = new
            {
                bore_mm = Math.Round(bore, 6), outside_diameter_mm = Math.Round(outside, 6), height_mm = Math.Round(height, 6),
                width_mm = Math.Round(height, 6), rolling_element_count = rollers.Length, section_verified = true,
                shaft_washer_height_mm = Math.Round(shaftBounds.ZMax - shaftBounds.ZMin, 6),
                housing_washer_height_mm = Math.Round(housingBounds.ZMax - housingBounds.ZMin, 6),
                rolling_element_diameter_mm = Math.Round(diameter, 6), closure_count = 0,
                assembly_count = nodes.Count(n => n.IsAssembly), solid_occurrence_count = nodes.Count(n => !n.IsAssembly),
                part_definition_count = nodes.Where(n => !n.IsAssembly).Select(n => n.DefinitionId).Distinct().Count(),
            },
        };
    }

    private static void VerifyWashers(Section section, BearingSpecs.SizeRow row, Shape shaft, Shape housing)
    {
        var s = shaft.Measure();
        var h = housing.Measure();
        Native.Check(Native.WidthY(shaft, out var shaftOutside));
        if (row.FlatThrust is { } flat)
        {
            BearingInspection.CheckDimension(s.ZMax - s.ZMin, flat.WasherThickness, "shaft washer thickness");
            BearingInspection.CheckDimension(h.ZMax - h.ZMin, flat.WasherThickness, "housing washer thickness");
            BearingInspection.CheckDimension(s.ZMin - h.ZMax, row.ElementDiameter, "distance between flat raceways");
            BearingInspection.CheckDimension(shaftOutside, flat.ShaftOutside, "shaft washer outside");
            BearingInspection.CheckDimension(housing.DiameterAt(h.ZMax / 2), flat.HousingBore, "housing washer bore");
            var pitch = section.Pitch;
            if (!Inside(shaft, pitch, 0, s.ZMin + 0.02) || !Inside(housing, pitch, 0, h.ZMax - 0.02))
                throw new InvalidOperationException("STEP flat thrust raceway did not reach its bearing plane.");
            return;
        }

        var sphere = row.SphericalThrust!;
        BearingInspection.CheckDimension(s.ZMax - s.ZMin, sphere.ShaftHeight, "shaft washer height");
        BearingInspection.CheckDimension(h.ZMax - h.ZMin, sphere.HousingHeight, "housing washer height");
        BearingInspection.CheckDimension(shaftOutside, sphere.ShaftOutside, "shaft washer outside");
        BearingInspection.CheckDimension(housing.DiameterAt(row.Chamfer + 0.15), sphere.HousingShoulder, "housing washer shoulder");
        var radius = section.RaceRadius!.Value;
        var center = section.RaceCenterZ!.Value;
        foreach (var x in new[] { section.Pitch - 0.16 * section.Length, section.Pitch, section.Pitch + 0.16 * section.Length })
        {
            var bottom = center - Math.Sqrt(radius * radius - x * x);
            var upperDistance = 2 * section.Pitch - x;
            var top = 2 * section.Middle - center + Math.Sqrt(radius * radius - upperDistance * upperDistance);
            if (!Inside(housing, x, 0, bottom - 0.05) || Inside(housing, x, 0, bottom + 0.05)
                || Inside(shaft, x, 0, top - 0.05) || !Inside(shaft, x, 0, top + 0.05))
                throw new InvalidOperationException("STEP spherical thrust bearing lost an inclined raceway.");
        }
    }

    private static void VerifyRoller(Shape shape, Section section, double radius)
    {
        var (sin, cos) = Math.SinCos(section.Tilt);
        var nearEnd = 0.46 * section.Length;
        if (!Inside(shape, nearEnd * sin, 0, nearEnd * cos))
            throw new InvalidOperationException("STEP roller did not retain its axis.");
        if (section.RaceRadius is { } race)
        {
            var crown = race - SphericalClearance;
            var probe = (radius + CrownRadius(crown, crown - radius, nearEnd)) / 2;
            if (!Inside(shape, 0, probe, 0) || Inside(shape, nearEnd * sin, probe, nearEnd * cos))
                throw new InvalidOperationException("STEP roller did not retain its barrel crown.");
        }
        else
        {
            Native.Check(Native.BoundsXY(shape, out var length, out _));
            BearingInspection.CheckDimension(length, section.Length, "radial roller length");
        }
    }

    private static bool Inside(Shape shape, double x, double y, double z) =>
        Native.Check(Native.Contains(shape, x, y, z)) == 1;
}
