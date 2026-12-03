using static Compago.ProfileBracketSpecs;

namespace Compago;

internal static class ProfileBracket
{
    private const double Probe = 0.05;
    private const double Tolerance = 0.002;

    internal static Shape Build(Geometry geometry, Model model)
    {
        var left = -model.Width / 2;
        var foot = geometry.Box(left, 0, 0, model.Width, model.Foot.Length, model.Web);
        var upright = geometry.Box(left, 0, 0, model.Width, model.Web, model.Upright.Length);
        var shape = geometry.Fuse(foot, upright);
        if (model.RibSide <= 0) shape = AddRib(geometry, shape, model, left);
        if (model.RibSide >= 0) shape = AddRib(geometry, shape, model, -left - model.Rib);
        shape = FinishLeg(geometry, shape, model.Foot, model, false);
        shape = FinishLeg(geometry, shape, model.Upright, model, true);
        using var unified = new Shape(Native.UnifyFaces(shape));
        // Face the open side toward the renderer's front view. The mounting planes still meet at the origin.
        return geometry.Reorient(unified, 0, 0, 1, Math.PI);
    }

    internal static object WriteVerifiedStep(Model model, string path, Mount? mount = null)
    {
        using var geometry = new Geometry();
        var oriented = Build(geometry, model);
        var hardware = mount is null ? null : new ProfileBracketHardware(geometry, model, oriented, mount.Fasteners);
        if (hardware is null)
        {
            using var document = new StepDocument();
            Native.Check(Native.DefinePart(document, model.Id, oriented));
            Native.Check(Native.Write(document, path));
        }
        else
        {
            BearingModel.WriteStep(hardware.Root, path);
        }

        using var tree = new StepTree(path);
        StepNode product;
        object? hardwareReport = null;
        if (hardware is null)
        {
            if (tree.ReadNodes() is not [{ IsAssembly: false } bracket] || bracket.Path != model.Id)
                throw new InvalidOperationException("STEP 未保留单个角码产品及其型号。");
            product = bracket;
        }
        else
        {
            var matched = Verification.MatchStep(hardware.Root, tree);
            product = matched.Single(node => node.Path == $"{hardware.Root.Name}/{model.Id}");
            hardwareReport = hardware.Verify(tree, matched);
        }
        using var imported = tree.ShapeAt(product.Index);
        using var readback = new Shape(Native.Reorient(imported, 0, 0, 1, -Math.PI, 0, 0, 0));
        using var turned = new Shape(Native.Reorient(readback, 1, 0, 0, -Math.PI / 2, 0, 0, 0));
        var (volume, bottom, top) = readback.Measure();
        var (_, back, locatorEnd) = turned.Measure();
        Native.Check(Native.BoundsXY(readback, out var width, out var depth));
        Match(width, model.Width, "总宽");
        Match(-back, model.Foot.Length, "底边安装尺寸");
        Match(top, model.Upright.Length, "立边安装尺寸");
        Match(-bottom, model.LocatorDepth, "底边定位凸起");
        Match(locatorEnd, model.LocatorDepth, "立边定位凸起");
        Match(depth, model.Foot.Length + model.LocatorDepth, "总深");
        var footReading = ReadLeg(readback, model.Foot, model, "foot", "-Y", 1);
        var uprightReading = ReadLeg(turned, model.Upright, model, "upright", "+Z", -1);
        var ribProbe = Math.Min(model.Foot.Length, model.Upright.Length) / 4;
        var left = -model.Width / 2;
        CheckMaterial(readback, left + model.Rib / 2, ribProbe, ribProbe, model.RibSide <= 0);
        CheckMaterial(readback, -left - model.Rib / 2, ribProbe, ribProbe, model.RibSide >= 0);

        return new
        {
            model = model.Id, supplier = "JLCFA", material = "ADC12",
            drawing_reference = model.Catalog.Drawing,
            geometry = "nominal_reconstruction_from_drawing",
            hardware = hardwareReport,
            mounting_interfaces = model.Catalog.Mounts.Select(mount => new
            {
                series = mount.Series, nominal_slot_mm = mount.Slot, screw = mount.Screw,
                nut = mount.Nut, washer = mount.Washer,
                check_locator_fit = Math.Max(model.Foot.LocatorWidth, model.Upright.LocatorWidth) >= mount.Slot,
            }).ToArray(),
            readback = new
            {
                solid_count = 1, mounting_angle_deg = 90,
                width_mm = Round(width), horizontal_leg_mm = Round(-back), vertical_leg_mm = Round(top),
                overall_depth_mm = Round(depth), overall_height_mm = Round(top - bottom),
                volume_mm3 = Round(volume), rib_count = model.RibSide == 0 ? 2 : 1,
                mounting_faces = new[] { footReading, uprightReading },
            },
        };
    }

    private static Shape AddRib(Geometry geometry, Shape shape, Model model, double x)
    {
        var length = model.Foot.Length;
        var height = model.Upright.Length;
        var rim = model.Rim;
        var land = Math.Min(length, height) * 0.085;
        return geometry.Fuse(shape, geometry.Prism(
            [x, 0, 0, x, length, 0, x, length, rim, x, length - land, rim,
                x, rim, height - land, x, rim, height, x, 0, height],
            model.Rib, 0, 0));
    }

