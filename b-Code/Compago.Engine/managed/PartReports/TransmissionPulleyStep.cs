using static Compago.TransmissionLeadScrewStep;
using static Compago.TransmissionPulley;

namespace Compago;

internal static class TransmissionPulleyStep
{
    internal static object WriteVerifiedStep(string section, double diameterMm, int grooves, double? widthMm,
        string structure, string crowned, string hubType, double? boreMm, bool keyway, string path)
    {
        var spec = Resolve(section, diameterMm, grooves, widthMm, structure, crowned, hubType, boreMm, keyway);
        using var geometry = new OcctGeometry();
        var shape = Build(geometry, spec);

        using var document = new StepDocument();
        Native.Check(Native.DefinePart(document, spec.ProductName, shape));
        Native.Check(Native.Write(document, path));

        using var tree = new StepTree(path);
        if (tree.ReadNodes() is not [{ IsAssembly: false } part] || part.Path != spec.ProductName)
            throw new InvalidOperationException("STEP 未保留单个带轮产品及其型号。");

        using var imported = tree.ShapeAt(part.Index);
        var (volume, bottom, top) = imported.Measure();
        Match(bottom, 0, "起始端面");
        Match(top - bottom, spec.OverallLengthMm, "总长");

        var boreProbeZ = spec.OverallLengthMm / 2.0;
        var maxRay = spec.OuterDiameterMm / 2.0 + 1.0;
        var minRay = Math.Max(0.1, spec.BoreDiameterMm / 2.0 - 0.5);

        // 沿 +X / -X 测轴孔内径（避开 +Y 方向的键槽）
        var boreRight = Intersections(imported, 0, 0, boreProbeZ, 1, 0, 0, minRay, maxRay).First();
        var boreLeft = Intersections(imported, 0, 0, boreProbeZ, -1, 0, 0, minRay, maxRay).First();
        var boreMeasured = boreRight + boreLeft;
        Match(boreMeasured, spec.BoreDiameterMm, "轴孔直径", 0.015);

        double outerZ;
        if (spec.Section.Kind == PulleyKind.Flat)
        {
            outerZ = spec.RimStartZMm + spec.RimWidthMm / 2.0;
        }
        else if (spec.Section.Kind == PulleyKind.PolyV)
        {
            outerZ = spec.RimStartZMm + (spec.RimChamferMm + (spec.Section.EdgeDistanceMm - spec.Section.PitchSpacingMm / 2.0)) / 2.0;
        }
        else
        {
            var beta = (spec.GrooveAngleDeg ?? 30.0) / 2.0 * Math.PI / 180.0;
            var wTop = spec.Section.Kind == PulleyKind.Round
                ? spec.Section.BelowDatumMm * Math.Cos(beta) + (spec.Section.AboveDatumMm + spec.Section.BelowDatumMm * Math.Sin(beta)) * Math.Tan(beta)
                : spec.Section.DatumWidthMm / 2.0 + spec.Section.AboveDatumMm * Math.Tan(beta);
            var t2 = spec.GrooveTopRadiusMm * Math.Tan(Math.PI / 4.0 - beta / 2.0);
            var landEnd = spec.RimStartZMm + spec.Section.EdgeDistanceMm - wTop - t2;
            outerZ = (spec.RimStartZMm + spec.RimChamferMm + landEnd) / 2.0;
        }

        var outerRight = Intersections(imported, 0, 0, outerZ, 1, 0, 0, minRay, maxRay).Last();
        var outerLeft = Intersections(imported, 0, 0, outerZ, -1, 0, 0, minRay, maxRay).Last();
        var outerMeasured = outerRight + outerLeft;
        Match(outerMeasured, spec.OuterDiameterMm, "外径", 0.02);

        double? rootMeasured = null;
        if (spec.Section.Kind != PulleyKind.Flat)
        {
            var sumRoot = 0.0;
            for (var i = 0; i < spec.Grooves; i++)
            {
                var grooveZ = spec.RimStartZMm + spec.Section.EdgeDistanceMm + i * spec.Section.PitchSpacingMm;
                var rRight = Intersections(imported, 0, 0, grooveZ, 1, 0, 0, minRay, maxRay).Last();
                var rLeft = Intersections(imported, 0, 0, grooveZ, -1, 0, 0, minRay, maxRay).Last();
                var dia = rRight + rLeft;
                Match(dia, spec.RootDiameterMm, $"第 {i + 1} 槽底径", 0.02);
                sumRoot += dia;
            }
            rootMeasured = sumRoot / spec.Grooves;
        }
        else if (spec.IsCrowned)
        {
            var edgeZ = spec.RimStartZMm + spec.RimChamferMm + 0.02;
            var eRight = Intersections(imported, 0, 0, edgeZ, 1, 0, 0, minRay, maxRay).Last();
            var eLeft = Intersections(imported, 0, 0, edgeZ, -1, 0, 0, minRay, maxRay).Last();
            rootMeasured = eRight + eLeft;
            Match(rootMeasured.Value, spec.RootDiameterMm, "平带轮边径", 0.05);
        }

        // 沿轮缘外侧轴向测轮宽
        var rimSpanZ = MeasureRimWidth(imported, spec);
        Match(rimSpanZ, spec.RimWidthMm, "轮缘宽度 B", 0.02);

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
            ? new[] { spec.Section.Standard, "GB/T 6403.4-2008", "GB/T 1095-2003" }
            : new[] { spec.Section.Standard, "GB/T 6403.4-2008" };

        return new
        {
            designation = spec.ProductName,
            family = spec.Section.FamilyLabel,
            standards,
            section = spec.Section.Designation,
            nominal_diameter_mm = spec.NominalDiameterMm,
            outer_diameter_mm = spec.OuterDiameterMm,
            root_diameter_mm = spec.RootDiameterMm,
            groove_angle_deg = spec.GrooveAngleDeg,
            groove_top_radius_mm = spec.GrooveTopRadiusMm > 0 ? spec.GrooveTopRadiusMm : (double?)null,
            groove_bottom_radius_mm = spec.GrooveBottomRadiusMm > 0 ? spec.GrooveBottomRadiusMm : (double?)null,
            rim_chamfer_mm = spec.RimChamferMm,
            web_fillet_mm = spec.WebFilletMm > 0 ? spec.WebFilletMm : (double?)null,
            crown_height_mm = spec.CrownHeightMm,
            grooves = spec.Grooves,
            rim_width_mm = spec.RimWidthMm,
            structure = spec.Structure,
            feature_count = spec.FeatureCount,
            feature_size_mm = spec.FeatureCount > 0 ? spec.FeatureSizeMm : (double?)null,
            hub_type = spec.HubType,
            hub_diameter_mm = spec.HubDiameterMm,
            hub_chamfer_mm = spec.HubChamferMm,
            overall_length_mm = spec.OverallLengthMm,
            bore_mm = spec.BoreDiameterMm,
            bore_chamfer_mm = spec.BoreChamferMm,
            keyway = spec.Keyway is { } k ? new { width_mm = k.WidthMm, hub_depth_mm = k.HubDepthMm } : null,
            readback = new
            {
                outer_diameter_mm = Round(outerMeasured),
                root_diameter_mm = rootMeasured is { } rm ? Round(rm) : (double?)null,
                rim_width_mm = Round(rimSpanZ),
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

    private static double MeasureRimWidth(Shape shape, PulleySpec spec)
    {
        double probeR;
        if (spec.Section.Kind == PulleyKind.Flat)
            probeR = Math.Max(spec.RimInnerDiameterMm / 2.0 + 0.5, spec.RootDiameterMm / 2.0 - spec.RimChamferMm - 0.5);
        else if (spec.Section.Kind == PulleyKind.PolyV)
            probeR = spec.RootDiameterMm / 2.0 - Math.Max(0.4, (spec.RootDiameterMm - spec.RimInnerDiameterMm) / 4.0);
        else
            probeR = Math.Max(spec.RimInnerDiameterMm / 2.0 + 0.5, spec.RootDiameterMm / 2.0 - 0.5);

        var crossings = Intersections(shape, probeR, 0, 0, 0, 0, 1, -1.0, spec.OverallLengthMm + 1.0);
        if (crossings.Length < 2)
            throw new InvalidOperationException($"STEP 轮缘轴向检测失败：交叉点数 {crossings.Length}。");
        var span = crossings.Last() - crossings.First();
        Match(crossings.First(), spec.RimStartZMm, "轮缘起始 Z", 0.02);
        return span;
    }

    private static object? MeasureKeyway(Shape shape, PulleySpec spec)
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
