namespace Compago;

internal static class DoubleRowBearing
{
    private const double RaceClearance = 0.045;
    private enum BallRace { SelfAligning, Angular, DeepGroove }

    private sealed record Section(Part InnerRing, Part OuterRing, Assembly RollingSet, Part[] Cages,
        double Pitch, double RowOffset, double? SphericalRadius = null, double? CylindricalRollerLength = null);

    internal static object WriteVerifiedStep(BearingSpecs.Spec spec, string path)
    {
        using var geometry = new Geometry();
        var dimensions = spec.Dimensions;
        var section = spec.Type switch
        {
            BearingSpecs.SelfAligningBall => Balls(geometry, dimensions, BallRace.SelfAligning),
            BearingSpecs.SphericalRoller => Rollers(geometry, dimensions),
            BearingSpecs.DoubleRowAngularContactBall => Balls(geometry, dimensions, BallRace.Angular),
            BearingSpecs.DoubleRowDeepGrooveBall => Balls(geometry, dimensions, BallRace.DeepGroove),
            BearingSpecs.CylindricalRollerNn or BearingSpecs.CylindricalRollerNnu
                => CylindricalRollers(geometry, dimensions, dimensions.DoubleCylinder!),
            _ => throw new ArgumentOutOfRangeException(nameof(spec)),
        };
        List<Occurrence> components = [new(section.InnerRing), new(section.OuterRing), new(section.RollingSet)];
        components.AddRange(section.Cages.Select(cage => new Occurrence(cage)));
        using var model = new BearingModel(geometry, new(spec.ProductName, components.ToArray()));
        model.WriteStep(path);

        using var tree = new StepTree(path);
        var nodes = Verification.MatchStep(model, tree);
        var root = model.Root.Name;
        using var inner = tree.ShapeAt(nodes.Single(n => n.Path == $"{root}/InnerRing").Index);
        using var outer = tree.ShapeAt(nodes.Single(n => n.Path == $"{root}/OuterRing").Index);
        var (bore, outside, width) = BearingGeometry.VerifyEnvelope(inner, outer, dimensions);
        VerifyRaceways(inner, outer, section, dimensions);
        var counts = new int[2];
        var cylinder = dimensions.DoubleCylinder;
        var element = cylinder is not null ? "CylindricalRoller" : dimensions.BarrelLength.HasValue ? "BarrelRoller" : "Ball";
        var elementKind = cylinder is not null ? "cylindrical_roller" : dimensions.BarrelLength.HasValue ? "barrel_roller" : "ball";
        int? innerFlanges = cylinder is null ? null : cylinder.InnerFlanges ? 3 : 0;
        int? outerFlanges = cylinder is null ? null : cylinder.InnerFlanges ? 0 : 3;
        string[] rows = ["LowerRow", "UpperRow"];
        for (int index = 0; index < rows.Length; index++)
        {
            var instances = nodes.Where(n => n.Path == $"{root}/RollingSet/{rows[index]}/{element}").ToArray();
            counts[index] = instances.Length;
            BearingGeometry.CheckDimension(counts[index], dimensions.ElementCount, $"{rows[index]} element count");
            using var shape = tree.ShapeAt(instances[0].Index);
            Native.Check(Native.WidthY(shape, out var diameter));
            BearingGeometry.CheckDimension(diameter, dimensions.ElementDiameter, $"{rows[index]} element diameter");
            if (dimensions.BarrelLength is { } length)
                VerifyCrown(shape, dimensions.ElementDiameter / 2, length, section.Pitch, section.RowOffset, index == 0 ? -1 : 1);
            if (section.CylindricalRollerLength is { } cylinderLength)
            {
                var bounds = shape.Measure();
                BearingGeometry.CheckDimension(bounds.ZMax - bounds.ZMin, cylinderLength, $"{rows[index]} roller length");
            }
        }

