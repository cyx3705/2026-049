using System.Globalization;

namespace Compago;

internal static class StandardBearingHousing
{
    internal const string DefaultEndCover = "none";

    internal enum HousingFamily
    {
        Ucp,
        Ucpa,
        Ucf,
        Ucfl,
        Ucfc,
        Uct,
        Sn500,
        Bk,
        Bf,
        Ek,
        Ef,
        Fk,
        Ff,
    }

    internal enum EndCoverMode
    {
        None,
        Through,
        Closed,
    }

    internal sealed record HousingModelSpec(
        string Designation,
        HousingFamily Family,
        string FamilyLabel,
        string Standard,
        string MatchedBearing,
        double ShaftDiameterMm,
        double BearingOutsideMm,
        double BearingWidthMm,
        double InnerWidthMm,
        double RaceOffsetMm,
        double BodyLengthXMm,
        double BodyWidthYMm,
        double BodyHeightZMm,
        double CenterHeightMm,
        double BoltPitchMm,
        double BoltHoleMm,
        double SlotLengthMm,
        double FlangeThicknessMm,
        double SeatDepthMm,
        double PilotDiameterMm,
        double PilotDepthMm,
        double CounterboreDiameterMm,
        double CounterboreDepthMm,
        double BallDiameterMm,
        int BallCount,
        double LockScrewMm,
        double GreaseThreadMm)
    {
        internal bool IsStanding => Family is HousingFamily.Ucp or HousingFamily.Ucpa
            or HousingFamily.Sn500 or HousingFamily.Bk or HousingFamily.Bf or HousingFamily.Ek or HousingFamily.Ef;
    }

    internal sealed record HousingSpec(
        HousingModelSpec Model,
        bool IncludeBearing,
        EndCoverMode EndCover)
    {
        internal string EndCoverId => EndCover switch
        {
            EndCoverMode.Through => "through",
            EndCoverMode.Closed => "closed",
            _ => "none",
        };

        internal string ProductName => (IncludeBearing, EndCover) switch
        {
            (true, EndCoverMode.None) => Model.Designation,
            (false, EndCoverMode.None) => $"{Model.Designation}-Housing",
            (true, _) => $"{Model.Designation}-{EndCoverId}",
            (false, _) => $"{Model.Designation}-Housing-{EndCoverId}",
        };

        internal bool IsStanding => Model.IsStanding;

        internal bool IsInsertUnit => Model.Family is HousingFamily.Ucp or HousingFamily.Ucpa
            or HousingFamily.Ucf or HousingFamily.Ucfl or HousingFamily.Ucfc or HousingFamily.Uct;

        internal bool SupportsEndCover => IsInsertUnit || Model.Family == HousingFamily.Sn500;
    }

    private sealed record UcInsertRow(
        string Code,
        double DShaft,
        double DOuter,
        double BInner,
        double COuter,
        double SRaceOffset,
        double BallDia,
        int BallCount,
        double SetScrewM,
        double GreaseM);

    private static readonly UcInsertRow[] UcInserts =
    [
        new("201", 12, 47, 31.0, 17, 12.7, 7.938, 8, 5, 6),
        new("202", 15, 47, 31.0, 17, 12.7, 7.938, 8, 5, 6),
        new("203", 17, 47, 31.0, 17, 12.7, 7.938, 8, 5, 6),
        new("204", 20, 47, 31.0, 17, 12.7, 7.938, 8, 6, 6),
        new("205", 25, 52, 34.1, 17, 14.3, 7.938, 9, 6, 6),
        new("206", 30, 62, 38.1, 19, 15.9, 9.525, 9, 6, 6),
        new("207", 35, 72, 42.9, 20, 17.5, 11.112, 9, 8, 6),
        new("208", 40, 80, 49.2, 21, 19.0, 11.906, 9, 8, 6),
        new("209", 45, 85, 49.2, 22, 19.0, 12.700, 9, 8, 6),
        new("210", 50, 90, 51.6, 22, 19.0, 12.700, 10, 10, 6),
        new("211", 55, 100, 55.6, 25, 22.2, 14.288, 10, 10, 8),
        new("212", 60, 110, 65.1, 27, 25.4, 15.875, 10, 10, 8),
        new("213", 65, 120, 65.1, 27, 25.4, 16.669, 10, 10, 8),
        new("214", 70, 125, 74.6, 29, 30.2, 17.462, 10, 12, 8),
        new("215", 75, 130, 77.8, 30, 33.3, 17.462, 11, 12, 8),
    ];

    private static readonly Dictionary<string, UcInsertRow> UcByCode =
        UcInserts.ToDictionary(r => r.Code, StringComparer.Ordinal);

    internal static readonly HousingModelSpec[] Catalog = BuildCatalog();

    private static readonly Dictionary<string, HousingModelSpec> ByDesignation =
        Catalog.ToDictionary(m => m.Designation, StringComparer.OrdinalIgnoreCase);

    internal static readonly string[] AllowedModels = Catalog.Select(m => m.Designation).ToArray();
    internal static readonly string[] AllowedEndCovers = ["none", "through", "closed"];

