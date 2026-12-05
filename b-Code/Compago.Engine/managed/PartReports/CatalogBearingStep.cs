using static Compago.CatalogBearing;

namespace Compago;

internal static class CatalogBearingStep
{
    internal static object WriteVerifiedStep(BearingSpecs.Spec spec, string path)
    {
        var dimensions = spec.Dimensions;
        using var geometry = new OcctGeometry();
        var (model, section) = BuildFromSpec(geometry, spec);
        StepWriter.Write(model, path);

        using var tree = new StepTree(path);
        var nodes = Verification.MatchStep(model, tree);
        var root = model.Name;
        using var inner = tree.ShapeAt(nodes.Single(node => node.Path == $"{root}/{section.Inner.Name}").Index);
        using var outer = tree.ShapeAt(nodes.Single(node => node.Path == $"{root}/{section.Outer.Name}").Index);
        var innerBounds = inner.Measure();
        var outerBounds = outer.Measure();
        var bore = inner.DiameterAt((innerBounds.ZMin + innerBounds.ZMax) / 2);
        Native.Check(Native.WidthY(outer, out var outside));
        var start = Math.Min(innerBounds.ZMin, outerBounds.ZMin);
        var width = Math.Max(innerBounds.ZMax, outerBounds.ZMax) - start;
        BearingInspection.CheckDimension(start, 0, "first mounting face");
        BearingInspection.CheckDimension(bore, dimensions.Bore, "bore");
        BearingInspection.CheckDimension(outside, dimensions.Outside, "outside diameter");
        BearingInspection.CheckDimension(width, dimensions.Width, "overall width");
        var sectionDetails = VerifySection(inner, outer, dimensions);

        var rolling = nodes.Where(node => !node.IsAssembly &&
            node.Path.StartsWith($"{root}/{section.RollingSet.Name}/", StringComparison.Ordinal)).ToArray();
        using var element = tree.ShapeAt(rolling[0].Index);
        Native.Check(Native.WidthY(element, out var diameter));
        var radiusIncrease = dimensions.Taper is null ? 0 : section.RollerLength!.Value
            * TaperSlope((dimensions.Bore + dimensions.Outside) / 4.0, dimensions.ElementDiameter / 2);
        BearingInspection.CheckDimension(diameter, dimensions.ElementDiameter + radiusIncrease, "largest rolling-element diameter");
        if (dimensions.Needle is { } needle)
        {
            var bounds = element.Measure();
            BearingInspection.CheckDimension(bounds.ZMax - bounds.ZMin, needle.RollerLength, "needle length");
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

    private static object VerifySection(Shape inner, Shape outer, BearingSpecs.SizeRow row)
    {
        if (row.Taper is { } taper)
        {
            var (innerWidth, outerWidth) = (AxialWidth(inner), AxialWidth(outer));
            BearingInspection.CheckDimension(innerWidth, taper.ConeWidth, "cone width");
            BearingInspection.CheckDimension(outerWidth, taper.CupWidth, "cup width");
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
            BearingInspection.CheckDimension(housingBore, thrust.HousingWasherBore, "housing washer bore");
            BearingInspection.CheckDimension(shaftOutside, thrust.ShaftWasherOutside, "shaft washer outside diameter");
            if (inner.Measure().ZMin <= bounds.ZMax)
                throw new InvalidOperationException("STEP thrust bearing did not retain two axially separated washers.");
            return new { housing_washer_bore_mm = Math.Round(housingBore, 6), shaft_washer_outside_mm = Math.Round(shaftOutside, 6) };
        }

        var race = row.Needle!.InnerRaceDiameter;
        Native.Check(Native.WidthY(inner, out var measuredRace));
        BearingInspection.CheckDimension(measuredRace, race, "needle inner-ring race diameter");
        var lowerFlange = outer.DiameterAt(0.75);
        var upperFlange = outer.DiameterAt(row.Width - 0.75);
        BearingInspection.CheckDimension(lowerFlange, upperFlange, "needle outer flange bores");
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
