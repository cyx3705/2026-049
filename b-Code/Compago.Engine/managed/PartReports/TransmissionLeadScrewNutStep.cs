using static Compago.TransmissionLeadScrewNut;
using static Compago.TransmissionLeadScrewStep;

namespace Compago;

internal static class TransmissionLeadScrewNutStep
{
    internal static object WriteVerifiedStep(double outside, double length, string path)
    {
        ValidateEnvelope(outside, length);
        using var geometry = new OcctGeometry();
        var nut = Build(geometry, outsideDiameterMm: outside, lengthMm: length,
            minorDiameterMm: MinorDiameterMm, pitchDiameterMm: PitchDiameterMm, majorDiameterMm: MajorDiameterMm,
            pitchMm: PitchMm, axialFlankClearanceMm: AxialFlankClearanceMm, entranceDiameterMm: EntranceDiameterMm);
        const string product = "LeadScrewNut-" + Designation;
        using var document = new StepDocument();
        Native.Check(Native.DefinePart(document, product, nut));
        Native.Check(Native.Write(document, path));

        using var tree = new StepTree(path);
        if (tree.ReadNodes() is not [{ IsAssembly: false } part] || part.Path != product)
            throw new InvalidOperationException("STEP 未保留单个丝杆螺母及其型号。");
        using var imported = tree.ShapeAt(part.Index);
        var (volume, bottom, top) = imported.Measure();
        Match(bottom, 0, "起始端面");
        Match(top - bottom, length, "总长");
        Native.Check(Native.BoundsXY(imported, out var width, out var depth));
        Match(width, outside, "外径 X");
        Match(depth, outside, "外径 Y");
        var thread = MeasureThread(imported, length);

        // Check the nut against an entire nominal, unchamfered screw thread at the mating phase.
        var section = TransmissionLeadScrew.Resolve(16, PitchMm, length, 1, "right", TransmissionLeadScrew.DefaultEndStyle);
        var screw = TransmissionLeadScrew.BuildThread(geometry, section.Diameter, section.PitchDiameter,
            section.RootDiameter, section.Pitch, length, starts: 1, leftHand: false);
        var common = geometry.Intersect(imported, screw);
        Native.Check(Native.RingVolume(common, out var interference));
        if (!(Math.Abs(interference) <= 0.00001))
            throw new InvalidOperationException($"丝杆与螺母的配合干涉为 {interference:G6} mm³。");

        return new
        {
            designation = Designation, outside_mm = outside, length_mm = length, pitch_mm = PitchMm,
            pitch_diameter_mm = PitchDiameterMm, axial_flank_clearance_mm_per_side = AxialFlankClearanceMm,
            readback = new { outside_mm = Round(width), length_mm = Round(top - bottom), volume_mm3 = Round(volume),
                solid_count = 1, screw_interference_mm3 = Round(interference), thread },
        };
    }

    private static object MeasureThread(Shape shape, double length)
    {
        const double reference = 0.37;
        var middle = length / 2;
        var pitchRadius = PitchDiameterMm / 2;
        var gaugeLength = 1.3 * PitchMm;
        double[] AxialCrossings(double radius, double angle) =>
            Intersections(shape, radius * Math.Cos(angle), radius * Math.Sin(angle), middle,
                0, 0, 1, -gaugeLength, gaugeLength);
        (double Start, double End) VoidInterval(double[] crossings, double radius, double angle)
        {
            for (var i = 1; i < crossings.Length; i++)
            {
                var z = middle + (crossings[i - 1] + crossings[i]) / 2;
                if (Native.Check(Native.Contains(shape, radius * Math.Cos(angle), radius * Math.Sin(angle), z)) == 0)
                    return (crossings[i - 1], crossings[i]);
            }
            throw new InvalidOperationException("STEP 内牙轴向剖线没有读到完整牙槽。");
        }

        var crossings = AxialCrossings(pitchRadius, reference);
        if (crossings.Length < 3)
            throw new InvalidOperationException("STEP 内牙轴向剖线没有读到重复牙型。");
        var pitch = crossings.Skip(2).Zip(crossings, (after, before) => after - before).Average();
        Match(pitch, PitchMm, "螺距");
        var slot = VoidInterval(crossings, pitchRadius, reference);
        var rotated = VoidInterval(AxialCrossings(pitchRadius, reference + Math.PI / 2), pitchRadius, reference + Math.PI / 2);
        var signedLead = 4 * Math.IEEERemainder(rotated.Start - slot.Start, pitch);
        Match(signedLead, PitchMm, "单头右旋导程", 0.015);
        var axialClearance = (slot.End - slot.Start - pitch / 2) / 2;
        Match(axialClearance, AxialFlankClearanceMm, "每侧轴向牙侧间隙");

        double InsideDiameterAt(double z) =>
            2 * Intersections(shape, 0, 0, z, Math.Cos(reference), Math.Sin(reference), 0,
                0, EntranceDiameterMm / 2 + 0.1).Single();
        var rootZ = middle + (slot.Start + slot.End) / 2;
        var crestZ = rootZ + (rootZ < middle ? pitch / 2 : -pitch / 2);
        var major = InsideDiameterAt(rootZ);
        var minor = InsideDiameterAt(crestZ);
        Match(major, MajorDiameterMm, "内牙大径");
        Match(minor, MinorDiameterMm, "内牙小径");
        var entrance = InsideDiameterAt(0.1) + 0.2;
        var exit = InsideDiameterAt(length - 0.1) + 0.2;
        Match(entrance, EntranceDiameterMm, "起始孔口直径");
        Match(exit, EntranceDiameterMm, "末端孔口直径");

        const double radialOffset = 0.25;
        var innerSlot = VoidInterval(AxialCrossings(pitchRadius - radialOffset, reference), pitchRadius - radialOffset, reference);
        var outerSlot = VoidInterval(AxialCrossings(pitchRadius + radialOffset, reference), pitchRadius + radialOffset, reference);
        var slope = ((innerSlot.End - innerSlot.Start) - (outerSlot.End - outerSlot.Start)) / (4 * radialOffset);
        var angle = 2 * Math.Atan(slope) * 180 / Math.PI;
        if (!(Math.Abs(angle - TransmissionLeadScrew.ThreadAngleDeg) <= 0.5))
            throw new InvalidOperationException($"STEP 内牙牙型角应为 30°，回读 {angle:F3}°。");
        return new
        {
            pitch_mm = Round(pitch), lead_mm = Round(signedLead), hand = "right", starts = 1,
            major_diameter_mm = Round(major), minor_diameter_mm = Round(minor),
            thread_angle_deg = Round(angle), axial_flank_clearance_mm_per_side = Round(axialClearance),
            entrance_diameters_mm = new[] { Round(entrance), Round(exit) },
        };
    }

    private static double Round(double value) => Math.Round(value, 5);
}
