using static Compago.TransmissionGear;
using static Compago.TransmissionLeadScrewStep;
using static Compago.TransmissionSprocket;

namespace Compago;

internal static class TransmissionGearStep
{
    internal static object WriteVerifiedStep(
        string gearType,
        double moduleMm,
        int teeth,
        double? widthMm,
        double? helixAngleDeg,
        string? hand,
        int? mateTeeth,
        double? outerDiameterMm,
        double? heightMm,
        double profileShift,
        string structure,
        string hubType,
        double? boreMm,
        bool keyway,
        string path)
    {
        var spec = Resolve(gearType, moduleMm, teeth, widthMm, helixAngleDeg, hand, mateTeeth,
            outerDiameterMm, heightMm, profileShift, structure, hubType, boreMm, keyway);
        using var geometry = new OcctGeometry();
        var shape = Build(geometry, spec);

        using var document = new StepDocument();
        Native.Check(Native.DefinePart(document, spec.ProductName, shape));
        Native.Check(Native.Write(document, path));

        using var tree = new StepTree(path);
        if (tree.ReadNodes() is not [{ IsAssembly: false } part] || part.Path != spec.ProductName)
            throw new InvalidOperationException("STEP 未保留单个齿轮产品及其型号。");

        using var imported = tree.ShapeAt(part.Index);
        var (volume, bottom, top) = imported.Measure();
        Match(bottom, 0, "起始端面");

        object readback = spec.GearType switch
        {
            "rack" => VerifyRack(imported, spec, volume, bottom, top),
            "internal" => VerifyInternal(imported, spec, volume, bottom, top),
            "bevel" => VerifyBevel(imported, spec, volume, bottom, top),
            _ => VerifyExternalCylindrical(imported, spec, volume, bottom, top),
        };

        var standards = BuildStandardsList(spec);
        return new
        {
            designation = spec.ProductName,
            type = spec.GearType,
            family = spec.FamilyLabel,
            standards,
            module_mm = spec.NormalModuleMm,
            transverse_module_mm = spec.TransverseModuleMm,
            teeth = spec.Teeth,
            mate_teeth = spec.MateTeeth,
            pressure_angle_deg = spec.NormalPressureAngleDeg,
            transverse_pressure_angle_deg = spec.TransversePressureAngleDeg,
            helix_angle_deg = spec.HelixAngleDeg > 0 ? spec.HelixAngleDeg : (double?)null,
            hand = spec.Hand,
            profile_shift = Math.Abs(spec.ProfileShift) > 1e-6 ? spec.ProfileShift : (double?)null,
            pitch_diameter_mm = spec.PitchDiameterMm > 0 ? spec.PitchDiameterMm : (double?)null,
            base_diameter_mm = spec.BaseDiameterMm > 0 ? spec.BaseDiameterMm : (double?)null,
            tip_diameter_mm = spec.TipDiameterMm > 0 ? spec.TipDiameterMm : (double?)null,
            root_diameter_mm = spec.RootDiameterMm > 0 ? spec.RootDiameterMm : (double?)null,
            outer_diameter_mm = spec.OuterDiameterMm > 0 ? spec.OuterDiameterMm : (double?)null,
            pitch_cone_angle_deg = spec.PitchConeAngleDeg,
            face_cone_angle_deg = spec.FaceConeAngleDeg,
            root_cone_angle_deg = spec.RootConeAngleDeg,
            outer_cone_distance_mm = spec.OuterConeDistanceMm,
            face_width_mm = spec.FaceWidthMm,
            overall_length_mm = spec.OverallLengthMm,
            total_height_mm = spec.TotalHeightMm > 0 ? spec.TotalHeightMm : (double?)null,
            pitch_length_mm = spec.PitchLengthMm > 0 ? spec.PitchLengthMm : (double?)null,
            structure = spec.Structure,
            hub_type = spec.HubType,
            hub_diameter_mm = spec.HubType is "b" or "c" ? spec.HubDiameterMm : (double?)null,
            bore_mm = spec.BoreDiameterMm,
            keyway = spec.Keyway is { } k ? new { width_mm = k.WidthMm, hub_depth_mm = k.HubDepthMm } : null,
            readback,
        };
    }

