namespace Compago;

internal static class ProfileLevelingFoot
{
    internal const string Pad = "GripPad-NBR";
    private const string Housing = "SwivelBase-PA";
    private const string Stud = "ThreadedBallStud";
    private const string Locknut = "HexLocknut";
    internal static readonly double CollarHeight = 4;
    internal static readonly double BallRadius = LevelingFootSpecs.BallDiameter / 2;
    internal static readonly double SocketClearance = 0.12;
    internal static readonly double Tolerance = 0.0001;

    internal static Assembly Build(Geometry geometry, string productName, double baseDiameterMm,
        double housingHeightMm, double threadStartMm, double threadDiameterMm, double threadLengthMm,
        double threadPitchMm, double nutAcrossFlatsMm, double nutThicknessMm, bool nutChamfer,
        double? locknutSeatZ = null)
    {
        var padTop = LevelingFootSpecs.PadHeight;
        var ballCenter = housingHeightMm - BallRadius * 0.65;
        var pad = BuildPad(geometry, baseDiameterMm / 2.0);
        var housing = BuildHousing(geometry, baseDiameterMm, housingHeightMm, ballCenter);
        var stud = BuildStud(geometry, threadDiameterMm, threadLengthMm, padTop + ballCenter - threadStartMm, threadPitchMm);
        var locknut = HexNut.BuildMetalBody<Shape>(geometry,
            acrossFlatsMm: nutAcrossFlatsMm,
            thicknessMm: nutThicknessMm,
            holeDiameterMm: threadDiameterMm,
            chamferEnds: nutChamfer);
        var locknutZ = locknutSeatZ is { } seat ? seat - nutThicknessMm : threadStartMm;
        if (locknutZ < threadStartMm || locknutZ + nutThicknessMm > (threadStartMm + threadLengthMm))
            throw new ArgumentOutOfRangeException(nameof(locknutSeatZ), "锁紧螺母须位于螺纹段内。");
        return new Assembly(productName,
            new(new Part(Pad, pad)),
            new(new Part(Housing, housing), new(Z: padTop)),
            new(new Part(Stud, stud), new(Z: threadStartMm)),
            new(new Part(Locknut, locknut), new(Z: locknutZ)));
    }

    internal static Assembly BuildFromSpec(Geometry geometry, LevelingFootSpecs.Spec spec, double? locknutSeatZ = null)
    {
        var nut = ResolveNut(spec);
        return Build(geometry, productName: spec.Id, baseDiameterMm: spec.Foot.Diameter,
            housingHeightMm: spec.Foot.Height, threadStartMm: spec.ThreadZ, threadDiameterMm: spec.Thread,
            threadLengthMm: spec.Length, threadPitchMm: (double)nut.Pitch, nutAcrossFlatsMm: (double)nut.AcrossFlats,
            nutThicknessMm: (double)nut.Thickness, nutChamfer: nut.HasExternalChamfer, locknutSeatZ: locknutSeatZ);
    }

    internal static HexNutSpecs.Spec ResolveNut(LevelingFootSpecs.Spec spec) =>
        HexNutSpecs.Resolve(FormattableString.Invariant($"M{spec.Thread}"), "A");

    private static Shape BuildPad(Geometry geometry, double baseRadius)
    {
        const double bevel = 0.6;
        var radius = baseRadius - 0.5;
        var bottom = geometry.Frustum(radius - bevel, radius, bevel);
        return geometry.Fuse(bottom, geometry.Cylinder(2 * radius, bevel, LevelingFootSpecs.PadHeight - bevel));
    }

    private static Shape BuildHousing(Geometry geometry, double baseDiameterMm, double housingHeightMm, double ballCenter)
    {
        var radius = baseDiameterMm / 2.0;
        var shoulder = housingHeightMm * 0.6;
        var skirt = geometry.Cylinder(baseDiameterMm, 0, 3);
        var lower = geometry.Frustum(radius, radius * 0.82, shoulder - 3, 3);
        var upper = geometry.Frustum(radius * 0.82, 9.5, housingHeightMm - shoulder, shoulder);
        var seat = geometry.Sphere(BallRadius + SocketClearance, ballCenter);
        var mouth = geometry.Cylinder(11, ballCenter, housingHeightMm - ballCenter + 1);
        var stock = geometry.Fuse(geometry.Fuse(skirt, lower), upper);
        return geometry.UnifyFaces(geometry.Cut(stock, geometry.Fuse(seat, mouth)));
    }

    private static Shape BuildStud(Geometry geometry, double threadDiameterMm, double threadLengthMm, double ballCenter, double pitch)
    {
        var ball = geometry.Sphere(BallRadius, ballCenter);
        var neckStart = ballCenter + 4.8;
        var neck = geometry.Cylinder(8, neckStart, -CollarHeight + 0.1 - neckStart);
        var collar = geometry.HexPrism(14, CollarHeight, -CollarHeight);
        var chamfer = pitch / 4;
        var rod = geometry.Cylinder(threadDiameterMm, 0, threadLengthMm - chamfer);
        var tip = geometry.Frustum(threadDiameterMm / 2.0, threadDiameterMm / 2.0 - chamfer, chamfer, threadLengthMm - chamfer);
        return geometry.UnifyFaces(geometry.Fuse(geometry.Fuse(geometry.Fuse(ball, neck), collar), geometry.Fuse(rod, tip)));
    }
}

internal static class LevelingFootSpecs
{
    internal static readonly double PadHeight = 3;
    internal static readonly double BallDiameter = 14;

    internal sealed record Base(int Diameter, int Height, int ThreadStart, int DrawingPage);

    internal sealed record Spec(Base Foot, int Thread, int Length)
    {
        internal string Id => FormattableString.Invariant($"leveling-foot-d{Foot.Diameter}-M{Thread}x{Length}");
        internal string ReferenceModel => FormattableString.Invariant($"LS.A-{Foot.Diameter}-14-AS-M{Thread}x{Length}");
        internal string Drawing => FormattableString.Invariant($"https://www.elesa-ganter.com/siteassets/PDF/EN/LS.A.pdf#page={Foot.DrawingPage}");
        internal double ThreadZ => PadHeight + Foot.ThreadStart;
        internal double Height => ThreadZ + Length;
    }

    // LS.A-AS, 14 mm ball joint. Heights h and l1 are measured above the pad.
    private static readonly Base[] Bases = [new(40, 17, 25, 5), new(50, 19, 27, 5), new(60, 24, 33, 6)];
    private static readonly Dictionary<int, int[]> LengthsByThread = new()
    {
        [8] = [43, 68],
        [10] = [43, 68, 98],
        [12] = [43, 68, 98],
        [16] = [68, 108, 148, 168],
    };

    internal static Spec Resolve(double diameter, double thread, double length)
    {
        var foot = Bases.SingleOrDefault(row => row.Diameter == diameter)
            ?? throw new ArgumentException($"底盘直径 base_diameter_mm 可选 {string.Join("、", Bases.Select(row => row.Diameter))}。");
        var lengths = LengthsByThread.FirstOrDefault(row => row.Key == thread).Value
            ?? throw new ArgumentException($"螺纹直径 thread_mm 可选 {string.Join("、", LengthsByThread.Keys)}。");
        if (!lengths.Any(value => value == length))
            throw new ArgumentException($"M{thread} 的 thread_length_mm 可选 {string.Join("、", lengths)}。");
        return new(foot, (int)thread, (int)length);
    }
}
