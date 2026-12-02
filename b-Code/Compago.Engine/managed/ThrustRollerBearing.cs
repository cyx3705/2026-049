namespace Compago;

internal static class ThrustRollerBearing
{
    private const double SphericalClearance = 0.065;
    private const double SphericalTilt = 56 * Math.PI / 180;
    private sealed record Section(Shape Shaft, Shape Housing, Part Cage, Part Element, double Pitch, double Middle,
        double Length, double Tilt, double? RaceRadius = null, double? RaceCenterZ = null);

    internal static object WriteVerifiedStep(BearingSpecs.Spec spec, string path)
    {
        var row = spec.Dimensions;
        using var g = new Geometry();
        var section = row.FlatThrust is { } flat
            ? Flat(g, row, flat)
            : Spherical(g, row, row.SphericalThrust!);
        var positions = Enumerable.Range(0, row.ElementCount).Select(index =>
        {
            var angle = index * Math.Tau / row.ElementCount;
            return new Occurrence(section.Element, Pose(section.Pitch, section.Middle, angle));
        }).ToArray();
        using var model = new BearingModel(g, new(spec.ProductName,
            new(new Part("ShaftWasher", section.Shaft)), new(new Part("HousingWasher", section.Housing)),
            new(new Assembly("RollingSet", positions)), new(section.Cage)));
        model.WriteStep(path);

        using var tree = new StepTree(path);
        var nodes = Verification.MatchStep(model, tree);
        var root = model.Root.Name;
        using var shaft = tree.ShapeAt(nodes.Single(n => n.Path == $"{root}/ShaftWasher").Index);
        using var housing = tree.ShapeAt(nodes.Single(n => n.Path == $"{root}/HousingWasher").Index);
        var shaftBounds = shaft.Measure();
        var housingBounds = housing.Measure();
        var bore = shaft.DiameterAt((shaftBounds.ZMin + shaftBounds.ZMax) / 2);
        Native.Check(Native.WidthY(housing, out var outside));
        var height = shaftBounds.ZMax - housingBounds.ZMin;
        BearingGeometry.CheckDimension(bore, row.Bore, "shaft washer bore");
        BearingGeometry.CheckDimension(outside, row.Outside, "housing washer outside diameter");
        BearingGeometry.CheckDimension(housingBounds.ZMin, 0, "housing back face");
        BearingGeometry.CheckDimension(height, row.Width, "assembled height");
        VerifyWashers(section, row, shaft, housing);

        var rollers = nodes.Where(n => n.Path == $"{root}/RollingSet/{section.Element.Name}").ToArray();
        BearingGeometry.CheckDimension(rollers.Length, row.ElementCount, "roller count");
        using var sample = tree.ShapeAt(rollers[0].Index);
        Native.Check(Native.WidthY(sample, out var diameter));
        BearingGeometry.CheckDimension(diameter, row.ElementDiameter, "roller maximum diameter");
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

    private static Section Flat(Geometry g, BearingSpecs.SizeRow row, BearingSpecs.FlatThrustSection spec)
    {
        var bore = row.Bore / 2.0;
        var outside = row.Outside / 2.0;
        var plate = spec.WasherThickness;
        var r = row.Chamfer;
        var pitch = (spec.RollerTrackInside + spec.RollerTrackOutside) / 4;
        var length = (spec.RollerTrackOutside - spec.RollerTrackInside) / 2;
        var gap = row.Width - 2 * plate;
        BearingGeometry.CheckDimension(gap, row.ElementDiameter, "catalog stack height");
        var mid = row.Width / 2;
        var shaft = FlatWasher(g, bore, spec.ShaftOutside / 2, row.Width - plate, plate, r);
        var housing = FlatWasher(g, spec.HousingBore / 2, outside, 0, plate, r);
        var needle = spec.UniversalWasher is not null;
        var element = new Part(needle ? "ThrustNeedle" : "ThrustRoller",
            g.Reorient(g.Cylinder(row.ElementDiameter, -length / 2, length), 0, 1, 0, Math.PI / 2));
        var cageThickness = (needle ? 0.43 : 0.52) * row.ElementDiameter;
        var cage = BearingGeometry.Annulus(g, bore, outside, mid - cageThickness / 2, cageThickness);
        const double pocketClearance = 0.08;
        var radius = row.ElementDiameter / 2;
        var window = g.Box(-length / 2 - pocketClearance, -radius - pocketClearance, -gap / 2,
            length + 2 * pocketClearance, row.ElementDiameter + 2 * pocketClearance, gap);
        cage = CutWindows(g, cage, window, row.ElementCount, pitch, mid);
        return new(shaft, housing, new("Cage", cage), element, pitch, mid, length, Math.PI / 2);
    }

    private static Shape FlatWasher(Geometry g, double bore, double outside, double z, double height, double chamfer)
    {
        if (chamfer == 0)
            return BearingGeometry.Annulus(g, bore, outside, z, height);
        var high = z + height;
        return g.RevolveProfile(
        [
            bore + chamfer, z, outside - chamfer, z, outside, z + chamfer, outside, high - chamfer,
            outside - chamfer, high, bore + chamfer, high, bore, high - chamfer, bore, z + chamfer,
        ]);
    }

