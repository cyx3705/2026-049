using static Compago.SketchEdge;

namespace Compago;

internal static class ReciprocatingSeal
{
    private static readonly double Tan20 = Math.Tan(20 * Math.PI / 180);
    private static readonly double Tan35 = Math.Tan(35 * Math.PI / 180);
    private static readonly double Tan30 = 1 / Math.Sqrt(3);
    private static readonly double Tan75 = 2 + Math.Sqrt(3);

    internal static Shape Build(Geometry geometry, double grooveRadiusMm, SketchEdge[] contour) =>
        geometry.RevolveMeridian(grooveRadiusMm, contour);

    // Parametric meridians for GB/T 10708.1/.2/.3 measured from groove radius and lower mounting face.
    internal static SketchEdge[] WiperAB(double delta, double h, double s, double lipOff, double tipRatio)
    {
        double c = s / 14, ci = s / 7, tipX = -delta / 2 + lipOff / 2, tipY = h * tipRatio;
        double xSlope = -0.8 * s - (tipY - h) * Tan20;
        double ySlope = tipY - (-tipX - s) / Tan20;
        if (ySlope >= ci)
        {
            return
            [
                LineAt(-c, 0), LineAt(0, c), LineAt(0, h - c), LineAt(-c, h), LineAt(-0.8 * s, h),
                LineAt(xSlope, tipY), LineAt(tipX, tipY), LineAt(-s, ySlope), LineAt(-s, ci), LineAt(-s + ci, 0),
            ];
        }
        double y0 = -ySlope;
        return
        [
            LineAt(-c, y0), LineAt(0, y0 + c), LineAt(0, y0 + h - c), LineAt(-c, y0 + h), LineAt(-0.8 * s, y0 + h),
            LineAt(xSlope, y0 + tipY), LineAt(tipX, y0 + tipY), LineAt(-s, 0), LineAt(-s, y0 - ci), LineAt(-s + ci, y0),
        ];
    }

    internal static SketchEdge[] WiperC(double delta, double h, double s, double lipOff, double sealLipOff)
    {
        double sealX = -delta / 2 + sealLipOff / 2, lipX = -delta / 2 + lipOff / 2;
        double xOut = sealX + s, c0 = h / 15, yCham = h / 5, tipY = 5 * h / 3;
        double xSlopeTop = lipX + s / 4, x5 = xSlopeTop + (tipY - h) * Tan30;
        double y8 = (lipX + tipY * Tan30 - sealX + yCham * Tan35) / (Tan30 + Tan35);
        double x8 = sealX + (y8 - yCham) * Tan35;
        double rxR = xOut - 1.75, rxL = xOut - 3.75, ry = 0.8, dRx = ry * Tan30;
        return
        [
            LineAt(xOut - c0, 0), LineAt(xOut, c0), LineAt(xOut, yCham), LineAt(0, yCham + xOut / Tan30),
            LineAt(0, h), LineAt(x5, h), LineAt(xSlopeTop, tipY), LineAt(lipX, tipY),
            LineAt(x8, y8), LineAt(sealX, yCham), LineAt(sealX, c0), LineAt(sealX + c0, 0),
            LineAt(rxL, 0), LineAt(rxL + dRx, ry), LineAt(rxR - dRx, ry), LineAt(rxR, 0),
        ];
    }

