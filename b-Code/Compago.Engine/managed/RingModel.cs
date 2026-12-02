namespace Compago;

internal static class RingModel
{
    internal static object WriteVerifiedStep(RingSpecs.Spec spec, string path)
    {
        using var geometry = new Geometry();
        Shape shape = Build(geometry, spec);
        using var doc = new StepDocument();
        Native.Check(Native.DefinePart(doc, spec.Name, shape));
        Native.Check(Native.Write(doc, path));
        using var tree = new StepTree(path);
        var node = tree.ReadNodes().Single();
        if (node.IsAssembly || node.Path != spec.Name) throw new InvalidDataException("挡圈产品结构不符。");
        using var imported = tree.ShapeAt(node.Index);
        var (_, bottom, top) = imported.Measure();
        Native.Check(Native.RingVolume(imported, out var volume));
        Native.Check(Native.RingVolume(shape, out var originalVolume));
        Verify(volume, originalVolume, 1e-5, "STEP 体积");
        Verify(volume, spec.Row.ReferenceVolume, .0008, "Toolbox 参考体积");
        Native.Check(Native.BoundsXY(imported, out var width, out var depth));
        double[] extents = spec.Row.ReferenceExtents;
        Verify(width, extents[0], 1e-6, "Toolbox X 外包尺寸");
        Verify(depth, extents[1], 1e-6, "Toolbox Y 外包尺寸");
        Verify(top - bottom, extents[2], 1e-6, "Toolbox Z 外包尺寸");
        var type = spec.Family.Type;
        if (type != "wire_lock")
        {
            var thickness = spec.Row.Dimensions.GetValueOrDefault("Thickness",
                spec.Row.Dimensions.GetValueOrDefault("S", spec.Row.Dimensions.GetValueOrDefault("Hole_Diameter")));
            Verify(top-bottom, thickness, 1e-5, "厚度");
        }
        return new { type, size = spec.Row.Size, standard = spec.Family.Standard, template = spec.Family.Template,
            solid_count = 1, width_mm = width, depth_mm = depth, height_mm = top-bottom, volume_mm3 = volume,
            toolbox_volume_mm3 = spec.Row.ReferenceVolume, radial_holes = spec.Row.RadialHoles };
    }

    private static void Verify(double actual, double expected, double relative, string label)
    {
        if (!double.IsFinite(actual) || !(actual > 0) || Math.Abs(actual-expected) > Math.Max(.002, relative*expected))
            throw new InvalidDataException($"{label} 回读 {actual:G10}，预期 {expected:G10}");
    }

    private static Shape Build(Geometry g, RingSpecs.Spec s)
    {
        if (s.Row.Loops != null) return Plate(g, s);
        return s.Family.Type switch
        {
            "wire_hole" or "wire_shaft" => OpenWire(g, s),
            "wire_lock" => g.RoundWireHelix(s.Get("Diameter2")/2, s.Get("Hole_Diameter")/2,
                s.Get("Hole_Diameter") + .1, s.Get("Diameter3")),
            "end_screw_a" or "end_screw_b" or "end_bolt_a" or "end_bolt_b" => EndPlate(g, s),
            "lock_pin" or "lock_screw" or "lock_grooved" => Collar(g, s),
            "shoulder_light" or "shoulder_medium_light" or "shoulder_medium_heavy" =>
                g.RevolveProfile([s.Get("Insid_dia")/2,0, s.Get("Outside_Diameter")/2,0,
                    s.Get("Outside_Diameter")/2,s.Get("Thickness"), s.Get("Insid_dia")/2,s.Get("Thickness")]),
            _ => throw new InvalidDataException(s.Family.Type)
        };
    }

    private static Shape Plate(Geometry g, RingSpecs.Spec s)
    {
        var data = new List<double>();
        var loops = s.Row.Loops!;
        for (int i=0; i<loops.Length; ++i)
        {
            var loop = loops[i];
            data.Add(i == 0 ? loop.Length : -loop.Length);
            for (int j=0; j<loop.Length; ++j)
            {
                var point = loop[j];
                var next = loop[(j+1) % loop.Length];
                data.AddRange([point.Length == 2 ? 1 : 2, point[0], point[1],
                    point.Length == 4 ? point[2] : 0, point.Length == 4 ? point[3] : 0, next[0], next[1]]);
            }
        }
        return g.RingPlate(data.ToArray(), s.Row.Dimensions.TryGetValue("Thickness", out var t) ? t : s.Get("S"));
    }

    private static Shape OpenWire(Geometry g, RingSpecs.Spec s)
    {
        double radius = s.Get("Diameter2")/2, wire = s.Get("Hole_Diameter")/2, slot = s.Get("Slot_Width");
        return g.Cut(g.Torus(wire, radius, wire), g.Box(-slot/2,0,-1,slot,radius+wire+1,2*wire+2));
    }

    private static Shape EndPlate(Geometry g, RingSpecs.Spec s)
    {
        var type = s.Family.Type;
        double r = s.Get("Outside_Diameter")/2, bore = s.Get("Insid_dia")/2, h = s.Get("Thickness"), c = s.Get("Chamfer");
        var points = new List<double> {r-c,0,r,c,r,h,bore,h};
        if (type.StartsWith("end_screw", StringComparison.Ordinal))
        {
            double mouth = s.Get("Diameter")/2;
            points.AddRange([bore,mouth-bore,mouth,0]);
        }
        else points.AddRange([bore,0]);
        Shape body = g.RevolveProfile(points.ToArray());
        if (type.EndsWith("_a", StringComparison.Ordinal))
        {
            double offset = type == "end_screw_a" ? -s.Get("Hole_Offset") : s.Get("Hole_Offset");
            body = g.Cut(body,g.Cylinder(s.Get("Hole_Diameter"),-1,h+2,0,offset));
        }
        return body;
    }

    private static Shape Collar(Geometry g, RingSpecs.Spec s)
    {
        double r = s.Get("Outside_Diameter")/2, bore = s.Get("Insid_dia")/2, h = s.Get("Thickness"), c = s.Get("Chamfer");
        // Toolbox uses a fixed 0.5 mm chamfer on the bore at both ends.
        const double boreChamfer = 0.5;
        var points = new List<double> {bore+boreChamfer,0,r-c,0,r,c};
        if (s.Family.Type == "lock_grooved")
        {
            double inner = r-s.Get("Slot_Depth"), low = (h-s.Get("Slot_Width"))/2, high=h-low;
            points.AddRange([r,low,inner,low,inner,high,r,high]);
        }
        points.AddRange([r,h-c,r-c,h,bore+boreChamfer,h,bore,h-boreChamfer,bore,boreChamfer]);
        var body = g.RevolveProfile(points.ToArray());
        var drill = g.Reorient(g.Cylinder(s.Get("Hole_Diameter"),0,r+1),1,0,0,Math.PI/2,0,0,h/2);
        body = g.Cut(body,drill);
        if (s.Row.RadialHoles == 2) body = g.Cut(body,g.Reorient(drill,0,0,1,2*Math.PI/3));
        return body;
    }
}