    private static Section Spherical(Geometry g, BearingSpecs.SizeRow row, BearingSpecs.SphericalThrustSection spec)
    {
        var bore = row.Bore / 2.0;
        var outside = row.Outside / 2.0;
        var shoulder = spec.HousingShoulder / 2.0;
        var shaftOutside = spec.ShaftOutside / 2.0;
        var pitch = (shoulder + shaftOutside) / 2;
        var mid = 0.43 * row.Width;
        var centerZ = mid + pitch * Math.Tan(SphericalTilt);
        var distance = Math.Sqrt(pitch * pitch + (centerZ - mid) * (centerZ - mid));
        var radius = row.ElementDiameter / 2;
        var crown = distance + radius;
        var race = crown + SphericalClearance;
        var length = spec.RollerLength;
        var r = row.Chamfer;

        var housing = g.RevolveProfile(
        [
            shoulder + r, 0, outside - r, 0, outside, r, outside, spec.HousingHeight - r / 2,
            outside - r / 2, spec.HousingHeight, shoulder, spec.HousingHeight, shoulder, r,
        ]);
        housing = g.Cut(housing, g.Sphere(race, centerZ));

        var low = row.Width - spec.ShaftHeight;
        var neck = bore + 0.17 * (shaftOutside - bore);
        var shaft = g.RevolveProfile(
        [
            bore + r, low, neck, low,
            shaftOutside, low + 0.43 * spec.ShaftHeight,
            shaftOutside, row.Width - r, shaftOutside - r, row.Width,
            bore + r, row.Width, bore, row.Width - r, bore, low + r,
        ]);
        // In a meridian, the two barrel contact arcs are reflections across its tilted roller axis.
        // Revolving the upper arc gives a toroidal relief in the shaft washer.
        shaft = g.Cut(shaft, g.Torus(2 * mid - centerZ, 2 * pitch, race));

        var element = new Part("BarrelThrustRoller", MakeBarrel(length, 0));
        var (sin, cos) = Math.SinCos(SphericalTilt);
        var cageHalf = length * cos / 2 + 1.10;
        var slope = sin / cos;
        var wall = 0.12 * radius;
        var lowRadius = pitch - cageHalf * slope;
        var highRadius = pitch + cageHalf * slope;
        var cage = g.RevolveProfile(
        [
            lowRadius - wall, mid - cageHalf, lowRadius + wall, mid - cageHalf,
            highRadius + wall, mid + cageHalf, highRadius - wall, mid + cageHalf,
        ]);
        cage = CutWindows(g, cage, MakeBarrel(length + 0.50, 0.16), row.ElementCount, pitch, mid);
        return new(shaft, housing, new("Cage", cage), element, pitch, mid, length, SphericalTilt, race, centerZ);

        Shape MakeBarrel(double rollerLength, double clearance) =>
            g.Reorient(g.Barrel(radius + clearance,
                CrownRadius(crown, distance, rollerLength / 2) + clearance, rollerLength), 0, 1, 0, SphericalTilt);
    }

    private static Shape CutWindows(Geometry g, Shape cage, Shape tool, int count, double pitch, double z)
    {
        for (int i = 0; i < count; i++)
        {
            var pos = Pose(pitch, z, i * Math.Tau / count);
            cage = g.Cut(cage, g.Reorient(tool, 0, 0, 1, pos.RotationZ, pos.X, pos.Y, z));
        }
        return cage;
    }

    private static Position Pose(double radius, double z, double angle) =>
        new(radius * Math.Cos(angle), radius * Math.Sin(angle), z, angle);

    private static double CrownRadius(double crown, double distance, double axial) =>
        Math.Sqrt(crown * crown - axial * axial) - distance;

    private static void VerifyWashers(Section section, BearingSpecs.SizeRow row, Shape shaft, Shape housing)
    {
        var s = shaft.Measure();
        var h = housing.Measure();
        Native.Check(Native.WidthY(shaft, out var shaftOutside));
        if (row.FlatThrust is { } flat)
        {
            BearingGeometry.CheckDimension(s.ZMax - s.ZMin, flat.WasherThickness, "shaft washer thickness");
            BearingGeometry.CheckDimension(h.ZMax - h.ZMin, flat.WasherThickness, "housing washer thickness");
            BearingGeometry.CheckDimension(s.ZMin - h.ZMax, row.ElementDiameter, "distance between flat raceways");
            BearingGeometry.CheckDimension(shaftOutside, flat.ShaftOutside, "shaft washer outside");
            BearingGeometry.CheckDimension(housing.DiameterAt(h.ZMax / 2), flat.HousingBore, "housing washer bore");
            var pitch = section.Pitch;
            if (!Inside(shaft, pitch, 0, s.ZMin + 0.02) || !Inside(housing, pitch, 0, h.ZMax - 0.02))
                throw new InvalidOperationException("STEP flat thrust raceway did not reach its bearing plane.");
            return;
        }

        var sphere = row.SphericalThrust!;
        BearingGeometry.CheckDimension(s.ZMax - s.ZMin, sphere.ShaftHeight, "shaft washer height");
        BearingGeometry.CheckDimension(h.ZMax - h.ZMin, sphere.HousingHeight, "housing washer height");
        BearingGeometry.CheckDimension(shaftOutside, sphere.ShaftOutside, "shaft washer outside");
        BearingGeometry.CheckDimension(housing.DiameterAt(row.Chamfer + 0.15), sphere.HousingShoulder, "housing washer shoulder");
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
            BearingGeometry.CheckDimension(length, section.Length, "radial roller length");
        }
    }

    private static bool Inside(Shape shape, double x, double y, double z) =>
        Native.Check(Native.Contains(shape, x, y, z)) == 1;
}
