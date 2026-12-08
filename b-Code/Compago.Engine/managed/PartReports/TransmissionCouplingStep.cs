using static Compago.TransmissionCoupling;
using static Compago.TransmissionLeadScrewStep;

namespace Compago;

internal static class TransmissionCouplingStep
{
    internal static object WriteVerifiedStep(
        string model,
        double? bore1Mm,
        double? bore2Mm,
        string boreType,
        bool keyway,
        string path)
    {
        var spec = Resolve(model, bore1Mm, bore2Mm, boreType, keyway);
        using var geometry = new OcctGeometry();
        var assembly = Build(geometry, spec);
        StepWriter.Write(assembly, path);

        using var tree = new StepTree(path);
        var nodes = Verification.MatchStep(assembly, tree);
        var root = assembly.Name;

        var driveNode = nodes.Single(n => !n.IsAssembly && n.Path == $"{root}/DriveHalf");
        var drivenNode = nodes.Single(n => !n.IsAssembly && n.Path == $"{root}/DrivenHalf");

        using var driveShape = tree.ShapeAt(driveNode.Index);
        using var drivenShape = tree.ShapeAt(drivenNode.Index);

        var (driveVol, driveZMin, driveZMax) = driveShape.Measure();
        var (drivenVol, drivenZMin, drivenZMax) = drivenShape.Measure();
        Native.Check(Native.BoundsXY(driveShape, out var driveOdMeasured, out _));
        Native.Check(Native.BoundsXY(drivenShape, out var drivenOdMeasured, out _));

        Match(driveZMin, 0, "主动端外端面 Z");
        Match(driveOdMeasured, spec.Model.OuterDiameterMm, "主动端外径 D", 0.025);
        Match(drivenOdMeasured, spec.Model.OuterDiameterMm, "从动端外径 D", 0.025);
        Match(drivenZMax, spec.OverallLengthMm, "联轴器总长 L", 0.025);

        var driveMidZ = spec.DriveBore.LengthMm / 2.0;
        var drivenMidZ = spec.DrivenFlangeStartZMm + spec.DrivenBore.LengthMm / 2.0;
        var maxRay = spec.Model.OuterDiameterMm / 2.0 + 2.0;

        var driveBoreMeasured = MeasureBoreDiameter(driveShape, driveMidZ, spec.DriveBore.DiameterMm, maxRay, "主动端轴孔");
        var drivenBoreMeasured = MeasureBoreDiameter(drivenShape, drivenMidZ, spec.DrivenBore.DiameterMm, maxRay, "从动端轴孔");

        var driveKeyway = MeasureKeyway(driveShape, driveMidZ, spec.DriveBore, "主动端");
        var drivenKeyway = MeasureKeyway(drivenShape, drivenMidZ, spec.DrivenBore, "从动端");

        // 无碰撞检查：主动端半联轴器与从动端半联轴器不得实体相交
        CheckZeroOverlap(geometry, driveNode, driveShape, drivenNode, drivenShape, "主从动半联轴器");

        var elementSummary = VerifyKindSpecificParts(geometry, tree, nodes, root, spec, driveNode, driveShape, drivenNode, drivenShape);

        var standards = keyway
            ? new[] { spec.Model.Standard, "GB/T 3852-2017", "GB/T 6403.4-2008", "GB/T 1095-2003" }
            : new[] { spec.Model.Standard, "GB/T 3852-2017", "GB/T 6403.4-2008" };

        return new
        {
            designation = spec.ProductName,
            model = spec.Model.Designation,
            family = spec.Model.FamilyLabel,
            standards,
            bore_type = spec.BoreType,
            nominal_torque_nm = spec.Model.NominalTorqueNm,
            outer_diameter_mm = spec.Model.OuterDiameterMm,
            hub_diameter_mm = spec.HubDiameterMm,
            gap_mm = spec.Model.GapMm,
            overall_length_mm = spec.OverallLengthMm,
            drive_bore = new
            {
                diameter_mm = spec.DriveBore.DiameterMm,
                length_mm = spec.DriveBore.LengthMm,
                keyway = spec.DriveBore.Keyway is { } dk ? new { width_mm = dk.WidthMm, hub_depth_mm = dk.HubDepthMm } : null,
            },
            driven_bore = new
            {
                diameter_mm = spec.DrivenBore.DiameterMm,
                length_mm = spec.DrivenBore.LengthMm,
                keyway = spec.DrivenBore.Keyway is { } fk ? new { width_mm = fk.WidthMm, hub_depth_mm = fk.HubDepthMm } : null,
            },
            readback = new
            {
                drive_outer_diameter_mm = Round(driveOdMeasured),
                driven_outer_diameter_mm = Round(drivenOdMeasured),
                overall_length_mm = Round(drivenZMax - driveZMin),
                drive_bore_mm = Round(driveBoreMeasured),
                driven_bore_mm = Round(drivenBoreMeasured),
                drive_keyway = driveKeyway,
                driven_keyway = drivenKeyway,
                drive_volume_mm3 = Round(driveVol),
                driven_volume_mm3 = Round(drivenVol),
                solid_occurrence_count = nodes.Count(n => !n.IsAssembly),
                part_definition_count = nodes.Where(n => !n.IsAssembly).Select(n => n.DefinitionId).Distinct().Count(),
                elements = elementSummary,
            },
        };
    }

