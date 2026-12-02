namespace Compago;

internal static class CatalogBearing
{
    private sealed record Section(Part Inner, Part Outer, Assembly RollingSet, Part Cage,
        string BoundaryStandard, string ElementType, double? RollerLength = null);

    internal static object WriteVerifiedStep(BearingSpecs.Spec spec, string path)
    {
        var dimensions = spec.Dimensions;
        using var geometry = new Geometry();
        var section = spec.Type switch
        {
            BearingSpecs.TaperedRoller => Tapered(geometry, dimensions, dimensions.Taper!),
            BearingSpecs.ThrustBall => Thrust(geometry, dimensions, dimensions.Thrust!),
            BearingSpecs.NeedleRoller => Needle(geometry, dimensions, dimensions.Needle!),
            _ => throw new ArgumentOutOfRangeException(nameof(spec)),
        };
        using var model = new BearingModel(geometry, new(spec.ProductName,
            new(section.Inner), new(section.Outer), new(section.RollingSet), new(section.Cage)));
        model.WriteStep(path);

        using var tree = new StepTree(path);
        var nodes = Verification.MatchStep(model, tree);
        var root = model.Root.Name;
        using var inner = tree.ShapeAt(nodes.Single(node => node.Path == $"{root}/{section.Inner.Name}").Index);
        using var outer = tree.ShapeAt(nodes.Single(node => node.Path == $"{root}/{section.Outer.Name}").Index);
        var innerBounds = inner.Measure();
        var outerBounds = outer.Measure();
        var bore = inner.DiameterAt((innerBounds.ZMin + innerBounds.ZMax) / 2);
        Native.Check(Native.WidthY(outer, out var outside));
        var start = Math.Min(innerBounds.ZMin, outerBounds.ZMin);
        var width = Math.Max(innerBounds.ZMax, outerBounds.ZMax) - start;
        BearingGeometry.CheckDimension(start, 0, "first mounting face");
        BearingGeometry.CheckDimension(bore, dimensions.Bore, "bore");
        BearingGeometry.CheckDimension(outside, dimensions.Outside, "outside diameter");
        BearingGeometry.CheckDimension(width, dimensions.Width, "overall width");
        var sectionDetails = VerifySection(inner, outer, dimensions);

        var rolling = nodes.Where(node => !node.IsAssembly &&
            node.Path.StartsWith($"{root}/{section.RollingSet.Name}/", StringComparison.Ordinal)).ToArray();
        using var element = tree.ShapeAt(rolling[0].Index);
        Native.Check(Native.WidthY(element, out var diameter));
        var radiusIncrease = dimensions.Taper is null ? 0 : section.RollerLength!.Value
            * TaperSlope((dimensions.Bore + dimensions.Outside) / 4.0, dimensions.ElementDiameter / 2);
        BearingGeometry.CheckDimension(diameter, dimensions.ElementDiameter + radiusIncrease, "largest rolling-element diameter");
        if (dimensions.Needle is { } needle)
        {
            var bounds = element.Measure();
            BearingGeometry.CheckDimension(bounds.ZMax - bounds.ZMin, needle.RollerLength, "needle length");
        }

        return new
        {
            type = spec.Type, size = dimensions.Size, closure = spec.Closure.Id, catalog = spec.Family.Catalog,
            designation = spec.Designation, base_designation = dimensions.BasicDesignation,
            base_catalog_reference = dimensions.ProductReference,
            boundary_standard = section.BoundaryStandard, bore_mm = dimensions.Bore,
            outside_diameter_mm = dimensions.Outside, width_mm = dimensions.Width,
            catalog_min_chamfer_mm = dimensions.Taper is null ? dimensions.Chamfer : (double?)null,
            modeled_chamfer_mm = dimensions.Chamfer, rolling_element_type = section.ElementType,
            rolling_element_count = dimensions.ElementCount, rolling_element_diameter_mm = dimensions.ElementDiameter,
            roller_length_mm = section.RollerLength, profile = "reference-geometry",
            axis = "+Z", mounting_face_z_mm = new[] { 0, dimensions.Width },
            readback = new
            {
                bore_mm = Math.Round(bore, 6), outside_diameter_mm = Math.Round(outside, 6),
                width_mm = Math.Round(width, 6), rolling_element_count = rolling.Length,
                largest_rolling_element_diameter_mm = Math.Round(diameter, 6), closure_count = 0,
                section_verified = true, section = sectionDetails,
                assembly_count = nodes.Count(node => node.IsAssembly),
                solid_occurrence_count = nodes.Count(node => !node.IsAssembly),
                part_definition_count = nodes.Where(node => !node.IsAssembly).Select(node => node.DefinitionId).Distinct().Count(),
            },
        };
    }

