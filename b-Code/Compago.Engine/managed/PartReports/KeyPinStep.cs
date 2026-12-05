namespace Compago;

internal static class KeyPinStep
{
    internal static object WriteVerifiedStep(KeyPinSpecs.Spec s, string path)
    {
        using var g = new OcctGeometry();
        bool pair = s.Type.StartsWith("tangential");
        Shape[] solids = pair ? FastenerKey.BuildTangentialPair(g,
            widthMm: s["width"], thicknessMm: s["thickness"], lengthMm: s.Length) :
            [s.Family.Kind == "key" ? FastenerKey.BuildFromSpec(g, s) : FastenerPin.BuildFromSpec(g, s)];
        using var doc = new StepDocument();
        int root = pair ? Native.Check(Native.DefineAssembly(doc, s.Name, 0)) : -1;
        for (int i = 0; i < solids.Length; i++)
        {
            int leaf = Native.Check(Native.DefinePart(doc, pair ? $"Wedge{i + 1}" : s.Name, solids[i]));
            if (pair) Native.Check(Native.Insert(doc, root, leaf, 0, 0, 0));
        }
        Native.Check(Native.Write(doc, path));
        using var tree = new StepTree(path);
        var nodes = tree.ReadNodes();
        var leaves = nodes.Where(n => !n.IsAssembly).ToArray();
        if (nodes[0].Path != s.Name || nodes[0].IsAssembly != pair || leaves.Length != solids.Length)
            throw new InvalidOperationException("STEP 产品或实体层级不符。");
        var measured = new List<object>();
        for (int i = 0; i < leaves.Length; i++)
        {
            if (pair && (leaves[i].Path != $"{s.Name}/Wedge{i + 1}" || leaves[i].World != default))
                throw new InvalidOperationException("切向键组件名称或位姿有误。");
            using var shape = tree.ShapeAt(leaves[i].Index);
            var (volume, lo, hi) = shape.Measure();
            Native.Check(Native.BoundsXY(shape, out double x, out double y));
            var (before, _, _) = solids[i].Measure();
            Match(volume, before, "实体体积", Math.Max(0.001, before * 1e-5));
            var checks = new List<string>();
            var actual = new Dictionary<string, double>();
            if (s.Family.Kind == "key")
                CheckKey(shape, s, i, x, y, hi - lo, checks, actual);
            else
                CheckPin(shape, s, lo, hi, checks);
            measured.Add(new
            {
                product = leaves[i].Path,
                x_mm = x,
                y_mm = y,
                z_min_mm = lo,
                z_max_mm = hi,
                volume_mm3 = volume,
                checks,
                measurements = actual
            });
        }
        return new
        {
            type = s.Type,
            size = s.Size,
            length = s.LengthOption,
            standard = s.Family.Standard,
            toolbox_template = s.Family.Template,
            dimensions = s.Dimensions,
            solid_count = leaves.Length,
            readback = measured
        };
    }

    private static void Match(double actual, double expected, string label, double tolerance = 0.003)
    {
        if (Math.Abs(actual - expected) > tolerance)
            throw new InvalidOperationException($"STEP {label} 实测 {actual:G9}，预期 {expected:G9}。");
    }

    private static bool Inside(Shape shape, double x, double y, double z) => Native.Check(Native.Contains(shape, x, y, z)) == 1;
    private static void Probe(Shape shape, double x, double y, double z, bool inside, string label, List<string> checks)
    {
        if (Inside(shape, x, y, z) != inside) throw new InvalidOperationException($"STEP 特征不符 {label}");
        checks.Add(label);
    }