    private static Shape FinishLeg(Geometry geometry, Shape shape, Leg leg, Model model, bool upright)
    {
        Shape Orient(Shape part) => upright ? geometry.Reorient(part, 1, 0, 0, Math.PI / 2) : part;
        var toeLength = LocatorLength(leg);
        var locatorBottom = upright ? -0.1 : -model.LocatorDepth;
        foreach (var x in leg.Openings.Select(opening => opening.X).Distinct())
        foreach (var along in LocatorCenters(leg))
        {
            var locator = geometry.Box(x - leg.LocatorWidth / 2, along - toeLength / 2, locatorBottom,
                leg.LocatorWidth, toeLength, model.LocatorDepth + 0.1);
            shape = geometry.Fuse(shape, Orient(locator));
        }

        var from = upright ? -model.Web - 1 : -model.LocatorDepth - 1;
        var length = model.Web + model.LocatorDepth + 2;
        foreach (var opening in leg.Openings)
        {
            var tool = geometry.Cylinder(opening.Width, from, length, opening.X, opening.FirstCenter);
            if (opening.FirstCenter != opening.LastCenter)
            {
                var secondEnd = geometry.Cylinder(opening.Width, from, length, opening.X, opening.LastCenter);
                var bridge = geometry.Box(opening.X - opening.Width / 2, opening.FirstCenter, from,
                    opening.Width, opening.LastCenter - opening.FirstCenter, length);
                tool = geometry.Fuse(geometry.Fuse(tool, bridge), secondEnd);
            }
            shape = geometry.Cut(shape, Orient(tool));
        }
        return shape;
    }

    private static object ReadLeg(Shape shape, Leg leg, Model model, string face, string axis, int inward)
    {
        // Verify a patch of each X-aligned mounting plane in its local coordinate system.
        foreach (var x in new[] { -model.Width / 2 + Probe, model.Width / 2 - Probe })
        foreach (var along in new[] { leg.Length / 3, 2 * leg.Length / 3 })
        {
            CheckMaterial(shape, x, along, inward * Probe, true);
            CheckMaterial(shape, x, along, -inward * Probe, false);
        }
        foreach (var x in leg.Openings.Select(opening => opening.X).Distinct())
        foreach (var along in LocatorCenters(leg))
        {
            var z = -inward * (model.LocatorDepth - Probe);
            var halfWidth = leg.LocatorWidth / 2;
            CheckBoundary(shape, x - halfWidth, along, z, true, -1, true);
            CheckBoundary(shape, x + halfWidth, along, z, true, 1, true);
        }

        var openings = leg.Openings.OrderByDescending(hole => hole.X).Select(hole =>
        {
            var z = inward * model.Web / 2;
            var across = MeasureOpening(shape, hole.X, hole.Center, z, true, hole.Width);
            var along = MeasureOpening(shape, hole.X, hole.Center, z, false, hole.Length);
            Match(across.Span, hole.Width, "安装孔宽");
            Match(along.Span, hole.Length, "安装孔长");
            Match(across.CenterOffset, 0, "安装孔横向位置");
            Match(along.CenterOffset, 0, "安装孔轴向位置");
            CheckMaterial(shape, hole.X, hole.Center, inward * Probe, false);
            CheckMaterial(shape, hole.X, hole.Center, inward * (model.Web - Probe), false);
            return new
            {
                kind = hole.FirstCenter == hole.LastCenter ? "round" : "slot",
                x_mm = Round(-hole.X - across.CenterOffset), axis_center_mm = Round(hole.Center + along.CenterOffset),
                width_mm = Round(across.Span), length_mm = Round(along.Span),
            };
        }).ToArray();
        return new { face, axis, locator_width_mm = leg.LocatorWidth, locator_depth_mm = model.LocatorDepth, openings };
    }

    private static double[] LocatorCenters(Leg leg) => [0.09 * leg.Length, 0.91 * leg.Length];
    private static double LocatorLength(Leg leg) => Math.Clamp(0.04 * leg.Length, 1.6, 3.2);

    private static (double CenterOffset, double Span) MeasureOpening(Shape shape, double x, double y,
        double z, bool alongX, double expected)
    {
        var low = Boundary(-1);
        var high = Boundary(1);
        return ((low + high) / 2, high - low);

        double Boundary(int direction)
        {
            var inside = expected / 2 - Probe;
            var outside = expected / 2 + Probe;
            if (HasMaterial(inside) || !HasMaterial(outside))
                throw new InvalidOperationException($"STEP 安装孔的边界超出测量范围 ({x}, {y}, {z})。");
            while (outside - inside > .00001)
            {
                var mid = (inside + outside) / 2;
                if (HasMaterial(mid))
                    outside = mid;
                else
                    inside = mid;
            }
            return direction * (inside + outside) / 2;

            bool HasMaterial(double distance)
            {
                var offset = direction * distance;
                return Native.Check(Native.Contains(shape, x + (alongX ? offset : 0),
                    y + (alongX ? 0 : offset), z)) == 1;
            }
        }
    }

    private static void CheckMaterial(Shape shape, double x, double y, double z, bool expected)
    {
        var material = Native.Check(Native.Contains(shape, x, y, z));
        if (material != (expected ? 1 : 0))
            throw new InvalidOperationException($"STEP 安装面或孔的局部几何不符 ({x}, {y}, {z})。");
    }

    private static void CheckBoundary(Shape shape, double x, double y, double z, bool alongX, int outward, bool inside)
    {
        var dx = alongX ? outward * Probe : 0;
        var dy = alongX ? 0 : outward * Probe;
        CheckMaterial(shape, x - dx, y - dy, z, inside);
        CheckMaterial(shape, x + dx, y + dy, z, !inside);
    }

    private static void Match(double actual, double expected, string feature)
    {
        if (Math.Abs(actual - expected) > Tolerance)
            throw new InvalidOperationException($"STEP {feature}应为 {expected} mm，实测 {actual:F4} mm。");
    }

    private static double Round(double value) => Math.Round(value, 4) + 0.0;
}