    private static string[] BuildStandardsList(GearSpec spec)
    {
        var list = new List<string>();
        if (spec.GearType == "bevel")
        {
            list.Add("GB/T 12368-1990");
            list.Add("GB/T 12369-1990");
        }
        else
        {
            list.Add("GB/T 1356-2001");
            list.Add("GB/T 1357-2008");
        }
        if (spec.GearType != "rack")
            list.Add("GB/T 6403.4-2008");
        if (spec.Keyway is not null)
            list.Add("GB/T 1095-2003");
        return list.ToArray();
    }

    private static object VerifyExternalCylindrical(Shape imported, GearSpec spec, double volume, double bottom, double top)
    {
        Match(top - bottom, spec.OverallLengthMm, "总长");

        var boreDia = spec.BoreDiameterMm!.Value;
        var boreProbeZ = spec.OverallLengthMm / 2.0;
        var maxRay = spec.TipDiameterMm / 2.0 + 2.0;
        var minRay = Math.Max(0.1, boreDia / 2.0 - 0.5);

        var boreRight = Intersections(imported, 0, 0, boreProbeZ, 1, 0, 0, minRay, maxRay).First();
        var boreLeft = Intersections(imported, 0, 0, boreProbeZ, -1, 0, 0, minRay, maxRay).First();
        var boreMeasured = boreRight + boreLeft;
        Match(boreMeasured, boreDia, "轴孔直径", 0.015);

        var localToothZ = spec.GearType == "herringbone"
            ? (spec.FaceWidthMm - spec.GrooveWidthMm!.Value) / 4.0
            : spec.FaceWidthMm / 2.0;
        var probeToothZ = spec.ToothStartZMm + localToothZ;

        double phaseOffset = 0.0;
        if (spec.GearType is "helical" or "herringbone")
        {
            var lead = Math.PI * spec.PitchDiameterMm / Math.Tan(spec.HelixAngleDeg * Math.PI / 180.0);
            var signedLead = spec.Hand == "left" ? -lead : lead;
            phaseOffset = Math.Tau * localToothZ / signedLead;
        }

        var tipAngle = Math.PI / spec.Teeth + phaseOffset;
        var rootAngle = phaseOffset;

        var tipRMeasured = Intersections(imported, 0, 0, probeToothZ,
            Math.Cos(tipAngle), Math.Sin(tipAngle), 0, minRay, maxRay).Last();
        var tipMeasured = 2.0 * tipRMeasured;
        Match(tipMeasured, spec.TipDiameterMm, "齿顶圆直径 da", 0.03);

        var rootRMeasured = Intersections(imported, 0, 0, probeToothZ,
            Math.Cos(rootAngle), Math.Sin(rootAngle), 0, minRay, maxRay).Last();
        var rootMeasured = 2.0 * rootRMeasured;
        Match(rootMeasured, spec.RootDiameterMm, "齿根圆直径 df", 0.03);

        // 沿轴向测齿宽与轮缘起点
        var probeMidToothR = (spec.RootDiameterMm + spec.TipDiameterMm) / 4.0;
        var rimR = Math.Max(spec.RimInnerDiameterMm / 2.0 + 0.2, spec.RootDiameterMm / 2.0 - (spec.GrooveDepthMm ?? 0) - 0.3);
        var rimCrossings = Intersections(imported, rimR, 0, 0, 0, 0, 1, -1.0, spec.OverallLengthMm + 1.0);
        if (rimCrossings.Length < 2)
            throw new InvalidOperationException($"STEP 齿轮轮缘轴向检测失败：交叉点数 {rimCrossings.Length}。");
        Match(rimCrossings.First(), spec.RimStartZMm, "轮缘起始 Z", 0.02);
        var faceWidthMeasured = rimCrossings.Last() - rimCrossings.First();
        Match(faceWidthMeasured, spec.FaceWidthMm, "齿宽 b", 0.02);