    private static void CheckKey(Shape shape, KeyPinSpecs.Spec s, int index, double x, double y, double h,
        List<string> checks, Dictionary<string, double> actual)
    {
        if (s.Type == "spline")
        {
            Match(h, s.Length, "齿长");
            var minor = s["inside_diameter"];
            var major = s["outside_diameter"];
            var radius = (minor + major) / 4;
            var z = h / 2;
            int teeth = (int)s["tooth_qty"], transitions = 0;
            bool last = Inside(shape, radius, 0, z);
            for (int i = 1; i <= teeth * 12; i++)
            {
                double angle = 2 * Math.PI * i / (teeth * 12);
                bool next = Inside(shape, radius * Math.Cos(angle), radius * Math.Sin(angle), z);
                if (next != last) transitions++;
                last = next;
            }
            Match(transitions / 2.0, teeth, "齿数", 0);
            double flank = Boundary(0, radius, v => Inside(shape, radius, v, z));
            double gapAngle = Math.PI / teeth;
            double root = Boundary(0, major, v => Inside(shape, v * Math.Cos(gapAngle), v * Math.Sin(gapAngle), z));
            double tip = Boundary(0, major, v => Inside(shape, v, 0, z));
            Match(2 * flank, s["spline_width"], "齿宽");
            Match(2 * tip, major, "大径"); Match(2 * root, minor, "小径");
            actual["teeth"] = transitions / 2; actual["minor_diameter_mm"] = 2 * root;
            actual["major_diameter_mm"] = 2 * tip; actual["tooth_width_mm"] = 2 * flank;
            checks.Add("矩形外花键完整齿圈");
            return;
        }
        if (s.Type == "woodruff")
        {
            double height = s["thickness"], d = s["diameter"];
            Match(h, height, "弓高"); Match(y, s["width"], "键宽");
            Match(x, 2 * Math.Sqrt(height * (d - height)), "弦长");
            checks.Add("圆弧截面"); return;
        }
        double w = s["width"];
        Match(x, s.Type == "gib_head" ? s.Length + w : s.Length, "键总长");
        if (s.Type.StartsWith("tangential"))
        {
            Match(h, s["thickness"], "厚度");
            Match(y, (w + s.Length / 100) / 2, "单楔最大宽度");
            Probe(shape, s.Length / 8, w / 2, h / 2, index == 1, "接合面左端", checks);
            Probe(shape, 7 * s.Length / 8, w / 2, h / 2, index == 0, "接合面右端", checks);
            return;
        }
        Match(y, w, "键宽");
        double heightExpected = s.Dimensions.GetValueOrDefault("height", s.Dimensions.GetValueOrDefault("thickness"));
        if (s.Type == "gib_head") Match(h, s["head_height"], "钩头高");
        else if (!s.Type.StartsWith("wedge")) Match(h, heightExpected, "键高");
        var zMid = heightExpected / 2;
        Probe(shape, w * 0.045, w * 0.43, zMid, !(s.Type.EndsWith("_a") || s.Type.EndsWith("_c")), "首端轮廓", checks);
        Probe(shape, s.Length - w * 0.045, w * 0.43, zMid, !s.Type.EndsWith("_a"), "尾端轮廓", checks);
        if (s.Type.StartsWith("feather"))
            Probe(shape, s["length_inner_hole_distance"], 0, zMid, false, "顶出孔", checks);
        if (s.Type.StartsWith("wedge") || s.Type == "gib_head")
        {
            double x1 = s.Length * 0.6, x2 = s.Length * 0.8;
            double h1 = Boundary(zMid, heightExpected + 1, v => Inside(shape, x1, 0, v));
            double h2 = Boundary(zMid, heightExpected + 1, v => Inside(shape, x2, 0, v));
            Match(h1 - h2, (x2 - x1) / 100, "斜面高差");
            checks.Add("1:100 斜面");
        }
    }

    // Bracket the outer boundary of a known continuous material interval.
    private static double Boundary(double low, double high, Func<double, bool> inside)
    {
        if (!inside(low) || inside(high)) throw new InvalidOperationException("STEP 截面测量未夹住边界。");
        for (int i = 0; i < 30; i++)
        {
            var middle = (low + high) / 2;
            if (inside(middle)) low = middle;
            else high = middle;
        }
        return (low + high) / 2;
    }

