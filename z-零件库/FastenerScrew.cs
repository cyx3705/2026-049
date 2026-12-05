using System.Globalization;

namespace Compago;

internal static class FastenerScrew
{
    internal static Shape Build(Geometry geometry, string head, double diameterMm, double pitchMm,
        double shankLengthMm, double headHeightMm, double headDiameterMm, double acrossFlatsMm,
        double socketDepthMm, double crownLandDiameterMm, double flangeRimMm, double bearingDiameterMm)
    {
        var radius = diameterMm / 2;
        var endChamfer = pitchMm / 4;
        var shaft = geometry.Cylinder(diameterMm, -shankLengthMm + endChamfer, shankLengthMm - endChamfer);
        var tip = geometry.Frustum(radius - endChamfer, radius, endChamfer, -shankLengthMm);
        var screw = geometry.Fuse(geometry.Fuse(shaft, tip), MakeHead(geometry, head, diameterMm, pitchMm, headHeightMm,
            headDiameterMm, acrossFlatsMm, crownLandDiameterMm, flangeRimMm, bearingDiameterMm));
        if (socketDepthMm > 0)
        {
            var socket = geometry.HexPrism(acrossFlatsMm, socketDepthMm + 1, headHeightMm - socketDepthMm);
            screw = geometry.Cut(screw, socket);
        }
        return screw;
    }

    internal static Shape BuildFromSpec(Geometry geometry, ScrewSpecs.Spec spec)
    {
        var row = spec.Dimensions;
        return Build(geometry, head: row.Head.Id, diameterMm: row.Diameter, pitchMm: row.Pitch,
            shankLengthMm: spec.ShankLength, headHeightMm: row.Height, headDiameterMm: row.HeadDiameter,
            acrossFlatsMm: row.Flats, socketDepthMm: row.SocketDepth, crownLandDiameterMm: row.CrownLandDiameter,
            flangeRimMm: row.FlangeRim, bearingDiameterMm: row.BearingDiameter);
    }

    private static Shape MakeHead(Geometry geometry, string head, double diameterMm, double pitchMm,
        double height, double headDiameterMm, double acrossFlatsMm, double crownLandDiameterMm,
        double flangeRimMm, double bearingDiameterMm)
    {
        var outerRadius = headDiameterMm / 2;
        switch (head)
        {
            case "cap":
                var bevel = Math.Min(pitchMm / 2, (headDiameterMm - acrossFlatsMm * 2 / Math.Sqrt(3)) / 4);
                return geometry.Fuse(geometry.Cylinder(headDiameterMm, 0, height - bevel),
                    geometry.Frustum(outerRadius, outerRadius - bevel, bevel, height - bevel));
            case "countersunk":
                // The 90-degree cone meets the measured head diameter below a short cylindrical rim.
                var shankRadius = diameterMm / 2;
                var coneHeight = outerRadius - shankRadius;
                return geometry.Fuse(geometry.Frustum(shankRadius, outerRadius, coneHeight),
                    geometry.Cylinder(headDiameterMm, coneHeight, height - coneHeight));
            case "round":
                var landRadius = crownLandDiameterMm / 2;
                var center = (height * height + landRadius * landRadius - outerRadius * outerRadius) / (2 * height);
                var sphereRadius = Math.Sqrt(center * center + outerRadius * outerRadius);
                return geometry.Intersect(geometry.Sphere(sphereRadius, center),
                    geometry.Cylinder(headDiameterMm, 0, height));
        }

        var hex = geometry.HexPrism(acrossFlatsMm, height);
        var topRadius = acrossFlatsMm / 2;
        hex = geometry.Intersect(hex, geometry.Frustum(topRadius + Math.Sqrt(3) * height, topRadius, height));
        if (flangeRimMm == 0)
            return hex;

        var bearingRadius = bearingDiameterMm / 2;
        var chamfer = Math.Min(flangeRimMm / 3, outerRadius - bearingRadius);
        var rim = geometry.Fuse(geometry.Frustum(bearingRadius, outerRadius, chamfer),
            geometry.Cylinder(headDiameterMm, chamfer, flangeRimMm - chamfer));
        var shoulder = geometry.Frustum(outerRadius, topRadius, (outerRadius - topRadius) / Math.Sqrt(3), flangeRimMm);
        return geometry.Fuse(hex, geometry.Fuse(rim, shoulder));
    }
}

internal static class ScrewSpecs
{
    internal sealed record Head(string Id, string Title, string Standard, string Reference);
    internal sealed record Row(Head Head, string Size, double Diameter, double Pitch, double Height,
        double HeadDiameter, double Flats, double SocketDepth, decimal[] Lengths,
        int ThreadLength = 0, int FirstPartialLength = 0, double FlangeRim = 0, double BearingDiameter = 0,
        double CrownLandDiameter = 0);
    internal sealed record Spec(Row Dimensions, decimal Length)
    {
        internal Head Head => Dimensions.Head;
        internal bool IncludesHead => Head == Countersunk;
        internal double ShankLength => (double)Length - (IncludesHead ? Dimensions.Height : 0);
        internal double? ThreadLength => Head == Round || (Head == Cap && Dimensions.ThreadLength == 0) ? null :
            Dimensions.FirstPartialLength > 0 && Length >= Dimensions.FirstPartialLength
                ? Dimensions.ThreadLength + (Head == HexBolt && Length > 125 ? 6 : 0)
                : ShankLength;
        internal string Designation => FormattableString.Invariant($"{Dimensions.Size}x{Length:G29}");
        internal string ProductName => $"Screw-{Head.Id}-{Designation}";
    }