    private const double RollerTilt = 10 * Math.PI / 180;
    // The cone, cup, and rollers converge toward a shared apex on the bearing axis.
    private static double TaperSlope(double pitch, double radius) => radius * Math.Sin(RollerTilt) / pitch;

    private static Section Tapered(Geometry g, BearingSpecs.SizeRow row, BearingSpecs.TaperSection spec)
    {
        var bore = row.Bore / 2.0;
        var outside = row.Outside / 2.0;
        var pitch = (bore + outside) / 2;
        var middle = row.Width / 2;
        var radius = row.ElementDiameter / 2;
        var length = 0.60 * row.Width;
        var innerStart = row.Width - spec.ConeWidth;
        var chamfer = row.Chamfer;
        var lowerRibEnd = innerStart + 0.065 * spec.ConeWidth;
        var upperRibStart = row.Width - 0.12 * spec.ConeWidth;
        var (sin, cos) = Math.SinCos(RollerTilt);
        var inner = g.RevolveProfile(
        [
            bore + chamfer, innerStart,
            RaceRadius(innerStart, -1) + 0.24 * radius, innerStart,
            RaceRadius(lowerRibEnd, -1) + 0.24 * radius, lowerRibEnd,
            RaceRadius(lowerRibEnd, -1), lowerRibEnd,
            RaceRadius(upperRibStart, -1), upperRibStart,
            RaceRadius(upperRibStart, -1) + 0.60 * radius, upperRibStart,
            RaceRadius(row.Width, -1) + 0.60 * radius, row.Width,
            bore + chamfer, row.Width, bore, row.Width - chamfer, bore, innerStart + chamfer,
        ]);
        var outer = g.RevolveProfile(
        [
            RaceRadius(0, 1), 0, outside - chamfer, 0, outside, chamfer,
            outside, spec.CupWidth - chamfer, outside - chamfer, spec.CupWidth,
            RaceRadius(spec.CupWidth, 1), spec.CupWidth,
        ]);
        var roller = new Part("TaperedRoller", Roller(length, 0));
        var cageLow = middle - 0.40 * row.Width;
        var cageHigh = middle + 0.39 * row.Width;
        var lowerCageRadius = pitch + (cageLow - middle) * sin / cos;
        var upperCageRadius = pitch + (cageHigh - middle) * sin / cos;
        var halfWall = 0.16 * radius;
        var cage = g.RevolveProfile(
        [
            lowerCageRadius - halfWall, cageLow, lowerCageRadius + halfWall, cageLow,
            upperCageRadius + halfWall, cageHigh, upperCageRadius - halfWall, cageHigh,
        ]);
        var pocket = Roller(length + 0.40, 0.10);
        var occurrences = new Occurrence[row.ElementCount];
        for (int index = 0; index < row.ElementCount; index++)
        {
            var angle = index * Math.Tau / row.ElementCount;
            var position = new Position(pitch * Math.Cos(angle), pitch * Math.Sin(angle), middle, angle);
            occurrences[index] = new(roller, position);
            cage = g.Cut(cage, g.Reorient(pocket, 0, 0, 1, angle, position.X, position.Y, position.Z));
        }
        return new(new("Cone", inner), new("Cup", outer), new("RollingSet", occurrences), new("Cage", cage),
            "ISO 355:2019", "tapered_roller", length);

        // Compute the conical race generatrices from the corresponding sides of the tilted roller.
        double RaceRadius(double z, int side) => TaperRaceRadius(pitch, middle, radius, z, side);

        Shape Roller(double height, double clearance)
        {
            var delta = height / 2 * TaperSlope(pitch, radius);
            return g.Reorient(g.Frustum(radius - delta + clearance, radius + delta + clearance, height, -height / 2),
                0, 1, 0, RollerTilt);
        }
    }

