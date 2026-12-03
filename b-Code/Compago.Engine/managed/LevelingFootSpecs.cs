namespace Compago;

internal static class LevelingFootSpecs
{
    internal const double PadHeight = 3;
    internal const double BallDiameter = 14;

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