    private static readonly Head Cap = new("cap", "内六角圆柱头", "ISO 4762:2004",
        "https://cdn.standards.iteh.ai/samples/34460/06335046afaf46fb8e84d91a3eda001d/ISO-4762-2004.pdf");
    private static readonly Head Countersunk = new("countersunk", "内六角沉头", "ISO 10642:2026",
        "https://www.iso.org/standard/90795.html");
    private static readonly Head Round = new("round", "内六角平圆头", "ISO 7380-1:2022",
        "https://cdn.standards.iteh.ai/samples/78699/a175805085534f98983d6c8aa583a5b0/ISO-7380-1-2022.pdf");
    private static readonly Head Hex = new("hex", "六角头全牙", "ISO 4017:2022",
        "https://cdn.standards.iteh.ai/samples/72585/1179998ddd594550a909d6e13c416f3e/ISO-4017-2022.pdf");
    private static readonly Head HexBolt = new("hex_bolt", "六角头半牙", "ISO 4014:2022",
        "https://cdn.standards.iteh.ai/samples/72579/81f2b1e966b440d7a25f6734e508ea48/ISO-4014-2022.pdf");
    private static readonly Head Flange = new("hex_flange", "六角法兰头", "ISO 4162:2012",
        "https://www.wqjgj.cn/product/luoshuan/falan/786.html");

    // Lengths are curated discrete subsets of the referenced tables.
    private static readonly decimal[] RoundLengths = [6, 8, 10, 12, 14, 16, 20, 25, 30, 35, 40, 45, 50, 55];
    private static readonly decimal[] NominalLengths = [2.5m, 3, 4, 5, 6, 8, 10, 12, 16, 20, 25, 30, 35, 40, 45, 50, 55, 60, 65,
        70, 80, 90, 100, 110, 120, 130, 140, 150];