    private static HousingModelSpec[] BuildCatalog()
    {
        var list = new List<HousingModelSpec>(144);
        const string gbt7810 = "GB/T 7810-2017 / ISO 3228";
        const string gbt7813 = "GB/T 7813-2008 / ISO 113";
        const string jisScrew = "JIS B 1192 / FA 丝杠支撑座";

        // 1. UCP201–UCP215 (立式带座外球面球轴承): (code, H, L, A, J, N, N1, H1, H2)
        (string Code, double H, double L, double A, double J, double N, double N1, double H1, double H2)[] ucpRows =
        [
            ("201", 30.2, 127, 38, 95, 13, 19, 14, 62),
            ("202", 30.2, 127, 38, 95, 13, 19, 14, 62),
            ("203", 30.2, 127, 38, 95, 13, 19, 14, 62),
            ("204", 33.3, 127, 38, 95, 13, 19, 14, 65),
            ("205", 36.5, 140, 38, 105, 13, 19, 15, 71),
            ("206", 42.9, 165, 48, 121, 17, 21, 17, 83),
            ("207", 47.6, 167, 48, 127, 17, 21, 18, 93),
            ("208", 49.2, 184, 54, 137, 17, 21, 18, 98),
            ("209", 54.0, 190, 54, 146, 17, 22, 20, 108),
            ("210", 57.2, 206, 60, 159, 20, 25, 21, 114),
            ("211", 63.5, 219, 60, 171, 20, 25, 22, 126),
            ("212", 69.8, 241, 70, 184, 20, 25, 25, 138),
            ("213", 76.2, 265, 70, 203, 25, 29, 27, 150),
            ("214", 79.4, 266, 72, 210, 25, 31, 27, 156),
            ("215", 82.6, 275, 74, 217, 25, 31, 28, 163),
        ];
        foreach (var r in ucpRows)
        {
            var uc = UcByCode[r.Code];
            list.Add(new($"UCP{r.Code}", HousingFamily.Ucp, "立式带座外球面球轴承", gbt7810, $"UC{r.Code}",
                uc.DShaft, uc.DOuter, uc.COuter, uc.BInner, uc.SRaceOffset,
                r.L, r.A, r.H2, r.H, r.J, r.N, r.N1, r.H1, r.A / 2.0, 0, 0, 0, 0,
                uc.BallDia, uc.BallCount, uc.SetScrewM, uc.GreaseM));
        }

        // 2. UCF201–UCF215 (方形四孔法兰带座外球面球轴承): (code, L, J, A2, A1, A0, N)
        (string Code, double L, double J, double A2, double A1, double A0, double N)[] ucfRows =
        [
            ("201", 86, 64, 15, 11, 33.3, 12),
            ("202", 86, 64, 15, 11, 33.3, 12),
            ("203", 86, 64, 15, 11, 33.3, 12),
            ("204", 86, 64, 15, 12, 33.3, 12),
            ("205", 95, 70, 16, 14, 35.7, 12),
            ("206", 108, 83, 18, 14, 40.2, 12),
            ("207", 117, 92, 19, 16, 44.4, 14),
            ("208", 130, 102, 21, 16, 51.2, 16),
            ("209", 137, 105, 22, 16, 52.2, 16),
            ("210", 143, 111, 22, 18, 54.6, 16),
            ("211", 162, 130, 25, 20, 58.4, 19),
            ("212", 175, 143, 29, 20, 68.7, 19),
            ("213", 187, 149, 30, 22, 69.7, 19),
            ("214", 193, 152, 31, 22, 75.4, 19),
            ("215", 200, 159, 34, 22, 78.5, 19),
        ];
        foreach (var r in ucfRows)
        {
            var uc = UcByCode[r.Code];
            list.Add(new($"UCF{r.Code}", HousingFamily.Ucf, "方形四孔法兰带座外球面球轴承", gbt7810, $"UC{r.Code}",
                uc.DShaft, uc.DOuter, uc.COuter, uc.BInner, uc.SRaceOffset,
                r.L, r.L, r.A0, 0, r.J, r.N, 0, r.A1, r.A2, 0, 0, 0, 0,
                uc.BallDia, uc.BallCount, uc.SetScrewM, uc.GreaseM));
        }

        // 3. UCFL201–UCFL215 (菱形两孔法兰带座外球面球轴承): (code, H, L, J, A2, A1, A0, N)
        (string Code, double H, double L, double J, double A2, double A1, double A0, double N)[] ucflRows =
        [
            ("201", 113, 60, 90, 15, 11, 33.3, 12),
            ("202", 113, 60, 90, 15, 11, 33.3, 12),
            ("203", 113, 60, 90, 15, 11, 33.3, 12),
            ("204", 113, 60, 90, 15, 11, 33.3, 12),
            ("205", 130, 68, 99, 16, 13, 35.7, 16),
            ("206", 148, 80, 117, 18, 13, 40.2, 16),
            ("207", 161, 90, 130, 19, 14, 44.4, 16),
            ("208", 175, 100, 144, 21, 15, 51.2, 16),
            ("209", 188, 108, 148, 22, 16, 52.2, 19),
            ("210", 197, 115, 157, 22, 16, 54.6, 19),
            ("211", 224, 130, 184, 25, 18, 58.4, 19),
            ("212", 250, 140, 202, 29, 18, 68.7, 23),
            ("213", 258, 155, 210, 30, 20, 69.7, 23),
            ("214", 265, 160, 216, 31, 20, 75.4, 23),
            ("215", 275, 165, 225, 34, 22, 78.5, 23),
        ];
        foreach (var r in ucflRows)
        {
            var uc = UcByCode[r.Code];
            list.Add(new($"UCFL{r.Code}", HousingFamily.Ucfl, "菱形两孔法兰带座外球面球轴承", gbt7810, $"UC{r.Code}",
                uc.DShaft, uc.DOuter, uc.COuter, uc.BInner, uc.SRaceOffset,
                r.L, r.H, r.A0, 0, r.J, r.N, 0, r.A1, r.A2, 0, 0, 0, 0,
                uc.BallDia, uc.BallCount, uc.SetScrewM, uc.GreaseM));
        }

        // 4. UCT201–UCT215 (滑块式带座外球面球轴承): (code, L, H, H1, H2, N, N1, A, A2)
        (string Code, double L, double H, double H1, double H2, double N, double N1, double A, double A2)[] uctRows =
        [
            ("201", 94, 89, 76, 51, 19, 12, 32, 21),
            ("202", 94, 89, 76, 51, 19, 12, 32, 21),
            ("203", 94, 89, 76, 51, 19, 12, 32, 21),
            ("204", 94, 89, 76, 51, 19, 12, 32, 21),
            ("205", 97, 89, 76, 51, 19, 12, 32, 21),
            ("206", 113, 102, 89, 56, 19, 12, 37, 24),
            ("207", 129, 102, 89, 64, 19, 13, 37, 30),
            ("208", 144, 114, 102, 83, 19, 16, 49, 35),
            ("209", 144, 117, 102, 83, 19, 16, 49, 35),
            ("210", 149, 117, 102, 86, 19, 16, 49, 35),
            ("211", 171, 146, 130, 95, 25, 19, 64, 41),
            ("212", 194, 146, 130, 102, 32, 19, 64, 42),
            ("213", 224, 167, 151, 111, 32, 22, 70, 44),
            ("214", 224, 167, 151, 111, 32, 22, 70, 46),
            ("215", 232, 167, 151, 111, 32, 22, 70, 48),
        ];
        foreach (var r in uctRows)
        {
            var uc = UcByCode[r.Code];
            list.Add(new($"UCT{r.Code}", HousingFamily.Uct, "滑块式带座外球面球轴承", gbt7810, $"UC{r.Code}",
                uc.DShaft, uc.DOuter, uc.COuter, uc.BInner, uc.SRaceOffset,
                r.L, r.H, r.A, r.H2, r.H1, r.N, r.N1, r.A2, 0, 0, 0, 0, 0,
                uc.BallDia, uc.BallCount, uc.SetScrewM, uc.GreaseM));
        }

        // 5. UCFC201–UCFC215 (带凸台圆形四孔法兰带座外球面球轴承): (code, L, J, H3, A2, A1, A0, N, spigotDepth)
        (string Code, double L, double J, double H3, double A2, double A1, double A0, double N, double Spigot)[] ucfcRows =
        [
            ("201", 100, 78, 62, 15, 7, 33.3, 12, 7),
            ("202", 100, 78, 62, 15, 7, 33.3, 12, 7),
            ("203", 100, 78, 62, 15, 7, 33.3, 12, 7),
            ("204", 100, 78, 62, 15, 7, 33.3, 12, 7),
            ("205", 115, 90, 70, 16, 7, 35.7, 12, 7),
            ("206", 125, 100, 80, 18, 8, 40.2, 12, 8),
            ("207", 135, 110, 90, 19, 9, 44.4, 14, 9),
            ("208", 145, 120, 100, 21, 9, 51.2, 14, 9),
            ("209", 160, 132, 105, 22, 10, 52.2, 16, 10),
            ("210", 165, 138, 110, 22, 10, 54.6, 16, 10),
            ("211", 185, 150, 125, 25, 12, 58.4, 19, 12),
            ("212", 195, 160, 135, 29, 14, 68.7, 19, 14),
            ("213", 205, 170, 145, 30, 14, 69.7, 19, 14),
            ("214", 215, 177, 150, 31, 14, 75.4, 19, 14),
            ("215", 220, 184, 160, 34, 16, 78.5, 19, 16),
        ];
        foreach (var r in ucfcRows)
        {
            var uc = UcByCode[r.Code];
            list.Add(new($"UCFC{r.Code}", HousingFamily.Ucfc, "带止口圆形法兰带座外球面球轴承", gbt7810, $"UC{r.Code}",
                uc.DShaft, uc.DOuter, uc.COuter, uc.BInner, uc.SRaceOffset,
                r.L, r.L, r.A0, 0, r.J, r.N, 0, r.A1 + 4, r.A2, r.H3, r.Spigot, 0, 0,
                uc.BallDia, uc.BallCount, uc.SetScrewM, uc.GreaseM));
        }

        // 6. UCPA201–UCPA210 (窄型底孔立式带座外球面球轴承): (code, H, L, A, J, H2, threadM)
        (string Code, double H, double L, double A, double J, double H2, double ThreadM)[] ucpaRows =
        [
            ("201", 30.2, 76, 38, 52, 62, 10),
            ("202", 30.2, 76, 38, 52, 62, 10),
            ("203", 30.2, 76, 38, 52, 62, 10),
            ("204", 30.2, 76, 38, 52, 62, 10),
            ("205", 36.5, 84, 38, 56, 72, 10),
            ("206", 42.9, 94, 48, 66, 84, 14),
            ("207", 47.6, 110, 48, 80, 95, 14),
            ("208", 49.2, 116, 54, 84, 100, 14),
            ("209", 54.0, 120, 54, 90, 108, 14),
            ("210", 57.2, 130, 60, 94, 116, 16),
        ];
        foreach (var r in ucpaRows)
        {
            var uc = UcByCode[r.Code];
            list.Add(new($"UCPA{r.Code}", HousingFamily.Ucpa, "窄型底孔立式带座外球面球轴承", gbt7810, $"UC{r.Code}",
                uc.DShaft, uc.DOuter, uc.COuter, uc.BInner, uc.SRaceOffset,
                r.L, r.A, r.H2, r.H, r.J, r.ThreadM, 0, 14, r.A / 2.0, 0, 0, 0, 0,
                uc.BallDia, uc.BallCount, uc.SetScrewM, uc.GreaseM));
        }

        // 7. SN505–SN518 (GB/T 7813-2008 剖分式立式轴承座，配 12xxK 调心球轴承 + H2xx 紧定套):
        // (name, bearingName, dShaft, D, brgW, L, A, J, H, H0, g, Ccap, CaSeat, N, N1, d3Seal, ballD, z)
        (string Name, string Brg, double d, double D, double Bw, double L, double A, double J, double H, double H0,
            double g, double Ccap, double Ca, double N, double N1, double d3, double dw, int z)[] snRows =
        [
            ("SN505", "1205K+H205", 20, 52, 15, 165, 46, 130, 40, 75, 22, 67, 25, 15, 20, 31, 6.35, 13),
            ("SN506", "1206K+H206", 25, 62, 16, 185, 52, 150, 50, 90, 22, 77, 30, 15, 20, 38, 7.144, 14),
            ("SN507", "1207K+H207", 30, 72, 17, 185, 52, 150, 50, 95, 25, 82, 33, 15, 20, 43, 7.938, 15),
            ("SN508", "1208K+H208", 35, 80, 18, 205, 60, 170, 60, 110, 25, 85, 33, 15, 20, 48, 8.731, 15),
            ("SN509", "1209K+H209", 40, 85, 19, 205, 60, 170, 60, 112, 25, 85, 31, 15, 20, 53, 8.731, 16),
            ("SN510", "1210K+H210", 45, 90, 20, 205, 60, 170, 60, 115, 25, 90, 33, 15, 20, 58, 8.731, 17),
            ("SN511", "1211K+H211", 50, 100, 21, 255, 70, 210, 70, 130, 28, 95, 33, 18, 23, 64, 9.525, 17),
            ("SN512", "1212K+H212", 55, 110, 22, 255, 70, 210, 70, 135, 30, 105, 38, 18, 23, 69, 10.319, 17),
            ("SN513", "1213K+H213", 60, 120, 23, 275, 80, 230, 80, 150, 30, 110, 43, 18, 23, 75, 11.112, 18),
            ("SN515", "1215K+H215", 65, 130, 25, 280, 80, 230, 80, 155, 30, 115, 41, 18, 23, 80, 11.906, 18),
            ("SN516", "1216K+H216", 70, 140, 26, 315, 90, 260, 95, 175, 32, 120, 43, 22, 27, 86, 12.700, 18),
            ("SN517", "1217K+H217", 75, 150, 28, 320, 90, 260, 95, 185, 32, 125, 46, 22, 27, 92, 13.494, 18),
            ("SN518", "1218K+H218", 80, 160, 30, 345, 100, 290, 100, 195, 35, 145, 62.4, 22, 27, 98, 14.288, 18),
        ];
        foreach (var r in snRows)
        {
            list.Add(new(r.Name, HousingFamily.Sn500, "剖分式立式轴承座", gbt7813, r.Brg,
                r.d, r.D, r.Bw, r.Bw + 12, r.Bw / 2.0,
                r.L, r.Ccap, r.H0, r.H, r.J, r.N, r.N1, r.g, r.Ca, r.d3, 0, 0, 0,
                r.dw, r.z, 0, r.D >= 100 ? 8 : 6));
        }

        // 8. BK10–BK40 (立式滚珠丝杠固定端支撑座) & BF10–BF40 (立式浮动端支撑座)
        // (size, dBK, brgBK, D_bk, w_bk, dw_bk, z_bk, dBF, brgBF, D_bf, w_bf, dw_bf, z_bf, B, H, h, B_bk_L, B_bf_L, B1, H1, P, C1, C2, X, Y, Z)
        (int Sz, double dBk, string BrgBk, double DBk, double WBk, double DwBk, int ZBk,
            double dBf, string BrgBf, double DBf, double WBf, double DwBf, int ZBf,
            double B, double H, double h, double LBk, double LBf, double B1, double H1, double P,
            double C1, double C2, double X, double Y, double Z)[] bkBfRows =
        [
            (10, 10, "7000A×2(DF)", 26, 8, 4.762, 10, 8, "608ZZ", 22, 7, 3.969, 7, 60, 39, 22, 25, 20, 34, 32.5, 46, 13, 6, 6.6, 10.8, 5),
            (12, 12, "7001A×2(DF)", 28, 8, 4.762, 10, 10, "6000ZZ", 26, 8, 4.762, 7, 60, 43, 25, 25, 20, 34, 32.5, 46, 13, 6, 6.6, 10.8, 5),
            (15, 15, "7002A×2(DF)", 32, 9, 4.762, 11, 15, "6002ZZ", 32, 9, 4.762, 9, 70, 48, 28, 27, 20, 40, 38, 54, 15, 6, 6.6, 11, 6.5),
            (17, 17, "7203A×2(DF)", 40, 12, 6.747, 10, 17, "6203ZZ", 40, 12, 6.747, 8, 86, 64, 39, 35, 23, 50, 55, 68, 19, 8, 9, 14, 8.5),
            (20, 20, "7004A×2(DF)", 42, 12, 6.350, 11, 20, "6004ZZ", 42, 12, 6.350, 9, 88, 60, 34, 35, 26, 52, 50, 70, 19, 8, 9, 14, 8.5),
            (25, 25, "7205A×2(DF)", 52, 15, 7.938, 11, 25, "6205ZZ", 52, 15, 7.938, 9, 106, 80, 48, 42, 30, 64, 70, 85, 22, 10, 11, 17.5, 11),
            (30, 30, "7206A×2(DF)", 62, 16, 9.525, 11, 30, "6206ZZ", 62, 16, 9.525, 9, 128, 89, 51, 45, 32, 76, 78, 102, 23, 11, 14, 20, 13),
            (35, 35, "7207A×2(DF)", 72, 17, 11.112, 12, 35, "6207ZZ", 72, 17, 11.112, 9, 140, 96, 52, 50, 32, 88, 79, 114, 26, 12, 14, 20, 13),
            (40, 40, "7208A×2(DF)", 80, 18, 11.906, 12, 40, "6208ZZ", 80, 18, 11.906, 9, 160, 110, 60, 61, 37, 100, 90, 130, 33, 14, 18, 26, 17.5),
        ];
        foreach (var r in bkBfRows)
        {
            list.Add(new($"BK{r.Sz}", HousingFamily.Bk, "立式固定端丝杠支撑座", jisScrew, r.BrgBk,
                r.dBk, r.DBk, r.WBk, 2 * r.WBk + 4, r.WBk,
                r.B, r.LBk, r.H, r.h, r.P, r.X, 0, r.C2, r.B1, r.H1, r.C1, r.Y, r.Z,
                r.DwBk, r.ZBk, 0, 0));
        }
        foreach (var r in bkBfRows)
        {
            list.Add(new($"BF{r.Sz}", HousingFamily.Bf, "立式支撑端丝杠支撑座", jisScrew, r.BrgBf,
                r.dBf, r.DBf, r.WBf, r.WBf, r.WBf / 2.0,
                r.B, r.LBf, r.H, r.h, r.P, r.X, 0, r.LBf, r.B1, r.H1, 0, r.Y, r.Z,
                r.DwBf, r.ZBf, 0, 0));
        }

        // 9. EK06–EK20 & EF06–EF20 (低重心矩形固定/浮动丝杠支撑座)
        // (sz, dEk, brgEk, DEk, WEk, DwEk, ZEk, dEf, brgEf, DEf, WEf, DwEf, ZEf, L_Ek, L_Ef, B, H, h, H1, P, X, Y, Z)
        (int Sz, double dEk, string BrgEk, double DEk, double WEk, double DwEk, int ZEk,
            double dEf, string BrgEf, double DEf, double WEf, double DwEf, int ZEf,
            double LEk, double LEf, double B, double H, double h, double H1, double P, double X, double Y, double Z)[] ekEfRows =
        [
            (6, 6, "706A×2(DF)", 17, 6, 3.0, 9, 6, "606ZZ", 17, 6, 3.0, 7, 20, 12, 42, 25, 13, 20, 30, 5.5, 9.5, 6),
            (8, 8, "708A×2(DF)", 22, 7, 3.969, 9, 6, "606ZZ", 17, 6, 3.0, 7, 23, 14, 52, 32, 26, 17, 38, 6.6, 11, 12),
            (10, 10, "7000A×2(DF)", 26, 8, 4.762, 10, 8, "608ZZ", 22, 7, 3.969, 7, 24, 20, 70, 43, 35, 25, 52, 9, 14, 14),
            (12, 12, "7001A×2(DF)", 28, 8, 4.762, 10, 10, "6000ZZ", 26, 8, 4.762, 7, 24, 20, 70, 43, 35, 25, 52, 9, 14, 14),
            (15, 15, "7002A×2(DF)", 32, 9, 4.762, 11, 15, "6002ZZ", 32, 9, 4.762, 9, 25, 20, 80, 49, 40, 30, 60, 11, 17, 15),
            (20, 20, "7004A×2(DF)", 42, 12, 6.350, 11, 20, "6004ZZ", 42, 12, 6.350, 9, 42, 26, 95, 58, 47.5, 30, 75, 11, 17, 15),
        ];
        foreach (var r in ekEfRows)
        {
            var tag = r.Sz < 10 ? $"0{r.Sz}" : r.Sz.ToString(CultureInfo.InvariantCulture);
            list.Add(new($"EK{tag}", HousingFamily.Ek, "低重心固定端丝杠支撑座", jisScrew, r.BrgEk,
                r.dEk, r.DEk, r.WEk, 2 * r.WEk + 4, r.WEk,
                r.B, r.LEk, r.H, r.h, r.P, r.X, 0, 6, r.LEk, r.B * 0.62, r.H1, r.Y, r.Z,
                r.DwEk, r.ZEk, 0, 0));
        }
        foreach (var r in ekEfRows)
        {
            var tag = r.Sz < 10 ? $"0{r.Sz}" : r.Sz.ToString(CultureInfo.InvariantCulture);
            list.Add(new($"EF{tag}", HousingFamily.Ef, "低重心支撑端丝杠支撑座", jisScrew, r.BrgEf,
                r.dEf, r.DEf, r.WEf, r.WEf, r.WEf / 2.0,
                r.B, r.LEf, r.H, r.h, r.P, r.X, 0, r.LEf, r.LEf, r.B * 0.62, r.H1, r.Y, r.Z,
                r.DwEf, r.ZEf, 0, 0));
        }

        // 10. FK08–FK30 & FF08–FF30 (圆形法兰固定/浮动丝杠支撑座)
        (int Sz, double dFk, string BrgFk, double DFk, double WFk, double DwFk, int ZFk,
            double dFf, string BrgFf, double DFf, double WFf, double DwFf, int ZFf,
            double LFk, double TFk, double AFk, double B_Fk, double DFkPilot, double PcdFk, double XFk, double YFk, double ZFkC,
            double LFf, double AFf, double B_Ff, double DFfPilot, double PcdFf, double XFf, double YFf, double ZFfC)[] fkFfRows =
        [
            (8, 8, "708A×2(DF)", 22, 7, 3.969, 9, 6, "606ZZ", 17, 6, 3.0, 7, 23, 9, 43, 35, 28, 35, 3.4, 6.5, 4, 10, 36, 28, 28, 28, 3.4, 6.5, 4),
            (10, 10, "7000A×2(DF)", 26, 8, 4.762, 10, 8, "608ZZ", 22, 7, 3.969, 7, 27, 10, 52, 42, 34, 42, 4.5, 8, 6, 12, 43, 35, 28, 35, 3.4, 6.5, 4),
            (12, 12, "7001A×2(DF)", 28, 8, 4.762, 10, 10, "6000ZZ", 26, 8, 4.762, 7, 27, 10, 54, 44, 36, 44, 4.5, 8, 6, 15, 52, 42, 34, 42, 4.5, 8, 4),
            (15, 15, "7002A×2(DF)", 32, 9, 4.762, 11, 15, "6002ZZ", 32, 9, 4.762, 9, 32, 15, 63, 52, 40, 50, 5.5, 9.5, 8, 17, 63, 52, 40, 50, 5.5, 9.5, 5.5),
            (17, 17, "7203A×2(DF)", 40, 12, 6.747, 10, 17, "6203ZZ", 40, 12, 6.747, 8, 45, 22, 77, 61, 50, 62, 6.6, 11, 12, 20, 77, 61, 50, 62, 6.6, 11, 6.5),
            (20, 20, "7004A×2(DF)", 42, 12, 6.350, 11, 20, "6004ZZ", 42, 12, 6.350, 9, 52, 22, 85, 68, 57, 70, 6.6, 11, 14, 20, 85, 68, 57, 70, 6.6, 11, 6.5),
            (25, 25, "7205A×2(DF)", 52, 15, 7.938, 11, 25, "6205ZZ", 52, 15, 7.938, 9, 57, 27, 98, 79, 63, 80, 9.0, 14, 17, 24, 98, 79, 63, 80, 9.0, 14, 11),
            (30, 30, "7206A×2(DF)", 62, 16, 9.525, 11, 30, "6206ZZ", 62, 16, 9.525, 9, 62, 30, 117, 93, 75, 95, 11.0, 17, 18, 27, 117, 93, 75, 95, 11.0, 17.5, 11),
        ];
        foreach (var r in fkFfRows)
        {
            var tag = r.Sz < 10 ? $"0{r.Sz}" : r.Sz.ToString(CultureInfo.InvariantCulture);
            list.Add(new($"FK{tag}", HousingFamily.Fk, "圆形法兰固定端丝杠支撑座", jisScrew, r.BrgFk,
                r.dFk, r.DFk, r.WFk, 2 * r.WFk + 4, r.WFk,
                r.AFk, r.B_Fk, r.LFk, 0, r.PcdFk, r.XFk, 0, r.TFk, r.LFk, r.DFkPilot, r.LFk - r.TFk, r.YFk, r.ZFkC,
                r.DwFk, r.ZFk, 0, 0));
        }
        foreach (var r in fkFfRows)
        {
            var tag = r.Sz < 10 ? $"0{r.Sz}" : r.Sz.ToString(CultureInfo.InvariantCulture);
            double ffFlangeT = Math.Min(r.LFf - 2, Math.Max(6, r.ZFfC + 2));
            list.Add(new($"FF{tag}", HousingFamily.Ff, "圆形法兰支撑端丝杠支撑座", jisScrew, r.BrgFf,
                r.dFf, r.DFf, r.WFf, r.WFf, r.WFf / 2.0,
                r.AFf, r.B_Ff, r.LFf, 0, r.PcdFf, r.XFf, 0, ffFlangeT, r.LFf, r.DFfPilot,
                r.LFf - ffFlangeT, r.YFf, r.ZFfC,
                r.DwFf, r.ZFf, 0, 0));
        }

        return [.. list];
    }

