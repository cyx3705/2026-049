using System.Globalization;
using Compago.ModelApi;

namespace Compago;

public static class HexNut
{
    public sealed record Parameter(string Name, string Description, bool Required);

    public static Parameter Diameter { get; } = new("diameter_mm", "公制螺纹公称直径（mm），如 10；微型可选 0.6 或 0.8", true);
    public static Parameter Pitch { get; } = new("pitch_mm", "螺距（mm），如 1.25；省略时选该直径的标准粗牙", false);
    public static Parameter Type { get; } = new("type", "A/B/C 普通型、thin 无倒角薄型、micro 微型、high 2 型加高、flange 六角法兰面、nylon 尼龙锁紧", true);

    public sealed record Model<TSolid>(TSolid Metal, NylonInsert<TSolid>? Insert = null);
    public sealed record NylonInsert<TSolid>(TSolid Solid, double Z, double Height, double Diameter);

    // 尺寸单位为 mm，螺母底面在 Z = 0；孔径采用公称螺纹大径包络。
    public static Model<TSolid> Build<TSolid>(
        IGeometry<TSolid> geometry,
        double acrossFlatsMm,
        double thicknessMm,
        double holeDiameterMm,
        bool chamferEnds,
        double? flangeOutsideDiameterMm = null,
        double? flangeBearingDiameterMm = null,
        double? flangeRimThicknessMm = null,
        double? nylonMetalHeightMm = null)
    {
        var flange = (flangeOutsideDiameterMm, flangeBearingDiameterMm, flangeRimThicknessMm);
        if (nylonMetalHeightMm is { } metalHeight)
        {
            if (flange is not (null, null, null))
                throw new ArgumentException("尼龙锁紧型不能同时指定法兰尺寸。");
            return BuildNylonNut(geometry, acrossFlatsMm, thicknessMm, holeDiameterMm, metalHeight);
        }

        var body = flange switch
        {
            (null, null, null) => BuildMetalBody(geometry, acrossFlatsMm, thicknessMm, holeDiameterMm, chamferEnds),
            (double outsideDiameter, double bearingDiameter, double rimThickness) => DrillThrough(
                geometry, FlangedStock(geometry, acrossFlatsMm, thicknessMm, outsideDiameter, bearingDiameter, rimThickness),
                holeDiameterMm, thicknessMm),
            _ => throw new ArgumentException("请同时指定法兰外径、承压面直径和法兰边厚。"),
        };
        return new(body);
    }

    public static TSolid BuildMetalBody<TSolid>(IGeometry<TSolid> geometry,
        double acrossFlatsMm, double thicknessMm, double holeDiameterMm, bool chamferEnds)
    {
        var blank = HexStock(geometry, acrossFlatsMm, thicknessMm, chamferEnds, chamferEnds);
        return DrillThrough(geometry, blank, holeDiameterMm, thicknessMm);
    }

    private static TSolid DrillThrough<TSolid>(IGeometry<TSolid> geometry, TSolid blank, double diameter, double height) =>
        geometry.Cut(blank, geometry.Cylinder(diameter, -1, height + 2));

    private static TSolid HexStock<TSolid>(IGeometry<TSolid> geometry, double flats, double height, bool bottom, bool top)
    {
        var chamferSlope = Math.Sqrt(3); // tan(60°)，锥面与端面成 30°。
        var hex = geometry.HexPrism(flats, height);
        var radius = flats / 2;
        var expanded = radius + chamferSlope * height;
        if (bottom)
            hex = geometry.Intersect(hex, geometry.Frustum(radius, expanded, height));
        if (top)
            hex = geometry.Intersect(hex, geometry.Frustum(expanded, radius, height));
        return hex;
    }

    private static TSolid FlangedStock<TSolid>(IGeometry<TSolid> geometry, double flats, double height,
        double outsideDiameter, double bearingDiameter, double rimThickness)
    {
        var hex = HexStock(geometry, flats, height, bottom: false, top: true);
        var rimRadius = outsideDiameter / 2;
        var bearingRadius = bearingDiameter / 2;
        var bottomCut = Math.Min(rimThickness / 3, rimRadius - bearingRadius);
        var lower = geometry.Frustum(bearingRadius, rimRadius, bottomCut);
        var rim = geometry.Cylinder(outsideDiameter, bottomCut, rimThickness - bottomCut);
        var upper = geometry.Frustum(rimRadius, flats / 2, (rimRadius - flats / 2) / Math.Sqrt(3), rimThickness);
        return geometry.Fuse(hex, geometry.Fuse(geometry.Fuse(lower, rim), upper));
    }

