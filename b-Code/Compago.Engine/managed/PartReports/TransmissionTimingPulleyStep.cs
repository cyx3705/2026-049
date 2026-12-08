using static Compago.TransmissionLeadScrewStep;
using static Compago.TransmissionTimingPulley;

namespace Compago;

internal static class TransmissionTimingPulleyStep
{
    internal static object WriteVerifiedStep(string section, int teeth, double? widthMm, string flange,
        string structure, string hubType, double? boreMm, bool keyway, string path)
    {
        var spec = Resolve(section, teeth, widthMm, flange, structure, hubType, boreMm, keyway);
        using var geometry = new OcctGeometry();
        var shape = Build(geometry, spec);

        using var document = new StepDocument();
        Native.Check(Native.DefinePart(document, spec.ProductName, shape));
        Native.Check(Native.Write(document, path));

        using var tree = new StepTree(path);
        if (tree.ReadNodes() is not [{ IsAssembly: false } part] || part.Path != spec.ProductName)
            throw new InvalidOperationException("STEP 未保留单个同步轮产品及其型号。");

        using var imported = tree.ShapeAt(part.Index);
        var (volume, bottom, top) = imported.Measure();
        Match(bottom, 0, "起始端面");
        Match(top - bottom, spec.OverallLengthMm, "总长");

        var boreProbeZ = spec.OverallLengthMm / 2.0;
        var maxRay = Math.Max(spec.OuterDiameterMm, spec.FlangeDiameterMm) / 2.0 + 2.0;
        var minRay = Math.Max(0.1, spec.BoreDiameterMm / 2.0 - 0.5);

        // 沿 +X / -X 测轴孔内径（避开 +Y 方向的键槽）
        var boreRight = Intersections(imported, 0, 0, boreProbeZ, 1, 0, 0, minRay, maxRay).First();
        var boreLeft = Intersections(imported, 0, 0, boreProbeZ, -1, 0, 0, minRay, maxRay).First();
        var boreMeasured = boreRight + boreLeft;
        Match(boreMeasured, spec.BoreDiameterMm, "轴孔直径", 0.015);

        // 在齿面中段测齿顶圆外径（齿0中心角 pi/z，兼容奇/偶齿数）与齿根圆直径（槽0角 0）
        var midToothZ = spec.ToothStartZMm + spec.ToothFaceWidthMm / 2.0;
        var toothCenterAngle = Math.PI / spec.Teeth;
        var outerRMeasured = Intersections(imported, 0, 0, midToothZ,
            Math.Cos(toothCenterAngle), Math.Sin(toothCenterAngle), 0, minRay, maxRay).Last();
        var outerMeasured = 2.0 * outerRMeasured;
        Match(outerMeasured, spec.OuterDiameterMm, "齿顶圆外径", 0.02);

        var rootRMeasured = Intersections(imported, 0, 0, midToothZ, 1, 0, 0, minRay, maxRay).Last();
        var rootMeasured = 2.0 * rootRMeasured;
        Match(rootMeasured, spec.RootDiameterMm, "齿根圆直径", 0.02);

        // 测轮缘宽度与纯齿宽
        var probeRimR = Math.Max(spec.RimInnerDiameterMm / 2.0 + 0.3, spec.RootDiameterMm / 2.0 - 0.35);
        var rimCrossings = Intersections(imported, probeRimR, 0, 0, 0, 0, 1, -1.0, spec.OverallLengthMm + 1.0);
        if (rimCrossings.Length < 2)
            throw new InvalidOperationException($"STEP 同步轮轮缘轴向检测失败：交叉点数 {rimCrossings.Length}。");
        Match(rimCrossings.First(), spec.RimStartZMm, "轮缘起始 Z", 0.02);
        var rimWidthMeasured = rimCrossings.Last() - rimCrossings.First();
        Match(rimWidthMeasured, spec.RimWidthMm, "轮缘总宽", 0.02);

        double toothFaceMeasured;
        double? flangeMeasured = null;
        if (spec.FlangeMode == "none")
        {
            var probeToothR = spec.RootDiameterMm / 2.0 + spec.Profile.PulleyGrooveDepthMm * 0.45;
            var toothCrossings = Intersections(imported,
                probeToothR * Math.Cos(toothCenterAngle), probeToothR * Math.Sin(toothCenterAngle), 0,
                0, 0, 1, -1.0, spec.OverallLengthMm + 1.0);
            if (toothCrossings.Length < 2)
                throw new InvalidOperationException($"STEP 同步轮齿面轴向检测失败：交叉点数 {toothCrossings.Length}。");
            Match(toothCrossings.First(), spec.ToothStartZMm, "齿面起始 Z", 0.02);
            toothFaceMeasured = toothCrossings.Last() - toothCrossings.First();
        }
        else
        {
            var flangeZ = spec.RimStartZMm + spec.FlangeThicknessMm / 2.0;
            var fRight = Intersections(imported, 0, 0, flangeZ, 1, 0, 0, minRay, maxRay).Last();
            flangeMeasured = 2.0 * fRight;
            Match(flangeMeasured.Value, spec.FlangeDiameterMm, "挡边外径 Df", 0.02);

            var probeFlangeR = spec.OuterDiameterMm / 2.0 + spec.Profile.FlangeHeightMm * 0.45;
            var flangeCrossings = Intersections(imported, probeFlangeR, 0, 0, 0, 0, 1, -1.0, spec.OverallLengthMm + 1.0);
            if (spec.FlangeMode == "double")
            {
                if (flangeCrossings.Length < 4)
                    throw new InvalidOperationException($"STEP 双挡边轴向检测失败：交叉点数 {flangeCrossings.Length}。");
                Match(flangeCrossings[1], spec.ToothStartZMm, "齿面起始 Z", 0.02);
                toothFaceMeasured = flangeCrossings[2] - flangeCrossings[1];
            }
            else
            {
                if (flangeCrossings.Length < 2)
                    throw new InvalidOperationException($"STEP 单挡边轴向检测失败：交叉点数 {flangeCrossings.Length}。");
                Match(flangeCrossings[1], spec.ToothStartZMm, "齿面起始 Z", 0.02);
                toothFaceMeasured = rimCrossings.Last() - flangeCrossings[1];
            }
        }
        Match(toothFaceMeasured, spec.ToothFaceWidthMm, "齿面宽度 bf", 0.02);

        double? hubMeasured = null;
        if (spec.HubType is "b" or "c")
        {
            var hubZ = spec.HubType == "b"
                ? (spec.RimStartZMm + spec.RimWidthMm + spec.OverallLengthMm) / 2.0
                : spec.RimStartZMm / 2.0;
            var hRight = Intersections(imported, 0, 0, hubZ, 1, 0, 0, minRay, maxRay).Last();
            hubMeasured = 2.0 * hRight;
            Match(hubMeasured.Value, spec.HubDiameterMm, "轮毂外径", 0.02);
        }

        var keywayMeasured = MeasureKeyway(imported, spec);
        double? boreChamferMeasured = null;
        if (spec.BoreChamferMm >= 0.4)
        {
            var zProbe = 0.05;
            var entryR = Intersections(imported, 0, 0, zProbe, 1, 0, 0, minRay, maxRay).First();
            var entryL = Intersections(imported, 0, 0, zProbe, -1, 0, 0, minRay, maxRay).First();
            boreChamferMeasured = ((entryR + entryL) - spec.BoreDiameterMm) / 2.0 + zProbe;
            Match(boreChamferMeasured.Value, spec.BoreChamferMm, "轴孔倒角 C", 0.03);
        }

        var standards = keyway
            ? new[] { spec.Profile.PulleyStandard, "GB/T 6403.4-2008", "GB/T 1095-2003" }
            : new[] { spec.Profile.PulleyStandard, "GB/T 6403.4-2008" };

        return new
        {
            designation = spec.ProductName,
            family = spec.Profile.FamilyLabel,
            standards,
            section = spec.Profile.Designation,
            teeth = spec.Teeth,
            pitch_mm = spec.Profile.PitchMm,
            pitch_diameter_mm = spec.PitchDiameterMm,
            outer_diameter_mm = spec.OuterDiameterMm,
            root_diameter_mm = spec.RootDiameterMm,
            groove_depth_mm = spec.Profile.PulleyGrooveDepthMm,
            belt_width_mm = spec.BeltWidthMm,
            tooth_face_width_mm = spec.ToothFaceWidthMm,
            flange = spec.FlangeMode,
            flange_diameter_mm = spec.FlangeDiameterMm > 0 ? spec.FlangeDiameterMm : (double?)null,
            flange_thickness_mm = spec.FlangeThicknessMm > 0 ? spec.FlangeThicknessMm : (double?)null,
            rim_width_mm = spec.RimWidthMm,
            structure = spec.Structure,
            feature_count = spec.FeatureCount,
            hub_type = spec.HubType,
            hub_diameter_mm = spec.HubDiameterMm,
            overall_length_mm = spec.OverallLengthMm,
            bore_mm = spec.BoreDiameterMm,
            bore_chamfer_mm = spec.BoreChamferMm,
            keyway = spec.Keyway is { } k ? new { width_mm = k.WidthMm, hub_depth_mm = k.HubDepthMm } : null,
            readback = new
            {
                outer_diameter_mm = Round(outerMeasured),
                root_diameter_mm = Round(rootMeasured),
                tooth_face_width_mm = Round(toothFaceMeasured),
                rim_width_mm = Round(rimWidthMeasured),
                flange_diameter_mm = flangeMeasured is { } fm ? Round(fm) : (double?)null,
                bore_mm = Round(boreMeasured),
                bore_chamfer_mm = boreChamferMeasured is { } bc ? Round(bc) : (double?)null,
                hub_diameter_mm = hubMeasured is { } hm ? Round(hm) : (double?)null,
                overall_length_mm = Round(top - bottom),
                keyway = keywayMeasured,
                volume_mm3 = Round(volume),
                solid_count = 1,
            },
        };
    }

