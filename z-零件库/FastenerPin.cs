namespace Compago;

internal static class FastenerPin
{
    internal static Shape Build(Geometry g, string type, double diameterMm, double lengthMm,
        double wallThicknessMm, double chamferMm, double firstChamferMm, double secondChamferMm,
        double endChamferMm, double headDiameterMm, double headHeightMm, double headLengthMm,
        double holeDiameterMm, double holeSpacingMm, double holeEdgeOffsetMm, double extensionMm,
        double threadedSectionLengthMm, double threadLengthMm, double pilotDiameterMm, double smallDiameterMm,
        double axialThreadDiameterMm, double axialHoleDiameterMm, double counterboreDiameterMm,
        double holeDepthMm, double counterboreDepthMm, double slotWidthMm, double slotDepthMm,
        double grooveStartMm, double grooveEndMm, double ribDiameterMm, double grooveHeadThicknessMm)
    {
        if (type == "split") return Split(g, diameterMm, lengthMm, extensionMm, headLengthMm, headDiameterMm);
        double d = diameterMm, l = lengthMm;
        if (type.StartsWith("groove_"))
            return Grooved(g, type, d, l, grooveStartMm, grooveEndMm, ribDiameterMm, grooveHeadThicknessMm, headDiameterMm);
        if (type.StartsWith("spring_"))
        {
            double wall = wallThicknessMm, bevel = chamferMm;
            var shell = Chamfered(g, d, l, bevel, bevel, wall * 0.6);
            shell = g.Cut(shell, g.Cylinder(d - 2 * wall, -1, l + 2));
            return g.Cut(shell, g.Box(0, -wall / 4, -1, d, wall / 2, l + 2));
        }
        if (type.StartsWith("clevis_"))
        {
            var shank = Chamfered(g, d, l, 0, endChamferMm, endChamferMm / 2);
            var head = g.Cylinder(headDiameterMm, -headHeightMm, headHeightMm);
            var pin = g.Fuse(shank, head);
            return type == "clevis_b" ? CrossHole(g, pin, d, holeDiameterMm, holeSpacingMm) : pin;
        }
        if (type == "cross_drilled")
        {
            var stock = Chamfered(g, d, l, headDiameterMm, headDiameterMm, headDiameterMm / 2);
            var first = holeEdgeOffsetMm;
            return CrossHole(g, CrossHole(g, stock, d, holeDiameterMm, first),
                d, holeDiameterMm, first + holeSpacingMm);
        }
        if (type.StartsWith("taper"))
        {
            if (type == "taper_threaded")
            {
                // GB/T 881 dimension l includes the neck, thread and pilot at the large end.
                double neck = chamferMm, thread = threadedSectionLengthMm, pilot = threadLengthMm;
                double land = l - neck - thread - pilot;
                var shank = g.Frustum(d / 2, d / 2 + land / 100, land);
                shank = g.Fuse(shank, g.Frustum(d / 2 + land / 100, smallDiameterMm / 2, neck, land));
                shank = g.Fuse(shank, g.Cylinder(pilotDiameterMm, land + neck, thread));
                return g.Fuse(shank, g.Cylinder(smallDiameterMm, l - pilot, pilot));
            }
            if (type is "taper_a" or "taper_b")
            {
                double a = extensionMm;
                double r1 = d / 2 + a / 100, r2 = d / 2 + (l - a) / 100;
                var land = g.Frustum(r1, r2, l - 2 * a, a);
                return g.Fuse(g.Fuse(land, Cap(g, r1, a, 0)), g.Reorient(Cap(g, r2, a, 0), 1, 0, 0, Math.PI, z: l));
            }
            var cone = g.Frustum(d / 2, d / 2 + l / 100, l);
            if (type.StartsWith("taper_tapped"))
                return Tapped(g, cone, l, axialThreadDiameterMm, axialHoleDiameterMm, counterboreDiameterMm,
                    holeDepthMm, threadLengthMm, counterboreDepthMm);
            if (type == "taper_split")
                return g.Cut(cone, g.Box(-slotWidthMm / 2, -d, l - slotDepthMm, slotWidthMm, 2 * d, slotDepthMm + 1));
            return cone;
        }
        if (type.StartsWith("tapped"))
        {
            double top = firstChamferMm;
            double bottom = secondChamferMm;
            var stock = Chamfered(g, d, l, bottom, top, bottom * Math.Tan(Math.PI / 12));
            if (type == "tapped_hardened_a")
            {
                // The alternative closed end is spherical. Blend its cap onto the cylindrical land.
                stock = g.Fuse(g.Intersect(stock, g.Box(-d, -d, bottom, 2 * d, 2 * d, l)), Cap(g, d / 2, bottom, 0));
            }
            return Tapped(g, stock, l, axialThreadDiameterMm, axialHoleDiameterMm, counterboreDiameterMm,
                holeDepthMm, threadLengthMm, counterboreDepthMm);
        }
        if (type == "threaded")
        {
            var body = Chamfered(g, d, l, chamferMm, chamferMm, chamferMm / 2);
            return g.Cut(body, g.Box(-slotWidthMm / 2, -d, l - slotDepthMm,
                slotWidthMm, 2 * d, slotDepthMm + 1));
        }
        if (type is "cylindrical" or "cylindrical_hardened")
            return Chamfered(g, d, l, headDiameterMm, headDiameterMm, headDiameterMm * Math.Tan(Math.PI / 12));
        throw new ArgumentException($"缺少销型式 {type} 的几何定义。");
    }