    private static Model<TSolid> BuildNylonNut<TSolid>(
        IGeometry<TSolid> geometry, double flats, double height, double bore, double hexHeight)
    {
        var collarHeight = height - hexHeight;
        // 目录给出总高和金属螺纹段高度，套圈和嵌件座按名义尺寸构造。
        var collarDiameter = flats * 0.94;
        var insertZ = hexHeight + collarHeight * 0.35;
        var insertHeight = collarHeight * 0.65;
        var insertDiameter = bore + (collarDiameter - bore) * 0.55;
        var hex = HexStock(geometry, flats, hexHeight, bottom: true, top: true);
        var collar = geometry.Frustum(flats / 2, collarDiameter / 2, collarHeight, hexHeight);
        var metal = DrillThrough(geometry, geometry.Fuse(hex, collar), bore, height);
        metal = geometry.Cut(metal, geometry.Cylinder(insertDiameter, insertZ, insertHeight + 1));
        var ring = DrillThrough(geometry, geometry.Cylinder(insertDiameter, 0, insertHeight), bore, insertHeight);
        return new(metal, new(ring, insertZ, insertHeight, insertDiameter));
    }
}

public static class HexNutSpecs
{
    public sealed record Spec(string? Standard, string DimensionsReference, string Type, string Size, string? Grade, bool Fine,
        decimal Diameter, decimal Pitch, decimal Thickness, decimal AcrossFlats, FlangeDimensions? Flange = null,
        decimal? MetalHeight = null)
    {
        public string Thread => FormattableString.Invariant($"{Size}x{Pitch:G29}");
        public bool HasExternalChamfer => Type != "thin";
        public string ProductName => Standard is not null
            ? $"Nut {Standard} {Thread} {Grade}"
            : Type == "micro" ? $"Nut {Thread} Prime Miniatures" : $"Nut {Thread} thin unchamfered";
    }

    public sealed record FlangeDimensions(decimal OutsideDiameter, decimal BearingDiameter, decimal RimThickness);

    // The two pitch series give the same s nominal and m max for the included regular/thin
    // sizes: GB/T 6170 and 6171 (regular), GB/T 6172.1 and 6173 (thin). GB/T 41 is coarse only.
    private sealed record Row(decimal Diameter, decimal CoarsePitch, decimal Flats,
        decimal Regular, decimal? Thin = null, decimal? GradeC = null, decimal[]? FinePitches = null)
    {
        public string Size => "M" + Diameter.ToString(CultureInfo.InvariantCulture);
    }

    private static readonly Row[] Rows =
    [
        // Prime Miniatures open hex nuts, catalog item 141476696030.
        new(.6m, .15m, 1m, .6m),
        new(.8m, .2m, 1.3m, .8m),
        new(1.6m, .35m, 3.2m, 1.3m, 1m),
        new(2m, .4m, 4m, 1.6m, 1.2m),
        new(2.5m, .45m, 5m, 2m, 1.6m),
        new(3m, .5m, 5.5m, 2.4m, 1.8m),
        new(3.5m, .6m, 6m, 2.8m, 2m),
        new(4m, .7m, 7m, 3.2m, 2.2m),
        new(5m, .8m, 8m, 4.7m, 2.7m, 5.6m),
        new(6m, 1m, 10m, 5.2m, 3.2m, 6.4m),
        new(8m, 1.25m, 13m, 6.8m, 4m, 7.9m, [1m]),
        new(10m, 1.5m, 16m, 8.4m, 5m, 9.5m, [1m, 1.25m]),
        new(12m, 1.75m, 18m, 10.8m, 6m, 12.2m, [1.25m, 1.5m]),
        new(14m, 2m, 21m, 12.8m, 7m, 13.9m, [1.5m]),
        new(16m, 2m, 24m, 14.8m, 8m, 15.9m, [1.5m]),
        new(18m, 2.5m, 27m, 15.8m, 9m, 16.9m, [1.5m]),
        new(20m, 2.5m, 30m, 18m, 10m, 19m, [1.5m, 2m]),
        new(22m, 2.5m, 34m, 19.4m, 11m, 20.2m, [1.5m]),
        new(24m, 3m, 36m, 21.5m, 12m, 22.3m, [2m]),
        new(27m, 3m, 41m, 23.8m, 13.5m, 24.7m, [2m]),
        new(30m, 3.5m, 46m, 25.6m, 15m, 26.4m, [2m]),
        new(33m, 3.5m, 50m, 28.7m, 16.5m, 29.5m, [2m]),
        new(36m, 4m, 55m, 31m, 18m, 31.9m, [3m]),
        new(39m, 4m, 60m, 33.4m, 19.5m, 34.3m, [3m]),
        new(42m, 4.5m, 65m, 34m, 21m, 34.9m, [3m]),
        new(45m, 4.5m, 70m, 36m, 22.5m, 36.9m, [3m]),
        new(48m, 5m, 75m, 38m, 24m, 38.9m, [3m]),
        new(52m, 5m, 80m, 42m, 26m, 42.9m, [4m]),
        new(56m, 5.5m, 85m, 45m, 28m, 45.9m, [4m]),
        new(60m, 5.5m, 90m, 48m, 30m, 48.9m, [4m]),
        new(64m, 6m, 95m, 51m, 32m, 52.4m, [4m]),
    ];

