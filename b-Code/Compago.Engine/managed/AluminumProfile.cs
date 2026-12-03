namespace Compago;

internal static class AluminumProfile
{
    private const double HalfWidth = 20;
    private const double GbCornerBoreOffset = 13.5;
    private const double GbCornerBoreRadius = 4.5;
    private const double EuCornerPocketCenter = 15.1;
    private const double EuCornerPocketHalfWidth = 3.4;
    private const double EuCornerPocketRadius = 0.5;

    internal static object WriteVerifiedStep(AluminumProfileSpecs.Section section, double length, string path)
    {
        var domestic = section.Id == AluminumProfileSpecs.GbSection;
        var slot = SlotOutline(section, domestic);
        var cornerCenter = domestic ? GbCornerBoreOffset : EuCornerPocketCenter;
        using var geometry = new Geometry();
        using var document = new StepDocument();
        var shape = BuildStandardShape(geometry, section, length, domestic, slot, cornerCenter);
        Native.Check(Native.DefinePart(document, section.Model, shape));
        Native.Check(Native.Write(document, path));

        using var tree = new StepTree(path);
        if (tree.ReadNodes() is not [{ IsAssembly: false } product] || product.Path != section.Model)
            throw new InvalidOperationException("STEP 未保留铝型材的单个产品及其型号。");
        using var readback = tree.ShapeAt(product.Index);
        var (volume, bottom, top) = readback.Measure();
        Native.Check(Native.BoundsXY(readback, out var width, out var height));
        Match(width, 2 * HalfWidth, "截面宽度");
        Match(height, 2 * HalfWidth, "截面高度");
        Match(bottom, 0, "起始端面 Z");
        Match(top, length, "结束端面 Z");

        var area = volume / (top - bottom);
        var cornerArea = domestic ? CircleArea(GbCornerBoreRadius)
            : RoundedSquareArea(EuCornerPocketHalfWidth, EuCornerPocketRadius);
        var expectedArea = RoundedSquareArea(HalfWidth, section.CornerRadiusMm) - 4 * PolygonArea(slot)
            - 4 * cornerArea - CircleArea(section.BoreMm / 2);
        Match(area, expectedArea, "截面积");

        var midZ = length / 2;
        var bore = readback.DiameterAt(midZ);
        Match(bore, section.BoreMm, "中心通孔");
        var throatWidths = new double[4];
        for (var turn = 0; turn < throatWidths.Length; turn++)
        {
            var throatY = HalfWidth - section.ThroatDepthMm;
            throatWidths[turn] = ReadThroatHalf(readback, turn, throatY, midZ, -1)
                + ReadThroatHalf(readback, turn, throatY, midZ, 1);
            Match(throatWidths[turn], section.SlotMm, $"第 {turn + 1} 个槽的喉口");
            if (Contains(readback, Rotate(new(6, 14), turn), midZ)
                || Contains(readback, Rotate(new(cornerCenter, cornerCenter), turn), midZ)
                || !Contains(readback, Rotate(new(19.5, 13), turn), midZ))
                throw new InvalidOperationException($"STEP 第 {turn + 1} 个槽腔、角部空腔或外壁有误。");
        }

        return new
        {
            section = section.Id, series = section.Series, model = section.Model, drawing_reference = section.Drawing,
            geometry = "nominal_reconstruction_from_drawing", length_mm = length,
            standards_context = new
            {
                gb = new[] { "GB/T 6892-2023", "GB/T 14846-2014" },
                en = new[] { "EN 755-1:2016", "EN 755-9:2016" },
            },
            catalog_area_mm2 = section.CatalogAreaMm2,
            readback = new
            {
                width_mm = Round(width), height_mm = Round(height), length_mm = Round(top - bottom),
                slot_throat_widths_mm = throatWidths.Select(Round).ToArray(), center_bore_mm = Round(bore),
                area_mm2 = Round(area), catalog_area_delta_pct = Round(100 * (area / section.CatalogAreaMm2 - 1)),
                volume_mm3 = Round(volume), solid_count = 1,
            },
        };
    }

    internal static Shape BuildStandardShape(Geometry geometry, string section, double length)
    {
        var spec = AluminumProfileSpecs.Resolve(section, length);
        var domestic = spec.Id == AluminumProfileSpecs.GbSection;
        return BuildStandardShape(geometry, spec, length, domestic, SlotOutline(spec, domestic),
            domestic ? GbCornerBoreOffset : EuCornerPocketCenter);
    }