    internal static HousingSpec Resolve(string model, bool includeBearing = true, string endCover = DefaultEndCover)
    {
        if (string.IsNullOrWhiteSpace(model) || !ByDesignation.TryGetValue(model.Trim(), out var spec))
        {
            throw new ArgumentException(
                $"不支持的轴承座型号“{model}”。可选系列：UCP201–215、UCF201–215、UCFL201–215、UCT201–215、UCFC201–215、UCPA201–210、SN505–518、BK/BF10–40、EK/EF06–20、FK/FF08–30。");
        }

        var coverMode = endCover.Trim().ToLowerInvariant() switch
        {
            "none" => EndCoverMode.None,
            "through" => EndCoverMode.Through,
            "closed" => EndCoverMode.Closed,
            _ => throw new ArgumentException("end_cover 可选 none（无端盖）、through（通孔防护端盖）或 closed（闷盖）。"),
        };

        var result = new HousingSpec(spec, includeBearing, coverMode);
        if (coverMode != EndCoverMode.None && !result.SupportsEndCover)
            throw new ArgumentException($"{spec.Designation} 已自带集成压盖/卡簧密封结构，仅外球面座（UCP/UCF/UCFL/UCT/UCFC/UCPA）及剖分座（SN500）支持 end_cover。");

        return result;
    }

    internal static Assembly Build(Geometry g, HousingSpec spec) => spec.Model.Family switch
    {
        HousingFamily.Ucp or HousingFamily.Ucpa or HousingFamily.Ucf or HousingFamily.Ucfl or HousingFamily.Ucfc or HousingFamily.Uct
            => BuildInsertUnit(g, spec),
        HousingFamily.Sn500 => BuildSplitPlummerBlock(g, spec),
        HousingFamily.Bk or HousingFamily.Ek or HousingFamily.Fk => BuildBallScrewFixedUnit(g, spec),
        HousingFamily.Bf or HousingFamily.Ef or HousingFamily.Ff => BuildBallScrewSupportUnit(g, spec),
        _ => throw new ArgumentOutOfRangeException(nameof(spec)),
    };

    // =========================================================================
    // 1. GB/T 7810-2017 带座外球面球轴承（UCP / UCPA / UCF / UCFL / UCFC / UCT）
    // =========================================================================

    private static Assembly BuildInsertUnit(Geometry g, HousingSpec spec)
    {
        var m = spec.Model;
        double d = m.ShaftDiameterMm;
        double dOuter = m.BearingOutsideMm;
        double c = m.BearingWidthMm;
        double b = m.InnerWidthMm;
        double s = m.RaceOffsetMm;
        double sphR = dOuter / 2.0;
        double halfC = c / 2.0;
        double edgeR = Math.Sqrt(sphR * sphR - halfC * halfC);
        double seatSphereR = sphR + 0.03;
        double throatR = edgeR + 0.06;

        Shape housingBody = m.Family switch
        {
            HousingFamily.Ucp => BuildUcpBody(g, m, dOuter, c),
            HousingFamily.Ucpa => BuildUcpaBody(g, m, dOuter, c),
            HousingFamily.Ucf => BuildUcfBody(g, m, dOuter, c),
            HousingFamily.Ucfl => BuildUcflBody(g, m, dOuter, c),
            HousingFamily.Ucfc => BuildUcfcBody(g, m, dOuter, c),
            HousingFamily.Uct => BuildUctBody(g, m, dOuter, c),
            _ => throw new ArgumentOutOfRangeException(nameof(spec)),
        };

        // Cut spherical bearing seat and side relief bores in housing local axis, then orient into world.
        double seatCenterZ = m.Family switch
        {
            HousingFamily.Ucf or HousingFamily.Ucfl or HousingFamily.Ucfc => m.SeatDepthMm,
            _ => 0,
        };
        double boreSpan = Math.Max(m.BodyWidthYMm, m.BodyHeightZMm) + 20;
        var throatCyl = g.Cylinder(2 * throatR, seatCenterZ - boreSpan, 2 * boreSpan);
        var sphereZone = SphericalZone(g, seatSphereR, halfC + 0.6, seatCenterZ);
        if (spec.IsStanding)
        {
            throatCyl = g.Reorient(throatCyl, 1, 0, 0, -Math.PI / 2, 0, 0, m.CenterHeightMm);
            sphereZone = g.Reorient(sphereZone, 1, 0, 0, -Math.PI / 2, 0, 0, m.CenterHeightMm);
        }

        housingBody = g.Cut(housingBody, throatCyl);
        housingBody = g.Cut(housingBody, sphereZone);

        // Grease passage & nipple boss on housing
        var (greaseBody, greaseNippleOcc) = AttachGreaseNipple(g, m, seatCenterZ, housingBody);
        housingBody = greaseBody;

        var parts = new List<Occurrence> { new(new Part("Housing", housingBody)) };
        if (greaseNippleOcc is { } nipple)
            parts.Add(nipple);

        if (spec.IncludeBearing)
        {
            var ucAsm = BuildUcInsertBearing(g, spec, d, dOuter, c, b, s, edgeR, seatCenterZ);
            parts.Add(new(ucAsm));
        }

        if (spec.EndCover != EndCoverMode.None)
        {
            var covers = BuildInsertEndCovers(g, spec, d, throatR, c, b, s, seatCenterZ);
            parts.AddRange(covers);
        }

        return new(spec.ProductName, parts.ToArray());
    }

    private static Shape BuildUcpBody(Geometry g, HousingModelSpec m, double dOuter, double c)
    {
        double l = m.BodyLengthXMm;
        double a = m.BodyWidthYMm;
        double h = m.CenterHeightMm;
        double h1 = m.FlangeThicknessMm;
        double h2 = m.BodyHeightZMm;
        double j = m.BoltPitchMm;
        double n = m.BoltHoleMm;
        double n1 = m.SlotLengthMm;
        double bossR = Math.Max(dOuter / 2.0 + Math.Max(6.5, 0.12 * dOuter), h2 - h - 2.0);
        double crownTop = Math.Min(h + bossR, h2 - 3.5); // leave top 3.5 mm for grease nipple height
        double footInnerX = Math.Min(j / 2.0 - n1 / 2.0 - 4.0, l / 2.0 - n1 - 5.0);
        double fillet = Math.Min(5.0, h1 * 0.35);

        // Compute true circular arch shoulder and midpoint around bearing center (0, h)
        double topShoulderX = Math.Sqrt(Math.Max(4.0, bossR * bossR - (crownTop - h) * (crownTop - h)));
        double shoulderY = Math.Min(h + bossR * 0.35, crownTop - 2.0);
        double xShoulder = Math.Sqrt(Math.Max(4.0, bossR * bossR - (shoulderY - h) * (shoulderY - h)));
        double midCrownTheta = 0.5 * (Math.Atan2(shoulderY - h, xShoulder) + Math.Atan2(crownTop - h, topShoulderX));
        double midCrownX = bossR * Math.Cos(midCrownTheta);
        double midCrownY = h + bossR * Math.Sin(midCrownTheta);
        double fArcD = fillet * (1.0 - Math.Sqrt(0.5));

        var profile = new[]
        {
            SketchEdge.LineAt(-l / 2.0, 0),
            SketchEdge.LineAt(l / 2.0, 0),
            SketchEdge.ArcAt(l / 2.0, h1 - fillet, l / 2.0 - fArcD, h1 - fArcD),
            SketchEdge.LineAt(l / 2.0 - fillet, h1),
            SketchEdge.LineAt(footInnerX, h1),
            SketchEdge.ArcAt(xShoulder, shoulderY, midCrownX, midCrownY),
            SketchEdge.LineAt(topShoulderX, crownTop),
            SketchEdge.ArcAt(-topShoulderX, crownTop, -midCrownX, midCrownY),
            SketchEdge.LineAt(-xShoulder, shoulderY),
            SketchEdge.LineAt(-footInnerX, h1),
            SketchEdge.ArcAt(-l / 2.0 + fillet, h1, -l / 2.0 + fArcD, h1 - fArcD),
            SketchEdge.LineAt(-l / 2.0, h1 - fillet),
        };

        var block = g.RingPlate([profile], a);
        block = g.Reorient(block, 1, 0, 0, Math.PI / 2, 0, a / 2.0, 0);

        // Enrich central barrel protrusion slightly around spherical seat
        double barrelLen = StandingBarrelLength(m);
        double barrelOD = Math.Min(2 * bossR * 0.88, dOuter + Math.Max(10.0, 0.16 * dOuter));
        var barrel = g.Reorient(g.Cylinder(barrelOD, -barrelLen / 2.0, barrelLen), 1, 0, 0, -Math.PI / 2, 0, 0, h);
        block = g.Fuse(block, barrel);

        // Cut mounting oblong bolt slots vertically through feet
        foreach (double sx in new[] { -j / 2.0, j / 2.0 })
            block = g.Cut(block, ElongatedSlot(g, sx, 0, -1, h1 + 3, n, n1));

        return block;
    }

