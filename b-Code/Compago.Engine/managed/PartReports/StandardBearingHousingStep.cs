using static Compago.StandardBearingHousing;
using static Compago.TransmissionLeadScrewStep;

namespace Compago;

internal static class StandardBearingHousingStep
{
    internal static object WriteVerifiedStep(string model, bool includeBearing, string endCover, string path)
    {
        var spec = Resolve(model, includeBearing, endCover);
        var m = spec.Model;
        using var geometry = new OcctGeometry();
        var assembly = Build(geometry, spec);
        StepWriter.Write(assembly, path);

        using var tree = new StepTree(path);
        var nodes = Verification.MatchStep(assembly, tree);
        var root = assembly.Name;

        // Open shapes for all solid occurrences once, mapped cleanly with world placement
        var solids = nodes.Where(n => !n.IsAssembly).ToArray();
        var openedShapes = new Dictionary<int, Shape>(solids.Length);
        try
        {
            foreach (var node in solids)
                openedShapes[node.Index] = tree.ShapeAt(node.Index);

            // Check housing overall bounds
            var primaryName = m.Family == HousingFamily.Sn500 ? $"{root}/HousingBase" : $"{root}/Housing";
            var housingNode = solids.Single(n => n.Path == primaryName);
            var housingShape = openedShapes[housingNode.Index];
            var (hVol, _, _) = housingShape.Measure();
            Native.Check(Native.RenderBounds(housingShape, out var hMinX, out var hMinY, out var hMinZ,
                out var hMaxX, out var hMaxY, out var hMaxZ));

            double spanX = hMaxX - hMinX;
            double spanY = hMaxY - hMinY;
            double spanZ = hMaxZ - hMinZ;

            if (m.Family is HousingFamily.Fk or HousingFamily.Ff)
            {
                Match(spanX, m.BodyWidthYMm, $"{m.Designation} 法兰扁方宽 B", 0.15);
                Match(spanY, m.BodyLengthXMm, $"{m.Designation} 法兰外径 A", 0.15);
            }
            else
            {
                Match(spanX, m.BodyLengthXMm, $"{m.Designation} 外形长度/宽度 X", 0.15);
                if (m.Family is HousingFamily.Ucf or HousingFamily.Ucfl)
                    Match(spanY, m.BodyWidthYMm, $"{m.Designation} 外形高度 Y", 0.15);
            }
            if (spec.IsStanding)
                Match(hMinZ, 0.0, $"{m.Designation} 底面安装基准 Z=0", 0.05);

            if (m.Family is HousingFamily.Ucfc or HousingFamily.Fk or HousingFamily.Ff)
                Match(hMinZ, -m.PilotDepthMm, $"{m.Designation} 止口凸台底端 Z", 0.08);

            if (m.Family == HousingFamily.Sn500)
            {
                var capNode = solids.Single(n => n.Path == $"{root}/HousingCap");
                var capShape = openedShapes[capNode.Index];
                Native.Check(Native.RenderBounds(capShape, out _, out _, out var capMinZ, out _, out _, out _));
                Match(capMinZ, m.CenterHeightMm, $"{m.Designation} 剖分面高度 H", 0.08);
            }

            // Measure bearing bore when included
            double? measuredBore = null;
            if (includeBearing)
            {
                var boreProbeTarget = m.Family is HousingFamily.Bk or HousingFamily.Ek or HousingFamily.Fk
                    ? "InnerRingFront"
                    : "InnerRing";
                var innerNode = solids.First(n => n.Path.EndsWith($"/{boreProbeTarget}", StringComparison.Ordinal));
                var innerShape = openedShapes[innerNode.Index];

                // For SN500 the AdapterSleeve carries the clamping shaft bore d1; InnerRing has tapered D_brg
                if (m.Family == HousingFamily.Sn500)
                {
                    innerNode = solids.Single(n => n.Path.EndsWith("/AdapterSleeve", StringComparison.Ordinal));
                    innerShape = openedShapes[innerNode.Index];
                }

                // Probe in innerShape's local solid coordinate space directly
                Native.Check(Native.RenderBounds(innerShape, out var bMinX, out var bMinY, out var bMinZ,
                    out var bMaxX, out var bMaxY, out var bMaxZ));
                double probeX = 0.5 * (bMinX + bMaxX);
                double probeY = 0.5 * (bMinY + bMaxY);
                double probeZ = 0.5 * (bMinZ + bMaxZ);

                double maxRay = m.BearingOutsideMm / 2.0 + 4.0;
                double minRay = Math.Max(0.1, m.ShaftDiameterMm / 2.0 - 0.5);
                var right = Intersections(innerShape, probeX, probeY, probeZ, 1, 0, 0, minRay, maxRay).First();
                var left = Intersections(innerShape, probeX, probeY, probeZ, -1, 0, 0, minRay, maxRay).First();
                measuredBore = right + left;
                Match(measuredBore.Value, m.ShaftDiameterMm, $"{m.Designation} 轴孔直径 d", 0.03);
            }

            // Pairwise zero-overlap verification: check Housing/Base/Cap against all non-Ball parts, and Inner/Outer/Cage/Seals
            var nonBallSolids = solids.Where(n => !n.Path.EndsWith("/Ball", StringComparison.Ordinal)).ToArray();
            for (int i = 0; i < nonBallSolids.Length; i++)
            {
                for (int j = i + 1; j < nonBallSolids.Length; j++)
                {
                    var aNode = nonBallSolids[i];
                    var bNode = nonBallSolids[j];
                    CheckZeroOverlap(geometry, aNode, openedShapes[aNode.Index], bNode, openedShapes[bNode.Index],
                        $"{LeafName(aNode.Path)} 与 {LeafName(bNode.Path)}");
                }
            }

            var firstBall = solids.FirstOrDefault(n => n.Path.EndsWith("/Ball", StringComparison.Ordinal));
            if (firstBall != default)
            {
                foreach (var targetPath in new[] { "InnerRing", "OuterRing", "InnerRingFront", "OuterRingFront", "Cage" })
                {
                    var ring = solids.FirstOrDefault(n => n.Path.EndsWith($"/{targetPath}", StringComparison.Ordinal));
                    if (ring != default)
                    {
                        CheckZeroOverlap(geometry, firstBall, openedShapes[firstBall.Index], ring, openedShapes[ring.Index],
                            $"钢球与 {targetPath}");
                    }
                }
            }

            return new
            {
                designation = spec.ProductName,
                model = m.Designation,
                family = m.FamilyLabel,
                standard = m.Standard,
                matched_bearing = m.MatchedBearing,
                include_bearing = spec.IncludeBearing,
                end_cover = spec.EndCoverId,
                shaft_diameter_mm = m.ShaftDiameterMm,
                bearing_outside_mm = m.BearingOutsideMm,
                center_height_mm = m.CenterHeightMm,
                bolt_pitch_mm = m.BoltPitchMm,
                bolt_hole_mm = m.BoltHoleMm,
                pilot_diameter_mm = m.PilotDiameterMm,
                readback = new
                {
                    housing_span_x_mm = Round(spanX),
                    housing_span_y_mm = Round(spanY),
                    housing_span_z_mm = Round(spanZ),
                    shaft_bore_mm = measuredBore is { } bVal ? Round(bVal) : (double?)null,
                    housing_volume_mm3 = Round(hVol),
                    assembly_node_count = nodes.Count(n => n.IsAssembly),
                    solid_occurrence_count = solids.Length,
                    part_definition_count = solids.Select(n => n.DefinitionId).Distinct().Count(),
                },
            };
        }
        finally
        {
            foreach (var shape in openedShapes.Values)
                shape.Dispose();
        }
    }

    private static string LeafName(string path)
    {
        var idx = path.LastIndexOf('/');
        return idx >= 0 ? path[(idx + 1)..] : path;
    }

    private static void CheckZeroOverlap(Geometry geometry, StepNode nodeA, Shape shapeA, StepNode nodeB, Shape shapeB, string label)
    {
        var worldA = geometry.Reorient(shapeA, 0, 0, 1, nodeA.World.RotationZ, nodeA.World.X, nodeA.World.Y, nodeA.World.Z);
        var worldB = geometry.Reorient(shapeB, 0, 0, 1, nodeB.World.RotationZ, nodeB.World.X, nodeB.World.Y, nodeB.World.Z);
        using var common = new OcctShape(Native.Intersect(worldA, worldB));
        Native.Check(Native.RingVolume(common, out var overlap));
        if (Math.Abs(overlap) > 1e-4)
            throw new InvalidOperationException($"STEP {label} 存在实体干涉（{overlap:F5} mm³）。");
    }

    private static double Round(double value) => Math.Round(value, 5);
}