    private static Shape Tapped(Geometry g, Shape stock, double l, double thread, double pilot,
        double counter, double holeDepthMm, double threadLengthMm, double recess)
    {
        stock = g.Cut(stock, g.Cylinder(pilot, l - holeDepthMm, holeDepthMm + 1));
        stock = g.Cut(stock, g.Cylinder(thread, l - threadLengthMm, threadLengthMm + 1));
        return g.Cut(stock, g.Cylinder(counter, l - recess, recess + 1));
    }

    private static Shape Cap(Geometry g, double radius, double height, double z)
    {
        double sphere = (radius * radius + height * height) / (2 * height);
        return g.Intersect(g.Sphere(sphere, z + sphere), g.Box(-radius, -radius, z - 1, 2 * radius, 2 * radius, height + 1));
    }

    private static Shape CrossHole(Geometry g, Shape stock, double d, double hole, double z) =>
        g.Cut(stock, g.Reorient(g.Cylinder(hole, -d, 2 * d), 1, 0, 0, Math.PI / 2, z: z));

    private static Shape Chamfered(Geometry g, double d, double l, double bottom, double top, double radial)
    {
        var body = g.Cylinder(d, bottom, l - bottom - top);
        if (bottom > 0) body = g.Fuse(body, g.Frustum(d / 2 - radial, d / 2, bottom));
        if (top > 0) body = g.Fuse(body, g.Frustum(d / 2, d / 2 - radial, top, l - top));
        return body;
    }

    internal static (double Start, double End) GrooveSpan(KeyPinSpecs.Spec spec)
    {
        var length = spec.Length;
        return spec.Type switch
        {
            "groove_parallel_a" => (spec["length_1"], length),
            "groove_parallel_c" or "groove_parallel_d" =>
                ((length - spec["length_length2"]) / 2, (length + spec["length_length2"]) / 2),
            "groove_taper_b" => (0, spec["length_length_2"]),
            "groove_taper_c" => (0, length / 2),
            _ => (0, length)
        };
    }

    private static Shape Grooved(Geometry g, string type, double d, double l,
        double start, double end, double ribDiameterMm, double headThicknessMm, double headDiameterMm)
    {
        double r = d / 2;
        double depth = d * 0.075, lip = ribDiameterMm / 2 - r;
        bool tapered = type.StartsWith("groove_taper");
        double startDepth = tapered && type != "groove_taper_c" ? depth * 0.08 : depth;
        double endDepth = tapered && type == "groove_taper_c" ? depth * 0.08 : depth;
        var stock = type == "groove_parallel_b" ? Chamfered(g, d, l, d * 0.12, 0, d * 0.08) : g.Cylinder(d, 0, l);
        // Local idealized upset at each flank; the tabulated expanded diameter bounds the ribs.
        var lipStock = g.Cylinder(2 * (r + lip), start, end - start);
        var rib = g.Intersect(lipStock, g.Box(r - 2 * depth, -1.6 * depth, start, 3 * depth + lip, 3.2 * depth, end - start));
        var cutter = g.Prism([r-startDepth,0,start, r+3*depth,-4*depth,start,
            r+3*depth,4*depth,start], startDepth - endDepth, 0, end - start);
        for (int i = 0; i < 3; i++)
        {
            double angle = 2 * Math.PI * i / 3;
            stock = g.Fuse(stock, g.Reorient(rib, 0, 0, 1, angle));
            stock = g.Cut(stock, g.Reorient(cutter, 0, 0, 1, angle));
        }
        if (type == "groove_round")
        {
            double h = headThicknessMm, a = headDiameterMm / 2, radius = (a * a + h * h) / (2 * h);
            var head = g.Intersect(g.Sphere(radius, radius - h), g.Box(-2 * a, -2 * a, -h - 1, 4 * a, 4 * a, h + 1));
            stock = g.Fuse(stock, head);
        }
        if (type == "groove_countersunk")
        {
            double h = (headDiameterMm - d) / 2;
            stock = g.Fuse(stock, g.Frustum(headDiameterMm / 2, r, h));
        }
        return stock;
    }

