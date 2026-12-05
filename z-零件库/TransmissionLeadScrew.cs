using System.Globalization;

namespace Compago;

internal static class TransmissionLeadScrew
{
    internal static readonly double ThreadAngleDeg = 30;
    internal static readonly double EndChamferAngleDeg = 45;
    internal static readonly double EndRadialClearanceMm = 0.05;
    internal const string EndStandard = "GB/T 32537-2016 §4.3";
    internal static readonly double MaxLengthMm = 1000;
    internal const string DefaultHand = "right";
    internal static readonly int DefaultStarts = 1;
    internal const string DefaultEndStyle = "plain";
    internal const string Mounted = "mounted";

    // Tr16×4 样件。固定侧的两只 7000A 占 16 mm，另留 1 mm 垫环和 9 mm 夹紧环。
    internal static readonly double CouplingDiameterMm = 8, CouplingLengthMm = 15;
    internal static readonly double JournalDiameterMm = 10, FixedJournalLengthMm = 26, FloatingJournalLengthMm = 12;
    internal static readonly double ShoulderDiameterMm = 14, ShoulderLengthMm = 3, ThreadClearanceLengthMm = 2;
    internal static readonly double FixedEndLengthMm = CouplingLengthMm + FixedJournalLengthMm + ShoulderLengthMm + ThreadClearanceLengthMm;
    internal static readonly double FloatingEndLengthMm = FloatingJournalLengthMm + ShoulderLengthMm + ThreadClearanceLengthMm;

    // 公制 Tr 名义外螺纹。大径 d、螺距 P、中径 d2 和小径 d3 以 mm 表示。
    internal static readonly ThreadSection[] Sections =
    [
        new(8, 1.5, 7.25, 6.2),
        new(10, 2, 9, 7.5),
        new(12, 3, 10.5, 8.5),
        new(16, 4, 14, 11.5),
        new(18, 4, 16, 13.5),
        new(20, 4, 18, 15.5),
    ];

    internal readonly record struct ThreadSection(double Diameter, double Pitch, double PitchDiameter, double RootDiameter)
    {
        internal string Designation(int starts, string hand)
        {
            var thread = starts == 1
                ? FormattableString.Invariant($"Tr{Diameter}x{Pitch}")
                : FormattableString.Invariant($"Tr{Diameter}x{Pitch * starts}(P{Pitch})");
            return hand == "left" ? thread + "-LH" : thread;
        }
    }

    internal static ThreadSection Resolve(double diameter, double pitch, double length, int starts, string hand, string endStyle)
    {
        var section = Sections.FirstOrDefault(row => row.Diameter == diameter && row.Pitch == pitch);
        if (section == default)
            throw new ArgumentException("可用直径与螺距组合为 Tr8×1.5、Tr10×2、Tr12×3、Tr16×4、Tr18×4、Tr20×4。");
        if (starts is not (1 or 2))
            throw new ArgumentException("starts 可选 1（单头）或 2（双头）。");
        if (hand is not ("right" or "left"))
            throw new ArgumentException("hand 可选 right（右旋）或 left（左旋）。");
        if (endStyle is not (DefaultEndStyle or Mounted))
            throw new ArgumentException("end_style 可选 plain（通丝）或 mounted（装机）。");
        if (endStyle == Mounted && (diameter != 16 || pitch != 4))
            throw new ArgumentException("end_style=mounted 适用于 Tr16×4，其他规格请选择 plain。");
        var minimumLength = 2 * pitch + (endStyle == Mounted ? FixedEndLengthMm + FloatingEndLengthMm : 0);
        if (!double.IsFinite(length) || length < minimumLength || length > MaxLengthMm)
            throw new ArgumentException(FormattableString.Invariant($"length_mm 可选 {minimumLength}–{MaxLengthMm} mm。"));
        return section;
    }

    internal static Shape Build(Geometry geometry, double majorDiameterMm, double pitchDiameterMm,
        double rootDiameterMm, double pitchMm, double lengthMm, int starts, bool leftHand)
    {
        var thread = BuildThread(geometry, majorDiameterMm, pitchDiameterMm, rootDiameterMm, pitchMm,
            lengthMm, starts, leftHand);
        var majorRadius = majorDiameterMm / 2;
        var rootRadius = rootDiameterMm / 2;

        // GB/T 32537 §4.3. The cone reaches just below the root so both end faces have a clean circular rim.
        const double toolExtension = 0.1;
        var endRadius = rootRadius - EndRadialClearanceMm;
        var chamferDepth = majorRadius - endRadius;
        var envelope = geometry.RevolveMeridian(0, [
            SketchEdge.LineAt(0, -toolExtension),
            SketchEdge.LineAt(endRadius - toolExtension, -toolExtension),
            SketchEdge.LineAt(majorRadius + toolExtension, chamferDepth + toolExtension),
            SketchEdge.LineAt(majorRadius + toolExtension, lengthMm - chamferDepth - toolExtension),
            SketchEdge.LineAt(endRadius - toolExtension, lengthMm + toolExtension),
            SketchEdge.LineAt(0, lengthMm + toolExtension),
        ]);
        // Keep the revolution seam offset from the twist sketch's first edge.
        var tool = geometry.Reorient(envelope, 0, 0, 1, Math.PI / 7);
        return geometry.Intersect(thread, tool);
    }