    private sealed record SizeChoice(string Name, Row Row, decimal Pitch);
    private static readonly SizeChoice[] Choices = Rows.SelectMany(row =>
        new[] { new SizeChoice(row.Size, row, row.CoarsePitch) }.Concat(
            (row.FinePitches ?? []).Select(pitch =>
                new SizeChoice(FormattableString.Invariant($"{row.Size}x{pitch:G29}"), row, pitch)))).ToArray();

    // Coarse and fine use the same outer dimensions where both are listed. A zero-length array permits coarse only.
    private sealed record FamilyRow(decimal Diameter, decimal Thickness, decimal[] FinePitches,
        bool Coarse = true, decimal? Flats = null, FlangeDimensions? Flange = null, decimal? MetalHeight = null);
    private sealed record Family(string CoarseStandard, string FineStandard, FamilyRow[] Rows);

    private static readonly Dictionary<string, Family> Families = new(StringComparer.OrdinalIgnoreCase)
    {
        ["high"] = new("GB/T 6175-2016", "GB/T 6176-2016",
        [
            new(5m, 5.1m, []), new(6m, 5.7m, []), new(8m, 7.5m, [1m]),
            new(10m, 9.3m, [1m, 1.25m]), new(12m, 12m, [1.25m, 1.5m]), new(14m, 14.1m, [1.5m]),
            new(16m, 16.4m, [1.5m]), new(18m, 17.6m, [1.5m], Coarse: false),
            new(20m, 20.3m, [1.5m, 2m]), new(22m, 21.8m, [1.5m], Coarse: false),
            new(24m, 23.9m, [2m]), new(27m, 26.7m, [2m], Coarse: false),
            new(30m, 28.6m, [2m]), new(33m, 32.5m, [2m], Coarse: false), new(36m, 34.7m, [3m]),
        ]),
        ["flange"] = new("GB/T 6177.1-2016", "GB/T 6177.2-2016",
        [
            new(5m, 5m, [], Flange: new(11.8m, 9.8m, 1m)),
            new(6m, 6m, [], Flange: new(14.2m, 12.2m, 1.1m)),
            new(8m, 8m, [1m], Flange: new(17.9m, 15.8m, 1.2m)),
            new(10m, 10m, [1m, 1.25m], Flats: 15m, Flange: new(21.8m, 19.6m, 1.5m)),
            new(12m, 12m, [1.25m, 1.5m], Flange: new(26m, 23.8m, 1.8m)),
            new(14m, 14m, [1.5m], Flange: new(29.9m, 27.6m, 2.1m)),
            new(16m, 16m, [1.5m], Flange: new(34.5m, 31.9m, 2.4m)),
            new(20m, 20m, [1.5m], Flange: new(42.8m, 39.9m, 3m)),
        ]),
        ["nylon"] = new("GB/T 889.1-2015", "GB/T 889.2-2016",
        [
            new(3m, 4.5m, [], MetalHeight: 2.15m), new(4m, 6m, [], MetalHeight: 2.9m),
            new(5m, 6.8m, [], MetalHeight: 4.4m), new(6m, 8m, [], MetalHeight: 4.9m),
            new(8m, 9.5m, [1m], MetalHeight: 6.44m),
            new(10m, 11.9m, [1m, 1.25m], MetalHeight: 8.04m),
            new(12m, 14.9m, [1.25m, 1.5m], MetalHeight: 10.37m),
            new(14m, 17m, [1.5m], MetalHeight: 12.1m), new(16m, 19.1m, [1.5m], MetalHeight: 14.1m),
            new(20m, 22.8m, [1.5m], MetalHeight: 16.9m), new(24m, 27.1m, [2m], MetalHeight: 20.2m),
            new(30m, 32.6m, [2m], MetalHeight: 24.3m), new(36m, 38.9m, [3m], MetalHeight: 29.4m),
        ]),
    };