    private static Shape BuildUcpaBody(Geometry g, HousingModelSpec m, double dOuter, double c)
    {
        double l = m.BodyLengthXMm;
        double a = m.BodyWidthYMm;
        double h = m.CenterHeightMm;
        double j = m.BoltPitchMm;
        double h2 = m.BodyHeightZMm;
        double threadM = m.BoltHoleMm;
        double bossR = Math.Min(l / 2.0 - 1.5, Math.Max(dOuter / 2.0 + 6.5, h2 - h - 2.0));
        double crownTop = Math.Min(h + bossR, h2 - 3.5);
        double shoulderY = Math.Min(h + 0.15 * bossR, crownTop - 2.0);
        double neckY = Math.Min(0.55 * h, shoulderY - 3.0);
        double xShoulder = Math.Sqrt(Math.Max(4.0, bossR * bossR - (shoulderY - h) * (shoulderY - h)));
        double topShoulderX = Math.Sqrt(Math.Max(4.0, bossR * bossR - (crownTop - h) * (crownTop - h)));
        double midPaTheta = 0.5 * (Math.Atan2(shoulderY - h, xShoulder) + Math.Atan2(crownTop - h, topShoulderX));
        double midPaX = bossR * Math.Cos(midPaTheta);
        double midPaY = h + bossR * Math.Sin(midPaTheta);

        var profile = new[]
        {
            SketchEdge.LineAt(-l / 2.0, 0),
            SketchEdge.LineAt(l / 2.0, 0),
            SketchEdge.LineAt(l / 2.0, neckY),
            SketchEdge.ArcAt(xShoulder, shoulderY, midPaX, midPaY),
            SketchEdge.LineAt(topShoulderX, crownTop),
            SketchEdge.ArcAt(-topShoulderX, crownTop, -midPaX, midPaY),
            SketchEdge.LineAt(-xShoulder, shoulderY),
            SketchEdge.LineAt(-l / 2.0, neckY),
        };
        var block = g.RingPlate([profile], a);
        block = g.Reorient(block, 1, 0, 0, Math.PI / 2, 0, a / 2.0, 0);

        double barrelLen = StandingBarrelLength(m);
        double barrelOD = Math.Min(2 * bossR * 0.88, dOuter + Math.Max(10.0, 0.16 * dOuter));
        var barrel = g.Reorient(g.Cylinder(barrelOD, -barrelLen / 2.0, barrelLen), 1, 0, 0, -Math.PI / 2, 0, 0, h);
        block = g.Fuse(block, barrel);

        // Two tapped bottom holes at ±J/2
        double maxUnderBore = h - Math.Sqrt(Math.Max(0, (dOuter / 2.0 + 1.5) * (dOuter / 2.0 + 1.5)
            - Math.Max(0, j / 2.0 - threadM / 2.0) * Math.Max(0, j / 2.0 - threadM / 2.0))) - 1.5;
        double tapDepth = Math.Clamp(1.3 * threadM, 5.0, Math.Max(6.0, maxUnderBore));
        foreach (double sx in new[] { -j / 2.0, j / 2.0 })
            block = g.Cut(block, g.Cylinder(threadM, -1, tapDepth + 1, sx, 0));

        return block;
    }

    private static Shape BuildUcfBody(Geometry g, HousingModelSpec m, double dOuter, double c)
    {
        double l = m.BodyLengthXMm;
        double j = m.BoltPitchMm;
        double n = m.BoltHoleMm;
        double a1 = m.FlangeThicknessMm;
        double a2 = m.SeatDepthMm;
        double bossOD = FlangeBowlDiameter(m);
        double bossH = a2 + c / 2.0 + 3.0;

        double cornerR = Math.Max(8.0, (l - j) / 2.0);
        var flange = RoundedRectPlate(g, l, l, cornerR, a1);
        var boss = g.Cylinder(bossOD, a1 - 0.5, bossH - a1 + 0.5);
        var body = g.Fuse(flange, boss);

        double skirtMaxH = Math.Min(6.0, a2 - a1 - m.GreaseThreadMm * 0.6 - 1.0);
        if (skirtMaxH >= 1.5)
        {
            double skirtD = Math.Min(l - 4, bossOD + 8.0);
            body = g.Fuse(body, g.Frustum(skirtD / 2.0, bossOD / 2.0, skirtMaxH, a1 - 0.2));
        }

        foreach (double sx in new[] { -j / 2.0, j / 2.0 })
            foreach (double sy in new[] { -j / 2.0, j / 2.0 })
                body = g.Cut(body, g.Cylinder(n, -1, a1 + 2, sx, sy));

        return body;
    }

    private static Shape BuildUcflBody(Geometry g, HousingModelSpec m, double dOuter, double c)
    {
        double l = m.BodyLengthXMm; // center width
        double h = m.BodyWidthYMm;  // overall height along Y
        double j = m.BoltPitchMm;
        double n = m.BoltHoleMm;
        double a1 = m.FlangeThicknessMm;
        double a2 = m.SeatDepthMm;
        double rCenter = l / 2.0;
        double rEar = Math.Max(n / 2.0 + 4.5, (h - j) / 2.0);
        double bossOD = FlangeBowlDiameter(m);
        double bossH = a2 + c / 2.0 + 3.0;

        double halfJ = j / 2.0;
        double sinA = Math.Clamp((rCenter - rEar) / halfJ, -0.95, 0.95);
        double cosA = Math.Sqrt(1.0 - sinA * sinA);
        double cxTop = rCenter * cosA, cyTop = rCenter * sinA;
        double exTop = rEar * cosA, eyTop = halfJ + rEar * sinA;

        // Lozenge CCW outline wrapping center circle (0,0,rCenter) and bolt ears (0,±halfJ,rEar)
        var outline = new[]
        {
            SketchEdge.LineAt(cxTop, cyTop),
            SketchEdge.ArcAt(exTop, eyTop, 0, halfJ + rEar),
            SketchEdge.LineAt(-exTop, eyTop),
            SketchEdge.ArcAt(-cxTop, cyTop, -rCenter, 0),
            SketchEdge.LineAt(-cxTop, -cyTop),
            SketchEdge.ArcAt(-exTop, -eyTop, 0, -(halfJ + rEar)),
            SketchEdge.LineAt(exTop, -eyTop),
            SketchEdge.ArcAt(cxTop, -cyTop, rCenter, 0),
        };

        var flange = g.RingPlate([outline], a1);
        var boss = g.Cylinder(Math.Min(l - 2, bossOD), a1 - 0.5, bossH - a1 + 0.5);
        var body = g.Fuse(flange, boss);

        foreach (double sy in new[] { -halfJ, halfJ })
            body = g.Cut(body, g.Cylinder(n, -1, a1 + 2, 0, sy));

        return body;
    }

    private static Shape BuildUcfcBody(Geometry g, HousingModelSpec m, double dOuter, double c)
    {
        double l = m.BodyLengthXMm; // round flange OD
        double j = m.BoltPitchMm;   // bolt PCD
        double n = m.BoltHoleMm;
        double h3 = m.PilotDiameterMm;
        double spigot = m.PilotDepthMm;
        double flangeT = Math.Max(7.0, m.FlangeThicknessMm);
        double a2 = m.SeatDepthMm;
        double bossOD = FlangeBowlDiameter(m);
        double bossH = a2 + c / 2.0 + 3.0;

        var flange = g.Cylinder(l, 0, flangeT);
        var pilot = g.Cylinder(h3, -spigot, spigot + 0.5);
        var frontBoss = g.Cylinder(bossOD, flangeT - 0.5, Math.Max(2.0, bossH - flangeT + 0.5));
        var body = g.Fuse(g.Fuse(flange, pilot), frontBoss);

        // 4 mounting holes at 45°, 135°, 225°, 315° on PCD = J
        double pcdR = j / 2.0;
        for (int i = 0; i < 4; i++)
        {
            double ang = (45 + i * 90) * Math.PI / 180.0;
            body = g.Cut(body, g.Cylinder(n, -spigot - 1, flangeT + spigot + 4, pcdR * Math.Cos(ang), pcdR * Math.Sin(ang)));
        }
        return body;
    }

    private static Shape BuildUctBody(Geometry g, HousingModelSpec m, double dOuter, double c)
    {
        double l = m.BodyLengthXMm; // total X length
        double h = m.BodyWidthYMm;  // total Y height
        double a = m.BodyHeightZMm; // guide flange total Z width
        double a2 = m.FlangeThicknessMm; // central web Z thickness
        double h1 = m.BoltPitchMm;  // guide rail groove root width
        double n = m.BoltHoleMm;    // tension clevis pin hole diameter
        double n1 = m.SlotLengthMm; // guide rail groove slot width
        double bossOD = Math.Min(h1 - 2.0, dOuter + Math.Max(12.0, 0.2 * dOuter));

        double halfL = l / 2.0;
        double halfH = h / 2.0;
        double clevisW = Math.Max(n + 14.0, h * 0.44);
        double clevisHeadX = -halfL;
        double barrelStart = Math.Max(-halfL + clevisW * 0.45, -bossOD / 2.0 - 10.0);

        // Core block + guide rails top and bottom + clevis tension head on -X
        var web = g.Box(-halfL + clevisW * 0.4, -halfH, -a2 / 2.0, l - clevisW * 0.4, h, a2);
        double uctBarrelLen = UctBarrelLength(m);
        var barrel = g.Cylinder(bossOD, -uctBarrelLen / 2.0, uctBarrelLen);
        var body = g.Fuse(web, barrel);

        // Top & bottom slide rails with N1 guide grooves leaving H1 distance between slot bases
        double railLen = Math.Max(barrelStart + halfL, halfL * 1.15);
        double railStart = halfL - railLen;
        double railHeight = (h - h1) / 2.0 + 4.0;
        foreach (double sy in new[] { -1.0, 1.0 })
        {
            double yRail = sy > 0 ? halfH - railHeight : -halfH;
            var rail = g.Box(railStart, yRail, -a / 2.0, railLen, railHeight, a);
            body = g.Fuse(body, rail);
            // Cut guide channel along X (groove width N1 centered on Z=0, depth down to ±H1/2)
            double cutDepth = halfH - h1 / 2.0;
            double cutY = sy > 0 ? h1 / 2.0 : -halfH - 1.0;
            body = g.Cut(body, g.Box(railStart - 1, cutY, -n1 / 2.0, railLen + 2, cutDepth + 1.0, n1));
        }

        // Clevis head at -X
        double headD = Math.Min(a, a2);
        var clevisBlock = g.Box(clevisHeadX, -clevisW / 2.0, -headD / 2.0, clevisW * 0.85, clevisW, headD);
        body = g.Fuse(body, clevisBlock);

        // Cross slot for adjusting screw head inside clevis & pin hole ØN
        double pinX = clevisHeadX + clevisW * 0.42;
        body = g.Cut(body, g.Box(clevisHeadX - 1, -clevisW * 0.25, -headD / 2.0 - 1, clevisW * 0.45, clevisW * 0.5, headD + 2));
        body = g.Cut(body, g.Cylinder(n, -headD / 2.0 - 2, headD + 4, pinX, 0));

        return body;
    }