        // 校核斜齿轮/人字齿轮端面与中面存在预期螺旋相位
        if (spec.GearType == "helical")
        {
            var lead = Math.PI * spec.PitchDiameterMm / Math.Tan(spec.HelixAngleDeg * Math.PI / 180.0);
            var signedLead = spec.Hand == "left" ? -lead : lead;
            var endLocalZ = spec.FaceWidthMm - Math.Max(0.6, spec.ToothEndChamferMm + 0.3);
            var endAngle = Math.PI / spec.Teeth + Math.Tau * endLocalZ / signedLead;
            var endTipR = Intersections(imported, 0, 0, spec.ToothStartZMm + endLocalZ,
                Math.Cos(endAngle), Math.Sin(endAngle), 0, minRay, maxRay).Last();
            Match(2.0 * endTipR, spec.TipDiameterMm, "斜齿末端齿顶圆验证", 0.04);
        }

        double? hubMeasured = null;
        if (spec.HubType is "b" or "c")
        {
            var hubZ = spec.HubType == "b"
                ? (spec.RimStartZMm + spec.FaceWidthMm + spec.OverallLengthMm) / 2.0
                : spec.RimStartZMm / 2.0;
            var hRight = Intersections(imported, 0, 0, hubZ, 1, 0, 0, minRay, maxRay).Last();
            hubMeasured = 2.0 * hRight;
            Match(hubMeasured.Value, spec.HubDiameterMm, "轮毂外径", 0.02);
        }

        var keywayMeasured = MeasureKeyway(imported, boreDia, spec.OverallLengthMm, spec.Keyway);
        return new
        {
            tip_diameter_mm = Round(tipMeasured),
            root_diameter_mm = Round(rootMeasured),
            face_width_mm = Round(faceWidthMeasured),
            hub_diameter_mm = hubMeasured is { } hd ? Round(hd) : (double?)null,
            bore_mm = Round(boreMeasured),
            overall_length_mm = Round(top - bottom),
            keyway = keywayMeasured,
            volume_mm3 = Round(volume),
            solid_count = 1,
        };
    }

    private static object VerifyInternal(Shape imported, GearSpec spec, double volume, double bottom, double top)
    {
        Match(top - bottom, spec.FaceWidthMm, "内齿圈宽度 b");
        var maxRay = spec.OuterDiameterMm / 2.0 + 2.0;
        var minRay = Math.Max(0.5, spec.TipDiameterMm / 2.0 - 2.0);
        var midZ = spec.FaceWidthMm / 2.0;

        var tipAngle = Math.PI / spec.Teeth;
        var tipRay = Intersections(imported, 0, 0, midZ, Math.Cos(tipAngle), Math.Sin(tipAngle), 0, minRay, maxRay);
        var tipMeasured = 2.0 * tipRay.First();
        Match(tipMeasured, spec.TipDiameterMm, "内齿顶圆直径 da", 0.03);

        var rootRay = Intersections(imported, 0, 0, midZ, 1, 0, 0, minRay, maxRay);
        var rootMeasured = 2.0 * rootRay.First();
        Match(rootMeasured, spec.RootDiameterMm, "内齿根圆直径 df", 0.03);

        var outerMeasured = 2.0 * rootRay.Last();
        Match(outerMeasured, spec.OuterDiameterMm, "外径 D", 0.02);

        return new
        {
            tip_diameter_mm = Round(tipMeasured),
            root_diameter_mm = Round(rootMeasured),
            outer_diameter_mm = Round(outerMeasured),
            face_width_mm = Round(top - bottom),
            volume_mm3 = Round(volume),
            solid_count = 1,
        };
    }

    private static object VerifyBevel(Shape imported, GearSpec spec, double volume, double bottom, double top)
    {
        Match(top - bottom, spec.OverallLengthMm, "锥齿轮总长", 0.04);