        return new
        {
            type = spec.Type, size = dimensions.Size, closure = spec.Closure.Id, catalog = spec.Family.Catalog,
            designation = spec.Designation, base_designation = dimensions.BasicDesignation,
            base_catalog_reference = dimensions.ProductReference, boundary_standard = "ISO 15:2017",
            bore_mm = dimensions.Bore, outside_diameter_mm = dimensions.Outside, width_mm = dimensions.Width,
            modeled_chamfer_mm = dimensions.Chamfer, contact_angle_deg = dimensions.ContactAngle,
            contact_arrangement = dimensions.ContactAngle.HasValue ? "back-to-back" : null,
            common_spherical_outer_race = section.SphericalRadius.HasValue,
            rolling_element_type = elementKind, inner_flange_count = innerFlanges, outer_flange_count = outerFlanges,
            inner_raceway_diameter_mm = cylinder?.Fw, outer_raceway_diameter_mm = cylinder?.Ew,
            rolling_element_count = 2 * dimensions.ElementCount, rolling_element_count_per_row = dimensions.ElementCount,
            rolling_element_diameter_mm = dimensions.ElementDiameter,
            roller_length_mm = dimensions.BarrelLength ?? section.CylindricalRollerLength,
            profile = "reference-geometry", axis = "+Z", mounting_face_z_mm = new[] { 0, dimensions.Width },
            readback = new
            {
                bore_mm = bore, outside_diameter_mm = outside, width_mm = width,
                rolling_row_count = counts.Length, rolling_elements_per_row = counts, rolling_element_count = counts.Sum(),
                common_spherical_outer_race = section.SphericalRadius.HasValue,
                inner_flange_count = innerFlanges, outer_flange_count = outerFlanges,
                section_verified = true, closure_count = 0,
                assembly_count = nodes.Count(n => n.IsAssembly),
                solid_occurrence_count = nodes.Count(n => !n.IsAssembly),
                part_definition_count = nodes.Where(n => !n.IsAssembly).Select(n => n.DefinitionId).Distinct().Count(),
            },
        };
    }

    private static Section Balls(Geometry g, BearingSpecs.SizeRow row, BallRace race)
    {
        var bore = row.Bore / 2.0;
        var outside = row.Outside / 2.0;
        var pitch = (bore + outside) / 2;
        var mid = row.Width / 2;
        var offset = (race == BallRace.Angular ? 0.225 : 0.233) * row.Width;
        var radius = row.ElementDiameter / 2;
        var lower = mid - offset;
        var upper = mid + offset;
        var chamfer = row.Chamfer;
        Shape inner;
        Shape outer;
        double? sphere = null;
        if (race == BallRace.Angular)
        {
            var innerHigh = pitch - 0.37 * radius;
            var innerLow = pitch - 0.92 * radius;
            var outerHigh = pitch + 0.37 * radius;
            var outerLow = pitch + 0.92 * radius;
            inner = g.RevolveProfile(
            [
                bore + chamfer, 0, innerHigh, 0, innerHigh, lower + 0.12 * radius,
                innerLow, lower + 0.62 * radius, innerLow, upper - 0.62 * radius,
                innerHigh, upper - 0.12 * radius, innerHigh, row.Width, bore + chamfer, row.Width,
                bore, row.Width - chamfer, bore, chamfer,
            ]);
            outer = g.RevolveProfile(
            [
                outerLow, 0, outside - chamfer, 0, outside, chamfer, outside, row.Width - chamfer,
                outside - chamfer, row.Width, outerLow, row.Width, outerLow, upper - 0.62 * radius,
                outerHigh, upper - 0.12 * radius, outerHigh, lower + 0.12 * radius, outerLow, lower + 0.62 * radius,
            ]);
            var shift = 0.050 * radius;
            var (sin, cos) = Math.SinCos(row.ContactAngle!.Value * Math.PI / 180);
            foreach (var side in new[] { -1, 1 })
            {
                var z = mid + side * offset;
                // In an O arrangement the inner contacts face the two ends and the outer contacts face the center.
                inner = g.Cut(inner, g.Torus(z - side * shift * sin, pitch + shift * cos, radius + shift + RaceClearance));
                outer = g.Cut(outer, g.Torus(z + side * shift * sin, pitch - shift * cos, radius + shift + RaceClearance));
            }
        }
        else
        {
            inner = InnerStock(g, row, pitch - 0.44 * radius);
            inner = g.Cut(inner, g.Torus(lower, pitch, radius + RaceClearance));
            inner = g.Cut(inner, g.Torus(upper, pitch, radius + RaceClearance));
            if (race == BallRace.SelfAligning)
            {
                sphere = Math.Sqrt(pitch * pitch + offset * offset) + radius + RaceClearance;
                outer = SphericalOuter(g, row, sphere.Value);
            }
            else
            {
                outer = OuterStock(g, row, pitch + 0.44 * radius);
                outer = g.Cut(outer, g.Torus(lower, pitch, radius + RaceClearance));
                outer = g.Cut(outer, g.Torus(upper, pitch, radius + RaceClearance));
            }
        }

        var ball = new Part("Ball", g.Sphere(radius));
        var rows = new Assembly("RollingSet", new(RollingRow("LowerRow", ball, row, pitch, lower)),
            new(RollingRow("UpperRow", ball, row, pitch, upper)));
        var lowerCage = BearingGeometry.WindowCage(g, row.ElementCount, pitch, lower, radius, radius + 0.31, 0.22);
        var upperCage = BearingGeometry.WindowCage(g, row.ElementCount, pitch, upper, radius, radius + 0.31, 0.22);
        if (race == BallRace.DeepGroove)
            return new(new("InnerRing", inner), new("OuterRing", outer), rows,
                [new("LowerCage", lowerCage.Shape), new("UpperCage", upperCage.Shape)], pitch, offset);
        var webStart = lower + radius + 0.13;
        var webEnd = upper - radius - 0.13;
        var web = BearingGeometry.Annulus(g, pitch - 0.19 * radius, pitch + 0.19 * radius, webStart, webEnd - webStart);
        var cage = g.Fuse(g.Fuse(lowerCage.Shape, web), upperCage.Shape);

        return new(new("InnerRing", inner), new("OuterRing", outer), rows, [new("Cage", cage)], pitch, offset, sphere);
    }

