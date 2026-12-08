using System.Globalization;
using static Compago.TransmissionLeadScrewStep;
using static Compago.TransmissionSprocket;

namespace Compago;

internal static class TransmissionSprocketStep
{
    internal static object WriteVerifiedStep(string chain, int teeth, int strands, string hubType,
        double? boreMm, bool keyway, string path)
    {
        var spec = Resolve(chain, teeth, strands, hubType, boreMm, keyway);
        using var geometry = new OcctGeometry();
        var shape = Build(geometry, spec);

        using var document = new StepDocument();
        Native.Check(Native.DefinePart(document, spec.ProductName, shape));
        Native.Check(Native.Write(document, path));

        using var tree = new StepTree(path);
        if (tree.ReadNodes() is not [{ IsAssembly: false } part] || part.Path != spec.ProductName)
            throw new InvalidOperationException("STEP 未保留单个链轮产品及其型号。");

        using var imported = tree.ShapeAt(part.Index);
        var (volume, bottom, top) = imported.Measure();
        Match(bottom, 0, "起始端面");
        Match(top - bottom, spec.OverallLengthMm, "总长");

        var toothStartZ = spec.HubType == "c" ? (spec.OverallLengthMm - spec.OverallToothWidthMm) / 2.0 : 0.0;
        var firstToothMidZ = toothStartZ + spec.ToothWidthMm / 2.0;

        // 回读检验齿顶圆、齿槽底圆、中心轴孔及全齿数分布
        var (tipMeasured, seatingMeasured, boreMeasured) = MeasureTeethAndBore(imported, spec, firstToothMidZ);
        var strandsMeasured = MeasureStrands(imported, spec, toothStartZ);
        var keywayMeasured = MeasureKeyway(imported, spec);
        double? boreChamferMeasured = null;
        if (spec.BoreChamferMm >= 0.4)
        {
            var zProbe = 0.05;
            var minR = Math.Max(0.1, spec.BoreDiameterMm / 2.0 - 0.5);
            var maxR = spec.TipDiameterMm / 2.0 + 1.0;
            var entryR = Intersections(imported, 0, 0, zProbe, 1, 0, 0, minR, maxR).First();
            var entryL = Intersections(imported, 0, 0, zProbe, -1, 0, 0, minR, maxR).First();
            boreChamferMeasured = ((entryR + entryL) - spec.BoreDiameterMm) / 2.0 + zProbe;
            Match(boreChamferMeasured.Value, spec.BoreChamferMm, "轴孔倒角 C", 0.03);
        }
        double? hubDiameterMeasured = null;
        if (spec.HubType is "b" or "c")
        {
            var hubZ = spec.HubType == "b"
                ? (spec.OverallToothWidthMm + spec.OverallLengthMm) / 2.0
                : toothStartZ / 2.0;
            var hubCrossings = Intersections(imported, 0, 0, hubZ, 1, 0, 0, 0, spec.HubDiameterMm / 2.0 + 0.5);
            hubDiameterMeasured = 2.0 * hubCrossings.Last();
            Match(hubDiameterMeasured.Value, spec.HubDiameterMm, "轮毂外径", 0.01);
        }

        return new
        {
            designation = spec.ProductName,
            standards = keyway
                ? new[] { "GB/T 1243-2006", "ISO 606:2015", "GB/T 1095-2003", "GB/T 6403.4-2008" }
                : new[] { "GB/T 1243-2006", "ISO 606:2015", "GB/T 6403.4-2008" },
            chain = spec.Chain.Designation,
            series = spec.Chain.Series,
            pitch_mm = spec.Chain.PitchMm,
            roller_diameter_mm = spec.Chain.RollerDiameterMm,
            inner_width_mm = spec.Chain.InnerWidthMm,
            transverse_pitch_mm = spec.Strands > 1 ? spec.Chain.TransversePitchMm : (double?)null,
            teeth = spec.Teeth,
            strands = spec.Strands,
            hub_type = spec.HubType,
            pitch_diameter_mm = spec.PitchDiameterMm,
            root_diameter_mm = spec.RootDiameterMm,
            seating_diameter_mm = spec.SeatingDiameterMm,
            tip_diameter_mm = spec.TipDiameterMm,
            tooth_width_mm = spec.ToothWidthMm,
            overall_tooth_width_mm = spec.OverallToothWidthMm,
            hub_diameter_mm = spec.HubType is "b" or "c" ? spec.HubDiameterMm : (double?)null,
            overall_length_mm = spec.OverallLengthMm,
            bore_mm = spec.BoreDiameterMm,
            bore_chamfer_mm = spec.BoreChamferMm,
            hub_chamfer_mm = spec.HubType is "b" or "c" ? spec.HubChamferMm : (double?)null,
            keyway = spec.Keyway is { } k ? new { width_mm = k.WidthMm, hub_depth_mm = k.HubDepthMm } : null,
            readback = new
            {
                tip_diameter_mm = Round(tipMeasured),
                seating_diameter_mm = Round(seatingMeasured),
                bore_mm = Round(boreMeasured),
                bore_chamfer_mm = boreChamferMeasured is { } bc ? Round(bc) : (double?)null,
                hub_diameter_mm = hubDiameterMeasured is { } hd ? Round(hd) : (double?)null,
                overall_length_mm = Round(top - bottom),
                strands = strandsMeasured,
                keyway = keywayMeasured,
                volume_mm3 = Round(volume),
                solid_count = 1,
            },
        };
    }

