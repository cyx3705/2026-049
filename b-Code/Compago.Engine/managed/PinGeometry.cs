namespace Compago;

internal static class PinGeometry
{
    internal static Shape Build(Geometry g, KeyPinSpecs.Spec s)
    {
        if (s.Type == "split") return Split(g, s);
        double d = double.Parse(s.Size, System.Globalization.CultureInfo.InvariantCulture), l = s.Length;
        if (s.Type.StartsWith("groove_")) return Grooved(g, s, d);
        if (s.Type.StartsWith("spring_"))
        {
            double wall = s["wall_thickness"], bevel = s["chamfer_distance"];
            var shell = Chamfered(g, d, l, bevel, bevel, wall * 0.6);
            shell = g.Cut(shell, g.Cylinder(d - 2 * wall, -1, l + 2));
            return g.Cut(shell, g.Box(0, -wall / 4, -1, d, wall / 2, l + 2));
        }
        if (s.Type.StartsWith("clevis_"))
        {
            var shank = Chamfered(g, d, l, 0, s["chamfer_length"], s["chamfer_length"] / 2);
            var head = g.Cylinder(s["head_diameter"], -s["head_height"], s["head_height"]);
            var pin = g.Fuse(shank, head);
            return s.Type == "clevis_b" ? CrossHole(g, pin, d, s["hole_diameter"], s["length_hole_spacing"]) : pin;
        }
        if (s.Type == "cross_drilled")
        {
            var stock = Chamfered(g, d, l, s["head_diameter"], s["head_diameter"], s["head_diameter"] / 2);
            var first = s["hole_edge_offset"];
            return CrossHole(g, CrossHole(g, stock, d, s["hole_diameter"], first),
                d, s["hole_diameter"], first + s["length_hole_spacing"]);
        }
        if (s.Type.StartsWith("taper"))
        {
            if (s.Type == "taper_threaded")
            {
                // GB/T 881 dimension l includes the neck, thread and pilot at the large end.
                double neck = s["chamfer_distance"], thread = s["width"], pilot = s["thread_length"];
                double land = l - neck - thread - pilot;
                var shank = g.Frustum(d / 2, d / 2 + land / 100, land);
                shank = g.Fuse(shank, g.Frustum(d / 2 + land / 100, s["diameter3"] / 2, neck, land));
                shank = g.Fuse(shank, g.Cylinder(s["inner_diameter2"], land + neck, thread));
                return g.Fuse(shank, g.Cylinder(s["diameter3"], l - pilot, pilot));
            }
            if (s.Type is "taper_a" or "taper_b")
            {
                double a = s["extension_length"];
                double r1 = d / 2 + a / 100, r2 = d / 2 + (l - a) / 100;
                var land = g.Frustum(r1, r2, l - 2 * a, a);
                return g.Fuse(g.Fuse(land, Cap(g, r1, a, 0)), g.Reorient(Cap(g, r2, a, 0), 1, 0, 0, Math.PI, z: l));
            }
            var cone = g.Frustum(d / 2, d / 2 + l / 100, l);
            if (s.Type.StartsWith("taper_tapped"))
                return Tapped(g, s, cone, s["inner_diameter1"], s["diameter2"], s["inner_diameter2"], s["cbore_depth"]);
            if (s.Type == "taper_split")
                return g.Cut(cone, g.Box(-s["split_pin_width"] / 2, -d, l - s["length_1"], s["split_pin_width"], 2 * d, s["length_1"] + 1));
            return cone;
        }
        if (s.Type.StartsWith("tapped"))
        {
            double top = s.Dimensions.GetValueOrDefault("chamfer_distance1", s.Dimensions.GetValueOrDefault("chamfer_distance"));
            double bottom = s["chamfer_distance2"];
            var stock = Chamfered(g, d, l, bottom, top, bottom * Math.Tan(Math.PI / 12));
            if (s.Type == "tapped_hardened_a")
            {
                // The alternative closed end is spherical. Blend its cap onto the cylindrical land.
                stock = g.Fuse(g.Intersect(stock, g.Box(-d, -d, bottom, 2 * d, 2 * d, l)), Cap(g, d / 2, bottom, 0));
            }
            return Tapped(g, s, stock, s["thread_diameter"], s["chamfer_diameter"], s["chamfer_diameter2"],
                s.Dimensions.GetValueOrDefault("cbore_depth", s.Dimensions.GetValueOrDefault("chamfer_distance3")));
        }
        if (s.Type == "threaded")
        {
            var body = Chamfered(g, d, l, s["chamfer"], s["chamfer"], s["chamfer"] / 2);
            return g.Cut(body, g.Box(-s["split_pin_width"] / 2, -d, l - s["slot_depth"],
                s["split_pin_width"], 2 * d, s["slot_depth"] + 1));
        }
        if (s.Type is "cylindrical" or "cylindrical_hardened")
            return Chamfered(g, d, l, s["head_diameter"], s["head_diameter"], s["head_diameter"] * Math.Tan(Math.PI / 12));
        throw new ArgumentException($"缺少销型式 {s.Type} 的几何定义。");
    }