    private static Section Rollers(Geometry g, BearingSpecs.SizeRow row)
    {
        var pitch = (row.Bore + row.Outside) / 4.0;
        var mid = row.Width / 2;
        var offset = 0.236 * row.Width;
        var radius = row.ElementDiameter / 2;
        var length = row.BarrelLength!.Value;
        var distance = Math.Sqrt(pitch * pitch + offset * offset);
        var crown = distance + radius;
        var inner = InnerStock(g, row, pitch - 0.61 * radius);
        var outer = SphericalOuter(g, row, crown + RaceClearance);
        var cages = new List<Part>(2);
        var rows = new List<Occurrence>(2);
        foreach (var side in new[] { -1, 1 })
        {
            var z = mid + side * offset;
            var tilt = Math.Atan2(-side * offset, pitch);
            var (sin, cos) = Math.SinCos(tilt);
            inner = g.Cut(inner, g.Torus(mid + side * 2 * offset, 2 * pitch, crown + RaceClearance));
            var barrel = g.Barrel(radius, EndRadius(crown, distance, length / 2), length);
            var element = new Part("BarrelRoller", g.Reorient(barrel, 0, 1, 0, tilt));
            rows.Add(new(RollingRow(side < 0 ? "LowerRow" : "UpperRow", element, row, pitch, z, orient: true)));

            var cageHalf = length / 2 + 0.50;
            var wall = 0.13 * radius;
            var lowRadius = pitch - cageHalf * sin / cos;
            var highRadius = pitch + cageHalf * sin / cos;
            var cage = g.RevolveProfile(
            [
                lowRadius - wall, z - cageHalf, lowRadius + wall, z - cageHalf,
                highRadius + wall, z + cageHalf, highRadius - wall, z + cageHalf,
            ]);
            var cavityLength = length + 0.22;
            var pocket = g.Barrel(radius + 0.11, EndRadius(crown, distance, cavityLength / 2) + 0.11, cavityLength);
            pocket = g.Reorient(pocket, 0, 1, 0, tilt);
            for (int index = 0; index < row.ElementCount; index++)
            {
                var angle = index * Math.Tau / row.ElementCount;
                cage = g.Cut(cage, g.Reorient(pocket, 0, 0, 1, angle,
                    pitch * Math.Cos(angle), pitch * Math.Sin(angle), z));
            }
            cages.Add(new(side < 0 ? "LowerCage" : "UpperCage", cage));
        }
        return new(new("InnerRing", inner), new("OuterRing", outer), new("RollingSet", rows.ToArray()),
            cages.ToArray(), pitch, offset, crown + RaceClearance);
    }