    internal static SketchEdge[] YSeal(double h, double s, double s1, double heelOff, double lipOff)
    {
        double x0 = heelOff / 2, x1 = x0 - s1, xMid = (x0 + x1) / 2;
        double lipShift = lipOff / 2 - (x0 + (s - s1) / 2);
        double vSpan = h / 3 * Tan20, dTip = (s / 2 - s1 / 6 - vSpan) / (1 + Math.Sqrt(2));
        double tipY = h - dTip, dPeak = dTip * Math.Sqrt(2);
        double y0 = tipY - (s - s1) / 2 * Tan75;
        double vShift = lipShift * ((2 * h / 3 - y0) / (tipY - y0));
        double vInL = xMid - s1 / 6 + vShift, vInR = xMid + s1 / 6 + vShift;
        double tipL = xMid - s / 2 + lipShift, tipR = xMid + s / 2 + lipShift;
        return
        [
            LineAt(x0, y0), LineAt(x0, 0), LineAt(x1, 0), LineAt(x1, y0),
            LineAt(tipL, tipY), LineAt(tipL + dTip, h), LineAt(tipL + dTip + dPeak, h),
            LineAt(vInL, 2 * h / 3), LineAt(vInR, 2 * h / 3),
            LineAt(tipR - dTip - dPeak, h), LineAt(tipR - dTip, h), LineAt(tipR, tipY),
        ];
    }

    internal static SketchEdge[] DrumG(double h, double s, double s1, double outerOff)
    {
        double xMax = outerOff / 2, midY = h / 2, tan = (s - s1) / h, theta = Math.Atan(tan);
        double ptX = xMax - s * (1 - Math.Cos(theta)), ptY = midY + s * Math.Sin(theta);
        double xOut = ptX - (h - ptY) * tan, xIn = xOut - s1, xMid = (xIn + xOut) / 2;
        double xMin = 2 * xMid - xMax, ptLX = 2 * xMid - ptX;
        double tLY = midY + s * Math.Sin(theta / 2), tLX = xMin + s * (1 - Math.Cos(theta / 2));
        return
        [
            ArcAt(xMin, midY, tLX, tLY), LineAt(ptLX, ptY), LineAt(xIn, h), LineAt(xOut, h),
            ArcAt(ptX, ptY, xMax, midY), LineAt(ptX, h - ptY), LineAt(xOut, 0), LineAt(xIn, 0),
            ArcAt(ptLX, h - ptY, tLX, h - tLY),
        ];
    }

    internal static SketchEdge[] ChevronS(double h, double s3, double s13, double outerOff)
    {
        double r = h / 5, baseX = outerOff / 2 - s3;
        double dx1 = 2 * s3 - 3 * s13, dy1 = 3 * r, len1 = Math.Sqrt(dx1 * dx1 + dy1 * dy1);
        double nx1 = dy1 / len1, ny1 = dx1 / len1;
        double cxTop = s13 + dx1 / 3 - r / nx1, cyTop = 4 * r;
        double aTop = (Math.Atan2(ny1, nx1) + Math.PI / 2) / 2;

        double len2 = Math.Sqrt(s13 * s13 + r * r), nx2 = r / len2, ny2 = s13 / len2;
        double c1 = r + nx1 * s13 + ny1 * 5 * r, c2 = r + nx2 * s3 + ny2 * 3 * r;
        double det = nx1 * ny2 - ny1 * nx2;
        double cxSh = (c1 * ny2 - ny1 * c2) / det, cySh = (nx1 * c2 - c1 * nx2) / det;
        double p2x = cxSh - r * nx1, p2y = cySh - r * ny1, p3x = cxSh - r * nx2, p3y = cySh - r * ny2;
        double aSh = (Math.Atan2(p2y - cySh, p2x - cxSh) + Math.Atan2(p3y - cySh, p3x - cxSh)) / 2;

        double cy5 = 2 * r + (r * len2 - r * r) / s13, cxCr2 = s3 - r;
        double p6x = cxCr2 + r * nx2, p6y = cy5 - r * ny2;
        double aCr2 = Math.Atan2(p6y - cy5, p6x - cxCr2) / 2;

        double m4 = -nx2 / ny2, dk = 3 * r + (nx2 * s3 - r) / ny2 - cy5;
        double qa = 1 + m4 * m4, qb = -2 * s3 + 2 * m4 * dk, qc = s3 * s3 + dk * dk - r * r;
        double cx4 = (-qb - Math.Sqrt(Math.Max(0, qb * qb - 4 * qa * qc))) / (2 * qa), cy4 = m4 * cx4 + dk + cy5;
        double p4x = cx4 + r * nx2, p4y = cy4 + r * ny2;
        double aCr1 = (Math.Atan2(p4y - cy4, p4x - cx4) + Math.Atan2(cy5 - cy4, s3 - cx4)) / 2;

        return
        [
            ArcAt(baseX + cxTop, 5 * r, baseX + cxTop + r * Math.Cos(aTop), cyTop + r * Math.Sin(aTop)),
            LineAt(baseX + cxTop + r * nx1, cyTop + r * ny1),
            ArcAt(baseX + p2x, p2y, baseX + cxSh + r * Math.Cos(aSh), cySh + r * Math.Sin(aSh)),
            LineAt(baseX + p3x, p3y),
            ArcAt(baseX + p4x, p4y, baseX + cx4 + r * Math.Cos(aCr1), cy4 + r * Math.Sin(aCr1)),
            ArcAt(baseX + s3, cy5, baseX + cxCr2 + r * Math.Cos(aCr2), cy5 + r * Math.Sin(aCr2)),
            LineAt(baseX + p6x, p6y),
            ArcAt(baseX + p3x, h - p3y, baseX + cxSh + r * Math.Cos(aSh), h - cySh - r * Math.Sin(aSh)),
            LineAt(baseX + p2x, h - p2y),
            ArcAt(baseX + cxTop + r * nx1, h - cyTop - r * ny1, baseX + cxTop + r * Math.Cos(aTop), h - cyTop - r * Math.Sin(aTop)),
            LineAt(baseX + cxTop, 0),
            LineAt(baseX, 0),
            LineAt(baseX, h),
        ];
    }
}