    private static (double TipDiameter, double SeatingDiameter, double BoreDiameter)
        MeasureTeethAndBore(Shape shape, SprocketSpec spec, double z)
    {
        var maxRay = spec.TipDiameterMm / 2.0 + 1.0;
        var minRay = Math.Max(0.1, spec.BoreDiameterMm / 2.0 - 0.5);

        // 沿 +X / -X 测轴孔内径（避开 +Y 方向的键槽）
        var boreRight = Intersections(shape, 0, 0, z, 1, 0, 0, minRay, maxRay).First();
        var boreLeft = Intersections(shape, 0, 0, z, -1, 0, 0, minRay, maxRay).First();
        var boreDiameter = boreRight + boreLeft;
        Match(boreDiameter, spec.BoreDiameterMm, "轴孔直径", 0.01);

        var step = Math.Tau / spec.Teeth;
        double sumSeating = 0;
        double sumTip = 0;
        for (var k = 0; k < spec.Teeth; k++)
        {
            var gapAngle = k * step;
            var gapOuter = Intersections(shape, 0, 0, z, Math.Cos(gapAngle), Math.Sin(gapAngle), 0, minRay, maxRay).Last();
            Match(2.0 * gapOuter, spec.SeatingDiameterMm, $"第 {k} 齿槽底径", 0.015);
            sumSeating += 2.0 * gapOuter;

            var tipAngle = (k + 0.5) * step;
            var tipOuter = Intersections(shape, 0, 0, z, Math.Cos(tipAngle), Math.Sin(tipAngle), 0, minRay, maxRay).Last();
            Match(2.0 * tipOuter, spec.TipDiameterMm, $"第 {k} 齿顶径", 0.02);
            sumTip += 2.0 * tipOuter;
        }

        return (sumTip / spec.Teeth, sumSeating / spec.Teeth, boreDiameter);
    }

    private static object[] MeasureStrands(Shape shape, SprocketSpec spec, double toothStartZ)
    {
        var tipRadius = spec.TipDiameterMm / 2.0;
        var chamferRadial = Math.Sqrt(Math.Max(0, 2 * spec.ChamferRadiusMm * spec.ChamferWidthMm - spec.ChamferWidthMm * spec.ChamferWidthMm));
        var chamferStart = tipRadius - chamferRadial;
        var flatRadius = (spec.MaxShroudDiameterMm / 2.0 + chamferStart) / 2.0;
        var tipAngle = Math.PI / spec.Teeth;
        var crossings = Intersections(shape, flatRadius * Math.Cos(tipAngle), flatRadius * Math.Sin(tipAngle), 0,
            0, 0, 1, -1.0, spec.OverallLengthMm + 1.0);
        if (crossings.Length != 2 * spec.Strands)
            throw new InvalidOperationException($"STEP 链轮排数应为 {spec.Strands}，轴向回读交点数 {crossings.Length}。");

        var result = new object[spec.Strands];
        for (var s = 0; s < spec.Strands; s++)
        {
            var start = crossings[2 * s];
            var end = crossings[2 * s + 1];
            var expectedStart = toothStartZ + s * spec.Chain.TransversePitchMm;
            Match(start, expectedStart, $"第 {s + 1} 排起始 Z", 0.01);
            Match(end - start, spec.ToothWidthMm, $"第 {s + 1} 排齿宽", 0.01);
            result[s] = new { strand = s + 1, z_from_mm = Round(start), z_to_mm = Round(end), width_mm = Round(end - start) };
        }

        return result;
    }

    private static object? MeasureKeyway(Shape shape, SprocketSpec spec)
    {
        if (spec.Keyway is not { } keyway)
            return null;

        var midZ = spec.OverallLengthMm / 2.0;
        var topCrossing = Intersections(shape, 0, 0, midZ, 0, 1, 0, 0.1, spec.BoreDiameterMm / 2.0 + keyway.HubDepthMm + 1.0).First();
        var actualHubDepth = topCrossing - spec.BoreDiameterMm / 2.0;
        Match(actualHubDepth, keyway.HubDepthMm, "键槽深度 t2", 0.01);

        var probeY = spec.BoreDiameterMm / 2.0 + keyway.HubDepthMm / 2.0;
        var rightWall = Intersections(shape, 0, probeY, midZ, 1, 0, 0, 0, keyway.WidthMm + 1.0).First();
        var leftWall = Intersections(shape, 0, probeY, midZ, -1, 0, 0, 0, keyway.WidthMm + 1.0).First();
        var actualWidth = rightWall + leftWall;
        Match(actualWidth, keyway.WidthMm, "键槽宽度 b", 0.01);

        return new { width_mm = Round(actualWidth), hub_depth_mm = Round(actualHubDepth) };
    }

    private static double Round(double value) => Math.Round(value, 5);
}