    private static (Shape Body, Occurrence? Nipple) AttachGreaseNipple(
        Geometry g, HousingModelSpec m, double seatCenterZ, Shape housingBody)
    {
        double bossOD = FlangeBowlDiameter(m);
        double dThread = m.GreaseThreadMm;
        double nippleTipZ = m.IsStanding ? m.BodyHeightZMm : bossOD / 2.0 + 5.0;

        if (m.IsStanding)
        {
            // Grease boss + vertical hole at X=0, Y=0, Z from seat up to crown
            double crownZ = m.CenterHeightMm + m.BearingOutsideMm / 2.0 + 2.0;
            double topZ = Math.Max(crownZ + 3.0, m.BodyHeightZMm - 3.5);
            double feedBottom = m.CenterHeightMm + m.BearingOutsideMm / 2.0 - 2.0;
            double tapBottom = topZ - 5.2;
            housingBody = g.Cut(housingBody, g.Cylinder(2.6, feedBottom, topZ - feedBottom + 1.0));
            housingBody = g.Cut(housingBody, g.Cylinder(dThread + 0.04, tapBottom, topZ - tapBottom + 1.0));
            var nipple = BuildGreaseNipplePart(g, dThread);
            return (housingBody, new Occurrence(nipple, new(0, 0, topZ - 1.8)));
        }

        // For UCF / UCFL / UCFC: radial grease boss at +45°. For UCT: mount cleanly at +X end face (X = +L/2).
        if (m.Family == HousingFamily.Uct)
        {
            double xEnd = m.BodyLengthXMm / 2.0;
            housingBody = g.Cut(housingBody, g.Reorient(g.Cylinder(2.5, m.BearingOutsideMm / 2.0 - 1.0, xEnd - m.BearingOutsideMm / 2.0 + 2.0), 0, 1, 0, Math.PI / 2, 0, 0, seatCenterZ));
            housingBody = g.Cut(housingBody, g.Reorient(g.Cylinder(dThread + 0.04, xEnd - 4.0, 5.5), 0, 1, 0, Math.PI / 2, 0, 0, seatCenterZ));
            var uctNipple = new Part("GreaseNipple", g.Reorient(BuildGreaseNippleShape(g, dThread), 0, 1, 0, Math.PI / 2));
            return (housingBody, new Occurrence(uctNipple, new(xEnd - 2.5, 0, seatCenterZ)));
        }

        double angle = Math.PI / 4.0;
        double rMount = bossOD / 2.0;
        double spotDia = (dThread <= 6.5 ? 7.0 : 9.0) * 1.3;
        var feedTool = g.Reorient(g.Cylinder(2.5, 0, 12), 0, 1, 0, Math.PI / 2);
        var tapTool = g.Reorient(g.Cylinder(dThread + 0.04, 0, 10), 0, 1, 0, Math.PI / 2);
        var spotTool = g.Reorient(g.Cylinder(spotDia, 0, 10), 0, 1, 0, Math.PI / 2);
        double rFeed = m.BearingOutsideMm / 2.0 - 1.0;
        housingBody = g.Cut(housingBody, g.Reorient(feedTool, 0, 0, 1, angle, rFeed * Math.Cos(angle), rFeed * Math.Sin(angle), seatCenterZ));
        housingBody = g.Cut(housingBody, g.Reorient(tapTool, 0, 0, 1, angle, (rMount - 4.0) * Math.Cos(angle), (rMount - 4.0) * Math.Sin(angle), seatCenterZ));
        housingBody = g.Cut(housingBody, g.Reorient(spotTool, 0, 0, 1, angle, (rMount - 0.5) * Math.Cos(angle), (rMount - 0.5) * Math.Sin(angle), seatCenterZ));

        var radialNipple = g.Reorient(BuildGreaseNippleShape(g, dThread), 0, 1, 0, Math.PI / 2);
        radialNipple = g.Reorient(radialNipple, 0, 0, 1, angle);
        var nipplePart = new Part("GreaseNipple", radialNipple);
        return (housingBody, new Occurrence(nipplePart, new(
            (rMount - 2.0) * Math.Cos(angle), (rMount - 2.0) * Math.Sin(angle), seatCenterZ)));
    }

    private static Part BuildGreaseNipplePart(Geometry g, double threadMm) =>
        new("GreaseNipple", BuildGreaseNippleShape(g, threadMm));

    private static Shape BuildGreaseNippleShape(Geometry g, double threadMm)
    {
        double rT = threadMm / 2.0;
        double hexFlats = threadMm <= 6.5 ? 7.0 : 9.0;
        var shank = g.Cylinder(threadMm, 0, 3.0);
        var hex = g.HexPrism(hexFlats, 2.2, 3.0);
        var neck = g.Frustum(rT * 0.72, rT * 0.50, 2.0, 5.2);
        var tip = g.Frustum(rT * 0.50, rT * 0.82, 1.4, 7.2);
        return g.Fuse(g.Fuse(shank, hex), g.Fuse(neck, tip));
    }

    private static Assembly BuildUcInsertBearing(Geometry g, HousingSpec spec,
        double d, double dOuter, double c, double b, double s, double edgeR, double seatCenterZ)
    {
        double boreR = d / 2.0;
        double outsideR = dOuter / 2.0;
        double stdInnerRef = Math.Max(d, 20.0) / 2.0;
        double pitchR = (stdInnerRef + outsideR) / 2.0;
        double ballR = spec.Model.BallDiameterMm / 2.0;
        int ballCount = spec.Model.BallCount;
        double halfC = c / 2.0;

        double innerShoulderR = Math.Max(boreR + 2.4, pitchR - 0.54 * ballR);
        double outerShoulderR = Math.Min(edgeR - 1.0, pitchR + 0.54 * ballR);
        double sleeveOuterR = Math.Min(innerShoulderR, Math.Max(boreR + 2.8, innerShoulderR - 0.4));
        double chamfer = Math.Clamp(0.06 * d, 0.5, 1.2);
        double zBack = -s;
        double zFront = b - s;

        // 1. Spherical outer ring (centered on local Z=0, spanning [-C/2, +C/2])
        var outerContour = new[]
        {
            SketchEdge.LineAt(outerShoulderR, -halfC),
            SketchEdge.ArcAt(edgeR, -halfC, outsideR, 0),
            SketchEdge.LineAt(edgeR, halfC),
            SketchEdge.LineAt(outerShoulderR, halfC),
        };
        var outerRing = g.RevolveMeridian(0, outerContour);
        outerRing = g.Cut(outerRing, g.Torus(0, pitchR, 1.02 * ballR));
        // Circumferential lubrication groove
        outerRing = g.Cut(outerRing, BearingGeometry.Annulus(g, outsideR - 0.7, outsideR + 0.5, -0.10 * c, 0.20 * c));

        // 2. Extended inner ring (spanning [-S, +(B-S)] with raceway & locking extension)
        var innerContour = new[]
        {
            SketchEdge.LineAt(boreR + chamfer, zBack),
            SketchEdge.LineAt(innerShoulderR - 0.4, zBack),
            SketchEdge.LineAt(innerShoulderR, zBack + 0.4),
            SketchEdge.LineAt(innerShoulderR, halfC - 0.4),
            SketchEdge.LineAt(sleeveOuterR, halfC + 0.4),
            SketchEdge.LineAt(sleeveOuterR, zFront - 0.5),
            SketchEdge.LineAt(sleeveOuterR - 0.5, zFront),
            SketchEdge.LineAt(boreR + chamfer, zFront),
            SketchEdge.LineAt(boreR, zFront - chamfer),
            SketchEdge.LineAt(boreR, zBack + chamfer),
        };
        var innerRing = g.RevolveMeridian(0, innerContour);
        innerRing = g.Cut(innerRing, g.Torus(0, pitchR, 1.02 * ballR));

        // Drill 2 set-screw holes (120° apart) on the extended sleeve (+Z end)
        double ds = spec.Model.LockScrewMm;
        double setZ = halfC + (zFront - halfC) * 0.58;
        double[] setAngles = [30.0 * Math.PI / 180.0, 150.0 * Math.PI / 180.0];
        double screwLen = Math.Max(3.5, sleeveOuterR - boreR - 0.15);
        foreach (double ang in setAngles)
        {
            var hole = RadialCylinder(g, ds + 0.04, boreR - 0.5, sleeveOuterR + 1.0, ang, setZ);
            innerRing = g.Cut(innerRing, hole);
        }

        // 3. Dual sealing rings (strictly between cage and ring face, zero overlap)
        double sealRIn = innerShoulderR + 0.08;
        double sealROut = outerShoulderR - 0.08;
        double sealThickness = Math.Max(1.0, (halfC - 1.25 * ballR) * 0.55);
        double sealOffset = halfC - sealThickness - 0.35;
        var sealShape = BearingGeometry.Annulus(g, sealRIn, sealROut, 0, sealThickness);

        // 4. Rolling balls & cage + 2 cup-point socket set screws
        var ballShape = g.Sphere(ballR);
        var cagePart = BearingGeometry.WindowCage(g, ballCount, pitchR, 0, ballR, 1.13 * ballR, 0.12 * ballR);
        double hexFlats = ds * 0.5;
        var setScrewLocal = g.Cylinder(ds, 0, screwLen);
        setScrewLocal = g.Cut(setScrewLocal, g.HexPrism(hexFlats, Math.Min(2.5, screwLen * 0.45) + 0.2, screwLen - Math.Min(2.5, screwLen * 0.45)));

        Shape OrientForTarget(Shape s0) => spec.IsStanding
            ? g.Reorient(s0, 1, 0, 0, -Math.PI / 2, 0, 0, spec.Model.CenterHeightMm)
            : g.Reorient(s0, 0, 0, 1, 0, 0, 0, seatCenterZ);

        var outerPart = new Part("OuterRing", OrientForTarget(outerRing));
        var innerPart = new Part("InnerRing", OrientForTarget(innerRing));
        var sealPart = new Part("SealRing", OrientForTarget(sealShape));
        var ballPart = new Part("Ball", ballShape);
        var cagePlaced = new Part("Cage", OrientForTarget(ExtractPartShape(cagePart)));

        var balls = new Occurrence[ballCount];
        for (int i = 0; i < ballCount; i++)
        {
            double ang = i * Math.Tau / ballCount;
            double px = pitchR * Math.Cos(ang);
            double py = pitchR * Math.Sin(ang);
            var worldPos = spec.IsStanding
                ? new Position(px, 0, spec.Model.CenterHeightMm - py)
                : new Position(px, py, seatCenterZ);
            balls[i] = new(ballPart, worldPos);
        }

        // Seals placed cleanly at ±sealOffset along local shaft axis
        Position SealWorld(double zLocal) => spec.IsStanding
            ? new Position(0, zLocal, 0)
            : new Position(0, 0, zLocal);

        var unitItems = new List<Occurrence>
        {
            new(outerPart),
            new(innerPart),
            new(sealPart, SealWorld(sealOffset)),
            new(sealPart, SealWorld(-sealOffset - sealThickness)),
            new(cagePlaced),
            new(new Assembly("RollingSet", balls)),
        };

        for (int i = 0; i < setAngles.Length; i++)
        {
            double ang = setAngles[i];
            var orientedScrew = OrientForTarget(RadialOrientShape(g, setScrewLocal, boreR + 0.12, ang, setZ));
            unitItems.Add(new(new Part($"SetScrew{i + 1}", orientedScrew)));
        }

        return new(spec.Model.MatchedBearing, unitItems.ToArray());
    }

    private static Occurrence[] BuildInsertEndCovers(Geometry g, HousingSpec spec,
        double d, double throatR, double c, double b, double s, double seatCenterZ)
    {
        var m = spec.Model;
        double flangeOD = throatR * 2.0 + Math.Max(8.0, 0.14 * d);
        double pilotOD = throatR * 2.0 - 0.12;
        double capWall = 2.5;
        double extFront = Math.Max(b - s, c / 2.0);
        double capClearFront = extFront + 3.0;
        double capClearBack = Math.Max(s, c / 2.0) + 3.0;

        Shape MakeCover(double clearAxial, bool closed)
        {
            double rIn = closed ? 0.0 : d / 2.0 + 0.35;
            double rInnerVoid = Math.Max(rIn + 0.5, throatR - 1.5);
            Shape sh;
            if (closed)
            {
                var ringPart = MakeCoverRaw(g, throatR, d, clearAxial, d / 2.0 + 0.35);
                var centerPlug = g.Cylinder(2 * (d / 2.0 + 0.5), clearAxial, capWall);
                sh = g.Fuse(ringPart, centerPlug);
            }
            else
            {
                sh = MakeCoverRaw(g, throatR, d, clearAxial, rIn);
            }
            return spec.IsStanding
                ? g.Reorient(sh, 1, 0, 0, -Math.PI / 2, 0, 0, spec.Model.CenterHeightMm)
                : g.Reorient(sh, 0, 0, 1, 0, 0, 0, seatCenterZ);
        }

        double frontFace = m.Family switch
        {
            HousingFamily.Ucp or HousingFamily.Ucpa => StandingBarrelLength(m) / 2.0,
            HousingFamily.Uct => UctBarrelLength(m) / 2.0,
            HousingFamily.Ucf or HousingFamily.Ucfl or HousingFamily.Ucfc => c / 2.0 + 3.0,
            _ => c / 2.0,
        };
        double rearFace = m.Family switch
        {
            HousingFamily.Ucp or HousingFamily.Ucpa => StandingBarrelLength(m) / 2.0,
            HousingFamily.Uct => UctBarrelLength(m) / 2.0,
            HousingFamily.Ucf or HousingFamily.Ucfl => m.SeatDepthMm,
            HousingFamily.Ucfc => m.SeatDepthMm + m.PilotDepthMm,
            _ => c / 2.0,
        };

        double clearFront = Math.Max(4.0, capClearFront - frontFace);
        double clearBack = Math.Max(4.0, capClearBack - rearFace);
        var frontCover = new Part("FrontEndCover", MakeCover(clearFront, spec.EndCover == EndCoverMode.Closed));
        var backRaw = spec.IsStanding
            ? g.Reorient(MakeCoverRaw(g, throatR, d, clearBack, d / 2.0 + 0.35), 1, 0, 0, Math.PI / 2, 0, 0, spec.Model.CenterHeightMm)
            : g.Reorient(MakeCoverRaw(g, throatR, d, clearBack, d / 2.0 + 0.35), 1, 0, 0, Math.PI, 0, 0, seatCenterZ);
        var backCover = new Part("RearEndCover", backRaw);

        Position AtLocalZ(double z) => spec.IsStanding ? new Position(0, z, 0) : new Position(0, 0, z);
        return
        [
            new(frontCover, AtLocalZ(frontFace)),
            new(backCover, AtLocalZ(-rearFace)),
        ];
    }