    private static object VerifyKindSpecificParts(
        Geometry geometry, StepTree tree, List<StepNode> nodes, string root, CouplingSpec spec,
        StepNode driveNode, Shape driveShape, StepNode drivenNode, Shape drivenShape)
    {
        var m = spec.Model;
        switch (m.Kind)
        {
            case CouplingKind.JawSpider:
            {
                var spiderNode = nodes.Single(n => !n.IsAssembly && n.Path == $"{root}/Spider");
                using var spiderShape = tree.ShapeAt(spiderNode.Index);
                Native.Check(Native.BoundsXY(spiderShape, out var spiderOd, out _));
                var (spiderVol, zMin, zMax) = spiderShape.Measure();
                Match(zMax - zMin, m.ElementDiameterMm, "梅花弹性体厚度", 0.02);
                CheckZeroOverlap(geometry, driveNode, driveShape, spiderNode, spiderShape, "主动爪与梅花垫");
                CheckZeroOverlap(geometry, drivenNode, drivenShape, spiderNode, spiderShape, "从动爪与梅花垫");
                return new { kind = "spider", lobes = m.ElementCount * 2, spider_od_mm = Round(spiderOd), spider_thickness_mm = Round(zMax - zMin), volume_mm3 = Round(spiderVol) };
            }
            case CouplingKind.RigidFlange:
            {
                var boltNodes = nodes.Where(n => !n.IsAssembly && n.Path == $"{root}/Bolt").ToArray();
                var nutNodes = nodes.Where(n => !n.IsAssembly && n.Path == $"{root}/Nut").ToArray();
                if (boltNodes.Length != m.ElementCount || nutNodes.Length != m.ElementCount)
                    throw new InvalidOperationException($"STEP 螺栓/螺母数量应各为 {m.ElementCount}，实测 {boltNodes.Length}/{nutNodes.Length}。");
                using var boltShape = tree.ShapeAt(boltNodes[0].Index);
                using var nutShape = tree.ShapeAt(nutNodes[0].Index);
                CheckZeroOverlap(geometry, driveNode, driveShape, boltNodes[0], boltShape, "主动盘与螺栓");
                CheckZeroOverlap(geometry, drivenNode, drivenShape, boltNodes[0], boltShape, "从动盘与螺栓");
                CheckZeroOverlap(geometry, boltNodes[0], boltShape, nutNodes[0], nutShape, "螺栓与螺母");
                CheckZeroOverlap(geometry, drivenNode, drivenShape, nutNodes[0], nutShape, "从动盘与螺母");
                return new { kind = "bolts", count = boltNodes.Length, bolt_circle_mm = m.PitchCircleMm, bolt_m = m.ElementDiameterMm, spigot = m.HasSpigot };
            }
            case CouplingKind.ElasticSleeve:
            {
                var pinNodes = nodes.Where(n => !n.IsAssembly && n.Path == $"{root}/Pin").ToArray();
                var sleeveNodes = nodes.Where(n => !n.IsAssembly && n.Path == $"{root}/ElasticSleeve").ToArray();
                var nutNodes = nodes.Where(n => !n.IsAssembly && n.Path == $"{root}/Nut").ToArray();
                if (pinNodes.Length != m.ElementCount || sleeveNodes.Length != m.ElementCount)
                    throw new InvalidOperationException($"STEP 柱销/弹性套数量应各为 {m.ElementCount}，实测 {pinNodes.Length}/{sleeveNodes.Length}。");
                using var pinShape = tree.ShapeAt(pinNodes[0].Index);
                using var sleeveShape = tree.ShapeAt(sleeveNodes[0].Index);
                using var nutShape = tree.ShapeAt(nutNodes[0].Index);
                Native.Check(Native.BoundsXY(sleeveShape, out var sleeveOdMeasured, out _));
                Match(sleeveOdMeasured, m.AuxiliaryDiameterMm, "弹性套外径", 0.025);
                CheckZeroOverlap(geometry, driveNode, driveShape, pinNodes[0], pinShape, "主动盘与柱销");
                CheckZeroOverlap(geometry, pinNodes[0], pinShape, sleeveNodes[0], sleeveShape, "柱销与弹性套");
                CheckZeroOverlap(geometry, sleeveNodes[0], sleeveShape, drivenNode, drivenShape, "弹性套与从动盘");
                CheckZeroOverlap(geometry, driveNode, driveShape, nutNodes[0], nutShape, "主动盘与锁紧螺母");
                return new { kind = "elastic_sleeves", count = pinNodes.Length, pin_circle_mm = m.PitchCircleMm, sleeve_od_mm = Round(sleeveOdMeasured) };
            }
            case CouplingKind.NylonPin:
            {
                var pinNodes = nodes.Where(n => !n.IsAssembly && n.Path == $"{root}/NylonPin").ToArray();
                var ringNodes = nodes.Where(n => !n.IsAssembly && n.Path == $"{root}/RetainingRing").ToArray();
                if (pinNodes.Length != m.ElementCount || ringNodes.Length != 2)
                    throw new InvalidOperationException($"STEP 尼龙柱销/挡板数量异常：{pinNodes.Length}/{ringNodes.Length}。");
                using var pinShape = tree.ShapeAt(pinNodes[0].Index);
                using var ringShape = tree.ShapeAt(ringNodes[0].Index);
                Native.Check(Native.BoundsXY(pinShape, out var pinOdMeasured, out _));
                Match(pinOdMeasured, m.ElementDiameterMm, "尼龙柱销直径", 0.02);
                CheckZeroOverlap(geometry, driveNode, driveShape, pinNodes[0], pinShape, "主动盘与尼龙柱销");
                CheckZeroOverlap(geometry, drivenNode, drivenShape, pinNodes[0], pinShape, "从动盘与尼龙柱销");
                CheckZeroOverlap(geometry, ringNodes[0], ringShape, pinNodes[0], pinShape, "挡板与尼龙柱销");
                return new { kind = "nylon_pins", count = pinNodes.Length, pin_circle_mm = m.PitchCircleMm, pin_diameter_mm = Round(pinOdMeasured) };
            }
            case CouplingKind.MetalDisc:
            {
                var discNode = nodes.Single(n => !n.IsAssembly && n.Path == $"{root}/DiscPack");
                var driveBolts = nodes.Where(n => !n.IsAssembly && n.Path == $"{root}/DriveBolt").ToArray();
                var drivenBolts = nodes.Where(n => !n.IsAssembly && n.Path == $"{root}/DrivenBolt").ToArray();
                var washers = nodes.Where(n => !n.IsAssembly && n.Path == $"{root}/SpacerWasher").ToArray();
                var nuts = nodes.Where(n => !n.IsAssembly && n.Path == $"{root}/Nut").ToArray();
                using var discShape = tree.ShapeAt(discNode.Index);
                using var driveBoltShape = tree.ShapeAt(driveBolts[0].Index);
                using var drivenBoltShape = tree.ShapeAt(drivenBolts[0].Index);
                using var washerShape = tree.ShapeAt(washers[0].Index);
                using var nutShape = tree.ShapeAt(nuts[0].Index);
                var (_, zMin, zMax) = discShape.Measure();
                Match(zMax - zMin, m.AuxiliaryDiameterMm, "膜片组总厚", 0.02);
                CheckZeroOverlap(geometry, driveNode, driveShape, discNode, discShape, "主动凸台与膜片组");
                CheckZeroOverlap(geometry, drivenNode, drivenShape, discNode, discShape, "从动凸台与膜片组");
                CheckZeroOverlap(geometry, driveNode, driveShape, driveBolts[0], driveBoltShape, "主动凸台与主动螺栓");
                CheckZeroOverlap(geometry, discNode, discShape, driveBolts[0], driveBoltShape, "膜片组与主动螺栓");
                CheckZeroOverlap(geometry, drivenNode, drivenShape, drivenBolts[0], drivenBoltShape, "从动凸台与从动螺栓");
                CheckZeroOverlap(geometry, discNode, discShape, drivenBolts[0], drivenBoltShape, "膜片组与从动螺栓");
                CheckZeroOverlap(geometry, drivenNode, drivenShape, driveBolts[0], driveBoltShape, "从动盘与对侧螺栓头");
                CheckZeroOverlap(geometry, driveNode, driveShape, drivenBolts[0], drivenBoltShape, "主动盘与对侧螺栓头");
                return new { kind = "metal_disc", bolts = m.ElementCount, bolt_circle_mm = m.PitchCircleMm, disc_thickness_mm = Round(zMax - zMin) };
            }
            default:
                throw new ArgumentOutOfRangeException(nameof(spec));
        }
    }