internal static class SealSpecs
{
    internal sealed record Row(string Type, string Size, double GrooveRadius, Func<SketchEdge[]> Contour,
        Dictionary<string, double> Dimensions)
    {
        internal string Name => $"seal-{Type}-{Size}";
        internal string Standard => Type switch
        {
            "FA" or "FB" or "FC" => "GB/T 10708.3-2000",
            "Y_piston" or "Y_rod" => "GB/T 10708.1-2000",
            "G" or "S" => "GB/T 10708.2-2000",
            _ => throw new InvalidDataException(Type)
        };
    }

    private static readonly double[] RodDiameters =
    [
        6, 8, 10, 12, 14, 16, 18, 20, 22, 25, 28, 32, 36, 40, 45, 50, 56, 60, 63,
        70, 80, 90, 100, 110, 125, 140, 160, 180, 200, 220, 250, 280, 320, 360,
    ];

    internal static readonly Row[] Rows = BuildRows();

    internal static string[] Types() => Rows.Select(r => r.Type).Distinct().ToArray();

    internal static Row Resolve(string type, string size)
    {
        var family = Rows.Where(r => string.Equals(r.Type, type, StringComparison.OrdinalIgnoreCase)).ToArray();
        return family.FirstOrDefault(r => string.Equals(r.Size, size, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException(family.Length == 0 ? $"密封型式可选 {string.Join("、", Types())}"
                : $"{type} 未收录 {size}。规格可选 {string.Join("、", family.Select(r => r.Size))}");
    }

    private static Row[] BuildRows()
    {
        List<Row> rows = [];

        // FA / FB / FC dust seals (GB/T 10708.3-2000, L == h). FA/FB share section thickness S by groove Delta.
        double WiperS(double delta) => delta switch { 8 => 3.5, 10 => 4.3, 15 => 6.5, 20 => 8.7, _ => throw new InvalidDataException() };
        void AddWiper(string type, double h, double delta, double lipOff, double[] inners,
            double? customS = null, double? sealLipOff = null)
        {
            double s = customS ?? WiperS(delta);
            foreach (var inner in inners)
            {
                double outer = inner + delta;
                double effectiveLip = type == "FA" && inner == 180 ? -12.5 : lipOff;
                Dictionary<string, double> dims = new() { ["s"] = s, ["h"] = h, ["lip"] = inner + effectiveLip, ["land"] = outer };
                if (sealLipOff is double sealOff) dims["sealLip"] = inner + sealOff;
                Func<SketchEdge[]> contour = type == "FC"
                    ? () => ReciprocatingSeal.WiperC(delta, h, s, effectiveLip, sealLipOff!.Value)
                    : () => ReciprocatingSeal.WiperAB(delta, h, s, effectiveLip, type == "FA" ? 4.0 / 3 : 5.0 / 3);
                rows.Add(new(type, FormattableString.Invariant($"{inner:R}x{outer:R}x{h:R}"), outer / 2, contour, dims));
            }
        }

        AddWiper("FA", 5, 8, -1.4, RodDiameters[..4]);
        AddWiper("FA", 5, 8, -1.5, RodDiameters[4..16]);
        AddWiper("FA", 6.3, 10, -2, RodDiameters[16..22]);
        AddWiper("FA", 9.5, 15, -2.5, RodDiameters[22..29]);
        AddWiper("FA", 12.5, 20, -3, RodDiameters[29..]);

        AddWiper("FB", 5, 8, -1.4, RodDiameters[..3]);
        AddWiper("FB", 7, 10, -1.5, RodDiameters[3..11]);
        AddWiper("FB", 7, 10, -2, RodDiameters[11..22]);
        AddWiper("FB", 9, 15, -2.5, RodDiameters[22..29]);
        AddWiper("FB", 12, 20, -3, RodDiameters[29..]);

        AddWiper("FC", 4, 6, -1.2, RodDiameters[..9], 4.2, -0.8);
        AddWiper("FC", 5, 8, -1.5, RodDiameters[9..16], 5.5, -1.0);
        AddWiper("FC", 6, 10, -1.8, RodDiameters[16..22], 6.8, -1.2);
        AddWiper("FC", 8.5, 15, -2.2, RodDiameters[22..29], 9.8, -1.6);
        AddWiper("FC", 11, 20, -2.6, RodDiameters[29..], 13.2, -1.8);

        // Y_piston and Y_rod seals (GB/T 10708.1-2000) share cross-section S/S1/L/H by groove Delta.
        var ySections = new Dictionary<double, (double L, double S, double S1, double H, double Lip, double Heel)>
        {
            [8] = (5, 5.0, 3.5, 4.4, 1.0, -0.5),
            [10] = (6.3, 6.2, 4.4, 5.6, 1.2, -0.6),
            [15] = (9.5, 9.0, 6.7, 8.5, 1.5, -0.8),
            [20] = (12.5, 11.8, 9.0, 11.3, 1.8, -1.0),
            [25] = (16, 14.7, 11.3, 14.8, 2.2, -1.2),
            [30] = (20, 17.8, 13.5, 18.5, 2.8, -1.5),
            [40] = (25, 23.3, 18.0, 23.0, 3.5, -2.0),
        };
        void AddY(string type, double delta, double[] primaries, double? h = null, double? lip = null, double? heel = null,
            double? specialOuter = null, double? specialInner = null)
        {
            bool piston = type == "Y_piston";
            var b = ySections[delta];
            double uh = h ?? b.H, uLip = lip ?? (piston ? b.Lip : -b.Lip), uHeel = heel ?? (piston ? b.Heel : -b.Heel);
            double sectionLip = Math.Abs(uLip), sectionHeel = -Math.Abs(uHeel);
            foreach (var primary in primaries)
            {
                var (inner, outer) = piston
                    ? (specialOuter == primary ? specialInner!.Value : primary - delta, primary)
                    : (primary, primary + delta);
                var refD = piston ? outer : inner;
                var size = piston ? $"{outer:R}x{inner:R}x{b.L:R}" : $"{inner:R}x{outer:R}x{b.L:R}";
                rows.Add(new(type, FormattableString.Invariant($"{size}"), outer / 2,
                    () => ReciprocatingSeal.YSeal(uh, b.S, b.S1, sectionHeel, sectionLip), new()
                    {
                        ["s"] = b.S, ["s1"] = b.S1, ["h"] = uh, ["lip"] = refD + uLip, ["heel"] = refD + uHeel,
                    }));
            }
        }

        AddY("Y_piston", 25, [125, 140, 160, 180, 200, 220, 250]);
        AddY("Y_piston", 30, [200, 220, 250, 280, 320, 360]);
        AddY("Y_piston", 40, [400, 450, 500]);
        AddY("Y_piston", 8, [12, 16]);
        AddY("Y_piston", 8, [20, 25, 32, 40], lip: 1.1, heel: -0.6);
        AddY("Y_piston", 10, [20, 25, 32, 40, 50, 63]);
        AddY("Y_piston", 10, [56], lip: 1.5);
        AddY("Y_piston", 15, [50, 56, 63, 70, 80, 90, 100, 110], specialOuter: 70, specialInner: 65);
        AddY("Y_piston", 20, [70, 80, 90, 100, 110, 125, 140, 160, 180]);

        AddY("Y_rod", 25, RodDiameters[26..29]);
        AddY("Y_rod", 30, RodDiameters[29..32]);
        AddY("Y_rod", 40, RodDiameters[32..], lip: -3.3);
        AddY("Y_rod", 10, RodDiameters[11..16]);
        AddY("Y_rod", 8, RodDiameters[..11], h: 4.6);
        AddY("Y_rod", 15, [56, 63, 70, 80, 90]);
        AddY("Y_rod", 20, RodDiameters[22..26]);

        // G (drum) and S (chevron) seals (GB/T 10708.2-2000) share all 38 groove sizes and outer envelopes.
        (double L, double Delta, double H, double S, double S1, double OuterOff, double S3, double S13, double[] Inners)[] gs =
        [
            (10, 8, 6.5, 4.6, 3.4, 0.6, 4.7, 2.5, [17, 24, 32]),
            (12.5, 10, 8.5, 5.7, 4.2, 0.7, 5.8, 3.2, [15, 22, 30, 40, 46, 53]),
            (20, 15, 14.5, 8.4, 6.5, 0.9, 8.5, 4.5, [35, 41, 48, 55, 65, 75, 85, 95]),
            (25, 20, 18.0, 11.0, 8.7, 1.0, 11.2, 5.5, [60, 70, 80, 90, 105, 120, 140, 160]),
            (32, 25, 24.0, 13.7, 10.8, 1.3, 13.9, 7.0, [100, 115, 135, 155]),
            (36, 30, 28.0, 16.5, 12.9, 1.5, 16.7, 8.6, [170, 190, 220, 250, 290, 330]),
            (50, 40, 40.0, 21.8, 17.5, 1.8, 22.0, 12.0, [360, 410, 460]),
        ];
        foreach (var g in gs)
            foreach (var inner in g.Inners)
            {
                var outer = inner + g.Delta;
                var size = FormattableString.Invariant($"{outer:R}x{inner:R}x{g.L:R}");
                rows.Add(new("G", size, outer / 2, () => ReciprocatingSeal.DrumG(g.H, g.S, g.S1, g.OuterOff),
                    new() { ["h"] = g.H, ["s"] = g.S, ["s1"] = g.S1, ["outer"] = outer + g.OuterOff }));
                rows.Add(new("S", size, outer / 2, () => ReciprocatingSeal.ChevronS(g.H, g.S3, g.S13, g.OuterOff),
                    new() { ["h"] = g.H, ["s"] = g.S, ["s1"] = g.S1, ["s3"] = g.S3, ["s13"] = g.S13, ["outer"] = outer + g.OuterOff }));
            }
        return rows.ToArray();
    }
}
