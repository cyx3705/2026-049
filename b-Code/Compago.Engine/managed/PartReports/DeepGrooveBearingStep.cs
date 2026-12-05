using static Compago.DeepGrooveBearing;

namespace Compago;

internal static class DeepGrooveBearingStep
{
    internal static object WriteVerifiedStep(BearingSpecs.Spec spec, string path)
    {
        var data = spec.Dimensions;
        using var geometry = new OcctGeometry();
        var assembly = Build(geometry, spec.ProductName, boreDiameterMm: data.Bore, outsideDiameterMm: data.Outside,
            widthMm: data.Width, chamferMm: data.Chamfer, elementDiameterMm: data.ElementDiameter,
            elementCount: data.ElementCount, closurePartName: spec.Closure.PartName,
            useSeal: spec.Closure.Id == "seal", flangeDiameterMm: data.OuterFlange?.Diameter,
            flangeWidthMm: data.OuterFlange?.Width, reliefChamferMm: data.Magneto?.ReliefChamfer);
        StepWriter.Write(assembly, path);
        using var tree = new StepTree(path);
        var nodes = Verification.MatchStep(assembly, tree);
        var root = assembly.Name;
        var rotatingPath = data.Magneto is null ? root : $"{root}/{InnerAssembly}";
        using var inner = tree.ShapeAt(nodes.Single(node => node.Path == $"{rotatingPath}/{InnerRing}").Index);
        using var outer = tree.ShapeAt(nodes.Single(node => node.Path == $"{root}/{OuterRing}").Index);
        var (bore, outside, width) = data.OuterFlange is { } flange
            ? VerifyFlangedEnvelope(inner, outer, data, flange)
            : BearingInspection.VerifyEnvelope(inner, outer, data);
        var releaseBore = data.Magneto is null ? (double?)null : VerifyOuterRelief(outer, data);

        var balls = nodes.Where(node => node.Path == $"{rotatingPath}/{RollingSet}/{Ball}").ToArray();
        using var ball = tree.ShapeAt(balls[0].Index);
        var ballBounds = ball.Measure();
        var ballDiameter = ballBounds.ZMax - ballBounds.ZMin;
        BearingInspection.CheckDimension(ballDiameter, data.ElementDiameter, "ball diameter");
        var coverCount = spec.Closure.PartName is { } name ? nodes.Count(node => node.Path == $"{root}/{name}") : 0;

        var tolerance = data.Magneto?.OutsideToleranceUm;
        var outerDeviation = tolerance is null ? null : new
        {
            lower = spec.Type == BearingSpecs.MagnetoEn ? -tolerance.Value : 0,
            upper = spec.Type == BearingSpecs.MagnetoE ? tolerance.Value : 0,
        };
        return new
        {
            type = spec.Type, size = data.Size, closure = spec.Closure.Id, catalog = spec.Family.Catalog,
            designation = spec.Designation, base_designation = data.BasicDesignation,
            base_catalog_reference = data.ProductReference,
            boundary_standard = spec.Type switch
            {
                BearingSpecs.FlangedMiniatureBall => "GB/T 7218:2013",
                BearingSpecs.InstrumentPrecisionBall => "ISO 1224-1:2007 (nominal envelope)",
                BearingSpecs.MagnetoE or BearingSpecs.MagnetoEn => null,
                _ => "ISO 15:2017",
            },
            bore_mm = data.Bore, outside_diameter_mm = data.Outside, width_mm = data.Width,
            flange_outside_diameter_mm = data.OuterFlange?.Diameter, flange_width_mm = data.OuterFlange?.Width,
            separable_outer_ring = data.Magneto is not null, inner_assembly_release_axis = data.Magneto is null ? null : "+Z",
            outside_diameter_class_n_deviation_um = outerDeviation,
            catalog_min_chamfer_mm = data.Chamfer, ball_count = data.ElementCount, ball_diameter_mm = data.ElementDiameter,
            rolling_element_type = "ball", rolling_element_count = data.ElementCount, rolling_element_diameter_mm = data.ElementDiameter,
            closure_material = spec.Closure.Material, profile = "reference-geometry",
            axis = "+Z", mounting_face_z_mm = new[] { 0, data.Width },
            readback = new
            {
                bore_mm = bore, outside_diameter_mm = outside, width_mm = width,
                ball_count = balls.Length, ball_diameter_mm = Math.Round(ballDiameter, 6), closure_count = coverCount,
                flange_outside_diameter_mm = data.OuterFlange?.Diameter, flange_width_mm = data.OuterFlange?.Width,
                separable_outer_ring = releaseBore.HasValue, counterbore_mm = releaseBore,
                rolling_element_count = balls.Length, rolling_element_diameter_mm = Math.Round(ballDiameter, 6),
                assembly_count = nodes.Count(node => node.IsAssembly),
                solid_occurrence_count = nodes.Count(node => !node.IsAssembly),
                part_definition_count = nodes.Where(node => !node.IsAssembly).Select(node => node.DefinitionId).Distinct().Count(),
            },
        };
    }

    private static (double Bore, double Outside, double Width) VerifyFlangedEnvelope(Shape inner, Shape outer,
        BearingSpecs.SizeRow data, BearingSpecs.OuterFlangeSection flange)
    {
        const double tolerance = 0.0001;
        var innerBounds = inner.Measure();
        var outerBounds = outer.Measure();
        var bore = inner.DiameterAt(data.Width / 2);
        Native.Check(Native.WidthY(outer, out var flangeDiameter));
        BearingInspection.CheckDimension(bore, data.Bore, "flanged bearing bore");
        BearingInspection.CheckDimension(flangeDiameter, flange.Diameter, "flange diameter");
        BearingInspection.CheckDimension(innerBounds.ZMin, outerBounds.ZMin, "first ring face");
        BearingInspection.CheckDimension(innerBounds.ZMax, outerBounds.ZMax, "second ring face");
        BearingInspection.CheckDimension(outerBounds.ZMax - outerBounds.ZMin, data.Width, "overall width");

        var stepZ = data.Width - flange.Width;
        var bodyRad = data.Outside / 2.0;
        var flangeProbe = (data.Outside + flange.Diameter) / 4;
        if (!Inside(outer, bodyRad - tolerance, stepZ / 2) || Inside(outer, bodyRad + tolerance, stepZ / 2) ||
            Inside(outer, flangeProbe, stepZ - tolerance) || !Inside(outer, flangeProbe, stepZ + tolerance))
            throw new InvalidOperationException("STEP flanged bearing did not retain its cylindrical body and flange width.");
        return (Math.Round(bore, 6), data.Outside, Math.Round(outerBounds.ZMax - outerBounds.ZMin, 6));
    }

    private static double VerifyOuterRelief(Shape outer, BearingSpecs.SizeRow row)
    {
        var pitch = (row.Bore + row.Outside) / 4;
        var radius = row.ElementDiameter / 2;
        var shoulderProbe = pitch + 0.64 * radius;
        var opening = outer.DiameterAt(row.Width * 0.78);
        BearingInspection.CheckDimension(opening, 2 * ReliefRadius(pitch, radius), "Magneto release diameter");
        if (!Inside(outer, shoulderProbe, row.Width * 0.10) ||
            Inside(outer, shoulderProbe, row.Width * 0.90) || opening <= 2 * (pitch + radius))
            throw new InvalidOperationException("STEP Magneto outer ring did not retain its single shoulder and release side.");
        return Math.Round(opening, 6);
    }

    private static bool Inside(Shape shape, double radius, double z) =>
        Native.Check(Native.Contains(shape, radius, 0, z)) == 1;
}
