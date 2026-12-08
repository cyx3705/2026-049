using static Compago.TransmissionChain;

namespace Compago;

internal static class TransmissionChainStep
{
    private const double Tolerance = 0.015;

    internal static object WriteVerifiedStep(string chain, int strands, int? links,
        string? path, string closedMode, string stepPath)
    {
        var spec = Resolve(chain, strands, links, path, closedMode);
        var d = spec.Dimensions;
        using var geometry = new OcctGeometry();
        var assembly = Build(geometry, spec);
        StepWriter.Write(assembly, stepPath);

        using var tree = new StepTree(stepPath);
        var nodes = Verification.MatchStep(assembly, tree);
        var root = assembly.Name;

        // 从 STEP 回读零件定义与实例位姿，检验节距、孔径/外径、链板厚与首对零件无干涉
        var innerLinks = nodes.Where(n => n.IsAssembly && n.Path == $"{root}/InnerLink").ToArray();
        var outerLinks = nodes.Where(n => n.IsAssembly && n.Path == $"{root}/OuterLink").ToArray();
        var linkAssemblies = nodes.Where(n => n.IsAssembly && (n.Path == $"{root}/InnerLink" || n.Path == $"{root}/OuterLink")).ToArray();
        if (linkAssemblies.Length != spec.Links)
            throw new InvalidOperationException($"STEP 链节子装配数量应为 {spec.Links}，实测 {linkAssemblies.Length}。");

        var rollerNodes = nodes.Where(n => !n.IsAssembly && n.Path == $"{root}/InnerLink/Roller").ToArray();
        var bushNodes = nodes.Where(n => !n.IsAssembly && n.Path == $"{root}/InnerLink/Bush").ToArray();
        var pinNodes = nodes.Where(n => !n.IsAssembly && n.Path == $"{root}/OuterLink/Pin").ToArray();
        var innerPlateNodes = nodes.Where(n => !n.IsAssembly && n.Path == $"{root}/InnerLink/InnerPlate").ToArray();
        var outerPlateNodes = nodes.Where(n => !n.IsAssembly && n.Path == $"{root}/OuterLink/OuterPlate").ToArray();

        using var rollerShape = tree.ShapeAt(rollerNodes[0].Index);
        using var bushShape = tree.ShapeAt(bushNodes[0].Index);
        using var pinShape = tree.ShapeAt(pinNodes[0].Index);
        using var innerPlateShape = tree.ShapeAt(innerPlateNodes[0].Index);
        using var outerPlateShape = tree.ShapeAt(outerPlateNodes[0].Index);

        var (rollerVol, rollerZMin, rollerZMax) = rollerShape.Measure();
        var (_, bushZMin, bushZMax) = bushShape.Measure();
        var (pinVol, pinZMin, pinZMax) = pinShape.Measure();
        var (_, innerPlateZMin, innerPlateZMax) = innerPlateShape.Measure();
        var (_, outerPlateZMin, outerPlateZMax) = outerPlateShape.Measure();

        var rollerBoreMeasured = rollerShape.DiameterAt(0);
        Native.Check(Native.BoundsXY(rollerShape, out var rollerDiaMeasured, out _));
        var bushBoreMeasured = bushShape.DiameterAt(0);
        Native.Check(Native.BoundsXY(bushShape, out var bushDiaMeasured, out _));
        var pinDiaMeasured = pinShape.DiameterAt(0);
        Native.Check(Native.BoundsXY(innerPlateShape, out _, out var innerPlateHeightMeasured));
        Native.Check(Native.BoundsXY(outerPlateShape, out _, out var outerPlateHeightMeasured));

        CheckNear(rollerDiaMeasured, d.RollerDiameterMm, "滚子外径 d1");
        CheckNear(rollerBoreMeasured, d.BushDiameterMm + 0.02, "滚子内孔");
        CheckNear(pinDiaMeasured, d.PinDiameterMm, "销轴直径 d2");
        CheckNear(bushDiaMeasured, d.BushDiameterMm, "套筒外径");
        CheckNear(bushBoreMeasured, d.PinDiameterMm + 0.02, "套筒内孔");
        CheckNear(rollerZMax - rollerZMin, d.InnerWidthMm - 0.10, "滚子宽度");
        CheckNear(bushZMax - bushZMin, d.InnerLinkWidthMm, "套筒长度");
        CheckNear(pinZMax - pinZMin, spec.PinLengthMm, "销轴总长");
        CheckNear(innerPlateZMax - innerPlateZMin, d.InnerPlateThicknessMm, "内链板厚度");
        CheckNear(outerPlateZMax - outerPlateZMin, d.OuterPlateThicknessMm, "外链板厚度");
        CheckNear(innerPlateHeightMeasured, d.InnerPlateHeightMm, "内链板高度 h2");
        CheckNear(outerPlateHeightMeasured, d.OuterPlateHeightMm, "外链板高度");

        // 核对回读到的相邻链接原点之间的真实距离是否严格等于节距 p
        var maxReadbackPitchErr = 0.0;
        for (var i = 0; i < spec.Placements.Length; i++)
        {
            var expected = spec.Placements[i].Start;
            var node = linkAssemblies.FirstOrDefault(n =>
                Math.Abs(n.World.X - expected.X) < 1e-4 &&
                Math.Abs(n.World.Y - expected.Y) < 1e-4 &&
                Math.Abs(Math.IEEERemainder(n.World.RotationZ - spec.Placements[i].AngleRad, Math.Tau)) < 1e-4);
            if (node == default)
                throw new InvalidOperationException($"STEP 第 {i} 节链节位姿与二维路径解不一致。");

            if (i > 0)
            {
                var prev = spec.Placements[i - 1].Start;
                var span = Hypot(node.World.X - prev.X, node.World.Y - prev.Y);
                maxReadbackPitchErr = Math.Max(maxReadbackPitchErr, Math.Abs(span - d.PitchMm));
            }
        }
        if (spec.Closed)
        {
            var last = spec.Placements[^1].Start;
            var first = spec.Placements[0].Start;
            maxReadbackPitchErr = Math.Max(maxReadbackPitchErr,
                Math.Abs(Hypot(first.X - last.X, first.Y - last.Y) - d.PitchMm));
        }
        if (maxReadbackPitchErr > 0.005)
            throw new InvalidOperationException($"STEP 链节实测节距偏差过大：{maxReadbackPitchErr:F5} mm。");

        // 在啮合关节处验证滚子/套筒/销轴/内外链板零实体干涉（InnerLink[0] 与 OuterLink[0] 在第 1 关节啮合）
        CheckZeroOverlap(geometry, bushNodes[0], bushShape, rollerNodes[0], rollerShape, "套筒与滚子");
        var mateBushIndex = bushNodes.Length > 1 ? 1 : 0;
        CheckZeroOverlap(geometry, pinNodes[0], pinShape, bushNodes[mateBushIndex], bushShape, "销轴与套筒");
        CheckZeroOverlap(geometry, innerPlateNodes[0], innerPlateShape, outerPlateNodes[0], outerPlateShape, "内链板与外链板");

        var minX = spec.Joints.Min(pt => pt.X);
        var maxX = spec.Joints.Max(pt => pt.X);
        var minY = spec.Joints.Min(pt => pt.Y);
        var maxY = spec.Joints.Max(pt => pt.Y);

        return new
        {
            designation = spec.ProductName,
            standards = new[] { "GB/T 1243-2006", "ISO 606:2015" },
            chain = d.Base.Designation,
            series = d.Base.Series,
            strands = spec.Strands,
            links = spec.Links,
            inner_links = innerLinks.Length,
            outer_links = outerLinks.Length,
            closed = spec.Closed,
            has_custom_path = spec.HasCustomPath,
            pitch_mm = d.PitchMm,
            roller_diameter_mm = d.RollerDiameterMm,
            inner_width_mm = d.InnerWidthMm,
            transverse_pitch_mm = spec.Strands > 1 ? d.TransversePitchMm : (double?)null,
            pin_diameter_mm = d.PinDiameterMm,
            bush_diameter_mm = d.BushDiameterMm,
            inner_plate_height_mm = d.InnerPlateHeightMm,
            outer_plate_height_mm = d.OuterPlateHeightMm,
            inner_plate_thickness_mm = d.InnerPlateThicknessMm,
            outer_plate_thickness_mm = d.OuterPlateThicknessMm,
            overall_plate_width_mm = spec.OverallPinWidthMm,
            pin_length_mm = spec.PinLengthMm,
            path_span_xy_mm = new
            {
                min_x = Round(minX),
                max_x = Round(maxX),
                min_y = Round(minY),
                max_y = Round(maxY),
            },
            readback = new
            {
                roller_diameter_mm = Round(rollerDiaMeasured),
                roller_width_mm = Round(rollerZMax - rollerZMin),
                pin_diameter_mm = Round(pinDiaMeasured),
                pin_length_mm = Round(pinZMax - pinZMin),
                bush_diameter_mm = Round(bushDiaMeasured),
                inner_plate_height_mm = Round(innerPlateHeightMeasured),
                outer_plate_height_mm = Round(outerPlateHeightMeasured),
                max_pitch_error_mm = Math.Round(maxReadbackPitchErr, 7),
                max_path_deviation_mm = Round(spec.MaxPathDeviationMm),
                roller_volume_mm3 = Round(rollerVol),
                pin_volume_mm3 = Round(pinVol),
                assembly_count = nodes.Count(node => node.IsAssembly),
                solid_occurrence_count = nodes.Count(node => !node.IsAssembly),
                part_definition_count = nodes.Where(node => !node.IsAssembly).Select(node => node.DefinitionId).Distinct().Count(),
            },
        };
    }

    private static void CheckZeroOverlap(Geometry geometry, StepNode nodeA, Shape shapeA, StepNode nodeB, Shape shapeB, string label)
    {
        var worldA = geometry.Reorient(shapeA, 0, 0, 1, nodeA.World.RotationZ, nodeA.World.X, nodeA.World.Y, nodeA.World.Z);
        var worldB = geometry.Reorient(shapeB, 0, 0, 1, nodeB.World.RotationZ, nodeB.World.X, nodeB.World.Y, nodeB.World.Z);
        using var common = new OcctShape(Native.Intersect(worldA, worldB));
        Native.Check(Native.RingVolume(common, out var overlap));
        if (Math.Abs(overlap) > 1e-4)
            throw new InvalidOperationException($"STEP {label}存在实体干涉（{overlap:F5} mm³）。");
    }

    private static void CheckNear(double measured, double expected, string name)
    {
        if (Math.Abs(measured - expected) > Tolerance)
            throw new InvalidOperationException($"STEP {name}应为 {expected} mm，实测 {measured:F5} mm。");
    }

    private static double Hypot(double x, double y) => Math.Sqrt(x * x + y * y);
    private static double Round(double value) => Math.Round(value, 5);
}