    private static void CheckPin(Shape shape, KeyPinSpecs.Spec s, double lo, double hi, List<string> checks)
    {
        double l = s.Length, d = double.Parse(s.Size, System.Globalization.CultureInfo.InvariantCulture);
        if (s.Type == "split")
        {
            Match(lo, -s["extension_length"], "长短脚差"); Match(hi, l + s["head_length"], "销眼顶");
            Probe(shape, 0, 0, l + s["head_length"] * 0.65, false, "销眼贯通", checks);
            Probe(shape, d / 4, 0, l / 2, true, "短脚", checks);
            Probe(shape, -d / 4, 0, -s["extension_length"] / 2, true, "突出长脚", checks);
            Probe(shape, d / 4, 0, -s["extension_length"] / 2, false, "短脚端面", checks);
            return;
        }
        Match(hi, l, "公称长末端");
        if (s.Type.StartsWith("clevis"))
        {
            Match(lo, -s["head_height"], "头底基准");
            Probe(shape, 0, 0, s["length_hole_spacing"], s.Type == "clevis_a", "横孔型式", checks);
        }
        else if (s.Type == "groove_round") Match(lo, -s["base_head_thickness"], "圆头高");
        else Match(lo, 0, "杆端基准");
        if (s.Type.Contains("tapped"))
        {
            Probe(shape, 0, 0, l - s["hole_depth"] * 0.9, false, "螺纹盲孔", checks);
            Probe(shape, 0, 0, (l - s["hole_depth"]) / 2, true, "盲孔底", checks);
        }
        if (s.Type.StartsWith("taper"))
        {
            double z1 = l * 0.25, z2 = l * 0.65;
            if (s.Type == "taper_threaded")
            {
                double shank = l - s["chamfer_distance"] - s["width"] - s["thread_length"];
                z1 = shank / 4; z2 = shank * 0.75;
                Match(shape.DiameterAt(l - s["thread_length"] / 2), s["diameter3"], "螺尾末端直径");
                checks.Add("螺尾计入公称总长");
            }
            double r1 = Boundary(d * 0.42, d + l, v => Inside(shape, v, 0, z1));
            double r2 = Boundary(d * 0.42, d + l, v => Inside(shape, v, 0, z2));
            Match(2 * (r2 - r1), (z2 - z1) / 50, "锥度"); checks.Add("1:50 锥面");
        }
        if (s.Type is "taper_split" or "threaded") Probe(shape, 0, 0, l - 0.1, false, "端槽", checks);
        if (s.Type == "cross_drilled")
        {
            Probe(shape, 0, 0, s["hole_edge_offset"], false, "第一横孔", checks);
            Probe(shape, 0, 0, s["hole_edge_offset"] + s["length_hole_spacing"], false, "第二横孔", checks);
        }
        if (s.Type.StartsWith("spring"))
        {
            double r = (d - s["wall_thickness"]) / 2;
            Probe(shape, 0, 0, l / 2, false, "内孔", checks);
            Probe(shape, r, 0, l / 2, false, "纵向开口", checks);
            Probe(shape, -r, 0, l / 2, true, "管壁", checks);
        }
        if (s.Type.StartsWith("groove"))
        {
            var (start, end) = FastenerPin.GrooveSpan(s);
            double z = (start + end) / 2;
            for (int i = 0; i < 3; i++)
            {
                double angle = 2 * Math.PI * i / 3, r = d * 0.487;
                Probe(shape, r * Math.Cos(angle), r * Math.Sin(angle), z, false, $"沟槽 {i + 1}", checks);
            }
            if (end < l) Probe(shape, d * 0.487, 0, (end + l) / 2, true, "无槽段", checks);
        }
        if (s.Type.StartsWith("cylindrical"))
        {
            Match(shape.DiameterAt(l / 2), d, "圆柱段直径"); checks.Add("圆柱段直径");
        }
    }
}