    private static Section CylindricalRollers(Geometry g, BearingSpecs.SizeRow row, BearingSpecs.DoubleCylinderSection spec)
    {
        var bore = row.Bore / 2.0;
        var outside = row.Outside / 2.0;
        var lowRace = spec.Fw / 2;
        var highRace = spec.Ew / 2;
        var pitch = (lowRace + highRace) / 2;
        var radius = row.ElementDiameter / 2;
        var r = row.Chamfer;
        var width = row.Width;
        var middle = width / 2;
        var end = 0.063 * width;
        var halfRib = 0.055 * width;
        var lower = (end + middle - halfRib) / 2;
        var upper = width - lower;
        var ribHeight = 0.57 * radius;
        var lowRib = lowRace + ribHeight;
        var highRib = highRace - ribHeight;
        Shape inner, outer;
        if (spec.InnerFlanges)
        {
            inner = g.RevolveProfile(
            [
                bore + r, 0, lowRib, 0, lowRib, end, lowRace, end,
                lowRace, middle - halfRib, lowRib, middle - halfRib,
                lowRib, middle + halfRib, lowRace, middle + halfRib,
                lowRace, width - end, lowRib, width - end, lowRib, width,
                bore + r, width, bore, width - r, bore, r,
            ]);
            outer = OuterStock(g, row, highRace);
        }
        else
        {
            inner = InnerStock(g, row, lowRace);
            outer = g.RevolveProfile(
            [
                highRib, 0, outside - r, 0, outside, r, outside, width - r,
                outside - r, width, highRib, width, highRib, width - end, highRace, width - end,
                highRace, middle + halfRib, highRib, middle + halfRib,
                highRib, middle - halfRib, highRace, middle - halfRib, highRace, end, highRib, end,
            ]);
        }

        var length = 0.345 * width;
        var roller = new Part("CylindricalRoller", g.Cylinder(row.ElementDiameter, -length / 2, length));
        var rows = new Assembly("RollingSet", new(RollingRow("LowerRow", roller, row, pitch, lower)),
            new(RollingRow("UpperRow", roller, row, pitch, upper)));
        var lowerCage = BearingGeometry.WindowCage(g, row.ElementCount, pitch, lower, radius, length / 2 + 0.30, 0.25);
        var upperCage = BearingGeometry.WindowCage(g, row.ElementCount, pitch, upper, radius, length / 2 + 0.30, 0.25);
        return new(new("InnerRing", inner), new("OuterRing", outer), rows,
            [new("LowerCage", lowerCage.Shape), new("UpperCage", upperCage.Shape)], pitch, middle - lower,
            CylindricalRollerLength: length);
    }

    // The roller axis is tangent to a sphere through its center. This crown follows the shared outer race.
    private static double EndRadius(double crown, double distance, double halfLength) =>
        Math.Sqrt(crown * crown - halfLength * halfLength) - distance;

    private static Assembly RollingRow(string name, Part element, BearingSpecs.SizeRow row, double pitch,
        double z, bool orient = false) =>
        new(name, Enumerable.Range(0, row.ElementCount).Select(index =>
        {
            var angle = index * Math.Tau / row.ElementCount;
            return new Occurrence(element, new(pitch * Math.Cos(angle), pitch * Math.Sin(angle), z, orient ? angle : 0));
        }).ToArray());

    private static Shape InnerStock(Geometry g, BearingSpecs.SizeRow row, double shoulder)
    {
        var bore = row.Bore / 2.0;
        var r = row.Chamfer;
        return g.RevolveProfile(
        [
            bore + r, 0, shoulder, 0, shoulder, row.Width, bore + r, row.Width,
            bore, row.Width - r, bore, r,
        ]);
    }

    private static Shape SphericalOuter(Geometry g, BearingSpecs.SizeRow row, double sphere) =>
        g.Cut(OuterStock(g, row, row.Bore / 2.0), g.Sphere(sphere, row.Width / 2));

    private static Shape OuterStock(Geometry g, BearingSpecs.SizeRow row, double stockBore)
    {
        var outside = row.Outside / 2.0;
        var r = row.Chamfer;
        return g.RevolveProfile(
        [
            stockBore, 0, outside - r, 0, outside, r, outside, row.Width - r,
            outside - r, row.Width, stockBore, row.Width,
        ]);
    }

