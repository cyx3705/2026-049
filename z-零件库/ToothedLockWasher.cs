using static Compago.SketchEdge;

namespace Compago;

internal static class ToothedLockWasher
{
    internal static bool Supports(string type) => type is
        "lock_internal_tooth" or "lock_internal_serrated" or
        "lock_external_tooth" or "lock_external_serrated" or
        "lock_countersunk_tooth" or "lock_countersunk_serrated";

    // The six Toolbox forms use a tool width derived from the circumferential tooth pitch.
    // The bore, outside diameter, thickness and tooth count come from the size table.
    internal static Shape Build(Geometry geometry, string type, double boreMm, double outsideMm, double thicknessMm, int teeth)
    {
        double bore = boreMm / 2, outside = outsideMm / 2, toothRoot = (bore + outside) / 2;
        double pitch = Math.Tau / teeth;
        return type switch
        {
            "lock_internal_tooth" => geometry.RingPlate([Circle(outside), InternalRound(bore, toothRoot, pitch, teeth)], thicknessMm),
            "lock_internal_serrated" => geometry.RingPlate([Circle(outside), InternalSerration(bore, toothRoot, pitch, teeth)], thicknessMm),
            "lock_external_tooth" or "lock_countersunk_tooth" =>
                geometry.RingPlate([ExternalRound(outside, toothRoot, pitch, teeth), Circle(bore)], thicknessMm),
            "lock_external_serrated" => geometry.RingPlate([ExternalSerration(outside, toothRoot, pitch, teeth), Circle(bore)], thicknessMm),
            "lock_countersunk_serrated" => CountersunkSerration(geometry, bore, outside, thicknessMm, pitch, teeth),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "未定义齿形垫圈。"),
        };
    }

    // A semicircular slot with parallel walls cuts the inside of the washer.
    private static SketchEdge[] InternalRound(double bore, double root, double pitch, int teeth)
    {
        double halfWidth = bore * pitch / 4;
        double flank = ChordX(bore, halfWidth), cap = root - halfWidth;
        double shoulder = Math.Asin(halfWidth / bore);
        List<SketchEdge> hole = [];
        for (int tooth = 0; tooth < teeth; tooth++)
        {
            var phase = Math.PI / 2 - tooth * pitch;
            hole.Add(Line(phase, flank, halfWidth));
            hole.Add(Arc(phase, cap, halfWidth, root, 0));
            hole.Add(Line(phase, cap, -halfWidth));
            hole.Add(CircleArc(bore, phase - shoulder, phase - pitch / 2));
        }
        return hole.ToArray();
    }

    private static SketchEdge[] InternalSerration(double bore, double root, double pitch, int teeth)
    {
        double halfWidth = bore * pitch / 8;
        double flank = ChordX(bore, halfWidth), tip = ChordX(root, halfWidth);
        double shoulder = Math.Asin(halfWidth / bore);
        List<SketchEdge> hole = [];
        for (int tooth = 0; tooth < teeth; tooth++)
        {
            var phase = Math.PI / 2 - tooth * pitch;
            hole.Add(Line(phase, flank, halfWidth));
            hole.Add(Line(phase, tip, -halfWidth));
            hole.Add(CircleArc(bore, phase - shoulder, phase - pitch / 2));
        }
        return hole.ToArray();
    }

    private static SketchEdge[] ExternalRound(double outside, double root, double pitch, int teeth)
    {
        double halfWidth = outside * pitch / 4;
        double cap = root + halfWidth;
        double rim = ChordX(outside, halfWidth);
        // A slot cap may meet the OD before the cut reaches either straight flank.
        bool hasFlank = cap < rim;
        double slotX = hasFlank ? cap : (outside * outside + cap * cap - halfWidth * halfWidth) / (2 * cap);
        double slotY = hasFlank ? halfWidth : Math.Sqrt(outside * outside - slotX * slotX);
        double shoulder = Math.Asin(slotY / outside);
        List<SketchEdge> outline = [];
        for (int tooth = 0; tooth < teeth; tooth++)
        {
            var phase = Math.PI / 2 + tooth * pitch;
            if (hasFlank) outline.Add(Line(phase, rim, -slotY));
            outline.Add(Arc(phase, slotX, -slotY, root, 0));
            if (hasFlank) outline.Add(Line(phase, slotX, slotY));
            outline.Add(CircleArc(outside, phase + shoulder, phase + pitch / 2));
        }
        return outline.ToArray();
    }

    private static SketchEdge[] ExternalSerration(double outside, double root, double pitch, int teeth)
    {
        double width = outside * pitch / 4, run = outside - root;
        double lengthSquared = run * run + width * width;
        double projection = root * run;
        double t = (Math.Sqrt(projection * projection + lengthSquared * (outside * outside - root * root)) - projection) / lengthSquared;
        double tipAngle = Math.Atan2(t * width, root + t * run);
        List<SketchEdge> outline = [];
        for (int tooth = 0; tooth < teeth; tooth++)
        {
            var phase = Math.PI / 2 + tooth * pitch;
            outline.Add(Line(phase, outside, 0));
            outline.Add(Line(phase, root, 0));
            outline.Add(CircleArc(outside, phase + tipAngle, phase + (tipAngle + pitch) / 2));
        }
        return outline.ToArray();
    }

    private static Shape CountersunkSerration(Geometry geometry, double bore, double outside, double thickness,
        double pitch, int teeth)
    {
        // Offset the 45° cone by its sheet thickness, measured normal to the cone.
        double slopeOffset = thickness / Math.Sqrt(2), rise = outside - bore;
        var blank = geometry.RevolveProfile([bore, 0, outside, rise,
            outside - slopeOffset, rise + slopeOffset, bore, 2 * slopeOffset]);
        double root = (bore + outside) / 2;
        double halfWidth = outside * pitch / 4;
        var toothCut = geometry.RingPlate([[LineAt(root, 0), LineAt(outside, 0), LineAt(outside, halfWidth)]], 2 * outside);
        toothCut = geometry.Reorient(toothCut, 0, 0, 1, 0, z: -outside);
        for (int tooth = 0; tooth < teeth; tooth++)
            blank = geometry.Cut(blank, geometry.Reorient(toothCut, 0, 0, 1, Math.PI / 2 + tooth * pitch));
        return blank;
    }

    private static double ChordX(double radius, double y) => Math.Sqrt(radius * radius - y * y);
    private static SketchEdge[] Circle(double radius) => [ArcAt(radius, 0, 0, radius), ArcAt(-radius, 0, 0, -radius)];

    private static SketchEdge CircleArc(double radius, double from, double through) =>
        ArcAt(radius * Math.Cos(from), radius * Math.Sin(from), radius * Math.Cos(through), radius * Math.Sin(through));

    private static SketchEdge Line(double phase, double x, double y)
    {
        var (sin, cos) = Math.SinCos(phase);
        return LineAt(x * cos - y * sin, x * sin + y * cos);
    }

    private static SketchEdge Arc(double phase, double x, double y, double throughX, double throughY)
    {
        var (sin, cos) = Math.SinCos(phase);
        return ArcAt(x * cos - y * sin, x * sin + y * cos, throughX * cos - throughY * sin, throughX * sin + throughY * cos);
    }
}
