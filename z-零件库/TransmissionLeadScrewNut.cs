namespace Compago;

internal static class TransmissionLeadScrewNut
{
    internal const string Designation = "Tr16x4";
    internal static readonly double DefaultOutsideDiameterMm = 26, DefaultLengthMm = 24;
    internal const double MinOutsideDiameterMm = 20, MaxOutsideDiameterMm = 100;
    internal const double MinLengthMm = 16, MaxLengthMm = 80;

    // Tr16×4 单头右旋内牙公称截面，D1 为牙顶小径，D4 为牙底大径。
    internal static readonly double MinorDiameterMm = 12, PitchDiameterMm = 14, MajorDiameterMm = 16.5;
    internal static readonly double PitchMm = 4, AxialFlankClearanceMm = 0.05, EntranceDiameterMm = 17.5;

    internal static void ValidateEnvelope(double outsideDiameterMm, double lengthMm)
    {
        if (!double.IsFinite(outsideDiameterMm) || outsideDiameterMm is < MinOutsideDiameterMm or > MaxOutsideDiameterMm)
            throw new ArgumentException($"outside_mm 可选 {MinOutsideDiameterMm}–{MaxOutsideDiameterMm} mm。");
        if (!double.IsFinite(lengthMm) || lengthMm is < MinLengthMm or > MaxLengthMm)
            throw new ArgumentException($"length_mm 可选 {MinLengthMm}–{MaxLengthMm} mm。");
    }

    internal static Shape Build(Geometry geometry, double outsideDiameterMm, double lengthMm,
        double minorDiameterMm, double pitchDiameterMm, double majorDiameterMm, double pitchMm,
        double axialFlankClearanceMm, double entranceDiameterMm)
    {
        var blank = geometry.Cylinder(outsideDiameterMm, z: 0, height: lengthMm);

        // 螺纹刀具两端各伸出一整圈，保持与配套丝杆相同的相位。
        var threadTool = TransmissionLeadScrew.BuildThread(geometry, majorDiameterMm, pitchDiameterMm,
            minorDiameterMm, pitchMm, lengthMm + 2 * pitchMm, starts: 1, leftHand: false, axialFlankClearanceMm);
        threadTool = geometry.Reorient(threadTool, 0, 0, 1, 0, z: -pitchMm);
        var threaded = geometry.Cut(blank, threadTool);

        // 双端 45° 孔口。刀具跨过端面，并在小径处收进已经贯通的孔中。
        const double extension = 0.1;
        var entranceRadius = entranceDiameterMm / 2;
        var toolEndRadius = minorDiameterMm / 2 - extension;
        var toolEndZ = entranceRadius - toolEndRadius;
        var entry = geometry.Frustum(entranceRadius + extension, toolEndRadius, toolEndZ + extension, z: -extension);
        var exit = geometry.Reorient(entry, 1, 0, 0, Math.PI, z: lengthMm);
        return geometry.Cut(geometry.Cut(threaded, entry), exit);
    }
}
