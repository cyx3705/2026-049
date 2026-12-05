using System.Globalization;
using static Compago.TransmissionLeadScrew;

namespace Compago;

internal static class TransmissionLeadScrewStep
{
    internal static object WriteVerifiedStep(double diameter, double pitch, double length, int starts, string hand,
        string path, string endStyle = DefaultEndStyle)
    {
        var section = Resolve(diameter, pitch, length, starts, hand, endStyle);
        var designation = section.Designation(starts, hand);
        var mounted = endStyle == Mounted;
        var threadStart = mounted ? FixedEndLengthMm : 0;
        var threadEnd = mounted ? length - FloatingEndLengthMm : length;
        var threadLength = threadEnd - threadStart;
        using var geometry = new OcctGeometry();
        var shape = mounted
            ? BuildMounted(geometry, majorDiameterMm: section.Diameter, pitchDiameterMm: section.PitchDiameter,
                rootDiameterMm: section.RootDiameter, pitchMm: section.Pitch, lengthMm: length, starts, leftHand: hand == "left",
                couplingDiameterMm: CouplingDiameterMm, couplingLengthMm: CouplingLengthMm, journalDiameterMm: JournalDiameterMm,
                fixedJournalLengthMm: FixedJournalLengthMm, floatingJournalLengthMm: FloatingJournalLengthMm,
                shoulderDiameterMm: ShoulderDiameterMm, shoulderLengthMm: ShoulderLengthMm, threadClearanceLengthMm: ThreadClearanceLengthMm)
            : Build(geometry, majorDiameterMm: section.Diameter, pitchDiameterMm: section.PitchDiameter,
                rootDiameterMm: section.RootDiameter, pitchMm: section.Pitch, lengthMm: length, starts, leftHand: hand == "left");
        var product = "LeadScrew-" + designation + (mounted ? "-Mounted" : "");
        using var document = new StepDocument();
        Native.Check(Native.DefinePart(document, product, shape));
        Native.Check(Native.Write(document, path));

        using var tree = new StepTree(path);
        if (tree.ReadNodes() is not [{ IsAssembly: false } part] || part.Path != product)
            throw new InvalidOperationException("STEP 未保留单个丝杆产品及其型号。");
        using var imported = tree.ShapeAt(part.Index);
        var (volume, bottom, top) = imported.Measure();
        Match(bottom, 0, "起始端面");
        Match(top - bottom, length, "总长");
        var readback = MeasureThread(imported, section, threadStart, threadLength, starts, hand);
        var endDiameter = section.RootDiameter - 2 * EndRadialClearanceMm;
        var endDepth = (section.Diameter - endDiameter) / 2;
        var endChamfers = MeasureEndChamfers(imported, section, threadStart, threadEnd, starts, hand, readback.Diameter);
        var mountedEnds = mounted ? MeasureMountedEnds(imported, length) : null;
        return new
        {
            designation,
            standards = new[] { "GB/T 5796.1/.2/.3-2022", "ISO 2901:2016", "ISO 2902:2016", "ISO 2904:2020", EndStandard },
            diameter_mm = diameter, pitch_diameter_mm = section.PitchDiameter, root_diameter_mm = section.RootDiameter,
            pitch_mm = pitch, lead_mm = pitch * starts, length_mm = length, starts, hand, end_style = endStyle,
            thread_span_z_mm = new[] { Round(threadStart), Round(threadEnd) },
            thread_span_mm = Round(threadLength), full_thread_span_mm = Round(threadLength - 2 * endDepth),
            thread_angle_deg = ThreadAngleDeg, axis = "+Z", end_faces_z_mm = new[] { 0, length },
            end_chamfer = new { angle_deg = EndChamferAngleDeg, depth_mm = Round(endDepth), end_diameter_mm = Round(endDiameter) },
            readback = new
            {
                diameter_mm = Round(readback.Diameter), pitch_diameter_mm = Round(readback.PitchDiameter),
                root_diameter_mm = Round(readback.RootDiameter),
                pitch_mm = Round(readback.Pitch), lead_mm = Round(readback.Lead), length_mm = Round(top - bottom),
                starts = readback.Starts, hand = readback.Hand, thread_angle_deg = Round(readback.Angle),
                end_chamfers = endChamfers,
                mounted_ends = mountedEnds,
                volume_mm3 = Round(volume), solid_count = 1,
            },
        };
    }