    private static Shape Split(Geometry g, double diameterMm, double l, double a, double b, double c)
    {
        double gap = diameterMm * 0.015, r = (diameterMm - gap) / 2, x = gap / 2;
        double eye = c / 2 - r, crown = l + b - r, shoulder = crown - eye;
        // The eye opens above the short-leg length datum. Two semicircular sections face flat-to-flat.
        const double k = 0.5522847498307936;
        return g.SweepHalfDisk([
            x,0, x,l/3, x,2*l/3, x,l,
            x,l+(shoulder-l)*0.45, eye,shoulder-(shoulder-l)*0.35, eye,shoulder,
            eye,shoulder+k*eye, k*eye,crown, 0,crown,
            -k*eye,crown, -eye,shoulder+k*eye, -eye,shoulder,
            -eye,shoulder-(shoulder-l)*0.35, -x,l+(shoulder-l)*0.45, -x,l,
            -x,l-(l+a)/3, -x,l-2*(l+a)/3, -x,-a], r);
    }

    internal static Shape BuildFromSpec(Geometry geometry, KeyPinSpecs.Spec spec)
    {
        double Dimension(string name) => spec.Dimensions.GetValueOrDefault(name);
        var type = spec.Type;
        var diameter = type == "split" ? spec["diameter"] : double.Parse(spec.Size, System.Globalization.CultureInfo.InvariantCulture);
        var (grooveStart, grooveEnd) = GrooveSpan(spec);
        bool taperTapped = type.StartsWith("taper_tapped");
        return Build(geometry, type: type, diameterMm: diameter, lengthMm: spec.Length,
            wallThicknessMm: Dimension("wall_thickness"),
            chamferMm: Dimension(type == "threaded" ? "chamfer" : "chamfer_distance"),
            firstChamferMm: spec.Dimensions.GetValueOrDefault("chamfer_distance1", Dimension("chamfer_distance")),
            secondChamferMm: Dimension("chamfer_distance2"), endChamferMm: Dimension("chamfer_length"),
            headDiameterMm: Dimension("head_diameter"), headHeightMm: Dimension("head_height"), headLengthMm: Dimension("head_length"),
            holeDiameterMm: Dimension("hole_diameter"), holeSpacingMm: Dimension("length_hole_spacing"),
            holeEdgeOffsetMm: Dimension("hole_edge_offset"), extensionMm: Dimension("extension_length"),
            threadedSectionLengthMm: Dimension("width"), threadLengthMm: Dimension("thread_length"),
            pilotDiameterMm: Dimension("inner_diameter2"), smallDiameterMm: Dimension("diameter3"),
            axialThreadDiameterMm: Dimension(taperTapped ? "inner_diameter1" : "thread_diameter"),
            axialHoleDiameterMm: Dimension(taperTapped ? "diameter2" : "chamfer_diameter"),
            counterboreDiameterMm: Dimension(taperTapped ? "inner_diameter2" : "chamfer_diameter2"),
            holeDepthMm: Dimension("hole_depth"),
            counterboreDepthMm: spec.Dimensions.GetValueOrDefault("cbore_depth", Dimension("chamfer_distance3")),
            slotWidthMm: Dimension("split_pin_width"), slotDepthMm: Dimension(type == "taper_split" ? "length_1" : "slot_depth"),
            grooveStartMm: grooveStart, grooveEndMm: grooveEnd,
            ribDiameterMm: spec.Dimensions.GetValueOrDefault("length_diameter2", diameter * 1.035),
            grooveHeadThicknessMm: Dimension("base_head_thickness"));
    }
}