    private static Shape MakeCoverRaw(Geometry g, double throatR, double d, double clearAxial, double rIn)
    {
        double flangeOD = throatR * 2.0 + Math.Max(8.0, 0.14 * d);
        double pilotOD = throatR * 2.0 - 0.12;
        double capWall = 2.5;
        double rInnerVoid = Math.Max(rIn + 0.5, throatR - 1.5);
        var prof = new[]
        {
            SketchEdge.LineAt(rInnerVoid, -2.5),
            SketchEdge.LineAt(pilotOD / 2.0, -2.5),
            SketchEdge.LineAt(pilotOD / 2.0, 0),
            SketchEdge.LineAt(flangeOD / 2.0, 0),
            SketchEdge.LineAt(flangeOD / 2.0, clearAxial + capWall - 1.0),
            SketchEdge.LineAt(flangeOD / 2.0 - 1.0, clearAxial + capWall),
            SketchEdge.LineAt(rIn, clearAxial + capWall),
            SketchEdge.LineAt(rIn, clearAxial),
            SketchEdge.LineAt(rInnerVoid, clearAxial),
        };
        return g.RevolveMeridian(0, prof);
    }

    // =========================================================================
    // 2. GB/T 7813-2008 剖分式立式轴承座（SN505–SN518）
    // =========================================================================

    private static Assembly BuildSplitPlummerBlock(Geometry g, HousingSpec spec)
    {
        var m = spec.Model;
        double l = m.BodyLengthXMm;
        double a = m.BodyWidthYMm; // cap width C along Y
        double h = m.CenterHeightMm;
        double h0 = m.BodyHeightZMm;
        double footH = m.FlangeThicknessMm;
        double j = m.BoltPitchMm;
        double n = m.BoltHoleMm;
        double n1 = m.SlotLengthMm;
        double dSeat = m.BearingOutsideMm;
        double seatW = m.SeatDepthMm;
        double d3Seal = m.PilotDiameterMm;
        double boreR = dSeat / 2.0 + 0.02;
        double outerArchR = Math.Max(boreR + 10.0, h0 - h - 3.5);
        double footBaseW = Math.Max(46.0, Math.Min(a * 0.72, j - l * 0.1));
        double capBoltX = boreR + 0.5 * Math.Max(14.0, (j - n1 - 2 * boreR) * 0.36);
        double earHalfX = capBoltX + Math.Max(10.0, dSeat * 0.12);
        double capBoltD = dSeat >= 100 ? 12.0 : 10.0;

        // Lower Housing Base (Z ∈ [0, H])
        var baseFootProfile = new[]
        {
            SketchEdge.LineAt(-l / 2.0, 0),
            SketchEdge.LineAt(l / 2.0, 0),
            SketchEdge.LineAt(l / 2.0, footH - 3.0),
            SketchEdge.LineAt(l / 2.0 - 3.0, footH),
            SketchEdge.LineAt(earHalfX, footH),
            SketchEdge.LineAt(earHalfX, h),
            SketchEdge.LineAt(-earHalfX, h),
            SketchEdge.LineAt(-earHalfX, footH),
            SketchEdge.LineAt(-l / 2.0 + 3.0, footH),
            SketchEdge.LineAt(-l / 2.0, footH - 3.0),
        };
        var baseShape = g.RingPlate([baseFootProfile], a * 0.74);
        baseShape = g.Reorient(baseShape, 1, 0, 0, Math.PI / 2, 0, a * 0.37, 0);

        // Central cylindrical saddle below split plane Z = H
        var lowerCylinder = g.Reorient(g.Cylinder(2 * outerArchR, -a / 2.0, a), 1, 0, 0, -Math.PI / 2, 0, 0, h);
        lowerCylinder = g.Intersect(lowerCylinder, g.Box(-outerArchR - 2, -a / 2.0 - 1, 0, 2 * outerArchR + 4, a + 2, h));
        baseShape = g.Fuse(baseShape, lowerCylinder);

        // Upper Housing Cap (Z ∈ [H, H0])
        double capEarH = Math.Min(h0 - h - 6.0, capBoltD * 1.4);
        var capEarBlock = g.Box(-earHalfX, -a * 0.36, h, 2 * earHalfX, a * 0.72, capEarH);
        var upperArch = g.Reorient(g.Cylinder(2 * outerArchR, -a / 2.0, a), 1, 0, 0, -Math.PI / 2, 0, 0, h);
        upperArch = g.Intersect(upperArch, g.Box(-outerArchR - 2, -a / 2.0 - 1, h, 2 * outerArchR + 4, a + 2, h0 - h - 2.0));
        var capShape = g.Fuse(capEarBlock, upperArch);

        // Bearing bore (ØD, width CaSeat), central locknut/lubrication chamber, side seal grooves (Ød3), shaft clearance bore
        double sealGrooveDepth = Math.Clamp((a - seatW) * 0.28, 5.5, 10.0);
        double chamberSpan = Math.Max(seatW + 4.0, a - 2.0 * sealGrooveDepth - 4.5);
        double chamberD = Math.Min(dSeat - 4.0, Math.Max(d3Seal + 8.0, m.ShaftDiameterMm + 22.0));
        var orientedSeat = g.Reorient(g.Cylinder(2 * boreR, -seatW / 2.0, seatW), 1, 0, 0, -Math.PI / 2, 0, 0, h);
        var orientedShaftBore = g.Reorient(g.Cylinder(d3Seal + 2.0, -a / 2.0 - 1, a + 2), 1, 0, 0, -Math.PI / 2, 0, 0, h);
        var orientedChamber = g.Reorient(g.Cylinder(chamberD, -chamberSpan / 2.0, chamberSpan), 1, 0, 0, -Math.PI / 2, 0, 0, h);
        var orientedRearSealGroove = g.Reorient(g.Cylinder(d3Seal + 6.5, -a / 2.0 + 2.0, sealGrooveDepth), 1, 0, 0, -Math.PI / 2, 0, 0, h);
        var orientedFrontSealGroove = g.Reorient(g.Cylinder(d3Seal + 6.5, a / 2.0 - 2.0 - sealGrooveDepth, sealGrooveDepth), 1, 0, 0, -Math.PI / 2, 0, 0, h);

        foreach (var tool in new[] { orientedSeat, orientedShaftBore, orientedChamber, orientedRearSealGroove, orientedFrontSealGroove })
        {
            baseShape = g.Cut(baseShape, tool);
            capShape = g.Cut(capShape, tool);
        }

        // Foot mounting bolt slots & split-plane cap bolt holes
        foreach (double sx in new[] { -j / 2.0, j / 2.0 })
            baseShape = g.Cut(baseShape, ElongatedSlot(g, sx, 0, -1, footH + 4, n, n1));

        double screwHeadD = capBoltD * 1.5;
        foreach (double bx in new[] { -capBoltX, capBoltX })
        {
            baseShape = g.Cut(baseShape, g.Cylinder(capBoltD, h - 18.0, 20.0, bx, 0));
            capShape = g.Cut(capShape, g.Cylinder(capBoltD + 0.6, h - 1.0, capEarH + 4, bx, 0));
            capShape = g.Cut(capShape, g.Cylinder(screwHeadD + 1.5, h + capEarH - 2.0, h0 - h + 4, bx, 0));
        }

        // Grease nipple on top flat face of cap
        double topCapZ = Math.Min(h + outerArchR, h0 - 2.0);
        capShape = g.Cut(capShape, g.Cylinder(2.6, h + boreR - 1.0, topCapZ - h - boreR + 2.0));
        capShape = g.Cut(capShape, g.Cylinder(m.GreaseThreadMm + 0.04, topCapZ - 4.5, 5.5));

        // 2 Socket Cap Bolts uniting Cap to Base
        var capBoltShape = FastenerScrew.Build(g, "cap", capBoltD, capBoltD >= 12 ? 1.75 : 1.5,
            16.0, capBoltD, screwHeadD, capBoltD * 0.85, capBoltD * 0.5, 0, 0, 0);
        var capBoltPart = new Part("CapBolt", capBoltShape);

        // 2 End Felt Seals in side grooves (or closed plug if end_cover=closed)
        double sealRIn = m.ShaftDiameterMm / 2.0 + 0.3;
        double sealROut = (d3Seal + 6.0) / 2.0 - 0.15;
        double sealThick = Math.Max(3.5, sealGrooveDepth - 0.8);
        Shape MakeSnSeal(bool closed) => g.Reorient(
            closed ? g.Cylinder(2 * sealROut, 0, sealThick) : BearingGeometry.Annulus(g, sealRIn, sealROut, 0, sealThick),
            1, 0, 0, -Math.PI / 2, 0, 0, h);
        var rearSealPart = new Part("SealRingRear", MakeSnSeal(false));
        var frontSealPart = new Part(spec.EndCover == EndCoverMode.Closed ? "EndPlugFront" : "SealRingFront",
            MakeSnSeal(spec.EndCover == EndCoverMode.Closed));

        var items = new List<Occurrence>
        {
            new(new Part("HousingBase", baseShape)),
            new(new Part("HousingCap", capShape)),
            new(BuildGreaseNipplePart(g, m.GreaseThreadMm), new(0, 0, topCapZ - 2.8)),
            new(capBoltPart, new(-capBoltX, 0, h + capEarH - 1.8)),
            new(capBoltPart, new(capBoltX, 0, h + capEarH - 1.8)),
            new(rearSealPart, new(0, -a / 2.0 + 2.4, 0)),
            new(frontSealPart, new(0, a / 2.0 - 2.4 - sealThick, 0)),
        };

        if (spec.IncludeBearing)
        {
            items.Add(new(BuildSelfAligningWithAdapter(g, m)));
        }

        return new(spec.ProductName, items.ToArray());
    }

    private static Assembly BuildSelfAligningWithAdapter(Geometry g, HousingModelSpec m)
    {
        double dShaft = m.ShaftDiameterMm;
        double dBrgBore = dShaft + 5.0; // standard tapered bore 12xxK has nominal d = dShaft + 5 mm (e.g. H205: shaft Ø20, brg Ø25)
        double dOuter = m.BearingOutsideMm;
        double bw = m.BearingWidthMm;
        double dw = m.BallDiameterMm;
        int z = m.BallCount;
        double h = m.CenterHeightMm;

        double brgInnerR = dBrgBore / 2.0;
        double outsideR = dOuter / 2.0;
        double pitchR = (brgInnerR + outsideR) / 2.0;
        double ballR = dw / 2.0;
        double mid = 0.0;
        double rowOff = 0.23 * bw;
        double cham = 0.6;
        double innerHigh = pitchR - 0.44 * ballR;
        double innerLow = pitchR - 0.90 * ballR;
        double sphR = Math.Sqrt(pitchR * pitchR + rowOff * rowOff) + ballR + 0.04;
        double outerHigh = Math.Sqrt(Math.Max(1.0, sphR * sphR - (bw / 2.0) * (bw / 2.0)));

        // Spherical raceway outer ring (centered at Z=0 -> Y=0)
        var outer = g.RevolveMeridian(0,
        [
            SketchEdge.LineAt(outerHigh, -bw / 2.0),
            SketchEdge.LineAt(outsideR - cham, -bw / 2.0),
            SketchEdge.LineAt(outsideR, -bw / 2.0 + cham),
            SketchEdge.LineAt(outsideR, bw / 2.0 - cham),
            SketchEdge.LineAt(outsideR - cham, bw / 2.0),
            SketchEdge.ArcAt(outerHigh, bw / 2.0, sphR, 0),
        ]);

        // Inner ring with 2 ball tracks
        var inner = g.RevolveMeridian(0,
        [
            SketchEdge.LineAt(brgInnerR + cham, -bw / 2.0),
            SketchEdge.LineAt(innerLow, -bw / 2.0),
            SketchEdge.LineAt(innerHigh, -bw / 2.0 + 0.5),
            SketchEdge.LineAt(innerHigh, bw / 2.0 - 0.5),
            SketchEdge.LineAt(innerLow, bw / 2.0),
            SketchEdge.LineAt(brgInnerR + cham, bw / 2.0),
            SketchEdge.LineAt(brgInnerR, bw / 2.0 - cham),
            SketchEdge.LineAt(brgInnerR, -bw / 2.0 + cham),
        ]);
        inner = g.Cut(inner, g.Torus(-rowOff, pitchR, 1.03 * ballR));
        inner = g.Cut(inner, g.Torus(rowOff, pitchR, 1.03 * ballR));

        // Adapter sleeve H2xx (clamping bore = dShaft, tapered OD under inner ring, DIN 981 KM slotted locknut)
        double sleeveW = bw + 12.0;
        var sleeve = BearingGeometry.Annulus(g, dShaft / 2.0, brgInnerR - 0.02, -sleeveW / 2.0, sleeveW);
        double kmOD = Math.Min(dOuter - 8.0, dBrgBore + 8.0);
        var lockNut = BuildSlottedLockNut(g, dBrgBore + 0.04, kmOD, 5.5);

        Shape Orient(Shape sh) => g.Reorient(sh, 1, 0, 0, -Math.PI / 2, 0, 0, h);
        var ballPart = new Part("Ball", g.Sphere(ballR));
        var ballOccs = new List<Occurrence>(z * 2);
        foreach (int rowSign in new[] { -1, 1 })
        {
            double phase = rowSign < 0 ? 0.0 : Math.PI / z;
            for (int i = 0; i < z; i++)
            {
                double ang = phase + i * Math.Tau / z;
                ballOccs.Add(new(ballPart, new(pitchR * Math.Cos(ang), mid + rowSign * rowOff, h - pitchR * Math.Sin(ang))));
            }
        }

        return new(m.MatchedBearing,
            new(new Part("OuterRing", Orient(outer))),
            new(new Part("InnerRing", Orient(inner))),
            new(new Part("AdapterSleeve", Orient(sleeve))),
            new(new Part("AdapterLockNut", Orient(lockNut)), new(0, bw / 2.0 + 0.4, 0)),
            new(new Assembly("RollingSet", ballOccs.ToArray())));
    }