    private static (double Diameter, double PitchDiameter, double RootDiameter, double Pitch, double Lead,
        int Starts, string Hand, double Angle)
        MeasureThread(Shape shape, ThreadSection section, double threadStart, double length, int expectedStarts, string expectedHand)
    {
        var pitchRadius = section.PitchDiameter / 2;
        var handSign = expectedHand == "right" ? 1 : -1;
        var middleZ = threadStart + length / 2;
        // Offset the gauge by a quarter pitch so even a two-pitch part exposes three crossings.
        var referenceZ = length / 2 - handSign * section.Pitch / 4;
        var referenceAngle = Math.IEEERemainder(handSign * referenceZ * Math.Tau / (section.Pitch * expectedStarts), Math.Tau);
        double[] AxialCrossings(double radius, double angle)
        {
            // Keep each line within the axial region where the chamfers have not reached its radius.
            var fromEnd = radius - section.RootDiameter / 2 + EndRadialClearanceMm + 0.0001;
            var gaugeHalfLength = Math.Min(length / 2 - fromEnd, section.Pitch * 1.65);
            return Intersections(shape, radius * Math.Cos(angle), radius * Math.Sin(angle), middleZ,
                0, 0, 1, -gaugeHalfLength, gaugeHalfLength);
        }
        (double Start, double End) FindGap(double[] crossings, double radius, double angle)
        {
            for (var i = 1; i < crossings.Length; i++)
            {
                var middle = middleZ + (crossings[i - 1] + crossings[i]) / 2;
                if (Native.Check(Native.Contains(shape, radius * Math.Cos(angle), radius * Math.Sin(angle), middle)) == 0)
                    return (crossings[i - 1], crossings[i]);
            }
            throw new InvalidOperationException("STEP 轴向剖线没有读到完整的螺纹槽。");
        }

        var crossings = AxialCrossings(pitchRadius, referenceAngle);
        if (crossings.Length < 3)
            throw new InvalidOperationException("STEP 轴向剖线没有读到重复牙型。");
        var pitch = crossings.Skip(2).Zip(crossings, (after, before) => after - before).Average();
        Match(pitch, section.Pitch, "螺距");
        var referenceGap = FindGap(crossings, pitchRadius, referenceAngle);

        // Rotate the gauge by a quarter of one start's angular spacing. The signed shift identifies the hand.
        var rotation = Math.Tau / (4 * expectedStarts);
        var rotatedGap = FindGap(AxialCrossings(pitchRadius, referenceAngle + rotation), pitchRadius, referenceAngle + rotation);
        var axialShift = Math.IEEERemainder(rotatedGap.Start - referenceGap.Start, pitch);
        var lead = Math.Abs(axialShift) * Math.Tau / rotation;
        var starts = (int)Math.Round(lead / pitch, MidpointRounding.AwayFromZero);
        var hand = axialShift > 0 ? "right" : "left";
        if (starts != expectedStarts || hand != expectedHand)
            throw new InvalidOperationException($"STEP 螺纹读得 {starts} 头、{hand}，与输入不符。");
        Match(lead, section.Pitch * expectedStarts, "导程", 0.015);

        double DiameterAt(double z) =>
            2 * Intersections(shape, 0, 0, z, Math.Cos(referenceAngle), Math.Sin(referenceAngle), 0,
                0, section.Diameter / 2 + 0.5).Single();
        var gapCenter = middleZ + (referenceGap.Start + referenceGap.End) / 2;
        var crestCenter = gapCenter + (gapCenter < middleZ ? pitch / 2 : -pitch / 2);
        var rootDiameter = DiameterAt(gapCenter);
        var diameter = DiameterAt(crestCenter);
        Match(rootDiameter, section.RootDiameter, "小径");
        Match(diameter, section.Diameter, "大径");

        var radialOffset = section.Pitch / 16;
        var lower = FindGap(AxialCrossings(pitchRadius - radialOffset, referenceAngle), pitchRadius - radialOffset, referenceAngle);
        var upper = FindGap(AxialCrossings(pitchRadius + radialOffset, referenceAngle), pitchRadius + radialOffset, referenceAngle);
        var flankSlope = ((upper.End - upper.Start) - (lower.End - lower.Start)) / (4 * radialOffset);
        var angle = 2 * Math.Atan(flankSlope) * 180 / Math.PI;
        if (Math.Abs(angle - ThreadAngleDeg) > 0.5)
            throw new InvalidOperationException($"STEP 牙型角应为 {ThreadAngleDeg}°，回读 {angle:F3}°。");
        var pitchDiameter = 2 * pitchRadius + (pitch / 2 - (referenceGap.End - referenceGap.Start)) / flankSlope;
        Match(pitchDiameter, section.PitchDiameter, "中径");
        return (diameter, pitchDiameter, rootDiameter, pitch, lead, starts, hand, angle);
    }

