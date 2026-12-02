namespace Compago;

internal static class DeepGrooveBearing
{
    private const string InnerRing = "InnerRing";
    private const string OuterRing = "OuterRing";
    private const string InnerAssembly = "InnerAssembly";
    private const string RollingSet = "RollingSet";
    private const string Ball = "Ball";

    internal static object WriteVerifiedStep(BearingSpecs.Spec spec, string path)
    {
        using var model = Build(spec);
        model.WriteStep(path);
        using var tree = new StepTree(path);
        var nodes = Verification.MatchStep(model, tree);
        var root = model.Root.Name;
        var data = spec.Dimensions;
        var rotatingPath = data.Magneto is null ? root : $"{root}/{InnerAssembly}";
        using var inner = tree.ShapeAt(nodes.Single(node => node.Path == $"{rotatingPath}/{InnerRing}").Index);
        using var outer = tree.ShapeAt(nodes.Single(node => node.Path == $"{root}/{OuterRing}").Index);
        var (bore, outside, width) = data.OuterFlange is { } flange
            ? VerifyFlangedEnvelope(inner, outer, data, flange)
            : BearingGeometry.VerifyEnvelope(inner, outer, data);
        var releaseBore = data.Magneto is null ? (double?)null : VerifyOuterRelief(outer, data);

        var balls = nodes.Where(node => node.Path == $"{rotatingPath}/{RollingSet}/{Ball}").ToArray();
        using var ball = tree.ShapeAt(balls[0].Index);
        var ballBounds = ball.Measure();
        var ballDiameter = ballBounds.ZMax - ballBounds.ZMin;
        BearingGeometry.CheckDimension(ballDiameter, data.ElementDiameter, "ball diameter");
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

    private static BearingModel Build(BearingSpecs.Spec spec)
    {
        var g = new Geometry();
        try
        {
            var data = spec.Dimensions;
            var bore = data.Bore / 2.0;
            var outside = data.Outside / 2.0;
            var pitch = (bore + outside) / 2;
            var middle = data.Width / 2.0;
            var ballRadius = data.ElementDiameter / 2;
            var innerShoulder = pitch - (data.Magneto is null ? 0.48 : 0.64) * ballRadius;
            var outerShoulder = pitch + 0.48 * ballRadius;
            var groove = g.Torus(middle, pitch, 1.02 * ballRadius);

            var insideStock = BearingGeometry.Annulus(g, bore, innerShoulder, 0, data.Width);
            var r = data.Chamfer;
            insideStock = g.Cut(insideStock, g.Frustum(bore + r, bore, r));
            insideStock = g.Cut(insideStock, g.Frustum(bore, bore + r, r, data.Width - r));
            var innerRing = new Part(InnerRing, g.Cut(insideStock, groove));

            Shape outerStock = data.OuterFlange is { } flange
                ? FlangedStock(g, data, flange, outerShoulder)
                : data.Magneto is { } magneto
                    ? CounterboredStock(g, data, magneto, outerShoulder, ReliefRadius(pitch, ballRadius))
                    : OrdinaryOuterStock(g, data, outside, outerShoulder);

            var ball = new Part(Ball, g.Sphere(ballRadius));
            var balls = BearingGeometry.RollingRow(ball, data.ElementCount, pitch, middle);
            var cage = BearingGeometry.WindowCage(g, data.ElementCount, pitch, middle,
                ballRadius, 1.17 * ballRadius, 0.13 * ballRadius);
            var mount = new List<Occurrence> { new(innerRing), new(balls), new(cage) };
            if (spec.Closure.PartName is { } name)
            {
                var seal = spec.Closure.Id == "seal";
                var thickness = data.Width * (seal ? 0.07 : 0.045);
                var lowerFace = data.Width * 0.06;
                var upperFace = data.Width - lowerFace - thickness;
                var capOutside = outerShoulder + 0.20 * ballRadius;
                var capInside = innerShoulder + 0.18 * ballRadius;
                var recessAllowance = 0.01 * ballRadius;
                foreach (var z in new[] { lowerFace, upperFace })
                    outerStock = g.Cut(outerStock, g.Cylinder(2 * (capOutside + recessAllowance), z - recessAllowance,
                        thickness + 2 * recessAllowance));

                var cover = BearingGeometry.Annulus(g, capInside, capOutside, 0, thickness);
                if (seal)
                {
                    var lip = BearingGeometry.Annulus(g, innerShoulder + recessAllowance, capInside + recessAllowance,
                        thickness / 4, thickness / 2);
                    cover = g.Fuse(cover, lip);
                }
                var part = new Part(name, cover);
                mount.Add(new(part, new(Z: lowerFace)));
                mount.Add(new(part, new(Z: upperFace)));
            }
            var outer = new Occurrence(new Part(OuterRing, g.Cut(outerStock, groove)));
            if (data.Magneto is not null)
                return new(g, new(spec.ProductName, outer, new(new Assembly(InnerAssembly, mount.ToArray()))));

            mount.Insert(1, outer);
            return new(g, new(spec.ProductName, mount.ToArray()));
        }
        catch
        {
            g.Dispose();
            throw;
        }
    }