    private static void VerifyRaceways(Shape inner, Shape outer, Section section, BearingSpecs.SizeRow row)
    {
        var middle = row.Width / 2;
        if (row.DoubleCylinder is { } cylinder)
        {
            var low = cylinder.Fw / 2;
            var high = cylinder.Ew / 2;
            var ribProbe = 0.18 * row.ElementDiameter;
            foreach (var z in new[] { middle - section.RowOffset, middle + section.RowOffset })
            {
                if (!Inside(inner, low - 0.04, z) || Inside(inner, low + 0.04, z) ||
                    Inside(outer, high - 0.04, z) || !Inside(outer, high + 0.04, z))
                    throw new InvalidOperationException("STEP cylinder did not retain both catalogue raceways.");
            }
            foreach (var z in new[] { 0.032 * row.Width, middle, 0.968 * row.Width })
            {
                if (Inside(inner, low + ribProbe, z) != cylinder.InnerFlanges ||
                    Inside(outer, high - ribProbe, z) == cylinder.InnerFlanges)
                    throw new InvalidOperationException("STEP cylinder did not retain the NN/NNU flange placement.");
            }
        }
        else if (section.SphericalRadius is { } sphere)
        {
            foreach (var z in new[] { middle - section.RowOffset, middle, middle + section.RowOffset })
            {
                var offset = z - middle;
                var radial = Math.Sqrt(sphere * sphere - offset * offset);
                if (Inside(outer, radial - 0.04, z) || !Inside(outer, radial + 0.04, z))
                    throw new InvalidOperationException("STEP outer ring did not retain its common spherical raceway.");
            }
            var elementRadius = row.ElementDiameter / 2;
            foreach (var side in new[] { -1, 1 })
            {
                var z = middle + side * section.RowOffset;
                var radial = row.BarrelLength.HasValue
                    ? 2 * section.Pitch - Math.Sqrt(sphere * sphere - section.RowOffset * section.RowOffset)
                    : section.Pitch - elementRadius - RaceClearance;
                if (!Inside(inner, radial - 0.045, z) || Inside(inner, radial + 0.045, z))
                    throw new InvalidOperationException("STEP inner ring lost one of its two raceways.");
            }
        }
        else if (row.ContactAngle.HasValue)
        {
            var probe = 0.64 * row.ElementDiameter / 2;
            foreach (var z in new[] { 0.10 * row.Width, 0.90 * row.Width })
            {
                if (!Inside(inner, section.Pitch - probe, z) || Inside(outer, section.Pitch + probe, z))
                    throw new InvalidOperationException("STEP double angular contact bearing lost its outward inner shoulders.");
            }
            if (Inside(inner, section.Pitch - probe, middle) || !Inside(outer, section.Pitch + probe, middle))
                throw new InvalidOperationException("STEP double angular contact bearing lost its central outer shoulder.");
        }

        else
        {
            var groove = row.ElementDiameter / 2 + RaceClearance;
            foreach (var z in new[] { middle - section.RowOffset, middle + section.RowOffset })
            {
                if (!Inside(inner, section.Pitch - groove - 0.04, z) ||
                    Inside(inner, section.Pitch - groove + 0.04, z) ||
                    !Inside(outer, section.Pitch + groove + 0.04, z) ||
                    Inside(outer, section.Pitch + groove - 0.04, z))
                    throw new InvalidOperationException("STEP double deep-groove bearing lost a row of opposed grooves.");
            }
            var shoulderProbe = 0.31 * row.ElementDiameter;
            if (!Inside(inner, section.Pitch - shoulderProbe, middle) ||
                !Inside(outer, section.Pitch + shoulderProbe, middle))
                throw new InvalidOperationException("STEP double deep-groove bearing lost its central shoulders.");
        }

        static bool Inside(Shape shape, double radius, double z) =>
            Native.Check(Native.Contains(shape, radius, 0, z)) == 1;
    }

    private static void VerifyCrown(Shape shape, double radius, double length, double pitch, double offset, int side)
    {
        var (sin, cos) = Math.SinCos(Math.Atan2(-side * offset, pitch));
        var distance = Math.Sqrt(pitch * pitch + offset * offset);
        var nearEnd = 0.47 * length;
        var probe = (radius + EndRadius(distance + radius, distance, nearEnd)) / 2;
        if (Native.Check(Native.Contains(shape, 0, probe, 0)) != 1
            || Native.Check(Native.Contains(shape, nearEnd * sin, probe, nearEnd * cos)) != 0)
            throw new InvalidOperationException("STEP roller did not retain its barrel crown.");
    }
}