    public static string[] Sizes() => Choices.Select(choice => choice.Name).ToArray();
    public static string[] Types() => ["A", "B", "C", "thin", "micro", .. Families.Keys];

    public static string ThreadSize(double diameter, double? pitch)
    {
        var nominal = FormattableString.Invariant($"M{diameter:R}");
        if (pitch is null || Rows.Any(row => (double)row.Diameter == diameter && (double)row.CoarsePitch == pitch.Value))
            return nominal;
        return FormattableString.Invariant($"{nominal}x{pitch.Value:R}");
    }

    public static Spec Resolve(string size, string type)
    {
        var choice = Array.Find(Choices, candidate => candidate.Name.Equals(size, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"没有螺纹规格 {size}。请选择 {string.Join("、", Sizes())}。");
        var row = choice.Row;
        type = Types().FirstOrDefault(value => value.Equals(type, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"未知类型 {type}。请选择 {string.Join("、", Types())}。");

        var pitch = choice.Pitch;
        bool fine = pitch != row.CoarsePitch;
        string regularGrade = row.Diameter <= 16 ? "A" : "B";
        if (Families.TryGetValue(type, out var family))
        {
            var familyRow = Array.Find(family.Rows, candidate => candidate.Diameter == row.Diameter);
            if (familyRow is null || !(fine ? familyRow.FinePitches.Contains(pitch) : familyRow.Coarse))
            {
                var sizes = Choices.Where(candidate => family.Rows.Any(item => item.Diameter == candidate.Row.Diameter
                    && (candidate.Pitch == candidate.Row.CoarsePitch ? item.Coarse : item.FinePitches.Contains(candidate.Pitch))));
                throw new ArgumentException($"type={type} 没有 {choice.Name} 规格。目录螺纹可选 {string.Join("、", sizes.Select(item => item.Name))}。");
            }

            string familyStandard = fine ? family.FineStandard : family.CoarseStandard;
            return new(familyStandard, familyStandard, type, row.Size, regularGrade, fine, row.Diameter, pitch,
                familyRow.Thickness, familyRow.Flats ?? row.Flats, familyRow.Flange, familyRow.MetalHeight);
        }

        if (row.Thin is null)
        {
            if (type != "micro")
                throw new ArgumentException($"{row.Size} 使用供应商微型系列，请选 type=micro。");
            return new(null, "Prime Miniatures", type, row.Size, null, false, row.Diameter, pitch, row.Regular, row.Flats);
        }
        if (type == "micro")
            throw new ArgumentException("微型系列可选 M0.6、M0.8。");

        if ((type is "A" or "B") && type != regularGrade)
            throw new ArgumentException($"{row.Size} 普通型的产品等级为 {regularGrade}。请使用 type={regularGrade}。");
        if (type == "C" && row.GradeC is null)
            throw new ArgumentException($"GB/T 41-2016 没有 {row.Size} C 级规格。");

        if (type == "C" && fine)
            throw new ArgumentException(FormattableString.Invariant(
                $"GB/T 41-2016 C 级使用粗牙。请填 diameter_mm={row.Diameter:G29} 并省略 pitch_mm。"));

        if (type == "thin")
        {
            bool unchamferedStandard = !fine && row.Diameter <= 10;
            string reference = unchamferedStandard ? "GB/T 6174-2016" : fine ? "GB/T 6173-2015" : "GB/T 6172.1-2016";
            return new(unchamferedStandard ? reference : null, reference, type, row.Size,
                unchamferedStandard ? "B" : null, fine, row.Diameter, pitch, row.Thin.Value, row.Flats);
        }

        var (standard, height, grade) = type switch
        {
            "C" => ("GB/T 41-2016", row.GradeC!.Value, "C"),
            _ => (fine ? "GB/T 6171-2016" : "GB/T 6170-2015", row.Regular, regularGrade),
        };
        return new(standard, standard, type, row.Size, grade, fine, row.Diameter, pitch, height, row.Flats);
    }
}
