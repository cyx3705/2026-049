namespace Compago;

internal static class BearingSpecs
{
    internal const string DeepGrooveBall = "deep_groove_ball";
    internal const string AngularContactBall = "angular_contact_ball";
    internal const string CylindricalRoller = "cylindrical_roller";
    private const string ProductPages = "https://www.nsk.com/engineering/products/bearings/ball-bearings/"
        + "deep-groove-ball-bearings/single-row-deep-groove-ball-bearings/";

    internal sealed record SizeRow(string BasicDesignation, int Bore, int Outside, double Width, double Chamfer,
        int ElementCount, double ElementDiameter, string? Reference = null,
        double? ContactAngle = null, NuSection? Nu = null)
    {
        internal string Size => FormattableString.Invariant($"{Bore}x{Outside}x{Width}");
        internal string ProductReference => Reference ?? $"{ProductPages}{BasicDesignation}-apn.html";
    }

    internal sealed record NuSection(double InnerRaceDiameter, double OuterFlangeBore, double RollerLength);
    internal sealed record Closure(string Id, string Suffix, string? PartName, string? Material);
    internal sealed record Family(string Type, string Title, string ProductStem, string Catalog,
        SizeRow[] Sizes, Closure[] Closures);

    internal sealed record Spec(Family Family, SizeRow Dimensions, Closure Closure)
    {
        internal string Type => Family.Type;
        internal string Designation => Dimensions.BasicDesignation + Closure.Suffix;
        internal string FileToken => Designation.Replace(' ', '-');
        internal string ProductName => $"{Family.ProductStem}-{FileToken}";
    }

    private static readonly Closure Open = new("open", "", null, null);
    private static readonly Closure[] Closures =
    [
        Open,
        new("shield", "ZZ", "MetalShield", "steel"),
        new("seal", "DDU", "RubberSeal", "rubber"),
    ];

    // NSK product data: d, D, B, minimum chamfer, number of balls and ball diameter.
    private static readonly SizeRow[] DeepGrooveSizes =
    [
        new("6000", 10, 26, 8, 0.3, 7, 4.762),
        new("6200", 10, 30, 9, 0.6, 8, 4.762),
        new("6201", 12, 32, 10, 0.6, 7, 5.953),
        new("6202", 15, 35, 11, 0.6, 8, 5.953, "https://www.nsk.com/eu-en/engineering/6202zz-apn.html"),
        new("6203", 17, 40, 12, 0.6, 8, 6.747),
        new("6204", 20, 47, 14, 1.0, 8, 7.938),
        new("6005", 25, 47, 12, 0.6, 10, 6.350, "https://www.nsk.com/my-en/engineering/6005ddu-apn.html"),
        new("6205", 25, 52, 15, 1.0, 9, 7.938),
        new("6305", 25, 62, 17, 1.1, 8, 10.319),
        new("6206", 30, 62, 16, 1.0, 9, 9.525),
    ];

    // SKF envelope and nominal contact angle. Rolling-element sizes and counts are reference geometry.
    private static readonly SizeRow[] AngularSizes =
    [
        new("7204 BECBP", 20, 47, 14, 1.0, 9, 7.0,
            "https://www.skf.com/uk/products/rolling-bearings/ball-bearings/angular-contact-ball-bearings/single-row-angular-contact-ball-bearings/productid-7204%20BECBP",
            ContactAngle: 40),
        new("7205 BECBP", 25, 52, 15, 1.0, 10, 7.5,
            "https://www.skf.com/kr/productinfo/productid-7205%20BECBP", ContactAngle: 40),
        new("7206 BECBP", 30, 62, 16, 1.0, 10, 9.0,
            "https://www.emarketplace.in.skf.com/angular-contact-ball-bearing/7206-becbp", ContactAngle: 40),
    ];

    private static readonly SizeRow[] NuSizes =
    [
        new("NU 204 ECP", 20, 47, 14, 1.0, 12, 7.25,
            "https://www.emarketplace.in.skf.com/cylindrical-roller-bearing/nu-204-ecp",
            Nu: new(26.5, 38.6, 9.2)),
        new("NU 205 ECP", 25, 52, 15, 1.0, 12, 7.5,
            "https://www.emarketplace.in.skf.com/cylindrical-roller-bearing/nu-205-ecp",
            Nu: new(31.5, 43.3, 10)),
        new("NU 206 ECP", 30, 62, 16, 1.0, 12, 8.75,
            "https://www.emarketplace.in.skf.com/cylindrical-roller-bearing/nu-206-ecp",
            Nu: new(37.5, 51.5, 10.6)),
    ];

    private static readonly Family[] Families =
    [
        new(DeepGrooveBall, "深沟球轴承", "DeepGrooveBallBearing", "NSK", DeepGrooveSizes, Closures),
        new(AngularContactBall, "单列角接触球轴承", "AngularContactBallBearing", "SKF", AngularSizes, [Open]),
        new(CylindricalRoller, "NU 型圆柱滚子轴承", "NuCylindricalRollerBearing", "SKF", NuSizes, [Open]),
    ];

    internal static string[] Types() => Families.Select(family => family.Type).ToArray();
    internal static string[] Sizes() => Families.SelectMany(family => family.Sizes).Select(row => row.Size).Distinct().ToArray();
    internal static string[] ClosureIds() => Families.SelectMany(family => family.Closures).Select(closure => closure.Id).Distinct().ToArray();

    internal static Spec Resolve(string type, string size, string closure)
    {
        var family = Families.SingleOrDefault(candidate => string.Equals(candidate.Type, type, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"轴承截面 {type} 未收录，可选 {string.Join("、", Types())}。");
        var row = family.Sizes.SingleOrDefault(candidate => string.Equals(candidate.Size, size, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"{family.Title}未收录 {size}，可选 {string.Join("、", family.Sizes.Select(row => row.Size))}。");
        var selected = family.Closures.SingleOrDefault(candidate => string.Equals(candidate.Id, closure, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"{family.Title}端部未收录 {closure}，可选 {string.Join("、", family.Closures.Select(item => item.Id))}。");
        return new(family, row, selected);
    }
}