    // 将经过轴线的 30° 牙型换算成端面轮廓，再沿 Z 轴旋转拉伸。
    internal static Shape BuildThread(Geometry geometry, double majorDiameterMm, double pitchDiameterMm,
        double rootDiameterMm, double pitchMm, double lengthMm, int starts, bool leftHand,
        double axialFlankClearanceMm = 0)
    {
        var majorRadius = majorDiameterMm / 2;
        var pitchRadius = pitchDiameterMm / 2;
        var rootRadius = rootDiameterMm / 2;
        var flankSlope = Math.Tan(ThreadAngleDeg * Math.PI / 360);
        var leadMm = pitchMm * starts;
        var startSpacing = Math.Tau / starts;
        double HalfAngleAt(double radius) =>
            (pitchMm / 4 + (radius - pitchRadius) * flankSlope - axialFlankClearanceMm) * Math.Tau / leadMm;
        static (double X, double Y) PointAt(double radius, double angle) =>
            (radius * Math.Cos(angle), radius * Math.Sin(angle));

        var first = PointAt(rootRadius, -HalfAngleAt(rootRadius));
        var section = new SectionSketch().BeginLoop(first.X, first.Y);
        for (var start = 0; start < starts; start++)
        {
            var center = start * startSpacing;
            var next = center + startSpacing;
            ArcTo(PointAt(rootRadius, center), PointAt(rootRadius, center + HalfAngleAt(rootRadius)));
            var crestStart = PointAt(majorRadius, center + HalfAngleAt(majorRadius));
            section.SpiralTo(crestStart.X, crestStart.Y);
            ArcTo(PointAt(majorRadius, center + startSpacing / 2), PointAt(majorRadius, next - HalfAngleAt(majorRadius)));
            var rootStart = start == starts - 1 ? first : PointAt(rootRadius, next - HalfAngleAt(rootRadius));
            section.SpiralTo(rootStart.X, rootStart.Y);
        }
        section.CloseLoop();
        return section.TwistExtrude(geometry, pitchRadius, lengthMm, leftHand ? -leadMm : leadMm);

        void ArcTo((double X, double Y) through, (double X, double Y) end) =>
            section.ArcTo(through.X, through.Y, end.X, end.Y);
    }

    internal static Shape BuildMounted(Geometry geometry, double majorDiameterMm, double pitchDiameterMm,
        double rootDiameterMm, double pitchMm, double lengthMm, int starts, bool leftHand,
        double couplingDiameterMm, double couplingLengthMm, double journalDiameterMm,
        double fixedJournalLengthMm, double floatingJournalLengthMm, double shoulderDiameterMm,
        double shoulderLengthMm, double threadClearanceLengthMm)
    {
        var couplingRadius = couplingDiameterMm / 2;
        var journalRadius = journalDiameterMm / 2;
        var shoulderRadius = shoulderDiameterMm / 2;
        var threadEndRadius = rootDiameterMm / 2 - EndRadialClearanceMm;
        var fixedShoulder = couplingLengthMm + fixedJournalLengthMm;
        var floatingShoulder = lengthMm - floatingJournalLengthMm;
        var threadStart = fixedShoulder + shoulderLengthMm + threadClearanceLengthMm;
        var threadEnd = floatingShoulder - shoulderLengthMm - threadClearanceLengthMm;
        var threaded = Build(geometry, majorDiameterMm, pitchDiameterMm, rootDiameterMm, pitchMm,
            threadEnd - threadStart, starts, leftHand);
        threaded = geometry.Reorient(threaded, 0, 0, 1, 0, z: threadStart);

        const double endChamfer = 0.4;
        const double bearingFillet = 0.2;
        // Positive overlap at the thread junction keeps the result a single solid.
        const double jointOverlap = 0.25;
        var filletOffset = bearingFillet * (1 - 1 / Math.Sqrt(2));
        var fixedEnd = geometry.RevolveMeridian(0, [
            SketchEdge.LineAt(0, 0),
            SketchEdge.LineAt(couplingRadius - endChamfer, 0),
            SketchEdge.LineAt(couplingRadius, endChamfer),
            SketchEdge.LineAt(couplingRadius, couplingLengthMm),
            SketchEdge.LineAt(journalRadius, couplingLengthMm),
            SketchEdge.ArcAt(journalRadius, fixedShoulder - bearingFillet, journalRadius + filletOffset, fixedShoulder - filletOffset),
            SketchEdge.LineAt(journalRadius + bearingFillet, fixedShoulder),
            SketchEdge.LineAt(shoulderRadius, fixedShoulder),
            SketchEdge.LineAt(shoulderRadius, fixedShoulder + shoulderLengthMm),
            SketchEdge.LineAt(threadEndRadius, fixedShoulder + shoulderLengthMm),
            SketchEdge.LineAt(threadEndRadius, threadStart + jointOverlap),
            SketchEdge.LineAt(0, threadStart + jointOverlap),
        ]);
        var floatingEnd = geometry.RevolveMeridian(0, [
            SketchEdge.LineAt(0, threadEnd - jointOverlap),
            SketchEdge.LineAt(threadEndRadius, threadEnd - jointOverlap),
            SketchEdge.LineAt(threadEndRadius, floatingShoulder - shoulderLengthMm),
            SketchEdge.LineAt(shoulderRadius, floatingShoulder - shoulderLengthMm),
            SketchEdge.LineAt(shoulderRadius, floatingShoulder),
            SketchEdge.ArcAt(journalRadius + bearingFillet, floatingShoulder, journalRadius + filletOffset, floatingShoulder + filletOffset),
            SketchEdge.LineAt(journalRadius, floatingShoulder + bearingFillet),
            SketchEdge.LineAt(journalRadius, lengthMm - endChamfer),
            SketchEdge.LineAt(journalRadius - endChamfer, lengthMm),
            SketchEdge.LineAt(0, lengthMm),
        ]);
        return geometry.UnifyFaces(geometry.Fuse(geometry.Fuse(threaded, fixedEnd), floatingEnd));
    }
}