    private static Shape BuildStandardShape(Geometry geometry, AluminumProfileSpecs.Section section,
        double length, bool domestic, Position[] slot, double cornerCenter)
    {
        var shape = RoundedSquare(geometry, 0, 0, HalfWidth, section.CornerRadiusMm, 0, length);
        var toolLength = length + 2;
        for (var turn = 0; turn < 4; turn++)
        {
            var toolOutline = slot.Select(point => point.Y == HalfWidth ? point with { Y = HalfWidth + 1 } : point)
                .Select(point => Rotate(point, turn));
            var tool = geometry.Prism(toolOutline.SelectMany(point => new[] { point.X, point.Y, -1.0 }).ToArray(),
                0, 0, toolLength);
            shape = geometry.Cut(shape, tool);

            var corner = Rotate(new(cornerCenter, cornerCenter), turn);
            var cavity = domestic
                ? geometry.Cylinder(2 * GbCornerBoreRadius, -1, toolLength, corner.X, corner.Y)
                : RoundedSquare(geometry, corner.X, corner.Y, EuCornerPocketHalfWidth, EuCornerPocketRadius, -1, toolLength);
            shape = geometry.Cut(shape, cavity);
        }
        return geometry.UnifyFaces(geometry.Cut(shape, geometry.Cylinder(section.BoreMm, -1, toolLength)));
    }

    private static Position[] SlotOutline(AluminumProfileSpecs.Section section, bool domestic)
    {
        var halfThroat = section.SlotMm / 2;
        // One half of the +Y slot, from the outside face to the floor. The opposite
        // half and the other three slots follow by reflection and quarter turns.
        Position[] halfSlot = domestic
            ? [new(halfThroat, 20), new(halfThroat, 16.5), new(7, 16.5), new(7, 9.5),
                new(halfThroat, 9.5), new(halfThroat, 6.5)]
            : [new(5.1, 20), new(5.1, 19), new(halfThroat, 19), new(halfThroat, 15.5),
                new(6.3, 15.5), new(6.3, 17.2), new(7.3, 18.2), new(9.2, 18.2),
                new(10.2, 17.2), new(10.2, 11.6), new(4.6, 6)];
        return [..halfSlot, ..halfSlot.Reverse().Select(point => point with { X = -point.X })];
    }

    private static Shape RoundedSquare(Geometry geometry, double x, double y, double halfWidth, double radius,
        double z, double length)
    {
        var side = 2 * halfWidth;
        var straight = side - 2 * radius;
        var shape = geometry.Fuse(geometry.Box(x - halfWidth + radius, y - halfWidth, z, straight, side, length),
            geometry.Box(x - halfWidth, y - halfWidth + radius, z, side, straight, length));
        for (var turn = 0; turn < 4; turn++)
        {
            var corner = Rotate(new(halfWidth - radius, halfWidth - radius), turn);
            shape = geometry.Fuse(shape, geometry.Cylinder(2 * radius, z, length, x + corner.X, y + corner.Y));
        }
        return shape;
    }

    private static Position Rotate(Position point, int turn) => turn switch
    {
        0 => point,
        1 => new(-point.Y, point.X),
        2 => new(-point.X, -point.Y),
        _ => new(point.Y, -point.X),
    };

    private static double ReadThroatHalf(Shape shape, int turn, double y, double z, int side)
    {
        var low = 0d;
        var high = HalfWidth / 2;
        if (Contains(shape, Rotate(new(0, y), turn), z) || !Contains(shape, Rotate(new(side * high, y), turn), z))
            throw new InvalidOperationException("无法在 STEP 截面上定位槽喉边界。");
        for (var step = 0; step < 24; step++)
        {
            var middle = (low + high) / 2;
            if (Contains(shape, Rotate(new(side * middle, y), turn), z))
                high = middle;
            else
                low = middle;
        }
        return (low + high) / 2;
    }

    private static bool Contains(Shape shape, Position point, double z) =>
        Native.Check(Native.Contains(shape, point.X, point.Y, z)) == 1;

    private static double PolygonArea(Position[] points)
    {
        var twiceArea = 0d;
        var previous = points[^1];
        foreach (var point in points)
        {
            twiceArea += previous.X * point.Y - previous.Y * point.X;
            previous = point;
        }
        return Math.Abs(twiceArea) / 2;
    }

    private static double CircleArea(double radius) => Math.PI * radius * radius;

    private static double RoundedSquareArea(double halfWidth, double radius) =>
        4 * halfWidth * halfWidth - 4 * radius * radius + CircleArea(radius);

    private static double Round(double value) => Math.Round(value, 4);

    private static void Match(double actual, double expected, string dimension)
    {
        if (Math.Abs(actual - expected) > 0.002)
            throw new InvalidOperationException(FormattableString.Invariant($"STEP {dimension}应为 {expected:0.####}，回读 {actual:0.####}。"));
    }
}