    // =========================================================================
    // 3. FA 滚珠丝杠支撑座：BK / EK / FK (固定端) & BF / EF / FF (支撑浮动端)
    // =========================================================================

    private static Assembly BuildBallScrewFixedUnit(Geometry g, HousingSpec spec)
    {
        var m = spec.Model;
        double dShaft = m.ShaftDiameterMm;
        double dOuter = m.BearingOutsideMm;
        double wBrg = m.BearingWidthMm;
        double seatR = dOuter / 2.0 + 0.02;
        double ballR = m.BallDiameterMm / 2.0;
        int zCount = m.BallCount;
        double bodyL = m.BodyWidthYMm; // axial thickness along shaft
        double frontCoverT = Math.Clamp(m.FlangeThicknessMm, 5.0, 12.0);

        Shape housing = m.Family switch
        {
            HousingFamily.Bk => BuildBkHousingBlock(g, m, bodyL),
            HousingFamily.Ek => BuildEkHousingBlock(g, m, bodyL),
            HousingFamily.Fk => BuildFkHousingFlange(g, m),
            _ => throw new ArgumentOutOfRangeException(nameof(spec)),
        };

        double bearingCenterZ = m.Family == HousingFamily.Fk
            ? (m.FlangeThicknessMm - m.PilotDepthMm) / 2.0
            : bodyL / 2.0;
        double rearBrgZ = bearingCenterZ - wBrg;
        double frontBrgZ = bearingCenterZ;
        double coverStartZ = m.Family == HousingFamily.Fk ? m.FlangeThicknessMm : bodyL;
        double nutStartZ = coverStartZ + frontCoverT + 0.5;
        double blockHalfW = m.Family == HousingFamily.Bk ? m.SeatDepthMm / 2.0 : m.BodyLengthXMm / 2.0;
        double maxCoverR = m.Family == HousingFamily.Fk
            ? Math.Min(m.BodyWidthYMm / 2.0 - 0.5, m.PilotDiameterMm / 2.0 + 3.0)
            : Math.Min(blockHalfW - 0.5, m.BodyHeightZMm - m.CenterHeightMm - 0.5);
        double coverR = Math.Clamp((seatR + maxCoverR) / 2.0 + (maxCoverR - seatR) * 0.45, seatR + 2.0, Math.Max(seatR + 2.5, maxCoverR));
        double boltCircleR = Math.Min(coverR - 2.2, (seatR + coverR) / 2.0 + 0.5);

        // Cut bearing bore & front preload cover screw holes
        double housingSpan = m.Family == HousingFamily.Fk ? m.BodyHeightZMm : bodyL;
        double boreStart = m.Family == HousingFamily.Fk ? -m.PilotDepthMm - 2.0 : -2.0;
        var boreCut = g.Cylinder(2 * seatR, boreStart, housingSpan + 4.0);
        var screwSize = dShaft >= 25 ? 5.0 : dShaft >= 15 ? 4.0 : 3.0;
        for (int i = 0; i < 4; i++)
        {
            double ang = (45 + i * 90) * Math.PI / 180.0;
            boreCut = g.Fuse(boreCut, g.Cylinder(screwSize + 0.1, coverStartZ - 8.5, 9.5,
                boltCircleR * Math.Cos(ang), boltCircleR * Math.Sin(ang)));
        }
        var orientedCut = m.IsStanding
            ? g.Reorient(boreCut, 1, 0, 0, -Math.PI / 2, 0, 0, m.CenterHeightMm)
            : boreCut;
        housing = g.Cut(housing, orientedCut);

        // Front preload cover plate
        double sealBoreR = dShaft / 2.0 + Math.Max(1.8, (seatR - dShaft / 2.0) * 0.36);
        var coverPlate = BearingGeometry.Annulus(g, sealBoreR + 1.8, coverR, 0, frontCoverT);
        var screwHead = FastenerScrew.Build(g, "cap", screwSize, screwSize * 0.15 + 0.35, 8.0,
            screwSize, screwSize * 1.5, screwSize * 0.85, screwSize * 0.5, 0, 0, 0);
        for (int i = 0; i < 4; i++)
        {
            double ang = (45 + i * 90) * Math.PI / 180.0;
            coverPlate = g.Cut(coverPlate, g.Cylinder(screwSize + 0.3, -1, frontCoverT + 2,
                boltCircleR * Math.Cos(ang), boltCircleR * Math.Sin(ang)));
        }

        // Back-to-back (DF) dual angular contact ball bearings (Front & Rear) + LockNut + 2 Oil Seals
        var (innerOne, outerOne, pitchR) = BuildAngularSingleRowShapes(g, dShaft, dOuter, wBrg, m.BallDiameterMm, 30.0);
        var cagePart = BearingGeometry.WindowCage(g, zCount, pitchR, wBrg / 2.0, ballR, 1.12 * ballR, 0.12 * ballR);
        double sealRIn = dShaft / 2.0 + 0.15;
        double sealROut = Math.Min(seatR - 0.1, sealBoreR + 1.7);
        double rearMargin = rearBrgZ - (m.Family == HousingFamily.Fk ? -m.PilotDepthMm : 0.0);
        double sealThick = Math.Clamp(rearMargin - 0.6, 1.4, 2.8);
        var oilSeal = BearingGeometry.Annulus(g, sealRIn, sealROut, 0, sealThick);
        double maxNutOD = 2.0 * (boltCircleR - screwSize * 0.75 - 0.5);
        double lockNutOD = Math.Min(maxNutOD, dShaft + Math.Max(6.0, dShaft * 0.45));
        double lockNutW = Math.Clamp(0.45 * dShaft, 5.0, 12.0);
        var lockNut = BuildSlottedLockNut(g, dShaft, lockNutOD, lockNutW);

        Shape OrientForAxis(Shape sh, double zAlongAxis) => m.IsStanding
            ? g.Reorient(sh, 1, 0, 0, -Math.PI / 2, 0, zAlongAxis, m.CenterHeightMm)
            : g.Reorient(sh, 0, 0, 1, 0, 0, 0, zAlongAxis);

        // Flip rear angular bearing 180° for DF back-to-back contact angles
        var rearOuter = OrientForAxis(g.Reorient(outerOne, 1, 0, 0, Math.PI, 0, 0, wBrg), rearBrgZ);
        var rearInner = OrientForAxis(g.Reorient(innerOne, 1, 0, 0, Math.PI, 0, 0, wBrg), rearBrgZ);
        var frontOuter = OrientForAxis(outerOne, frontBrgZ);
        var frontInner = OrientForAxis(innerOne, frontBrgZ);
        var ballPart = new Part("Ball", g.Sphere(ballR));

        Occurrence MakeBallRow(string name, double zMid)
        {
            var arr = new Occurrence[zCount];
            for (int i = 0; i < zCount; i++)
            {
                double ang = i * Math.Tau / zCount;
                double px = pitchR * Math.Cos(ang);
                double py = pitchR * Math.Sin(ang);
                var pos = m.IsStanding
                    ? new Position(px, zMid, m.CenterHeightMm - py)
                    : new Position(px, py, zMid);
                arr[i] = new(ballPart, pos);
            }
            return new(new Assembly(name, arr));
        }

        var coverPart = new Part("PreloadCover", OrientForAxis(coverPlate, coverStartZ));
        var sealPart = new Part("OilSeal", OrientForAxis(oilSeal, 0));
        var nutPart = new Part("LockNut", OrientForAxis(lockNut, nutStartZ));

        Position LocalZ(double z) => m.IsStanding ? new Position(0, z, 0) : new Position(0, 0, z);
        var coverScrewPart = new Part("CoverScrew", m.IsStanding
            ? g.Reorient(screwHead, 1, 0, 0, -Math.PI / 2)
            : screwHead);

        double rearSealPos = rearBrgZ - sealThick - 0.3;
        var items = new List<Occurrence> { new(new Part("Housing", housing)) };
        if (!spec.IncludeBearing)
            return new(spec.ProductName, items.ToArray());

        items.AddRange(
        [
            new(coverPart),
            new(new Part("OuterRingRear", rearOuter)),
            new(new Part("InnerRingRear", rearInner)),
            new(new Part("OuterRingFront", frontOuter)),
            new(new Part("InnerRingFront", frontInner)),
            new(new Part("Cage", OrientForAxis(ExtractPartShape(cagePart), 0)), LocalZ(rearBrgZ)),
            new(new Part("Cage", OrientForAxis(ExtractPartShape(cagePart), 0)), LocalZ(frontBrgZ)),
            MakeBallRow("RearRollingSet", rearBrgZ + wBrg / 2.0),
            MakeBallRow("FrontRollingSet", frontBrgZ + wBrg / 2.0),
            new(sealPart, LocalZ(rearSealPos)),
            new(sealPart, LocalZ(coverStartZ + 0.5)),
            new(nutPart),
        ]);
        for (int i = 0; i < 4; i++)
        {
            double ang = (45 + i * 90) * Math.PI / 180.0;
            double px = boltCircleR * Math.Cos(ang);
            double py = boltCircleR * Math.Sin(ang);
            var pos = m.IsStanding
                ? new Position(px, coverStartZ + frontCoverT, m.CenterHeightMm - py)
                : new Position(px, py, coverStartZ + frontCoverT);
            items.Add(new(coverScrewPart, pos));
        }

        return new(spec.ProductName, items.ToArray());
    }

    private static Assembly BuildBallScrewSupportUnit(Geometry g, HousingSpec spec)
    {
        var m = spec.Model;
        double dShaft = m.ShaftDiameterMm;
        double dOuter = m.BearingOutsideMm;
        double wBrg = m.BearingWidthMm;
        double seatR = dOuter / 2.0 + 0.02;
        double ballR = m.BallDiameterMm / 2.0;
        int zCount = m.BallCount;
        double bodyL = m.BodyWidthYMm;

        Shape housing = m.Family switch
        {
            HousingFamily.Bf => BuildBkHousingBlock(g, m, bodyL),
            HousingFamily.Ef => BuildEkHousingBlock(g, m, bodyL),
            HousingFamily.Ff => BuildFkHousingFlange(g, m),
            _ => throw new ArgumentOutOfRangeException(nameof(spec)),
        };

        double bearingCenterZ = m.Family == HousingFamily.Ff
            ? (m.FlangeThicknessMm - m.PilotDepthMm) / 2.0
            : bodyL / 2.0;
        double brgStartZ = bearingCenterZ - wBrg / 2.0;

        // Bore ØD with side clearance
        double boreSpan = m.Family == HousingFamily.Ff ? m.BodyHeightZMm : bodyL;
        double boreStart = m.Family == HousingFamily.Ff ? -m.PilotDepthMm - 2.0 : -2.0;
        var boreCut = g.Cylinder(2 * seatR, boreStart, boreSpan + 4.0);
        var orientedCut = m.IsStanding
            ? g.Reorient(boreCut, 1, 0, 0, -Math.PI / 2, 0, 0, m.CenterHeightMm)
            : boreCut;
        housing = g.Cut(housing, orientedCut);

        // Single Deep-Groove Ball Bearing + Retaining Circlip
        double pitchR = (dShaft / 2.0 + dOuter / 2.0) / 2.0;
        double cham = Math.Clamp(0.05 * dShaft, 0.35, 0.8);
        double innerSh = Math.Max(dShaft / 2.0 + 1.5, pitchR - 0.48 * ballR);
        double outerSh = Math.Min(dOuter / 2.0 - 1.5, pitchR + 0.48 * ballR);
        var groove = g.Torus(wBrg / 2.0, pitchR, 1.02 * ballR);

        var inner = g.RevolveMeridian(0,
        [
            SketchEdge.LineAt(dShaft / 2.0 + cham, 0),
            SketchEdge.LineAt(innerSh, 0),
            SketchEdge.LineAt(innerSh, wBrg),
            SketchEdge.LineAt(dShaft / 2.0 + cham, wBrg),
            SketchEdge.LineAt(dShaft / 2.0, wBrg - cham),
            SketchEdge.LineAt(dShaft / 2.0, cham),
        ]);
        inner = g.Cut(inner, groove);

        var outer = g.RevolveMeridian(0,
        [
            SketchEdge.LineAt(outerSh, 0),
            SketchEdge.LineAt(dOuter / 2.0 - cham, 0),
            SketchEdge.LineAt(dOuter / 2.0, cham),
            SketchEdge.LineAt(dOuter / 2.0, wBrg - cham),
            SketchEdge.LineAt(dOuter / 2.0 - cham, wBrg),
            SketchEdge.LineAt(outerSh, wBrg),
        ]);
        outer = g.Cut(outer, groove);

        var cage = BearingGeometry.WindowCage(g, zCount, pitchR, wBrg / 2.0, ballR, 1.12 * ballR, 0.12 * ballR);
        double ringThick = Math.Clamp(0.08 * dShaft, 0.8, 1.6);
        var circlip = BuildCirclip(g, dShaft, ringThick);

        Shape Orient(Shape sh, double zLocal) => m.IsStanding
            ? g.Reorient(sh, 1, 0, 0, -Math.PI / 2, 0, zLocal, m.CenterHeightMm)
            : g.Reorient(sh, 0, 0, 1, 0, 0, 0, zLocal);

        var ballPart = new Part("Ball", g.Sphere(ballR));
        var balls = new Occurrence[zCount];
        for (int i = 0; i < zCount; i++)
        {
            double ang = i * Math.Tau / zCount;
            double px = pitchR * Math.Cos(ang);
            double py = pitchR * Math.Sin(ang);
            var pos = m.IsStanding
                ? new Position(px, bearingCenterZ, m.CenterHeightMm - py)
                : new Position(px, py, bearingCenterZ);
            balls[i] = new(ballPart, pos);
        }

        if (!spec.IncludeBearing)
            return new(spec.ProductName, new Occurrence(new Part("Housing", housing)));

        return new(spec.ProductName,
            new(new Part("Housing", housing)),
            new(new Part("OuterRing", Orient(outer, brgStartZ))),
            new(new Part("InnerRing", Orient(inner, brgStartZ))),
            new(new Part("Cage", Orient(ExtractPartShape(cage), brgStartZ))),
            new(new Assembly("RollingSet", balls)),
            new(new Part("RetainingRing", Orient(circlip, brgStartZ + wBrg + 0.4))));
    }

