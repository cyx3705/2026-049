using static Compago.RadialNeedleBearing;

namespace Compago;

internal static class RadialNeedleBearingStep
{
    internal static object WriteVerifiedStep(BearingSpecs.Spec spec, string path)
    {
        var row = spec.Dimensions;
        var needleLength = row.Needle!.RollerLength;
        var ringKind = spec.Type switch
        {
            BearingSpecs.NeedleRollerRna => "machined",
            BearingSpecs.NeedleRollerHk => "drawn_cup",
            BearingSpecs.NeedleRollerK => null,
            _ => throw new ArgumentOutOfRangeException(nameof(spec)),
        };
        using var geometry = new OcctGeometry();
        var (rootAssembly, rollingName, cageName, ringName, middle, lipWidth, raceRadius, lipRadius) =
            Build(geometry, spec.ProductName, ringKind, boreDiameterMm: row.Bore, outsideDiameterMm: row.Outside,
                widthMm: row.Width, chamferMm: row.Chamfer, elementDiameterMm: row.ElementDiameter,
                elementCount: row.ElementCount, needleLength);
        using var model = new BearingModel(geometry, rootAssembly);
        model.WriteStep(path);

        using var tree = new StepTree(path);
        var nodes = Verification.MatchStep(model, tree);
        var root = model.Root.Name;
        var rollers = nodes.Where(node => node.Path == $"{root}/{rollingName}/Needle").ToArray();
        using var element = tree.ShapeAt(rollers[0].Index);
        Native.Check(Native.WidthY(element, out var diameter));
        var elementBounds = element.Measure();
        BearingInspection.CheckDimension(diameter, row.ElementDiameter, "needle diameter");
        BearingInspection.CheckDimension(elementBounds.ZMax - elementBounds.ZMin, needleLength, "needle length");
        // The first instance is at +X. Its measured diameter and STEP placement locate both running envelopes.
        var fw = 2 * rollers[0].World.X - diameter;
        var ew = 2 * rollers[0].World.X + diameter;
        BearingInspection.CheckDimension(fw, row.Bore, "needle inner envelope Fw");
        if (ringName is null)
            BearingInspection.CheckDimension(ew, row.Outside, "needle outer envelope Ew");

        using var cageShape = tree.ShapeAt(nodes.Single(node => node.Path == $"{root}/{cageName}").Index);
        using var ringShape = ringName is null ? null : tree.ShapeAt(nodes.Single(node => node.Path == $"{root}/{ringName}").Index);
        var bounds = (ringShape ?? cageShape).Measure();
        BearingInspection.CheckDimension(bounds.ZMin, 0, "first axial face");
        BearingInspection.CheckDimension(bounds.ZMax, row.Width, "second axial face");
        double? outside = null;
        double? race = null;
        double? lip = null;
        if (ringShape is not null)
        {
            Native.Check(Native.WidthY(ringShape, out var ringDiameter));
            outside = ringDiameter;
            race = ringShape.DiameterAt(middle);
            lip = ringShape.DiameterAt(lipWidth / 2);
            var otherLip = ringShape.DiameterAt(row.Width - lipWidth / 2);
            BearingInspection.CheckDimension(ringDiameter, row.Outside, "outer ring diameter");
            BearingInspection.CheckDimension(race.Value, 2 * raceRadius, "outer ring raceway diameter");
            BearingInspection.CheckDimension(lip.Value, 2 * lipRadius, "first outer ring lip");
            BearingInspection.CheckDimension(otherLip, 2 * lipRadius, "second outer ring lip");
        }

        return new
        {
            type = spec.Type, size = row.Size, closure = spec.Closure.Id, catalog = spec.Family.Catalog,
            designation = spec.Designation, base_designation = row.BasicDesignation,
            base_catalog_reference = row.ProductReference,
            boundary_standard = ringKind switch
            {
                "machined" => "ISO 1206:2023",
                "drawn_cup" => "ISO 3245:2023",
                _ => "ISO 3030:2022",
            },
            bore_mm = (double?)null, outside_diameter_mm = ringName is null ? (double?)null : row.Outside,
            roller_inner_envelope_mm = row.Bore, roller_outer_envelope_mm = Math.Round(ew, 6),
            width_mm = row.Width, outer_ring_kind = ringKind,
            shaft_raceway_required = true, housing_raceway_required = ringName is null,
            rolling_element_type = "needle_roller", rolling_element_count = row.ElementCount,
            rolling_element_diameter_mm = row.ElementDiameter, roller_length_mm = needleLength,
            profile = "reference-geometry", axis = "+Z", mounting_face_z_mm = new[] { 0, row.Width },
            readback = new
            {
                roller_inner_envelope_mm = Math.Round(fw, 6), roller_outer_envelope_mm = Math.Round(ew, 6),
                outside_diameter_mm = Round(outside), width_mm = Math.Round(bounds.ZMax - bounds.ZMin, 6),
                inner_ring_present = false, outer_ring_present = ringShape is not null,
                outer_flange_count = ringShape is null ? 0 : 2,
                outer_ring_raceway_mm = Round(race), outer_flange_bore_mm = Round(lip),
                rolling_element_count = rollers.Length, rolling_element_diameter_mm = Math.Round(diameter, 6),
                assembly_count = nodes.Count(node => node.IsAssembly),
                solid_occurrence_count = nodes.Count(node => !node.IsAssembly),
                part_definition_count = nodes.Where(node => !node.IsAssembly).Select(node => node.DefinitionId).Distinct().Count(),
                section_verified = true,
            },
        };

        static double? Round(double? value) => value.HasValue ? Math.Round(value.Value, 6) : null;
    }
}