    private static double TaperRaceRadius(double pitch, double middle, double radius, double z, int side)
    {
        var (sin, cos) = Math.SinCos(RollerTilt);
        var raceRadius = radius + 0.035;
        var slope = TaperSlope(pitch, raceRadius);
        var axial = (z - middle + side * raceRadius * sin) / (cos - side * slope * sin);
        return pitch + axial * sin + side * (raceRadius + axial * slope) * cos;
    }

    private static Section Thrust(Geometry g, BearingSpecs.SizeRow row, BearingSpecs.ThrustSection spec)
    {
        var bore = row.Bore / 2.0;
        var outside = row.Outside / 2.0;
        var housingBore = spec.HousingWasherBore / 2;
        var shaftOutside = spec.ShaftWasherOutside / 2;
        var radius = row.ElementDiameter / 2;
        var pitch = (housingBore + shaftOutside) / 2;
        var middle = row.Width / 2;
        var lowerFace = middle - 0.71 * radius;
        var upperFace = middle + 0.71 * radius;
        var r = row.Chamfer;
        var groove = g.Torus(middle, pitch, 1.025 * radius);
        var shaft = g.Cut(g.RevolveProfile(
        [
            bore, upperFace, shaftOutside, upperFace, shaftOutside, row.Width - r,
            shaftOutside - r, row.Width, bore + r, row.Width, bore, row.Width - r,
        ]), groove);
        var housing = g.Cut(g.RevolveProfile(
        [
            housingBore + r, 0, outside - r, 0, outside, r, outside, lowerFace,
            housingBore, lowerFace, housingBore, r,
        ]), groove);

        var cage = BearingGeometry.Annulus(g, pitch - 1.24 * radius, pitch + 1.24 * radius,
            middle - 0.17 * radius, 0.34 * radius);
        for (int index = 0; index < row.ElementCount; index++)
        {
            var angle = index * Math.Tau / row.ElementCount;
            cage = g.Cut(cage, g.Cylinder(2.07 * radius, middle - radius, 2 * radius,
                pitch * Math.Cos(angle), pitch * Math.Sin(angle)));
        }

        var balls = BearingGeometry.RollingRow(new("Ball", g.Sphere(radius)), row.ElementCount, pitch, middle);
        return new(new("ShaftWasher", shaft), new("HousingWasher", housing), balls, new("Cage", cage),
            "ISO 104:2015", "ball");
    }

    private static Section Needle(Geometry g, BearingSpecs.SizeRow row, BearingSpecs.NeedleSection spec)
    {
        var bore = row.Bore / 2.0;
        var outside = row.Outside / 2.0;
        var shaftRace = spec.InnerRaceDiameter / 2;
        var radius = row.ElementDiameter / 2;
        var pitch = shaftRace + radius + 0.02;
        var outerRace = pitch + radius + 0.02;
        var flange = pitch - 0.52 * radius;
        var middle = row.Width / 2;
        var lipWidth = (row.Width - spec.RollerLength) / 2 - 1.1;
        var r = row.Chamfer;
        var inner = g.RevolveProfile(
        [
            bore + r, 0, shaftRace - r, 0, shaftRace, r, shaftRace, row.Width - r,
            shaftRace - r, row.Width, bore + r, row.Width, bore, row.Width - r, bore, r,
        ]);
        var outer = g.RevolveProfile(
        [
            flange, 0, outside - r, 0, outside, r, outside, row.Width - r, outside - r, row.Width,
            flange, row.Width, flange, row.Width - lipWidth,
            outerRace, row.Width - lipWidth, outerRace, lipWidth, flange, lipWidth,
        ]);
        var needle = new Part("Needle", g.Cylinder(row.ElementDiameter, -spec.RollerLength / 2, spec.RollerLength));
        var rolling = BearingGeometry.RollingRow(needle, row.ElementCount, pitch, middle);
        var cage = BearingGeometry.WindowCage(g, row.ElementCount, pitch, middle,
            radius, spec.RollerLength / 2 + 0.56, 0.28);
        return new(new("InnerRing", inner), new("OuterRing", outer), rolling, cage,
            "ISO 1206:2023", "needle_roller", spec.RollerLength);
    }

