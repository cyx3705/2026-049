namespace Compago;

internal static class DeepGrooveBearing
{
    private const string InnerRing = "InnerRing";
    private const string OuterRing = "OuterRing";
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
        using var inner = tree.ShapeAt(nodes.Single(node => node.Path == $"{root}/{InnerRing}").Index);
        using var outer = tree.ShapeAt(nodes.Single(node => node.Path == $"{root}/{OuterRing}").Index);
        var (bore, outside, width) = BearingGeometry.VerifyEnvelope(inner, outer, data);

        var balls = nodes.Where(node => node.Path == $"{root}/{RollingSet}/{Ball}").ToArray();
        using var ball = tree.ShapeAt(balls[0].Index);
        var ballBounds = ball.Measure();
        var ballDiameter = ballBounds.ZMax - ballBounds.ZMin;
        BearingGeometry.CheckDimension(ballDiameter, data.ElementDiameter, "ball diameter");
        var coverCount = spec.Closure.PartName is { } name ? nodes.Count(node => node.Path == $"{root}/{name}") : 0;

        return new
        {
            type = spec.Type, size = data.Size, closure = spec.Closure.Id, catalog = spec.Family.Catalog,
            designation = spec.Designation, base_designation = data.BasicDesignation,
            base_catalog_reference = data.ProductReference,
            boundary_standard = "ISO 15:2017", bore_mm = data.Bore, outside_diameter_mm = data.Outside, width_mm = data.Width,
            catalog_min_chamfer_mm = data.Chamfer, ball_count = data.ElementCount, ball_diameter_mm = data.ElementDiameter,
            rolling_element_type = "ball", rolling_element_count = data.ElementCount, rolling_element_diameter_mm = data.ElementDiameter,
            closure_material = spec.Closure.Material, profile = "reference-geometry",
            axis = "+Z", mounting_face_z_mm = new[] { 0, data.Width },
            readback = new
            {
                bore_mm = bore, outside_diameter_mm = outside, width_mm = width,
                ball_count = balls.Length, ball_diameter_mm = Math.Round(ballDiameter, 6), closure_count = coverCount,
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
            var innerShoulder = pitch - 0.48 * ballRadius;
            var outerShoulder = pitch + 0.48 * ballRadius;
            var groove = g.Torus(middle, pitch, 1.02 * ballRadius);

            var insideStock = BearingGeometry.Annulus(g, bore, innerShoulder, 0, data.Width);
            var r = data.Chamfer;
            insideStock = g.Cut(insideStock, g.Frustum(bore + r, bore, r));
            insideStock = g.Cut(insideStock, g.Frustum(bore, bore + r, r, data.Width - r));
            var innerRing = new Part(InnerRing, g.Cut(insideStock, groove));

            var outerEnvelope = g.Fuse(g.Frustum(outside - r, outside, r),
                g.Cylinder(data.Outside, r, data.Width - 2 * r));
            outerEnvelope = g.Fuse(outerEnvelope, g.Frustum(outside, outside - r, r, data.Width - r));
            var outerStock = g.Cut(outerEnvelope, g.Cylinder(2 * outerShoulder, -1, data.Width + 2));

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
            mount.Insert(1, new(new Part(OuterRing, g.Cut(outerStock, groove))));
            return new(g, new(spec.ProductName, mount.ToArray()));
        }
        catch
        {
            g.Dispose();
            throw;
        }
    }
}
