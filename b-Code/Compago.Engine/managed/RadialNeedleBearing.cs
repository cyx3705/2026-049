namespace Compago;

internal static class RadialNeedleBearing
{
    private const double RacewayClearance = 0.025;

    internal static object WriteVerifiedStep(BearingSpecs.Spec spec, string path)
    {
        var row = spec.Dimensions;
        var needleLength = row.Needle!.RollerLength;
        var rollerRadius = row.ElementDiameter / 2;
        var pitch = row.Bore / 2 + rollerRadius;
        var middle = row.Width / 2;
        var outerRadius = row.Outside / 2.0;
        var raceRadius = pitch + rollerRadius + RacewayClearance;
        var lipRadius = pitch - 0.34 * rollerRadius;
        var ringKind = spec.Type switch
        {
            BearingSpecs.NeedleRollerRna => "machined",
            BearingSpecs.NeedleRollerHk => "drawn_cup",
            BearingSpecs.NeedleRollerK => null,
            _ => throw new ArgumentOutOfRangeException(nameof(spec)),
        };
        var lipWidth = ringKind == "drawn_cup" ? outerRadius - raceRadius : 0.075 * row.Width;
        using var geometry = new Geometry();
        var rolling = BearingGeometry.RollingRow(
            new("Needle", geometry.Cylinder(row.ElementDiameter, -needleLength / 2, needleLength)),
            row.ElementCount, pitch, middle);
        var cageHalf = ringKind is null ? middle : needleLength / 2 + 0.38;
        var cage = BearingGeometry.WindowCage(geometry, row.ElementCount, pitch, middle, rollerRadius, cageHalf, 0.28);
        var ring = ringKind switch
        {
            "machined" => new Part("OuterRing", MachinedRing(geometry, outerRadius, raceRadius, lipRadius,
                row.Width, lipWidth, row.Chamfer)),
            "drawn_cup" => new Part("Cup", DrawnCup(geometry, outerRadius, raceRadius, lipRadius, row.Width, lipWidth)),
            _ => null,
        };
        using var model = new BearingModel(geometry, ring is null
            ? new(spec.ProductName, new(rolling), new(cage))
            : new(spec.ProductName, new(ring), new(rolling), new(cage)));
        model.WriteStep(path);

        using var tree = new StepTree(path);
        var nodes = Verification.MatchStep(model, tree);
        var root = model.Root.Name;
        var rollers = nodes.Where(node => node.Path == $"{root}/{rolling.Name}/Needle").ToArray();
        using var element = tree.ShapeAt(rollers[0].Index);
        Native.Check(Native.WidthY(element, out var diameter));
        var elementBounds = element.Measure();
        BearingGeometry.CheckDimension(diameter, row.ElementDiameter, "needle diameter");
        BearingGeometry.CheckDimension(elementBounds.ZMax - elementBounds.ZMin, needleLength, "needle length");
        // The first instance is at +X. Its measured diameter and STEP placement locate both running envelopes.
        var fw = 2 * rollers[0].World.X - diameter;
        var ew = 2 * rollers[0].World.X + diameter;
        BearingGeometry.CheckDimension(fw, row.Bore, "needle inner envelope Fw");
        if (ring is null)
            BearingGeometry.CheckDimension(ew, row.Outside, "needle outer envelope Ew");

        using var cageShape = tree.ShapeAt(nodes.Single(node => node.Path == $"{root}/{cage.Name}").Index);
        using var ringShape = ring is null ? null : tree.ShapeAt(nodes.Single(node => node.Path == $"{root}/{ring.Name}").Index);
        var bounds = (ringShape ?? cageShape).Measure();
        BearingGeometry.CheckDimension(bounds.ZMin, 0, "first axial face");
        BearingGeometry.CheckDimension(bounds.ZMax, row.Width, "second axial face");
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
            BearingGeometry.CheckDimension(ringDiameter, row.Outside, "outer ring diameter");
            BearingGeometry.CheckDimension(race.Value, 2 * raceRadius, "outer ring raceway diameter");
            BearingGeometry.CheckDimension(lip.Value, 2 * lipRadius, "first outer ring lip");
            BearingGeometry.CheckDimension(otherLip, 2 * lipRadius, "second outer ring lip");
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
            bore_mm = (double?)null, outside_diameter_mm = ring is null ? (double?)null : row.Outside,
            roller_inner_envelope_mm = row.Bore, roller_outer_envelope_mm = Math.Round(ew, 6),
            width_mm = row.Width, outer_ring_kind = ringKind,
            shaft_raceway_required = true, housing_raceway_required = ring is null,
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

    private static Shape MachinedRing(Geometry geometry, double outside, double race, double lip,
        double width, double lipWidth, double chamfer) =>
        geometry.RevolveProfile(
        [
            lip, 0, outside - chamfer, 0, outside, chamfer, outside, width - chamfer,
            outside - chamfer, width, lip, width, lip, width - lipWidth,
            race, width - lipWidth, race, lipWidth, lip, lipWidth,
        ]);

    private static Shape DrawnCup(Geometry geometry, double outside, double race, double lip,
        double width, double wall)
    {
        // A continuous thin wall with equal thickness around the four circular bends.
        var bend = 1.4 * wall;
        var bendCenterRadius = outside - bend;
        var outerDiagonal = bend / Math.Sqrt(2);
        var innerDiagonal = (bend - wall) / Math.Sqrt(2);
        return geometry.RevolveMeridian(
        [
            lip, 0,                           0, 0, 0,
            bendCenterRadius, 0,              1, bendCenterRadius + outerDiagonal, bend - outerDiagonal,
            outside, bend,                    0, 0, 0,
            outside, width - bend,            1, bendCenterRadius + outerDiagonal, width - bend + outerDiagonal,
            bendCenterRadius, width,          0, 0, 0,
            lip, width,                       0, 0, 0,
            lip, width - wall,                0, 0, 0,
            bendCenterRadius, width - wall,   1, bendCenterRadius + innerDiagonal, width - bend + innerDiagonal,
            race, width - bend,               0, 0, 0,
            race, bend,                       1, bendCenterRadius + innerDiagonal, bend - innerDiagonal,
            bendCenterRadius, wall,           0, 0, 0,
            lip, wall,                        0, 0, 0,
        ]);
    }
}
