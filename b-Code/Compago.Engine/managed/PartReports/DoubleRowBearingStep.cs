using static Compago.DoubleRowBearing;

namespace Compago;

internal static class DoubleRowBearingStep
{
    internal static object WriteVerifiedStep(BearingSpecs.Spec spec, string path)
    {
        using var geometry = new OcctGeometry();
        var dimensions = spec.Dimensions;
        var (model, section) = BuildFromSpec(geometry, spec);
        StepWriter.Write(model, path);

        using var tree = new StepTree(path);
        var nodes = Verification.MatchStep(model, tree);
        var root = model.Name;
        using var inner = tree.ShapeAt(nodes.Single(n => n.Path == $"{root}/InnerRing").Index);
        using var outer = tree.ShapeAt(nodes.Single(n => n.Path == $"{root}/OuterRing").Index);
        var (bore, outside, width) = BearingInspection.VerifyEnvelope(inner, outer, dimensions);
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
            BearingInspection.CheckDimension(counts[index], dimensions.ElementCount, $"{rows[index]} element count");
            using var shape = tree.ShapeAt(instances[0].Index);
            Native.Check(Native.WidthY(shape, out var diameter));
            BearingInspection.CheckDimension(diameter, dimensions.ElementDiameter, $"{rows[index]} element diameter");
            if (dimensions.BarrelLength is { } length)
                VerifyCrown(shape, dimensions.ElementDiameter / 2, length, section.Pitch, section.RowOffset, index == 0 ? -1 : 1);
            if (section.CylindricalRollerLength is { } cylinderLength)
            {
                var bounds = shape.Measure();
                BearingInspection.CheckDimension(bounds.ZMax - bounds.ZMin, cylinderLength, $"{rows[index]} roller length");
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