    private static Shape Tapped(Geometry g, KeyPinSpecs.Spec s, Shape stock, double thread, double pilot,
        double counter, double recess)
    {
        var l = s.Length;
        stock = g.Cut(stock, g.Cylinder(pilot, l - s["hole_depth"], s["hole_depth"] + 1));
        stock = g.Cut(stock, g.Cylinder(thread, l - s["thread_length"], s["thread_length"] + 1));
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

    internal static (double Start, double End) GrooveSpan(KeyPinSpecs.Spec s)
    {
        double l = s.Length;
        return s.Type switch
        {
            "groove_parallel_a" => (s["length_1"], l),
            "groove_parallel_c" or "groove_parallel_d" =>
                ((l - s["length_length2"]) / 2, (l + s["length_length2"]) / 2),
            "groove_taper_b" => (0, s["length_length_2"]),
            "groove_taper_c" => (0, l / 2),
            _ => (0, l)
        };
    }

    private static Shape Grooved(Geometry g, KeyPinSpecs.Spec s, double d)
    {
        double l = s.Length, r = d / 2;
        var (start, end) = GrooveSpan(s);
        double depth = d * 0.075, lip = s.Dimensions.GetValueOrDefault("length_diameter2", d * 1.035) / 2 - r;
        bool tapered = s.Type.StartsWith("groove_taper");
        double startDepth = tapered && s.Type != "groove_taper_c" ? depth * 0.08 : depth;
        double endDepth = tapered && s.Type == "groove_taper_c" ? depth * 0.08 : depth;
        var stock = s.Type == "groove_parallel_b" ? Chamfered(g, d, l, d * 0.12, 0, d * 0.08) : g.Cylinder(d, 0, l);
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
        if (s.Type == "groove_round")
        {
            double h = s["base_head_thickness"], a = s["head_diameter"] / 2, radius = (a * a + h * h) / (2 * h);
            var head = g.Intersect(g.Sphere(radius, radius - h), g.Box(-2 * a, -2 * a, -h - 1, 4 * a, 4 * a, h + 1));
            stock = g.Fuse(stock, head);
        }
        if (s.Type == "groove_countersunk")
        {
            double h = (s["head_diameter"] - d) / 2;
            stock = g.Fuse(stock, g.Frustum(s["head_diameter"] / 2, r, h));
        }
        return stock;
    }

    private static Shape Split(Geometry g, KeyPinSpecs.Spec s)
    {
        double l = s.Length, a = s["extension_length"], b = s["head_length"], c = s["head_diameter"];
        double gap = s["diameter"] * 0.015, r = (s["diameter"] - gap) / 2, x = gap / 2;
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
}