    private static object VerifySection(Shape inner, Shape outer, BearingSpecs.SizeRow row)
    {
        if (row.Taper is { } taper)
        {
            var (innerWidth, outerWidth) = (AxialWidth(inner), AxialWidth(outer));
            BearingGeometry.CheckDimension(innerWidth, taper.ConeWidth, "cone width");
            BearingGeometry.CheckDimension(outerWidth, taper.CupWidth, "cup width");
            var pitch = (row.Bore + row.Outside) / 4.0;
            foreach (var z in new[] { taper.CupWidth * 0.35, taper.CupWidth * 0.70 })
            {
                var coneRace = TaperRaceRadius(pitch, row.Width / 2, row.ElementDiameter / 2, z, -1);
                var cupRace = TaperRaceRadius(pitch, row.Width / 2, row.ElementDiameter / 2, z, 1);
                if (!Inside(inner, coneRace - 0.05, z) || Inside(inner, coneRace + 0.05, z) ||
                    Inside(outer, cupRace - 0.05, z) || !Inside(outer, cupRace + 0.05, z))
                    throw new InvalidOperationException("STEP taper did not retain the two inclined raceways.");
            }
            return new { cone_width_mm = Math.Round(innerWidth, 6), cup_width_mm = Math.Round(outerWidth, 6) };
        }
        if (row.Thrust is { } thrust)
        {
            var bounds = outer.Measure();
            var housingBore = outer.DiameterAt((bounds.ZMin + bounds.ZMax) / 2);
            Native.Check(Native.WidthY(inner, out var shaftOutside));
            BearingGeometry.CheckDimension(housingBore, thrust.HousingWasherBore, "housing washer bore");
            BearingGeometry.CheckDimension(shaftOutside, thrust.ShaftWasherOutside, "shaft washer outside diameter");
            if (inner.Measure().ZMin <= bounds.ZMax)
                throw new InvalidOperationException("STEP thrust bearing did not retain two axially separated washers.");
            return new { housing_washer_bore_mm = Math.Round(housingBore, 6), shaft_washer_outside_mm = Math.Round(shaftOutside, 6) };
        }

        var race = row.Needle!.InnerRaceDiameter;
        Native.Check(Native.WidthY(inner, out var measuredRace));
        BearingGeometry.CheckDimension(measuredRace, race, "needle inner-ring race diameter");
        var lowerFlange = outer.DiameterAt(0.75);
        var upperFlange = outer.DiameterAt(row.Width - 0.75);
        BearingGeometry.CheckDimension(lowerFlange, upperFlange, "needle outer flange bores");
        if (outer.DiameterAt(row.Width / 2) <= lowerFlange)
            throw new InvalidOperationException("STEP needle bearing did not retain its two outer flanges.");
        return new { inner_ring_race_mm = Math.Round(measuredRace, 6), outer_flange_count = 2 };

        static bool Inside(Shape shape, double radius, double z) =>
            Native.Check(Native.Contains(shape, radius, 0, z)) == 1;

        static double AxialWidth(Shape shape)
        {
            var bounds = shape.Measure();
            return bounds.ZMax - bounds.ZMin;
        }
    }
}