    private static object? MeasureKeyway(Shape shape, TimingPulleySpec spec)
    {
        if (spec.Keyway is not { } keyway)
            return null;

        var midZ = spec.OverallLengthMm / 2.0;
        var topCrossing = Intersections(shape, 0, 0, midZ, 0, 1, 0, 0.1, spec.BoreDiameterMm / 2.0 + keyway.HubDepthMm + 1.0).First();
        var actualHubDepth = topCrossing - spec.BoreDiameterMm / 2.0;
        Match(actualHubDepth, keyway.HubDepthMm, "键槽深度 t2", 0.015);

        var probeY = spec.BoreDiameterMm / 2.0 + keyway.HubDepthMm / 2.0;
        var rightWall = Intersections(shape, 0, probeY, midZ, 1, 0, 0, 0, keyway.WidthMm + 1.0).First();
        var leftWall = Intersections(shape, 0, probeY, midZ, -1, 0, 0, 0, keyway.WidthMm + 1.0).First();
        var actualWidth = rightWall + leftWall;
        Match(actualWidth, keyway.WidthMm, "键槽宽度 b", 0.015);

        return new { width_mm = Round(actualWidth), hub_depth_mm = Round(actualHubDepth) };
    }

    private static double Round(double value) => Math.Round(value, 5);
}
