using System.Globalization;
using static Compago.TransmissionChain;
using static Compago.TransmissionLeadScrewStep;
using static Compago.TransmissionTimingBelt;

namespace Compago;

internal static class TransmissionTimingBeltStep
{
    internal static object WriteVerifiedStep(string section, int? teeth, double? widthMm,
        string? path, string closedMode, string stepPath)
    {
        var spec = TransmissionTimingBelt.Resolve(section, teeth, widthMm, path, closedMode);
        var p = spec.Profile;
        var modeTag = spec.HasCustomPath ? (spec.Closed ? "closed-path" : "path") : (spec.Closed ? "loop" : "straight");
        var productName = FormattableString.Invariant(
            $"TimingBelt-{p.Designation}-{spec.Teeth}T-w{spec.WidthMm:0.##}-{modeTag}");

        using var geometry = new OcctGeometry();
        var shape = Build(geometry, spec);

        using var document = new StepDocument();
        Native.Check(Native.DefinePart(document, productName, shape));
        Native.Check(Native.Write(document, stepPath));

        using var tree = new StepTree(stepPath);
        if (tree.ReadNodes() is not [{ IsAssembly: false } part] || part.Path != productName)
            throw new InvalidOperationException("STEP 未保留单个同步带产品及其型号。");

        using var imported = tree.ShapeAt(part.Index);
        var (volume, bottom, top) = imported.Measure();
        Match(bottom, 0, "同步带底面 Z");
        var widthMeasured = top - bottom;
        Match(widthMeasured, spec.WidthMm, "同步带宽度 B", 0.02);

        var midZ = spec.WidthMm / 2.0;
        var a = p.PitchDiff2aMm / 2.0;
        double beltHeightMeasured;
        double backingMeasured;

        if (!spec.HasCustomPath && spec.Closed)
        {
            var rp = spec.PitchDiameterMm!.Value / 2.0;
            var rMin = Math.Max(0.2, rp - a - p.BeltToothHeightMm - 0.5);
            var rMax = rp - a + spec.BackingThicknessMm + 0.5;

            var toothSpan = Intersections(imported, 0, 0, midZ, 1, 0, 0, rMin, rMax);
            if (toothSpan.Length < 2)
                throw new InvalidOperationException("STEP 同步带环形齿高探测失败。");
            beltHeightMeasured = toothSpan[^1] - toothSpan[0];

            var phi = Math.PI / spec.Teeth;
            var landSpan = Intersections(imported, 0, 0, midZ, Math.Cos(phi), Math.Sin(phi), 0, rMin, rMax);
            if (landSpan.Length < 2)
                throw new InvalidOperationException("STEP 同步带环形带背探测失败。");
            backingMeasured = landSpan[^1] - landSpan[0];
        }
        else if (!spec.HasCustomPath && !spec.Closed)
        {
            var yMin = -a - p.BeltToothHeightMm - 1.0;
            var yMax = spec.BackingThicknessMm + 1.0;
            var spanLen = yMax - yMin;

            var toothCross = Intersections(imported, 0.5 * p.PitchMm, yMin, midZ, 0, 1, 0, 0.1, spanLen);
            if (toothCross.Length < 2)
                throw new InvalidOperationException("STEP 直线同步带齿高探测失败。");
            beltHeightMeasured = toothCross[^1] - toothCross[0];

            var landCross = Intersections(imported, 1.0 * p.PitchMm, yMin, midZ, 0, 1, 0, 0.1, spanLen);
            if (landCross.Length < 2)
                throw new InvalidOperationException("STEP 直线同步带背厚探测失败。");
            backingMeasured = landCross[^1] - landCross[0];
        }
        else
        {
            // 选择最长非近端曲线/直线段中段对应的带齿与齿间节距点，避开折线锐角转角区探针
            var bestSegIdx = 0;
            double bestSegLen = -1;
            for (var i = 0; i < spec.PathSegments.Count; i++)
            {
                if (spec.PathSegments[i].Length > bestSegLen)
                {
                    bestSegLen = spec.PathSegments[i].Length;
                    bestSegIdx = i;
                }
            }

            double sBefore = 0;
            for (var i = 0; i < bestSegIdx; i++)
                sBefore += spec.PathSegments[i].Length;
            var sMidSeg = sBefore + bestSegLen * 0.5;
            var effPitch = spec.Closed ? spec.ActualPathLengthMm / spec.Teeth : p.PitchMm;
            var toothIdx = Math.Clamp((int)Math.Round(sMidSeg / effPitch - 0.5), 0, spec.Teeth - 1);
            var sTooth = (toothIdx + 0.5) * effPitch;
            var sLand = Math.Min(toothIdx * effPitch, spec.ActualPathLengthMm);

            (double Nx, double Ny) NormalAtArc(double sPos)
            {
                double acc = 0;
                for (var i = 0; i < spec.PathSegments.Count; i++)
                {
                    var seg = spec.PathSegments[i];
                    if (acc + seg.Length >= sPos - 1e-9 || i == spec.PathSegments.Count - 1)
                    {
                        var t = seg.Length < 1e-12 ? 0.0 : Math.Clamp((sPos - acc) / seg.Length, 0.0, 1.0);
                        var (tx, ty) = seg switch
                        {
                            LineSeg l => ((l.B.X - l.A.X) / l.Length, (l.B.Y - l.A.Y) / l.Length),
                            ArcSeg arc => ((arc.SweepAngle >= 0 ? -1.0 : 1.0) * Math.Sin(arc.StartAngle + arc.SweepAngle * t),
                                (arc.SweepAngle >= 0 ? 1.0 : -1.0) * Math.Cos(arc.StartAngle + arc.SweepAngle * t)),
                            _ => (1.0, 0.0),
                        };
                        return spec.Closed ? (ty, -tx) : (-ty, tx);
                    }
                    acc += seg.Length;
                }
                return (0, 1);
            }

            var (nx, ny) = NormalAtArc(sTooth);
            var centerProbe = spec.ToothCenters[toothIdx];
            var backClear = p.BeltHeightMm + 0.8;
            var toothHits = Intersections(imported, centerProbe.X - backClear * nx, centerProbe.Y - backClear * ny, midZ,
                nx, ny, 0, 0.1, 2.0 * backClear + p.BeltHeightMm);
            if (toothHits.Length < 2)
                throw new InvalidOperationException("STEP 路径同步带齿总厚探测失败。");
            beltHeightMeasured = toothHits[1] - toothHits[0];

            var (lnx, lny) = NormalAtArc(sLand);
            var landPt = PointAtArcFraction(spec.PathSegments, spec.ActualPathLengthMm, sLand / spec.ActualPathLengthMm);
            var landHits = Intersections(imported, landPt.X - backClear * lnx, landPt.Y - backClear * lny, midZ,
                lnx, lny, 0, 0.1, 2.0 * backClear + p.BeltHeightMm);
            if (landHits.Length < 2)
                throw new InvalidOperationException("STEP 路径同步带背厚探测失败。");
            backingMeasured = landHits[1] - landHits[0];
        }

        Match(beltHeightMeasured, p.BeltHeightMm, "同步带总厚 hs", 0.04);
        Match(backingMeasured, spec.BackingThicknessMm, "带背厚度 hb", 0.04);

        var minX = spec.ToothCenters.Min(pt => pt.X);
        var maxX = spec.ToothCenters.Max(pt => pt.X);
        var minY = spec.ToothCenters.Min(pt => pt.Y);
        var maxY = spec.ToothCenters.Max(pt => pt.Y);

        return new
        {
            designation = productName,
            family = p.FamilyLabel,
            standards = new[] { p.BeltStandard },
            section = p.Designation,
            teeth = spec.Teeth,
            pitch_mm = p.PitchMm,
            width_mm = spec.WidthMm,
            belt_height_mm = p.BeltHeightMm,
            tooth_height_mm = p.BeltToothHeightMm,
            backing_thickness_mm = spec.BackingThicknessMm,
            closed = spec.Closed,
            has_custom_path = spec.HasCustomPath,
            pitch_length_mm = spec.PitchLengthMm,
            path_length_mm = spec.ActualPathLengthMm,
            pitch_diameter_mm = spec.PitchDiameterMm,
            max_pitch_error_mm = spec.MaxPitchErrorMm,
            path_bounds_mm = new
            {
                min_x = Math.Round(minX, 3),
                max_x = Math.Round(maxX, 3),
                min_y = Math.Round(minY, 3),
                max_y = Math.Round(maxY, 3),
            },
            readback = new
            {
                width_mm = Round(widthMeasured),
                belt_height_mm = Round(beltHeightMeasured),
                backing_thickness_mm = Round(backingMeasured),
                tooth_height_mm = Round(beltHeightMeasured - backingMeasured),
                pitch_length_mm = spec.PitchLengthMm,
                max_pitch_error_mm = spec.MaxPitchErrorMm,
                volume_mm3 = Round(volume),
                solid_count = 1,
            },
        };
    }

    private static double Round(double value) => Math.Round(value, 5);
}