        var boreDia = spec.BoreDiameterMm!.Value;
        var boreProbeZ = spec.OverallLengthMm / 2.0;
        var maxRay = spec.TipDiameterMm / 2.0 + 2.0;
        var minRay = Math.Max(0.1, boreDia / 2.0 - 0.5);

        var boreRight = Intersections(imported, 0, 0, boreProbeZ, 1, 0, 0, minRay, maxRay).First();
        var boreLeft = Intersections(imported, 0, 0, boreProbeZ, -1, 0, 0, minRay, maxRay).First();
        var boreMeasured = boreRight + boreLeft;
        Match(boreMeasured, boreDia, "轴孔直径", 0.015);

        Native.Check(Native.BoundsXY(imported, out var bx, out var by));
        if (bx > spec.TipDiameterMm + 0.08 || bx < spec.RootDiameterMm * 0.9)
            throw new InvalidOperationException($"STEP 直齿锥齿轮 X 外包 {bx:0.###} mm 超出大端预期范围。");
        if (by > spec.TipDiameterMm + 0.08 || by < spec.RootDiameterMm * 0.9)
            throw new InvalidOperationException($"STEP 直齿锥齿轮 Y 外包 {by:0.###} mm 超出大端预期范围。");

        // 在大端齿背附近核对精确大端齿顶圆与齿槽
        var deltaRad = spec.PitchConeAngleDeg!.Value * Math.PI / 180.0;
        var faceRad = spec.FaceConeAngleDeg!.Value * Math.PI / 180.0;
        var outerCone = spec.OuterConeDistanceMm!.Value;
        var innerCone = outerCone - spec.FaceWidthMm;
        var outerPitchZ = spec.RimStartZMm + AddendumFactor * spec.NormalModuleMm * Math.Sin(deltaRad);
        var apexZ = outerPitchZ + (spec.PitchDiameterMm / 2.0) / Math.Tan(deltaRad);
        var innerTipR = innerCone * Math.Sin(faceRad);
        var innerTipZ = apexZ - innerCone * Math.Cos(faceRad);
        var outerTipR = spec.TipDiameterMm / 2.0;
        var probeTipZ = spec.RimStartZMm + 0.05;
        var expectedProbeTipDia = 2.0 * (outerTipR + (innerTipR - outerTipR) * (probeTipZ - spec.RimStartZMm) / (innerTipZ - spec.RimStartZMm));

        var tipAngle = Math.PI / spec.Teeth;
        var probeToothR = Intersections(imported, 0, 0, probeTipZ,
            Math.Cos(tipAngle), Math.Sin(tipAngle), 0, minRay, maxRay).Last();
        Match(2.0 * probeToothR, expectedProbeTipDia, "大端顶锥直径", 0.06);
        var extrapolatedOuterTipDia = 2.0 * (probeToothR - (innerTipR - outerTipR) * (probeTipZ - spec.RimStartZMm) / (innerTipZ - spec.RimStartZMm));

        var outerToothR = Intersections(imported, 0, 0, outerPitchZ,
            Math.Cos(tipAngle), Math.Sin(tipAngle), 0, minRay, maxRay).Last();
        var outerSpaceR = Intersections(imported, 0, 0, outerPitchZ, 1, 0, 0, minRay, maxRay).Last();
        if (outerToothR <= outerSpaceR + 0.4 * spec.NormalModuleMm)
            throw new InvalidOperationException("STEP 直齿锥齿轮大端未检测到明显的齿顶与齿槽高度差。");

        double? hubMeasured = null;
        if (spec.HubType == "b")
        {
            var hubZ = spec.RimStartZMm / 2.0;
            var hRight = Intersections(imported, 0, 0, hubZ, 1, 0, 0, minRay, maxRay).Last();
            hubMeasured = 2.0 * hRight;
            Match(hubMeasured.Value, spec.HubDiameterMm, "后轮毂外径", 0.02);
        }

