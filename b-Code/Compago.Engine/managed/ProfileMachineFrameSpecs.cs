namespace Compago;

internal static class ProfileMachineFrameSpecs
{
    internal const string FixedBay = "fixed_bay";
    internal const string Proportional = "proportional";
    internal const string Countersunk = "countersunk";
    internal const string Cap = "cap";
    internal const double ProfileSize = 40;
    internal const double DefaultBayLength = 800;
    internal const double DefaultBayRatio = 1.5;
    private const double MinEndBay = 120;
    private const int MaxBays = 16;

    internal sealed record Layout(double Length, double Width, double Height, string Mode,
        double TargetPitch, double? Ratio, double[] Stations, string TabletopScrewHead)
    {
        internal int FootCount => Stations.Length * 2;
        internal string Id
        {
            get
            {
                var pitch = Ratio is { } ratio ? FormattableString.Invariant($"ratio{ratio:R}")
                    : FormattableString.Invariant($"bay{TargetPitch:R}");
                var headSuffix = TabletopScrewHead == Cap ? "-cap" : "";
                return FormattableString.Invariant($"machine-frame-{Length:R}x{Width:R}x{Height:R}-{pitch}-{FootCount}feet{headSuffix}");
            }
        }
    }

    internal static string[] Modes() => [FixedBay, Proportional];
    internal static string[] TabletopScrewHeads() => [Countersunk, Cap];

    internal static Layout Resolve(double length, double width, double height, string mode,
        double? bayLength, double? bayRatio, string tabletopScrewHead = Countersunk)
    {
        CheckRange(length, 400, 6000, "length_mm");
        CheckRange(width, 300, 2400, "width_mm");
        CheckRange(height, 450, 1800, "height_mm");
        tabletopScrewHead = tabletopScrewHead.ToLowerInvariant();
        if (tabletopScrewHead is not (Countersunk or Cap))
            throw new ArgumentException("tabletop_screw_head 可选 countersunk 或 cap。");

        mode = mode.ToLowerInvariant();
        var span = length - ProfileSize;
        var pitch = mode switch
        {
            FixedBay when bayRatio is null => CheckRange(bayLength ?? DefaultBayLength, 300, 1500, "bay_length_mm"),
            Proportional when bayLength is null =>
                (width - ProfileSize) * CheckRange(bayRatio ?? DefaultBayRatio, 0.75, 3, "bay_ratio"),
            FixedBay => throw new ArgumentException("fixed_bay 模式请省略 bay_ratio。"),
            Proportional => throw new ArgumentException("proportional 模式请省略 bay_length_mm。"),
            _ => throw new ArgumentException("mode 可选 fixed_bay 或 proportional。"),
        };
        var bays = Math.Max(1, (int)Math.Ceiling((span - 0.000001) / pitch));
        if (bays > MaxBays)
            throw new ArgumentException($"当前组合需要 {bays} 格，最多支持 {MaxBays} 格。请增大目标格长或比例。");
        var end = length - ProfileSize / 2;
        var interval = mode == FixedBay ? pitch : span / bays;
        var stations = Enumerable.Range(0, bays).Select(index => ProfileSize / 2 + index * interval).Append(end).ToArray();
        if (mode == FixedBay && bays > 1 && end - stations[^2] < MinEndBay)
            stations[^2] = (stations[^3] + end) / 2;

        return new(length, width, height, mode, pitch, mode == Proportional ? bayRatio ?? DefaultBayRatio : null,
            stations, tabletopScrewHead);
    }

    private static double CheckRange(double value, double minimum, double maximum, string parameter)
    {
        if (!double.IsFinite(value) || value < minimum || value > maximum)
            throw new ArgumentException(FormattableString.Invariant($"{parameter} 可选 {minimum}–{maximum}。"));
        return value;
    }
}