    private static double MeasureBoreDiameter(Shape shape, double z, double expected, double maxRay, string label)
    {
        var minRay = Math.Max(0.1, expected / 2.0 - 0.5);
        var right = Intersections(shape, 0, 0, z, 1, 0, 0, minRay, maxRay).First();
        var left = Intersections(shape, 0, 0, z, -1, 0, 0, minRay, maxRay).First();
        var measured = right + left;
        Match(measured, expected, label, 0.015);
        return measured;
    }

    private static object? MeasureKeyway(Shape shape, double z, BoreSpec bore, string label)
    {
        if (bore.Keyway is not { } kw)
            return null;

        var topCrossing = Intersections(shape, 0, 0, z, 0, 1, 0, 0.1, bore.DiameterMm / 2.0 + kw.HubDepthMm + 1.0).First();
        var actualDepth = topCrossing - bore.DiameterMm / 2.0;
        Match(actualDepth, kw.HubDepthMm, $"{label}键槽深度 t2", 0.015);

        var probeY = bore.DiameterMm / 2.0 + kw.HubDepthMm / 2.0;
        var right = Intersections(shape, 0, probeY, z, 1, 0, 0, 0, kw.WidthMm + 1.0).First();
        var left = Intersections(shape, 0, probeY, z, -1, 0, 0, 0, kw.WidthMm + 1.0).First();
        var actualWidth = right + left;
        Match(actualWidth, kw.WidthMm, $"{label}键槽宽度 b", 0.015);

        return new { width_mm = Round(actualWidth), hub_depth_mm = Round(actualDepth) };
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

    private static double Round(double value) => Math.Round(value, 5);
}
