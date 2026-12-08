namespace Compago;

internal readonly record struct Measurements(double ShaftDiameter, double InnerBore, double ShaftOrigin,
    double JournalLength, double HousingHeight, double LowerRingZ, double UpperRingZ, double UpperBallsZ,
    int AssemblyCount, int PartCount, int PartDefinitions);

internal static class Verification
{
    private const double Tolerance = 1e-5;
    private const string Root = "BearingPedestal";

    internal static List<StepNode> MatchStep(BearingModel model, StepTree tree) => MatchStep(model.Root, tree);

    internal static List<StepNode> MatchStep(Definition root, StepTree tree)
    {
        var remaining = tree.ReadNodes();
        var expected = new List<(Definition Definition, string Path, Position World)>();
        AddExpected(root, "", default);
        Require(remaining.Count == expected.Count, "STEP occurrence count changed.");

        var definitions = new Dictionary<Definition, int>();
        var matched = new List<StepNode>();
        foreach (var item in expected)
        {
            int index = remaining.FindIndex(node => node.Path == item.Path &&
                node.IsAssembly == (item.Definition is Assembly) &&
                Close(node.World.X, item.World.X) && Close(node.World.Y, item.World.Y) &&
                Close(node.World.Z, item.World.Z) &&
                Close(Math.IEEERemainder(node.World.RotationZ - item.World.RotationZ, Math.Tau), 0));
            Require(index >= 0, $"STEP placement or hierarchy changed at {item.Path} ({item.World}).");
            StepNode node = remaining[index];
            remaining.RemoveAt(index);
            matched.Add(node);
            if (definitions.TryGetValue(item.Definition, out int existing))
            {
                Require(existing == node.DefinitionId, $"STEP flattened a reused definition at {item.Path}.");
                continue;
            }
            definitions.Add(item.Definition, node.DefinitionId);

            if (item.Definition is Part part)
            {
                using var actual = tree.ShapeAt(node.Index);
                try
                {
                    var source = part.Shape.Measure();
                    var imported = actual.Measure();
                    Require(Math.Abs(source.Volume - imported.Volume) < Math.Max(1e-3, 1e-4 * source.Volume) &&
                        Close(source.ZMin, imported.ZMin) && Close(source.ZMax, imported.ZMax),
                        "Volume or axial bounds changed.");
                }
                catch (InvalidOperationException error)
                {
                    throw new InvalidOperationException($"STEP solid check failed at {item.Path}: {error.Message}", error);
                }
            }
        }
        Require(definitions.Values.Distinct().Count() == definitions.Count, "STEP merged different definitions.");
        return matched;

        void AddExpected(Definition def, string parent, Position world)
        {
            string fullPath = parent.Length == 0 ? def.Name : $"{parent}/{def.Name}";
            expected.Add((def, fullPath, world));
            if (def is Assembly assembly)
                foreach (var occurrence in assembly.Components)
                    AddExpected(occurrence.Definition, fullPath, world + occurrence.Local);
        }
    }

    internal static Measurements ReadStep(BearingModel model, string path)
    {
        using var tree = new StepTree(path);
        var matched = MatchStep(model, tree);
        var shaft = matched.Single(n => n.Path == $"{Root}/RotorModule/SteppedShaft");
        var rings = matched.Where(n => n.Path == $"{Root}/RotorModule/InnerRing")
            .OrderBy(n => n.World.Z).ToArray();
        var outerRings = matched.Where(n => n.Path == $"{Root}/HousingModule/OuterRing")
            .OrderBy(n => n.World.Z).ToArray();
        var housing = matched.Single(n => n.Path == $"{Root}/HousingModule/FlangedHousing");
        var upperBalls = matched.Single(n => n.Path == $"{Root}/RollingSet/UpperBearingBalls");
        using var shaftSolid = tree.ShapeAt(shaft.Index);
        using var lowerRingSolid = tree.ShapeAt(rings[0].Index);
        using var upperRingSolid = tree.ShapeAt(rings[1].Index);
        using var housingSolid = tree.ShapeAt(housing.Index);
        double innerBore = lowerRingSolid.DiameterAt(2);
        var shaftBounds = shaftSolid.Measure();
        var housingBounds = housingSolid.Measure();
        double shoulderZ = shaft.World.Z + shaftBounds.ZMax - 15;
        Near(upperRingSolid.DiameterAt(2), innerBore, "Upper and lower inner bores");
        Near(outerRings[0].World.Z, rings[0].World.Z, "Lower inner and outer ring heights");
        Near(outerRings[1].World.Z, rings[1].World.Z, "Upper inner and outer ring heights");
        Near(upperBalls.World.Z, rings[1].World.Z + 8, "Upper rolling plane");
        Near(shoulderZ, rings[1].World.Z + upperRingSolid.Measure().ZMax, "Shaft shoulder");
        Near(housingSolid.DiameterAt(rings[0].World.Z + 2), 52.04, "Lower seat bore");
        Near(housingSolid.DiameterAt(rings[1].World.Z + 2), 52.04, "Upper seat bore");
        Near(housingSolid.DiameterAt((rings[0].World.Z + 16 + rings[1].World.Z) / 2), 38,
            "Between-seat clearance bore");

        return new(shaftSolid.DiameterAt(5), innerBore, shaft.World.Z,
            shaftBounds.ZMax - shaftBounds.ZMin - 15, housingBounds.ZMax - housingBounds.ZMin,
            rings[0].World.Z, rings[1].World.Z, upperBalls.World.Z,
            matched.Count(node => node.IsAssembly), matched.Count(node => !node.IsAssembly),
            matched.Where(node => !node.IsAssembly).Select(node => node.DefinitionId).Distinct().Count());
    }

    internal static void CheckCase(Measurements actual, BearingParameters input)
    {
        Near(actual.ShaftDiameter, input.ShaftDiameterMm, "Shaft journal diameter");
        Near(actual.InnerBore, input.ShaftDiameterMm + 0.02, "Inner ring bore");
        Near(actual.UpperRingZ - actual.LowerRingZ, input.BearingSpacingMm, "Bearing centre spacing");
        Require(actual.AssemblyCount == 6 && actual.PartCount == 23 && actual.PartDefinitions == 6,
            "Expected one root, five subassemblies, 23 solid occurrences and six part definitions.");
    }

    internal static void CheckRebuild(Measurements baseline, Measurements rebuilt)
    {
        Near(baseline.HousingHeight, 92, "Baseline housing height");
        Near(rebuilt.HousingHeight, 116, "Rebuilt housing height");
        Near(baseline.JournalLength, 96, "Baseline journal length");
        Near(rebuilt.JournalLength, 122, "Rebuilt journal length");
        Near(baseline.ShaftOrigin, -8, "Baseline shaft origin");
        Near(rebuilt.ShaftOrigin, -10, "Rebuilt shaft origin");
        Near(rebuilt.LowerRingZ, baseline.LowerRingZ, "Lower bearing fixed position");
        Near(rebuilt.UpperRingZ - baseline.UpperRingZ, 24, "Upper bearing travel");
        Near(rebuilt.UpperBallsZ - baseline.UpperBallsZ, 24, "Upper rolling-set travel");
    }

    private static bool Close(double a, double b) => Math.Abs(a - b) < Tolerance;
    private static void Near(double actual, double expected, string subject) =>
        Require(Close(actual, expected), $"{subject}: expected {expected}, got {actual}.");
    private static void Require(bool valid, string message)
    {
        if (!valid)
            throw new InvalidOperationException(message);
    }
}