    private static Shape BuildBkHousingBlock(Geometry g, HousingModelSpec m, double lengthY)
    {
        // Stepped T-block profile: base width B (height H1), upper neck width B1 (height H)
        double b = m.BodyLengthXMm;
        double h = m.BodyHeightZMm;
        double b1 = m.SeatDepthMm;
        double h1 = m.PilotDiameterMm;
        double p = m.BoltPitchMm;
        double xHole = m.BoltHoleMm;
        double yCbore = m.CounterboreDiameterMm;
        double zCbore = m.CounterboreDepthMm;

        var profile = new[]
        {
            SketchEdge.LineAt(-b / 2.0, 0),
            SketchEdge.LineAt(b / 2.0, 0),
            SketchEdge.LineAt(b / 2.0, h1),
            SketchEdge.LineAt(b1 / 2.0, h1),
            SketchEdge.LineAt(b1 / 2.0, h),
            SketchEdge.LineAt(-b1 / 2.0, h),
            SketchEdge.LineAt(-b1 / 2.0, h1),
            SketchEdge.LineAt(-b / 2.0, h1),
        };
        var block = g.RingPlate([profile], lengthY);
        block = g.Reorient(block, 1, 0, 0, Math.PI / 2, 0, lengthY, 0);

        // Two vertical counterbored mounting holes on flange wings (X = ±P/2, Y = lengthY/2)
        foreach (double sx in new[] { -p / 2.0, p / 2.0 })
        {
            block = g.Cut(block, g.Cylinder(xHole, -1, h1 + 2, sx, lengthY / 2.0));
            block = g.Cut(block, g.Cylinder(yCbore, h1 - zCbore, zCbore + 2, sx, lengthY / 2.0));
        }
        return block;
    }

    private static Shape BuildEkHousingBlock(Geometry g, HousingModelSpec m, double lengthY)
    {
        double b = m.BodyLengthXMm;
        double h = m.BodyHeightZMm;
        double p = m.BoltPitchMm;
        double xHole = m.BoltHoleMm;
        double yCbore = m.CounterboreDiameterMm;
        double zCbore = m.CounterboreDepthMm;

        var block = g.Box(-b / 2.0, 0, 0, b, lengthY, h);
        // Side machined reliefs & counterbored mounting holes
        foreach (double sx in new[] { -p / 2.0, p / 2.0 })
        {
            block = g.Cut(block, g.Cylinder(xHole, -1, h + 2, sx, lengthY / 2.0));
            block = g.Cut(block, g.Cylinder(yCbore, h - zCbore, zCbore + 2, sx, lengthY / 2.0));
        }
        return block;
    }

    private static Shape BuildFkHousingFlange(Geometry g, HousingModelSpec m)
    {
        double aFlange = m.BodyLengthXMm;   // circular flange OD
        double bWidth = m.BodyWidthYMm;     // parallel flat cropped width
        double overallL = m.BodyHeightZMm;  // total axial housing length
        double tFlange = m.FlangeThicknessMm;
        double dPilot = m.PilotDiameterMm;
        double pilotLen = m.PilotDepthMm;
        double pcd = m.BoltPitchMm;
        double xHole = m.BoltHoleMm;
        double yCbore = m.CounterboreDiameterMm;
        double zCbore = m.CounterboreDepthMm;

        // Cropped circular flange (intersection of circle ØA and rectangle B wide)
        var round = g.Cylinder(aFlange, 0, tFlange);
        var crop = g.Box(-bWidth / 2.0, -aFlange / 2.0 - 2.0, -1, bWidth, aFlange + 4.0, tFlange + 2);
        var flange = g.Intersect(round, crop);
        var pilot = g.Cylinder(dPilot, -pilotLen, pilotLen + tFlange);
        var body = g.Fuse(flange, pilot);

        // 4 mounting holes on PCD at 45° with counterbores recessed from +Z flange face
        double pcdR = pcd / 2.0;
        for (int i = 0; i < 4; i++)
        {
            double ang = (45 + i * 90) * Math.PI / 180.0;
            double px = pcdR * Math.Cos(ang);
            double py = pcdR * Math.Sin(ang);
            body = g.Cut(body, g.Cylinder(xHole, -pilotLen - 2, overallL + 4, px, py));
            body = g.Cut(body, g.Cylinder(yCbore, tFlange - zCbore, zCbore + 2, px, py));
        }
        return body;
    }

    private static (Shape Inner, Shape Outer, double PitchR) BuildAngularSingleRowShapes(
        Geometry g, double boreD, double outsideD, double width, double ballD, double contactAngleDeg)
    {
        double bore = boreD / 2.0;
        double outside = outsideD / 2.0;
        double pitch = (bore + outside) / 2.0;
        double middle = width / 2.0;
        double radius = ballD / 2.0;
        double chamfer = Math.Clamp(0.04 * boreD, 0.3, 0.8);
        double innerHigh = pitch - 0.38 * radius;
        double innerLow = pitch - 0.88 * radius;
        double outerHigh = pitch + 0.38 * radius;
        double outerLow = pitch + 0.88 * radius;

        var inner = g.RevolveProfile(
        [
            bore + chamfer, 0, innerHigh, 0, innerHigh, middle + 0.10 * radius,
            innerLow, middle + 0.65 * radius, innerLow, width, bore + chamfer, width,
            bore, width - chamfer, bore, chamfer,
        ]);
        var outer = g.RevolveProfile(
        [
            outerLow, 0, outside - chamfer, 0, outside, chamfer, outside, width - chamfer,
            outside - chamfer, width, outerHigh, width, outerHigh, middle - 0.10 * radius,
            outerLow, middle - 0.65 * radius,
        ]);
        double rad = contactAngleDeg * Math.PI / 180.0;
        double dr = 0.03 * radius * Math.Cos(rad);
        double dz = 0.03 * radius * Math.Sin(rad);
        inner = g.Cut(inner, g.Torus(middle + dz, pitch + dr, 1.03 * radius));
        outer = g.Cut(outer, g.Torus(middle - dz, pitch - dr, 1.03 * radius));
        return (inner, outer, pitch);
    }

    private static Shape BuildSlottedLockNut(Geometry g, double dShaft, double outsideD, double thickness)
    {
        var body = BearingGeometry.Annulus(g, dShaft / 2.0, outsideD / 2.0, 0, thickness);
        body = g.Cut(body, g.Frustum(outsideD / 2.0 - 0.6, outsideD / 2.0 + 0.2, 0.8, thickness - 0.8));
        // 4 spanner slots around rim
        double slotW = Math.Clamp(outsideD * 0.14, 2.5, 5.0);
        double slotR = outsideD / 2.0 - 1.5;
        for (int i = 0; i < 4; i++)
        {
            var slot = g.Box(slotR, -slotW / 2.0, -0.5, 3.0, slotW, thickness + 1.0);
            body = g.Cut(body, g.Reorient(slot, 0, 0, 1, i * Math.PI / 2.0));
        }
        return body;
    }

    private static Shape BuildCirclip(Geometry g, double dShaft, double thickness)
    {
        double rIn = dShaft / 2.0 + 0.08;
        double rOut = rIn + Math.Clamp(0.22 * dShaft, 2.0, 4.5);
        var ring = BearingGeometry.Annulus(g, rIn, rOut, 0, thickness);
        return g.Cut(ring, g.Box(0, -1.5, -0.5, rOut + 2.0, 3.0, thickness + 1.0));
    }

    // =========================================================================
    // 4. Geometry Helpers
    // =========================================================================

    private static Shape SphericalZone(Geometry g, double radius, double halfWidth, double centerZ)
    {
        double halfW = Math.Min(halfWidth, radius - 0.5);
        return g.Intersect(g.Sphere(radius, centerZ), g.Cylinder(2 * radius + 2, centerZ - halfW, 2 * halfW));
    }

    private static Shape RoundedRectPlate(Geometry g, double widthX, double heightY, double cornerR, double thickness)
    {
        double hx = widthX / 2.0;
        double hy = heightY / 2.0;
        double r = Math.Min(cornerR, Math.Min(hx, hy) * 0.45);
        double dMid = r * (1.0 - Math.Sqrt(0.5));
        var loop = new[]
        {
            SketchEdge.LineAt(-hx + r, -hy),
            SketchEdge.ArcAt(hx - r, -hy, hx - dMid, -hy + dMid),
            SketchEdge.LineAt(hx, -hy + r),
            SketchEdge.ArcAt(hx, hy - r, hx - dMid, hy - dMid),
            SketchEdge.LineAt(hx - r, hy),
            SketchEdge.ArcAt(-hx + r, hy, -hx + dMid, hy - dMid),
            SketchEdge.LineAt(-hx, hy - r),
            SketchEdge.ArcAt(-hx, -hy + r, -hx + dMid, -hy + dMid),
        };
        return g.RingPlate([loop], thickness);
    }

    private static Shape ElongatedSlot(Geometry g, double cx, double cy, double z, double depth, double widthN, double lengthN1)
    {
        double dx = Math.Max(0, lengthN1 - widthN);
        var core = g.Cylinder(widthN, z, depth, cx - dx / 2.0, cy);
        if (dx <= 1e-4)
            return core;
        core = g.Fuse(core, g.Cylinder(widthN, z, depth, cx + dx / 2.0, cy));
        return g.Fuse(core, g.Box(cx - dx / 2.0, cy - widthN / 2.0, z, dx, widthN, depth));
    }

    private static Shape RadialCylinder(Geometry g, double diameter, double rStart, double rEnd, double angleRad, double z)
    {
        double len = rEnd - rStart;
        var cyl = g.Reorient(g.Cylinder(diameter, 0, len), 0, 1, 0, Math.PI / 2);
        return g.Reorient(cyl, 0, 0, 1, angleRad, rStart * Math.Cos(angleRad), rStart * Math.Sin(angleRad), z);
    }

    private static Shape RadialOrientShape(Geometry g, Shape zShape, double rStart, double angleRad, double z)
    {
        var cyl = g.Reorient(zShape, 0, 1, 0, Math.PI / 2);
        return g.Reorient(cyl, 0, 0, 1, angleRad, rStart * Math.Cos(angleRad), rStart * Math.Sin(angleRad), z);
    }

    private static double StandingBarrelLength(HousingModelSpec m) =>
        Math.Max(m.BodyWidthYMm + 2.4, m.BearingWidthMm + 12.0);

    private static double UctBarrelLength(HousingModelSpec m) =>
        Math.Max(m.BodyHeightZMm + 2.0, m.BearingWidthMm + 12.0);

    private static double FlangeBowlDiameter(HousingModelSpec m) => m.Family switch
    {
        HousingFamily.Ucfc => Math.Min(m.BoltPitchMm - m.BoltHoleMm - 3.0, m.BearingOutsideMm + Math.Max(10.0, 0.18 * m.BearingOutsideMm)),
        HousingFamily.Ucfl => Math.Min(m.BodyLengthXMm - 2.0, m.BearingOutsideMm + Math.Max(12.0, 0.22 * m.BearingOutsideMm)),
        HousingFamily.Ucf => m.BearingOutsideMm + Math.Max(13.0, 0.22 * m.BearingOutsideMm),
        _ => m.BearingOutsideMm + Math.Max(12.0, 0.20 * m.BearingOutsideMm),
    };

    private static Shape ExtractPartShape(Part part) => part.Shape;
}