    private static object[] MeasureEndChamfers(Shape shape, ThreadSection section, double threadStart, double threadEnd,
        int starts, string hand, double measuredDiameter)
    {
        var nominalEndDiameter = section.RootDiameter - 2 * EndRadialClearanceMm;
        var nominalDepth = (section.Diameter - nominalEndDiameter) / 2;
        var firstOffset = nominalDepth / 3;
        var secondOffset = 2 * firstOffset;
        var rotationPerMm = (hand == "right" ? 1 : -1) * Math.Tau / (starts * section.Pitch);
        double RadiusAtCrest(double z)
        {
            var angle = Math.PI / starts + (z - threadStart) * rotationPerMm;
            return Intersections(shape, 0, 0, z, Math.Cos(angle), Math.Sin(angle), 0,
                0, section.Diameter / 2 + 0.5).Single();
        }

        object Measure(double endZ, double intoPart)
        {
            var firstRadius = RadiusAtCrest(endZ + intoPart * firstOffset);
            var secondRadius = RadiusAtCrest(endZ + intoPart * secondOffset);
            var slope = (secondRadius - firstRadius) / (secondOffset - firstOffset);
            var angle = Math.Atan(slope) * 180 / Math.PI;
            if (!(Math.Abs(angle - EndChamferAngleDeg) <= 0.1))
                throw new InvalidOperationException($"Z={endZ:0.#####} mm 端部倒角应为 {EndChamferAngleDeg}°，回读 {angle:0.#####}°。");
            var endRadius = firstRadius - firstOffset * slope;
            var depth = (measuredDiameter / 2 - endRadius) / slope;
            Match(2 * endRadius, nominalEndDiameter, $"Z={endZ:0.#####} mm 端面直径");
            Match(depth, nominalDepth, $"Z={endZ:0.#####} mm 端部倒角深度");
            return new { end_z_mm = endZ, angle_deg = Round(angle), depth_mm = Round(depth), end_diameter_mm = Round(2 * endRadius) };
        }

        return [Measure(threadStart, 1), Measure(threadEnd, -1)];
    }

    private static object MeasureMountedEnds(Shape shape, double length)
    {
        double StepAt(double radius, double expectedZ, string label)
        {
            var offset = Intersections(shape, radius, 0, expectedZ, 0, 0, 1, -0.25, 0.25).Single();
            Match(offset, 0, label);
            return expectedZ + offset;
        }

        object Land(double start, double end, double diameter, double nominalLength, string name)
        {
            var z = (start + end) / 2;
            var measuredDiameter = 2 * Intersections(shape, 0, 0, z, 1, 0, 0, 0, ShoulderDiameterMm / 2 + 0.5).Single();
            Match(measuredDiameter, diameter, name + "直径");
            Match(end - start, nominalLength, name + "长度");
            return new { z_from_mm = Round(start), z_to_mm = Round(end), diameter_mm = Round(measuredDiameter), length_mm = Round(end - start) };
        }

        var couplingStep = StepAt((CouplingDiameterMm + JournalDiameterMm) / 4, CouplingLengthMm, "联轴器台阶");
        // Probe the annular bearing and clearance faces above the small bearing fillets.
        const double shoulderProbeRadius = 6.5;
        var fixedShoulder = StepAt(shoulderProbeRadius, CouplingLengthMm + FixedJournalLengthMm, "固定端轴肩");
        var floatShoulder = StepAt(shoulderProbeRadius, length - FloatingJournalLengthMm, "支撑端轴肩");
        var fixedShoulderRear = StepAt(shoulderProbeRadius, fixedShoulder + ShoulderLengthMm, "固定端轴肩背面");
        var floatShoulderFront = StepAt(shoulderProbeRadius, floatShoulder - ShoulderLengthMm, "支撑端轴肩背面");
        var firstFace = StepAt(CouplingDiameterMm / 4, 0, "驱动端面");
        var lastFace = StepAt(JournalDiameterMm / 4, length, "支撑端面");

        return new
        {
            coupling = Land(firstFace, couplingStep, CouplingDiameterMm, CouplingLengthMm, "联轴器轴伸"),
            fixed_journal = Land(couplingStep, fixedShoulder, JournalDiameterMm, FixedJournalLengthMm, "固定端轴颈"),
            fixed_shoulder = Land(fixedShoulder, fixedShoulderRear, ShoulderDiameterMm, ShoulderLengthMm, "固定端轴肩"),
            floating_shoulder = Land(floatShoulderFront, floatShoulder, ShoulderDiameterMm, ShoulderLengthMm, "支撑端轴肩"),
            floating_journal = Land(floatShoulder, lastFace, JournalDiameterMm, FloatingJournalLengthMm, "支撑端轴颈"),
        };
    }

    internal static unsafe double[] Intersections(Shape shape, double x, double y, double z,
        double dx, double dy, double dz, double from, double to)
    {
        Span<double> distances = stackalloc double[16];
        fixed (double* pointer = distances)
        {
            var count = Native.Check(Native.LineDistances(shape, x, y, z, dx, dy, dz, from, to, pointer, distances.Length));
            return distances[..count].ToArray();
        }
    }

    internal static void Match(double measured, double expected, string name, double tolerance = 0.005)
    {
        if (!(Math.Abs(measured - expected) <= tolerance))
            throw new InvalidOperationException($"STEP {name}应为 {expected:0.#####} mm，回读 {measured:0.#####} mm。");
    }

    private static double Round(double value) => Math.Round(value, 5);
}
