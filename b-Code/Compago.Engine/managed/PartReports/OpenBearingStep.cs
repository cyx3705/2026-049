using static Compago.OpenBearing;

namespace Compago;

internal static class OpenBearingStep
{
    internal static object WriteVerifiedStep(BearingSpecs.Spec spec, string path)
    {
        var dimensions = spec.Dimensions;
        using var geometry = new OcctGeometry();
        var instrument = spec.Type == BearingSpecs.InstrumentPrecisionRoller;
        var (model, section) = BuildFromSpec(geometry, spec);
        StepWriter.Write(model, path);

        using var tree = new StepTree(path);
        var nodes = Verification.MatchStep(model, tree);
        var root = model.Name;
        using var inner = tree.ShapeAt(nodes.Single(node => node.Path == $"{root}/InnerRing").Index);
        using var outer = tree.ShapeAt(nodes.Single(node => node.Path == $"{root}/OuterRing").Index);
        var (bore, outside, width) = BearingInspection.VerifyEnvelope(inner, outer, dimensions);
        var rolling = nodes.Where(node => node.Path == $"{root}/RollingSet/{section.Element.Name}").ToArray();
        using var element = tree.ShapeAt(rolling[0].Index);
        Native.Check(Native.WidthY(element, out var elementDiameter));
        BearingInspection.CheckDimension(elementDiameter, dimensions.ElementDiameter, "rolling element diameter");
        var elementBounds = element.Measure();
        var elementLength = elementBounds.ZMax - elementBounds.ZMin;
        double? flangeBore = null;
        if (dimensions.Nu is { } nu)
        {
            BearingInspection.CheckDimension(elementLength, nu.RollerLength, "roller length");
            flangeBore = VerifyNuSection(inner, outer, dimensions, nu);
        }
        else
        {
            VerifyAngularSection(inner, outer, dimensions, section.Pitch);
        }

        return new
        {
            type = spec.Type, size = dimensions.Size, closure = spec.Closure.Id, catalog = spec.Family.Catalog,
            designation = spec.Designation, base_designation = dimensions.BasicDesignation,
            base_catalog_reference = instrument ? null : dimensions.ProductReference,
            boundary_standard = instrument ? null : "ISO 15:2017",
            catalog_table = instrument ? "ISO Instrument Roller / ISO_DATA_BEARINGS_RAD_CYL_ROLLER" : null,
            bore_mm = dimensions.Bore, outside_diameter_mm = dimensions.Outside,
            width_mm = dimensions.Width, catalog_min_chamfer_mm = instrument ? (double?)null : dimensions.Chamfer,
            modeled_chamfer_mm = instrument ? dimensions.Chamfer : (double?)null, contact_angle_deg = dimensions.ContactAngle,
            rolling_element_type = dimensions.Nu is null ? "ball" : "cylindrical_roller",
            rolling_element_count = dimensions.ElementCount, rolling_element_diameter_mm = dimensions.ElementDiameter,
            roller_length_mm = dimensions.Nu?.RollerLength, profile = "reference-geometry",
            axis = "+Z", mounting_face_z_mm = new[] { 0, dimensions.Width },
            readback = new
            {
                bore_mm = bore, outside_diameter_mm = outside, width_mm = width,
                rolling_element_count = rolling.Length, rolling_element_diameter_mm = Math.Round(elementDiameter, 6),
                roller_length_mm = dimensions.Nu is null ? (double?)null : Math.Round(elementLength, 6),
                closure_count = 0, section_verified = true, outer_flange_count = flangeBore.HasValue ? (int?)2 : null,
                inner_flange_count = flangeBore.HasValue ? (int?)0 : null, outer_flange_bore_mm = flangeBore,
                assembly_count = nodes.Count(node => node.IsAssembly),
                solid_occurrence_count = nodes.Count(node => !node.IsAssembly),
                part_definition_count = nodes.Where(node => !node.IsAssembly).Select(node => node.DefinitionId).Distinct().Count(),
            },
        };
    }

    private static void VerifyAngularSection(Shape inner, Shape outer, BearingSpecs.SizeRow row, double pitch)
    {
        var offset = 0.65 * row.ElementDiameter / 2;
        var low = row.Width * 0.12;
        var high = row.Width - low;
        if (!Inside(inner, pitch - offset, low) || Inside(inner, pitch - offset, high)
            || Inside(outer, pitch + offset, low) || !Inside(outer, pitch + offset, high))
            throw new InvalidOperationException("STEP angular contact bearing lost its opposed high shoulders.");
    }

    private static double VerifyNuSection(Shape inner, Shape outer, BearingSpecs.SizeRow row, BearingSpecs.NuSection nu)
    {
        var low = row.Width * 0.06;
        var high = row.Width - low;
        var firstFlange = outer.DiameterAt(low);
        BearingInspection.CheckDimension(firstFlange, nu.OuterFlangeBore, "lower outer flange bore");
        BearingInspection.CheckDimension(outer.DiameterAt(high), nu.OuterFlangeBore, "upper outer flange bore");
        if (outer.DiameterAt(row.Width / 2.0) <= firstFlange
            || Inside(inner, nu.InnerRaceDiameter / 2 + 0.02, low)
            || Inside(inner, nu.InnerRaceDiameter / 2 + 0.02, high)
            || !Inside(inner, nu.InnerRaceDiameter / 2 - 0.02, low)
            || !Inside(inner, nu.InnerRaceDiameter / 2 - 0.02, high))
            throw new InvalidOperationException("STEP NU bearing lost its two outer flanges or its flush inner race.");
        return Math.Round(firstFlange, 6);
    }

    private static bool Inside(Shape shape, double radius, double z) =>
        Native.Check(Native.Contains(shape, radius, 0, z)) == 1;
}
