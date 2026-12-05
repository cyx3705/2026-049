namespace Compago;

internal static class FastenerKey
{
    // Straight keys run along X, width along Y and height along Z. Splines use shaft axis +Z.
    internal static Shape Build(Geometry g, string type, double lengthMm, double widthMm, double heightMm,
        double chamferMm, double rimRadiusMm, double arcDiameterMm, double arcHeightMm,
        double firstOuterHoleMm, double outerHoleSpacingMm, double outerHoleDiameterMm,
        double boreDiameterMm, double boreDepthMm, double innerHoleDiameterMm, double innerHolePositionMm,
        double headHeightMm, int teeth, double minorDiameterMm, double majorDiameterMm, double splineWidthMm)
    {
        if (type == "spline") return Spline(g, teeth, minorDiameterMm, majorDiameterMm, splineWidthMm, lengthMm);
        if (type == "woodruff")
        {
            double d = arcDiameterMm, h = arcHeightMm, w = widthMm;
            var disk = g.Cylinder(d, -w / 2, w, y: d / 2);
            var segment = g.Intersect(disk, g.Box(-d, -1, -w, 2 * d, h + 1, 2 * w));
            return g.Reorient(g.FinishRims(segment, chamferMm), 1, 0, 0, Math.PI / 2);
        }

        double width = widthMm, length = lengthMm, height = heightMm;
        bool firstRound = type.EndsWith("_a") || type.EndsWith("_c");
        bool lastRound = type.EndsWith("_a");
        double start = firstRound ? width / 2 : 0, end = lastRound ? length - width / 2 : length;
        var body = g.Box(start, -width / 2, 0, end - start, width, height);
        if (firstRound) body = g.Fuse(body, g.Cylinder(width, 0, height, start));
        if (lastRound) body = g.Fuse(body, g.Cylinder(width, 0, height, end));
        bool roundedRims = type.StartsWith("thin_fillet");
        body = g.FinishRims(body, roundedRims ? rimRadiusMm : chamferMm, roundedRims);
        if (type.StartsWith("feather"))
        {
            var first = firstOuterHoleMm;
            foreach (var x in new[] { first, first + outerHoleSpacingMm })
            {
                body = g.Cut(body, g.Cylinder(outerHoleDiameterMm, -1, height + 2, x));
                body = g.Cut(body, g.Cylinder(boreDiameterMm, height - boreDepthMm, height, x));
            }
            return g.Cut(body, g.Cylinder(innerHoleDiameterMm, -1, height + 2, innerHolePositionMm));
        }
        if (type.StartsWith("wedge") || type == "gib_head")
        {
            // Top face falls 1:100 from the thick end.
            var tool = g.Prism([0,-width,height, length,-width,height-length/100,
                length,-width,height+1, 0,-width,height+1], 0, 2 * width, 0);
            body = g.Cut(body, tool);
            if (type == "gib_head")
            {
                double head = headHeightMm;
                // GB 1565 measures L from the inner face of the head. Its extra length is b.
                var hook = g.Prism([-width,-width/2,0, 0,-width/2,0, 0,-width/2,head,
                    -Math.Min(height,width),-width/2,head, -width,-width/2,head-(width-Math.Min(height,width))], 0, width, 0);
                body = g.Fuse(body, hook);
            }
        }
        return body;
    }

    internal static Shape[] BuildTangentialPair(Geometry g, double widthMm, double thicknessMm, double lengthMm)
    {
        double w = widthMm, t = thicknessMm, l = lengthMm;
        double left = (w - l / 100) / 2, right = w - left;
        return [
            g.Prism([0,0,0, l,0,0, l,right,0, 0,left,0], 0,0,t),
            g.Prism([0,left,0, l,right,0, l,w,0, 0,w,0], 0,0,t)
        ];
    }

    private static Shape Spline(Geometry g, int teeth, double minorDiameterMm, double majorDiameterMm,
        double widthMm, double lengthMm)
    {
        double minor = minorDiameterMm, major = majorDiameterMm, w = widthMm, l = lengthMm;
        var core = g.Cylinder(minor, 0, l);
        var outside = g.Cylinder(major, 0, l);
        var tooth = g.Intersect(outside, g.Box(0, -w / 2, 0, major / 2, w, l));
        for (var i = 0; i < teeth; i++)
            core = g.Fuse(core, g.Reorient(tooth, 0, 0, 1, i * 2 * Math.PI / teeth));
        return core;
    }

    internal static Shape BuildFromSpec(Geometry geometry, KeyPinSpecs.Spec spec)
    {
        double Dimension(string name) => spec.Dimensions.GetValueOrDefault(name);
        var height = spec.Dimensions.GetValueOrDefault("height", Dimension("thickness"));
        var length = spec.Type == "woodruff" ? 0 : spec.Length;
        return Build(geometry, type: spec.Type, lengthMm: length, widthMm: Dimension("width"), heightMm: height,
            chamferMm: Dimension("chamfer_distance"), rimRadiusMm: Dimension("radius"),
            arcDiameterMm: Dimension("diameter"), arcHeightMm: Dimension("thickness"),
            firstOuterHoleMm: Dimension("length_outer_hole_to_end_length"),
            outerHoleSpacingMm: Dimension("length_outer_hole_distance"), outerHoleDiameterMm: Dimension("outer_hole_diameter"),
            boreDiameterMm: Dimension("bore_diameter"), boreDepthMm: Dimension("hole_depth1"),
            innerHoleDiameterMm: Dimension("inner_hole_diameter"), innerHolePositionMm: Dimension("length_inner_hole_distance"),
            headHeightMm: Dimension("head_height"), teeth: (int)Dimension("tooth_qty"), minorDiameterMm: Dimension("inside_diameter"),
            majorDiameterMm: Dimension("outside_diameter"), splineWidthMm: Dimension("spline_width"));
    }
}
