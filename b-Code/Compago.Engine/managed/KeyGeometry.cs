namespace Compago;

internal static class KeyGeometry
{
    // Straight keys run along X, width along Y and height along Z. Splines use shaft axis +Z.
    internal static Shape Build(Geometry g, KeyPinSpecs.Spec s)
    {
        if (s.Type == "spline") return Spline(g, s);
        if (s.Type == "woodruff")
        {
            double d = s["diameter"], h = s["thickness"], w = s["width"];
            var disk = g.Cylinder(d, -w / 2, w, y: d / 2);
            var segment = g.Intersect(disk, g.Box(-d, -1, -w, 2 * d, h + 1, 2 * w));
            return g.Reorient(g.FinishRims(segment, s["chamfer_distance"]), 1, 0, 0, Math.PI / 2);
        }

        double width = s["width"], length = s.Length;
        double height = s.Dimensions.GetValueOrDefault("height", s.Dimensions.GetValueOrDefault("thickness"));
        bool firstRound = s.Type.EndsWith("_a") || s.Type.EndsWith("_c");
        bool lastRound = s.Type.EndsWith("_a");
        double start = firstRound ? width / 2 : 0, end = lastRound ? length - width / 2 : length;
        var body = g.Box(start, -width / 2, 0, end - start, width, height);
        if (firstRound) body = g.Fuse(body, g.Cylinder(width, 0, height, start));
        if (lastRound) body = g.Fuse(body, g.Cylinder(width, 0, height, end));
        bool roundedRims = s.Type.StartsWith("thin_fillet");
        body = g.FinishRims(body, s[roundedRims ? "radius" : "chamfer_distance"], roundedRims);
        if (s.Type.StartsWith("feather"))
        {
            var first = s["length_outer_hole_to_end_length"];
            foreach (var x in new[] { first, first + s["length_outer_hole_distance"] })
            {
                body = g.Cut(body, g.Cylinder(s["outer_hole_diameter"], -1, height + 2, x));
                body = g.Cut(body, g.Cylinder(s["bore_diameter"], height - s["hole_depth1"], height, x));
            }
            return g.Cut(body, g.Cylinder(s["inner_hole_diameter"], -1, height + 2, s["length_inner_hole_distance"]));
        }
        if (s.Type.StartsWith("wedge") || s.Type == "gib_head")
        {
            // Top face falls 1:100 from the thick end.
            var tool = g.Prism([0,-width,height, length,-width,height-length/100,
                length,-width,height+1, 0,-width,height+1], 0, 2 * width, 0);
            body = g.Cut(body, tool);
            if (s.Type == "gib_head")
            {
                double head = s["head_height"];
                // GB 1565 measures L from the inner face of the head. Its extra length is b.
                var hook = g.Prism([-width,-width/2,0, 0,-width/2,0, 0,-width/2,head,
                    -Math.Min(height,width),-width/2,head, -width,-width/2,head-(width-Math.Min(height,width))], 0, width, 0);
                body = g.Fuse(body, hook);
            }
        }
        return body;
    }

    internal static Shape[] TangentialPair(Geometry g, KeyPinSpecs.Spec s)
    {
        double w = s["width"], t = s["thickness"], l = s.Length;
        double left = (w - l / 100) / 2, right = w - left;
        return [
            g.Prism([0,0,0, l,0,0, l,right,0, 0,left,0], 0,0,t),
            g.Prism([0,left,0, l,right,0, l,w,0, 0,w,0], 0,0,t)
        ];
    }

    private static Shape Spline(Geometry g, KeyPinSpecs.Spec s)
    {
        int teeth = (int)s["tooth_qty"];
        double minor = s["inside_diameter"], major = s["outside_diameter"], w = s["spline_width"], l = s.Length;
        var core = g.Cylinder(minor, 0, l);
        var outside = g.Cylinder(major, 0, l);
        var tooth = g.Intersect(outside, g.Box(0, -w / 2, 0, major / 2, w, l));
        for (var i = 0; i < teeth; i++)
            core = g.Fuse(core, g.Reorient(tooth, 0, 0, 1, i * 2 * Math.PI / teeth));
        return core;
    }
}