    private static readonly Row[] Rows =
    [
        Socket(Cap, 1.6, .35, 3, 1.6, 1.5, .7, 2.5m, 16, 15),
        Socket(Cap, 2, .4, 3.8, 2, 1.5, 1, 3, 20, 16, 20),
        Socket(Cap, 2.5, .45, 4.5, 2.5, 2, 1.1, 4, 25, 17, 25),
        Socket(Cap, 3, .5, 5.5, 3, 2.5, 1.3, 5, 40, 18, 25),
        Socket(Cap, 4, .7, 7, 4, 3, 2, 6, 50, 20, 30),
        Socket(Cap, 5, .8, 8.5, 5, 4, 2.5, 6, 60, 22, 30),
        Socket(Cap, 6, 1, 10, 6, 5, 3, 8, 70, 24, 35),
        Socket(Cap, 8, 1.25, 13, 8, 6, 4, 10, 80, 28, 40),
        Socket(Cap, 10, 1.5, 16, 10, 8, 5, 12, 100, 32, 45),
        Socket(Cap, 12, 1.75, 18, 12, 10, 6, 20, 100, 36, 55),
        Socket(Cap, 16, 2, 24, 16, 14, 8, 20, 100),
        Socket(Countersunk, 2, .4, 4.09, 1.13, 1.3, .75, 5, 16),
        Socket(Countersunk, 2.5, .45, 5.08, 1.408, 1.5, 1, 6, 20),
        Socket(Countersunk, 3, .5, 5.81, 1.522, 2, 1.1, 8, 30, 18, 30),
        Socket(Countersunk, 4, .7, 7.96, 2.121, 2.5, 1.4, 10, 40, 20, 30),
        Socket(Countersunk, 5, .8, 10.07, 2.669, 3, 1.75, 12, 50, 22, 40),
        Socket(Countersunk, 6, 1, 12.16, 3.218, 4, 2.2, 12, 60, 24, 45),
        Socket(Countersunk, 8, 1.25, 16.43, 4.366, 5, 2.9, 16, 80, 28, 50),
        Socket(Countersunk, 10, 1.5, 20.69, 5.563, 6, 3.5, 20, 100, 32, 55),
        Socket(Countersunk, 12, 1.75, 24.81, 6.711, 8, 4.3, 25, 100, 36, 65),
        Socket(Countersunk, 16, 2, 30.61, 7.874, 10, 4.8, 35, 100, 48, 80),
        Socket(Countersunk, 20, 2.5, 36.75, 9.037, 12, 5.6, 40, 100, 60, 100),
        Socket(Round, 3, .5, 5.7, 1.65, 2, 1.04, 6, 16, crownLand: 2.6),
        Socket(Round, 4, .7, 7.6, 2.2, 2.5, 1.3, 8, 20, crownLand: 3.8),
        Socket(Round, 5, .8, 9.5, 2.75, 3, 1.56, 10, 25, crownLand: 5),
        Socket(Round, 6, 1, 10.5, 3.3, 4, 2.08, 12, 30, crownLand: 6),
        Socket(Round, 8, 1.25, 14, 4.4, 5, 2.6, 16, 40, crownLand: 7.7),
        Socket(Round, 10, 1.5, 17.5, 5.5, 6, 3.12, 20, 50, crownLand: 10),
        Socket(Round, 12, 1.75, 21, 6.6, 8, 4.16, 25, 55, crownLand: 12),
        External(Hex, 3, .5, 5.5, 2, 6, 30),
        External(Hex, 4, .7, 7, 2.8, 8, 40),
        External(Hex, 5, .8, 8, 3.5, 10, 50),
        External(Hex, 6, 1, 10, 4, 12, 60),
        External(Hex, 8, 1.25, 13, 5.3, 16, 80),
        External(Hex, 10, 1.5, 16, 6.4, 20, 100),
        External(Hex, 12, 1.75, 18, 7.5, 25, 120),
        External(Hex, 16, 2, 24, 10, 35, 150),
        External(Hex, 20, 2.5, 30, 12.5, 40, 150),
        External(Hex, 24, 3, 36, 15, 50, 150),
        External(HexBolt, 5, .8, 8, 3.5, 25, 50, 16),
        External(HexBolt, 6, 1, 10, 4, 30, 60, 18),
        External(HexBolt, 8, 1.25, 13, 5.3, 40, 80, 22),
        External(HexBolt, 10, 1.5, 16, 6.4, 45, 100, 26),
        External(HexBolt, 12, 1.75, 18, 7.5, 50, 120, 30),
        External(HexBolt, 16, 2, 24, 10, 65, 150, 38),
        External(HexBolt, 20, 2.5, 30, 12.5, 80, 150, 46),
        External(HexBolt, 24, 3, 36, 15, 90, 150, 54),
        External(Flange, 5, .8, 7, 5.6, 25, 50, 16, 11.4, 1, 9.4),
        External(Flange, 6, 1, 8, 6.8, 30, 60, 18, 13.6, 1.1, 11.6),
        External(Flange, 8, 1.25, 10, 8.5, 35, 80, 22, 17, 1.2, 14.9),
        External(Flange, 10, 1.5, 13, 9.7, 45, 100, 26, 20.8, 1.5, 18.7),
        External(Flange, 12, 1.75, 15, 11.9, 55, 120, 30, 24.7, 1.8, 22.5),
        External(Flange, 16, 2, 21, 15.1, 65, 120, 38, 32.8, 2.4, 30.6),
    ];

    internal static string[] Heads() => Rows.Select(row => row.Head.Id).Distinct().ToArray();
    internal static string[] Sizes() => Rows.OrderBy(row => row.Diameter).Select(row => row.Size).Distinct().ToArray();
    internal static string[] Lengths() => Rows.SelectMany(row => row.Lengths).Distinct().Order()
        .Select(length => length.ToString(CultureInfo.InvariantCulture)).ToArray();

    internal static Spec Resolve(string size, string length, string head)
    {
        var row = ResolveRow(size, head);
        if (!decimal.TryParse(length, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var l) || !row.Lengths.Contains(l))
            throw new ArgumentException($"{row.Head.Title} {row.Size} 的公称长度可选 "
                + $"{string.Join("、", row.Lengths.Select(value => value.ToString(CultureInfo.InvariantCulture)))} mm。");
        return new(row, l);
    }

    internal static Row ResolveRow(string size, string head)
    {
        var family = Rows.Where(row => string.Equals(row.Head.Id, head, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (family.Length == 0)
            throw new ArgumentException($"头型 {head} 未收录，可选 {string.Join("、", Heads())}。");
        return family.FirstOrDefault(row => string.Equals(row.Size, size, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"{family[0].Head.Title}未收录 {size}，直径可选 {string.Join("、", family.Select(row => row.Size))}。");
    }

    private static Row Socket(Head head, double diameter, double pitch, double headDiameter, double height,
        double socket, double depth, decimal min, int max, int b = 0, int firstPartial = 0, double crownLand = 0) =>
        new(head, Size(diameter), diameter, pitch, height, headDiameter, socket, depth,
            (head == Round ? RoundLengths : NominalLengths).Where(length => length >= min && length <= max).ToArray(),
            b, firstPartial, CrownLandDiameter: crownLand);

    private static Row External(Head head, double diameter, double pitch, double flats, double height,
        int min, int max, int b = 0, double flangeDiameter = 0, double rim = 0, double bearing = 0) =>
        new(head, Size(diameter), diameter, pitch, height, flangeDiameter, flats, 0,
            NominalLengths.Where(length => length >= min && length <= max).ToArray(), b, b > 0 ? min : 0, rim, bearing);

    private static string Size(double diameter) => FormattableString.Invariant($"M{diameter}");
}
