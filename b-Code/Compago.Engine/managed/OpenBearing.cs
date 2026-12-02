namespace Compago;

internal static class OpenBearing
{
    private sealed record Section(Shape Inner, Shape Outer, Part Element, double Pitch, double HalfCage, double CageRim);

    internal static object WriteVerifiedStep(BearingSpecs.Spec spec, string path)
    {
        var dimensions = spec.Dimensions;
        using var geometry = new Geometry();
        var instrument = spec.Type == BearingSpecs.InstrumentPrecisionRoller;
        var section = dimensions.Nu is { } profile
            ? Cylindrical(geometry, dimensions, profile, instrument ? 0.07 : 0.12)
            : Angular(geometry, dimensions);
        var middle = dimensions.Width / 2.0;
        var cage = BearingGeometry.WindowCage(geometry, dimensions.ElementCount, section.Pitch, middle,
            dimensions.ElementDiameter / 2, section.HalfCage, section.CageRim);
        var row = BearingGeometry.RollingRow(section.Element, dimensions.ElementCount, section.Pitch, middle);
        using var model = new BearingModel(geometry, new(spec.ProductName,
            new(new Part("InnerRing", section.Inner)), new(new Part("OuterRing", section.Outer)), new(row), new(cage)));
        model.WriteStep(path);

        using var tree = new StepTree(path);
        var nodes = Verification.MatchStep(model, tree);
        var root = model.Root.Name;
        using var inner = tree.ShapeAt(nodes.Single(node => node.Path == $"{root}/InnerRing").Index);
        using var outer = tree.ShapeAt(nodes.Single(node => node.Path == $"{root}/OuterRing").Index);
        var (bore, outside, width) = BearingGeometry.VerifyEnvelope(inner, outer, dimensions);
        var rolling = nodes.Where(node => node.Path == $"{root}/RollingSet/{section.Element.Name}").ToArray();
        using var element = tree.ShapeAt(rolling[0].Index);
        Native.Check(Native.WidthY(element, out var elementDiameter));
        BearingGeometry.CheckDimension(elementDiameter, dimensions.ElementDiameter, "rolling element diameter");
        var elementBounds = element.Measure();
        var elementLength = elementBounds.ZMax - elementBounds.ZMin;
        double? flangeBore = null;
        if (dimensions.Nu is { } nu)
        {
            BearingGeometry.CheckDimension(elementLength, nu.RollerLength, "roller length");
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

    private static Section Angular(Geometry geometry, BearingSpecs.SizeRow row)
    {
        var bore = row.Bore / 2.0;
        var outside = row.Outside / 2.0;
        var pitch = (bore + outside) / 2;
        var middle = row.Width / 2.0;
        var radius = row.ElementDiameter / 2;
        var chamfer = row.Chamfer;
        var innerHigh = pitch - 0.38 * radius;
        var innerLow = pitch - 0.90 * radius;
        var outerHigh = pitch + 0.38 * radius;
        var outerLow = pitch + 0.90 * radius;
        var inner = geometry.RevolveProfile(
        [
            bore + chamfer, 0, innerHigh, 0, innerHigh, middle + 0.10 * radius,
            innerLow, middle + 0.65 * radius, innerLow, row.Width, bore + chamfer, row.Width,
            bore, row.Width - chamfer, bore, chamfer,
        ]);
        var outer = geometry.RevolveProfile(
        [
            outerLow, 0, outside - chamfer, 0, outside, chamfer, outside, row.Width - chamfer,
            outside - chamfer, row.Width, outerHigh, row.Width, outerHigh, middle - 0.10 * radius,
            outerLow, middle - 0.65 * radius,
        ]);

        // Offset the raceway curvature centers along the nominal line of contact.
        var angle = row.ContactAngle!.Value * Math.PI / 180;
        var radialOffset = 0.03 * radius * Math.Cos(angle);
        var axialOffset = 0.03 * radius * Math.Sin(angle);
        inner = geometry.Cut(inner, geometry.Torus(middle + axialOffset, pitch + radialOffset, 1.04 * radius));
        outer = geometry.Cut(outer, geometry.Torus(middle - axialOffset, pitch - radialOffset, 1.04 * radius));
        return new(inner, outer, new("Ball", geometry.Sphere(radius)), pitch, 1.17 * radius, 0.13 * radius);
    }

    private static Section Cylindrical(Geometry geometry, BearingSpecs.SizeRow row, BearingSpecs.NuSection profile,
        double lipFraction)
    {
        var bore = row.Bore / 2.0;
        var outside = row.Outside / 2.0;
        var radius = row.ElementDiameter / 2;
        var chamfer = row.Chamfer;
        var innerRace = profile.InnerRaceDiameter / 2;
        var rollerClearance = 0.012 * radius;
        var pitch = innerRace + radius + rollerClearance;
        var outerRace = pitch + radius + rollerClearance;
        var flange = profile.OuterFlangeBore / 2;
        var lipWidth = lipFraction * row.Width;
        var inner = geometry.RevolveProfile(
        [
            bore + chamfer, 0, innerRace, 0, innerRace, row.Width, bore + chamfer, row.Width,
            bore, row.Width - chamfer, bore, chamfer,
        ]);
        var outer = geometry.RevolveProfile(
        [
            flange, 0, outside - chamfer, 0, outside, chamfer, outside, row.Width - chamfer,
            outside - chamfer, row.Width, flange, row.Width, flange, row.Width - lipWidth,
            outerRace, row.Width - lipWidth, outerRace, lipWidth, flange, lipWidth,
        ]);
        var roller = geometry.Cylinder(row.ElementDiameter, -profile.RollerLength / 2, profile.RollerLength);
        return new(inner, outer, new("Roller", roller), pitch,
            profile.RollerLength / 2 + 0.040 * row.Width, 0.022 * row.Width);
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
        BearingGeometry.CheckDimension(firstFlange, nu.OuterFlangeBore, "lower outer flange bore");
        BearingGeometry.CheckDimension(outer.DiameterAt(high), nu.OuterFlangeBore, "upper outer flange bore");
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