    private static Shape OrdinaryOuterStock(Geometry g, BearingSpecs.SizeRow data, double outside, double shoulder)
    {
        var r = data.Chamfer;
        var envelope = g.Fuse(g.Frustum(outside - r, outside, r), g.Cylinder(data.Outside, r, data.Width - 2 * r));
        envelope = g.Fuse(envelope, g.Frustum(outside, outside - r, r, data.Width - r));
        return g.Cut(envelope, g.Cylinder(2 * shoulder, -1, data.Width + 2));
    }

    private static Shape FlangedStock(Geometry g, BearingSpecs.SizeRow data, BearingSpecs.OuterFlangeSection flange,
        double shoulder)
    {
        var body = data.Outside / 2.0;
        var outer = flange.Diameter / 2;
        var start = data.Width - flange.Width;
        var edge = Math.Min(data.Chamfer / 2, (outer - body) / 4);
        return g.RevolveProfile(
        [
            shoulder, 0, body - data.Chamfer, 0, body, data.Chamfer, body, start,
            outer, start, outer, data.Width - edge, outer - edge, data.Width, shoulder, data.Width,
        ]);
    }

    private static Shape CounterboredStock(Geometry g, BearingSpecs.SizeRow data, BearingSpecs.MagnetoSection magneto,
        double shoulder, double relief)
    {
        var outside = data.Outside / 2.0;
        var r1 = magneto.ReliefChamfer;
        var mid = data.Width / 2;
        return g.RevolveProfile(
        [
            shoulder, 0, outside - data.Chamfer, 0, outside, data.Chamfer, outside, data.Width - r1,
            outside - r1, data.Width, relief + r1, data.Width, relief, data.Width - r1, relief, mid,
            shoulder, mid,
        ]);
    }

    private static double ReliefRadius(double pitch, double ballRadius) => pitch + 1.045 * ballRadius;

    private static (double Bore, double Outside, double Width) VerifyFlangedEnvelope(Shape inner, Shape outer,
        BearingSpecs.SizeRow data, BearingSpecs.OuterFlangeSection flange)
    {
        const double tolerance = 0.0001;
        var innerBounds = inner.Measure();
        var outerBounds = outer.Measure();
        var bore = inner.DiameterAt(data.Width / 2);
        Native.Check(Native.WidthY(outer, out var flangeDiameter));
        BearingGeometry.CheckDimension(bore, data.Bore, "flanged bearing bore");
        BearingGeometry.CheckDimension(flangeDiameter, flange.Diameter, "flange diameter");
        BearingGeometry.CheckDimension(innerBounds.ZMin, outerBounds.ZMin, "first ring face");
        BearingGeometry.CheckDimension(innerBounds.ZMax, outerBounds.ZMax, "second ring face");
        BearingGeometry.CheckDimension(outerBounds.ZMax - outerBounds.ZMin, data.Width, "overall width");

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
        BearingGeometry.CheckDimension(opening, 2 * ReliefRadius(pitch, radius), "Magneto release diameter");
        if (!Inside(outer, shoulderProbe, row.Width * 0.10) ||
            Inside(outer, shoulderProbe, row.Width * 0.90) || opening <= 2 * (pitch + radius))
            throw new InvalidOperationException("STEP Magneto outer ring did not retain its single shoulder and release side.");
        return Math.Round(opening, 6);
    }

    private static bool Inside(Shape shape, double radius, double z) =>
        Native.Check(Native.Contains(shape, radius, 0, z)) == 1;
}