        var keywayMeasured = MeasureKeyway(imported, boreDia, spec.OverallLengthMm, spec.Keyway);
        return new
        {
            outer_tip_diameter_mm = Round(extrapolatedOuterTipDia),
            bounds_x_mm = Round(bx),
            bounds_y_mm = Round(by),
            outer_pitch_tooth_diameter_mm = Round(2.0 * outerToothR),
            outer_pitch_space_diameter_mm = Round(2.0 * outerSpaceR),
            hub_diameter_mm = hubMeasured is { } hd ? Round(hd) : (double?)null,
            bore_mm = Round(boreMeasured),
            overall_length_mm = Round(top - bottom),
            keyway = keywayMeasured,
            volume_mm3 = Round(volume),
            solid_count = 1,
        };
    }

    private static object VerifyRack(Shape imported, GearSpec spec, double volume, double bottom, double top)
    {
        Match(top - bottom, spec.TotalHeightMm, "齿条总高 H", 0.02);
        Native.Check(Native.BoundsXY(imported, out var lengthX, out var widthY));
        Match(lengthX, spec.OverallLengthMm, "齿条总长 L", 0.02);
        Match(widthY, spec.FaceWidthMm, "齿条齿宽 b", 0.02);

        var pitch = Math.PI * spec.NormalModuleMm;
        var expectedToothDepth = (2.0 * AddendumFactor + CylindricalClearanceFactor) * spec.NormalModuleMm;
        for (var k = 0; k < spec.Teeth; k++)
        {
            var toothX = (k + 0.5) * pitch;
            var tipCrossings = Intersections(imported, toothX, 0, 0, 0, 0, 1, -1.0, spec.TotalHeightMm + 1.0);
            if (tipCrossings.Length != 2)
                throw new InvalidOperationException($"STEP 齿条第 {k} 齿顶测量异常。");
            Match(tipCrossings[1], spec.TotalHeightMm, $"齿条第 {k} 齿顶高", 0.02);

            if (k > 0)
            {
                var spaceX = k * pitch;
                var rootCrossings = Intersections(imported, spaceX, 0, 0, 0, 0, 1, -1.0, spec.TotalHeightMm + 1.0);
                if (rootCrossings.Length != 2)
                    throw new InvalidOperationException($"STEP 齿条第 {k} 齿槽测量异常。");
                Match(spec.TotalHeightMm - rootCrossings[1], expectedToothDepth, $"齿条第 {k} 全齿高", 0.02);
            }
        }

        return new
        {
            overall_length_mm = Round(lengthX),
            face_width_mm = Round(widthY),
            total_height_mm = Round(top - bottom),
            tooth_depth_mm = Round(expectedToothDepth),
            volume_mm3 = Round(volume),
            solid_count = 1,
        };
    }

    private static object? MeasureKeyway(Shape shape, double boreDia, double overallLength, KeywaySpec? keywaySpec)
    {
        if (keywaySpec is not { } keyway)
            return null;

        var midZ = overallLength / 2.0;
        var topCrossing = Intersections(shape, 0, 0, midZ, 0, 1, 0, 0.1, boreDia / 2.0 + keyway.HubDepthMm + 1.0).First();
        var actualHubDepth = topCrossing - boreDia / 2.0;
        Match(actualHubDepth, keyway.HubDepthMm, "键槽深度 t2", 0.02);

        var probeY = boreDia / 2.0 + keyway.HubDepthMm / 2.0;
        var rightWall = Intersections(shape, 0, probeY, midZ, 1, 0, 0, 0, keyway.WidthMm + 1.0).First();
        var leftWall = Intersections(shape, 0, probeY, midZ, -1, 0, 0, 0, keyway.WidthMm + 1.0).First();
        var actualWidth = rightWall + leftWall;
        Match(actualWidth, keyway.WidthMm, "键槽宽度 b", 0.02);

        return new { width_mm = Round(actualWidth), hub_depth_mm = Round(actualHubDepth) };
    }

    private static double Round(double value) => Math.Round(value, 5);
}
