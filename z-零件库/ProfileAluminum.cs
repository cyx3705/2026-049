using System.Globalization;

namespace Compago;

internal static partial class ProfileAluminum
{
    internal static Shape Build(Geometry geometry, string section, double length) => section switch
    {
        "gb_2020" => Gb2020(geometry, length),
        "eu_2020" => Eu2020(geometry, length),
        "gb_3030" => Gb3030(geometry, length),
        "eu_3030" => Eu3030(geometry, length),
        "gb_3060" => Gb3060(geometry, length),
        "eu_3060" => Eu3060(geometry, length),
        "gb_4040" => Gb4040(geometry, length),
        "eu_j4040ge" => EuJ4040Ge(geometry, length),
        "gb_4080" => Gb4080(geometry, length),
        "eu_4080" => Eu4080(geometry, length),
        "gb_6060" => Gb6060(geometry, length),
        "eu_6060" => Eu6060(geometry, length),
        "eu_1515" => Eu1515(geometry, length),
        "eu_1530" => Eu1530(geometry, length),
        "eu_1540" => Eu1540(geometry, length),
        "eu_2040" => Eu2040(geometry, length),
        "gb_2040" => Gb2040(geometry, length),
        "eu_2060" => Eu2060(geometry, length),
        "eu_2080" => Eu2080(geometry, length),
        "eu_2525" => Eu2525(geometry, length),
        "eu_3090" => Eu3090(geometry, length),
        "gb_3090" => Gb3090(geometry, length),
        "eu_30120" => Eu30120(geometry, length),
        "eu_30150" => Eu30150(geometry, length),
        "eu_h4040" => EuH4040(geometry, length),
        "eu_4060" => Eu4060(geometry, length),
        "eu_h4080" => EuH4080(geometry, length),
        "eu_40120" => Eu40120(geometry, length),
        "gb_40120" => Gb40120(geometry, length),
        "eu_40160" => Eu40160(geometry, length),
        "eu_4545" => Eu4545(geometry, length),
        "eu_4560" => Eu4560(geometry, length),
        "eu_4590" => Eu4590(geometry, length),
        "eu_5050" => Eu5050(geometry, length),
        "eu_50100" => Eu50100(geometry, length),
        "eu_6060_slot10" => Eu6060Slot10(geometry, length),
        "eu_6090" => Eu6090(geometry, length),
        "eu_60120" => Eu60120(geometry, length),
        "eu_8080" => Eu8080(geometry, length),
        "gb_8080" => Gb8080(geometry, length),
        "eu_80120" => Eu80120(geometry, length),
        "eu_80160" => Eu80160(geometry, length),
        "eu_9090" => Eu9090(geometry, length),
        "eu_100100" => Eu100100(geometry, length),
        _ => throw new ArgumentOutOfRangeException(nameof(section), section, "Missing aluminum profile method."),
    };
}

internal static partial class ProfileAluminum
{
    // TXCL-J4040GE. Dimensions are in mm.
    internal static Shape EuJ4040Ge(Geometry geometry, double length)
    {
        const double halfThroat = 8.2 / 2;
        Position[] halfSlot =
        [
            new(5.1, 0), new(5.1, -1), new(halfThroat, -1), new(halfThroat, -4.5),
            new(6.3, -4.5), new(6.3, -2.8), new(7.3, -1.8), new(9.2, -1.8),
            new(10.2, -2.8), new(10.2, -8.4), new(4.6, -14),
        ];

        return new ProfileStock(geometry, length, width: 40, height: 40, cornerRadius: 0.5)
            .CutTSlots(halfSlot)
            .DrillThrough(6.8, new Position())
            .CutRoundedPockets(side: 6.8, radius: 0.5, Corners(15.1, 15.1))
            .Finish();
    }
}

internal static partial class ProfileAluminum
{
    private static readonly Position[] Gb30Slot =
    [
        new(3.15, 0), new(3.15, -2.5), new(5.15, -2.5), new(5.15, -8.5),
        new(3.75, -9.55), new(2.05, -10.2), new(0.4, -10.55),
    ];

    private static readonly Position[] Eu30Slot =
    [
        new(5.1, 0), new(5.1, -0.9), new(4.1, -0.9), new(4.1, -1.8),
        new(8.25, -1.8), new(8.25, -5.25), new(4.35, -9.3),
    ];

    private static Shape Gb2020(Geometry geometry, double length) =>
        new ProfileStock(geometry, length, 20, 20, cornerRadius: 0.5)
            .CutTSlots(SteppedSlot(throat: 4.3, lip: 1.3, chamber: 8, step: 5.3, depth: 7.1))
            .DrillThrough(3.3, new Position())
            .DrillThrough(4, Corners(7.1, 7.1))
            .Finish();

    private static Shape Eu2020(Geometry geometry, double length) =>
        new ProfileStock(geometry, length, 20, 20, cornerRadius: 1.5)
            .CutTSlots([new(3.6, 0), new(3.6, -0.55), new(3.1, -0.55), new(3.1, -2),
                new(5.5, -2), new(5.5, -3.55), new(2.9, -6.1)])
            .DrillThrough(5, new Position())
            .Finish();

    private static Shape Gb3030(Geometry geometry, double length) =>
        new ProfileStock(geometry, length, 30, 30, cornerRadius: 1)
            .CutTSlots(Gb30Slot)
            .DrillThrough(5, new Position())
            .DrillThrough(6, Corners(10, 10))
            .Finish();

    private static Shape Eu3030(Geometry geometry, double length) =>
        new ProfileStock(geometry, length, 30, 30, cornerRadius: 2)
            .CutTSlots(Eu30Slot)
            .CutFourLobedHoles(6.8, radius: 0.75, reach: 4.35, new Position())
            .DrillThrough(4.2, Corners(11.5, 11.5))
            .Finish();

    private static Shape Gb3060(Geometry geometry, double length) =>
        new ProfileStock(geometry, length, 60, 30, cornerRadius: 1)
            .CutTSlots(Gb30Slot, alongWidth: 2)
            .DrillThrough(5, new(-15, 0), new(15, 0))
            .DrillThrough(6, Corners(25, 10))
            .CutPocket(MiddlePocket(8, 12.5, 5.6, 10.65, 3))
            .Finish();

    private static Shape Eu3060(Geometry geometry, double length) =>
        new ProfileStock(geometry, length, 60, 30, cornerRadius: 2)
            .CutTSlots(Eu30Slot, alongWidth: 2)
            .CutFourLobedHoles(6.8, radius: 0.75, reach: 4.35, new(-15, 0), new(15, 0))
            .DrillThrough(4.2, Corners(26.5, 11.5))
            .CutPocket(MiddlePocket(4.75, 13, 8.8, 9.25, 4.4))
            .Finish();

    private static Shape Gb4040(Geometry geometry, double length) =>
        new ProfileStock(geometry, length, 40, 40, cornerRadius: 3)
            .CutTSlots(SteppedSlot(throat: 8.5, lip: 3.5, chamber: 14, step: 10.5, depth: 13.5))
            .DrillThrough(8.8, new Position())
            .DrillThrough(9, Corners(13.5, 13.5))
            .Finish();

    private static Shape Gb4080(Geometry geometry, double length) =>
        new ProfileStock(geometry, length, 80, 40, cornerRadius: 1.5)
            .CutTSlots(SteppedSlot(throat: 8.3, lip: 4, chamber: 14.2, step: 11, depth: 14), alongWidth: 2)
            .DrillThrough(6.8, new(-20, 0), new(20, 0))
            .CutRoundedPockets(side: 8, radius: 0, Corners(33.5, 13.5))
            .CutPocket(MiddlePocket(10.4, 16, 7.6, 14, 4.1))
            .Finish();

    private static Shape Eu4080(Geometry geometry, double length) =>
        new ProfileStock(geometry, length, 80, 40, cornerRadius: 4.5)
            .CutTSlots([new(5.1, 0), new(5.1, -1), new(4.1, -1), new(4.1, -4.5),
                new(6.6, -4.5), new(6.6, -2.8), new(7.6, -2.4), new(10, -2.4),
                new(10.3, -2.7), new(10.3, -8.2), new(5.8, -12.5)], alongWidth: 2)
            .CutFourLobedHoles(6.8, radius: 0.85, reach: 5.05, new(-20, 0), new(20, 0))
            .CutRoundedPockets(side: 6.3, radius: 0.55, Corners(34.9, 14.8))
            .CutPocket(MiddlePocket(7.3, 16.9, 11, 12.4, 5.8))
            .Finish();

    private static Shape Gb6060(Geometry geometry, double length) =>
        new ProfileStock(geometry, length, 60, 60, cornerRadius: 1)
            .CutTSlots(Gb30Slot, alongWidth: 2, alongHeight: 2)
            .DrillThrough(5, Corners(15, 15))
            .DrillThrough(6, Corners(25, 25))
            .CutPocket(FourfoldPocket([new(27, 8), new(20.65, 8), new(17.95, 10.65), new(16.6, 10.05),
                new(15, 9.8), new(13.1, 10.1), new(11.4, 11.35), new(10.35, 12.5), new(9.8, 14.3),
                new(9.85, 16), new(10.35, 17.25), new(8, 20.55), new(8, 27)]))
            .Finish();

    private static Shape Eu6060(Geometry geometry, double length) =>
        new ProfileStock(geometry, length, 60, 60, cornerRadius: 2)
            .CutTSlots(Eu30Slot, alongWidth: 2, alongHeight: 2)
            .CutFourLobedHoles(6.8, radius: 0.75, reach: 4.35, Corners(15, 15))
            .DrillThrough(4.2, Corners(26.5, 26.5))
            .CutPocket(FourfoldPocket([new(28, 4.75), new(23.85, 4.75), new(19.4, 9.2), new(11.4, 9.2),
                new(10.2, 9.55), new(9.55, 10.2), new(9.2, 11.4), new(9.2, 19.4),
                new(4.75, 23.85), new(4.75, 28)]))
            .Finish();

    private static Position[] SteppedSlot(double throat, double lip, double chamber, double step, double depth) =>
        [new(throat / 2, 0), new(throat / 2, -lip), new(chamber / 2, -lip), new(chamber / 2, -step),
            new(throat / 2, -step), new(throat / 2, -depth)];

    private static Position[] FourfoldPocket(Position[] quadrant) =>
        Enumerable.Range(0, 4).SelectMany(turn => quadrant.Select(point => Rotate(point, turn))).ToArray();

    private static Position[] MiddlePocket(double neck, double height, double shoulder, double waist, double waistHeight)
    {
        Position[] right = [new(neck, height), new(neck, shoulder), new(waist, waistHeight), new(waist, -waistHeight),
            new(neck, -shoulder), new(neck, -height)];
        return [..right, ..right.Reverse().Select(point => point with { X = -point.X })];
    }
}

internal static partial class ProfileAluminum
{
    private sealed class ProfileStock(Geometry geometry, double length, double width,
        double height, double cornerRadius)
    {
        private Shape shape = RoundedRectangle(geometry, new(), width, height, cornerRadius, 0, length);
        private double CutterLength => length + 2;

        // The half slot starts at the outside face (local Y = 0) and runs inward.
        internal ProfileStock CutTSlots(Position[] halfSlot, int alongWidth = 1, int alongHeight = 1)
        {
            for (var turn = 0; turn < 4; turn++)
                CutSlots(halfSlot, turn, turn % 2 == 0 ? alongWidth : alongHeight);
            return this;
        }

        internal ProfileStock CutSlots(Position[] halfSlot, int turn, int count = 1)
        {
            if (count == 0)
                return this;
            var outline = halfSlot.Concat(ReflectX(halfSlot.Reverse().Where(point => point.X != 0))).ToArray();
            var horizontal = turn % 2 == 0;
            var pitch = (horizontal ? width : height) / count;
            var face = (horizontal ? height : width) / 2;
            foreach (var slot in Row(count, pitch))
                CutPocket(outline.Select(p => Rotate(new(p.X + slot.X, face + (p.Y == 0 ? 1 : p.Y)), turn)));
            return this;
        }

        internal ProfileStock CutRoundBottomSlots(double throat, double lip, double chamber, double depth,
            double radius, int alongWidth, int alongHeight = 1)
        {
            var halfChamber = chamber / 2;
            var halfThroat = throat / 2;
            var edgeDepth = depth - radius + Math.Sqrt(radius * radius - halfChamber * halfChamber);
            for (var turn = 0; turn < 4; turn++)
            {
                var horizontal = turn % 2 == 0;
                var count = horizontal ? alongWidth : alongHeight;
                var span = horizontal ? width : height;
                var face = (horizontal ? height : width) / 2;
                foreach (var slot in Row(count, span / count))
                {
                    Position At(double x, double y) => Rotate(new(x + slot.X, y + face), turn);
                    var a = At(halfThroat, 1);
                    var b = At(halfThroat, -lip);
                    var c = At(halfChamber, -lip);
                    var d = At(halfChamber, -edgeDepth);
                    var through = At(0, -depth);
                    var e = At(-halfChamber, -edgeDepth);
                    var f = At(-halfChamber, -lip);
                    var g = At(-halfThroat, -lip);
                    var h = At(-halfThroat, 1);
                    var sketch = new SectionSketch().BeginLoop(a.X, a.Y).LineTo(b.X, b.Y).LineTo(c.X, c.Y)
                        .LineTo(d.X, d.Y).ArcTo(through.X, through.Y, e.X, e.Y)
                        .LineTo(f.X, f.Y).LineTo(g.X, g.Y).LineTo(h.X, h.Y);
                    sketch.CloseLoop();
                    CutSketch(sketch);
                }
            }
            return this;
        }

        internal ProfileStock CutSerratedBores(double rootDiameter, double outerRadius, double toothHalfAngle,
            params Position[] centers)
        {
            const int lobes = 8;
            var halfAngle = toothHalfAngle * Math.PI / 180;
            var pitch = Math.Tau / lobes;
            var rootRadius = rootDiameter / 2;
            foreach (var center in centers)
            {
                Position At(double angle, double radius) =>
                    new(center.X + radius * Math.Cos(angle), center.Y + radius * Math.Sin(angle));
                var first = At(pitch / 2 - halfAngle, rootRadius);
                var sketch = new SectionSketch().BeginLoop(first.X, first.Y);
                for (var tooth = 0; tooth < lobes; tooth++)
                {
                    var middle = pitch * (tooth + 0.5);
                    var start = At(middle - halfAngle, outerRadius);
                    var tip = At(middle, outerRadius);
                    var end = At(middle + halfAngle, outerRadius);
                    var root = At(middle + halfAngle, rootRadius);
                    var rootMidpoint = At(middle + pitch / 2, rootRadius);
                    var next = tooth + 1 == lobes ? first : At(middle + pitch - halfAngle, rootRadius);
                    sketch.LineTo(start.X, start.Y).ArcTo(tip.X, tip.Y, end.X, end.Y)
                        .LineTo(root.X, root.Y).ArcTo(rootMidpoint.X, rootMidpoint.Y, next.X, next.Y);
                }
                sketch.CloseLoop();
                CutSketch(sketch);
            }
            return this;
        }

        internal ProfileStock CutRadialRelief(Position center, double angleDeg, double reach, double radius)
        {
            var (sine, cosine) = Math.SinCos(angleDeg * Math.PI / 180);
            Position At(double along, double across) =>
                new(center.X + along * cosine - across * sine, center.Y + along * sine + across * cosine);
            CutPocket([At(0, -radius), At(reach, -radius), At(reach, radius), At(0, radius)]);
            return DrillThrough(radius * 2, At(reach, 0));
        }

        internal ProfileStock CutRepeatedPocket(Position[] outline, params Position[] centers)
        {
            foreach (var center in centers)
                CutPocket(outline.Select(point => point + center));
            return this;
        }

        internal ProfileStock CutMirroredPocket(Position[] quadrant)
        {
            foreach (var sx in new[] { -1, 1 })
                foreach (var sy in new[] { -1, 1 })
                    CutPocket(quadrant.Select(point => new Position(sx * point.X, sy * point.Y)));
            return this;
        }

        internal ProfileStock CutPocketAroundBosses(Position[] outline, double bossDiameter, params Position[] centers)
        {
            var cutter = ExtrudePocket(outline);
            foreach (var center in centers)
                cutter = geometry.Cut(cutter, geometry.Cylinder(bossDiameter, -2, CutterLength + 2, center.X, center.Y));
            shape = geometry.Cut(shape, cutter);
            return this;
        }

        internal ProfileStock CutPocketWithSleeve(Position[] outline, double partitionX, double sleeveDiameter)
        {
            var cutter = ExtrudePocket(outline);
            var sleeve = geometry.Cylinder(sleeveDiameter, -2, CutterLength + 2);
            var web = geometry.Box(-Math.Abs(partitionX), -height / 2, -2, 2 * Math.Abs(partitionX), height, CutterLength + 2);
            cutter = geometry.Cut(geometry.Cut(cutter, sleeve), web);
            shape = geometry.Cut(shape, cutter);
            return this;
        }

        private void CutSketch(SectionSketch sketch) =>
            shape = geometry.Cut(shape, geometry.Reorient(sketch.Extrude(geometry, CutterLength), 0, 0, 1, 0, z: -1));

        internal ProfileStock DrillThrough(double diameter, params Position[] centers)
        {
            foreach (var center in centers)
                shape = geometry.Cut(shape, geometry.Cylinder(diameter, -1, CutterLength, center.X, center.Y));
            return this;
        }

        internal ProfileStock CutFourLobedHoles(double diameter, double radius, double reach, params Position[] centers)
        {
            DrillThrough(diameter, centers);
            foreach (var center in centers)
                for (var turn = 0; turn < 4; turn++)
                {
                    Position At(double axial, double across)
                    {
                        const double diagonal = 0.7071067811865475;
                        return center + Rotate(new((axial - across) * diagonal, (axial + across) * diagonal), turn);
                    }

                    CutPocket([At(0, -radius), At(reach, -radius), At(reach, radius), At(0, radius)]);
                    DrillThrough(2 * radius, At(reach, 0));
                }
            return this;
        }

        internal ProfileStock CutRoundedPockets(double side, double radius, params Position[] centers)
        {
            foreach (var center in centers)
                shape = geometry.Cut(shape, RoundedRectangle(geometry, center, side, side, radius, -1, CutterLength));
            return this;
        }

        internal ProfileStock CutPocket(IEnumerable<Position> outline)
        {
            shape = geometry.Cut(shape, ExtrudePocket(outline));
            return this;
        }

        private Shape ExtrudePocket(IEnumerable<Position> outline)
        {
            var coordinates = outline.Distinct().SelectMany(point => new[] { point.X, point.Y, -1.0 }).ToArray();
            return geometry.Prism(coordinates, 0, 0, CutterLength);
        }

        internal Shape Finish() => geometry.UnifyFaces(shape);

        private static Shape RoundedRectangle(Geometry geometry, Position center, double width, double height,
            double radius, double z, double length)
        {
            var x = center.X - width / 2;
            var y = center.Y - height / 2;
            if (radius == 0)
                return geometry.Box(x, y, z, width, height, length);
            var shape = geometry.Fuse(geometry.Box(x + radius, y, z, width - 2 * radius, height, length),
                geometry.Box(x, y + radius, z, width, height - 2 * radius, length));
            foreach (var cornerX in new[] { x + radius, x + width - radius })
                foreach (var cornerY in new[] { y + radius, y + height - radius })
                    shape = geometry.Fuse(shape, geometry.Cylinder(2 * radius, z, length, cornerX, cornerY));
            return shape;
        }
    }

    private static Position[] Corners(double x, double y) => [new(x, y), new(-x, y), new(-x, -y), new(x, -y)];

    private static Position Rotate(Position point, int turn) => turn switch
    {
        0 => point,
        1 => new(-point.Y, point.X),
        2 => new(-point.X, -point.Y),
        _ => new(point.Y, -point.X),
    };
}

internal static partial class ProfileAluminum
{
    // TXCE-H1-1515. Dimensions are in mm.
    private static Shape Eu1515(Geometry geometry, double length)
    {
        const double size = 15;
        const double cornerRadius = 1;
        const double boreDiameter = 3.3;
        const double halfThroat = 6.2 / 2;
        const double halfChamber = 9.4 / 2;
        const double lipDepth = 1;
        const double shoulderDepth = 2.1; // Unmarked on the drawing, inferred from the profile.
        const double slotDepth = 4.7;
        const double halfFloor = halfChamber - (slotDepth - shoulderDepth); // 45° flanks.

        Position[] halfSlot =
        [
            new(halfThroat, 0),
            new(halfThroat, -lipDepth),
            new(halfChamber, -lipDepth),
            new(halfChamber, -shoulderDepth),
            new(halfFloor, -slotDepth),
        ];

        return new ProfileStock(geometry, length, size, size, cornerRadius)
            .CutTSlots(halfSlot)
            .DrillThrough(boreDiameter, new Position())
            .Finish();
    }

    // TXCE-H6-1530
    private static Shape Eu1530(Geometry geometry, double length)
    {
        const double width = 30, height = 15, throat = 6.5, chamber = 10.6, lip = 2.4;
        const double chamberDepth = 6, materialBetweenSlots = 9.4;
        return new ProfileStock(geometry, length, width, height, cornerRadius: 1)
            .CutTSlots(SteppedSlot(throat, lip, chamber, lip + chamberDepth, (width - materialBetweenSlots) / 2),
                alongWidth: 0)
            .CutFourLobedHoles(5, radius: 0.55, reach: 3.55, new Position())
            .Finish();
    }

    // TXCE-H6-1540. The base is closed and the three open faces use two slot types.
    private static Shape Eu1540(Geometry geometry, double length)
    {
        const double width = 40, height = 15, borePitch = 18.6, boreHeight = 4.5;
        const double topThroat = 8.2, topChamber = 16.5, topLip = 2, topDepth = 9.2;
        return new ProfileStock(geometry, length, width, height, cornerRadius: 1)
            .CutSlots(BeveledSlot(topThroat, mouth: 9.8, mouthDepth: 0.8, lip: topLip,
                chamber: topChamber, shoulder: 5.3, floor: 9, depth: topDepth, notch: 0.3), turn: 0)
            .CutTSlots(Eu20Slots(), alongWidth: 0)
            .DrillThrough(4.3, new(-borePitch / 2, boreHeight - height / 2), new(borePitch / 2, boreHeight - height / 2))
            .Finish();
    }

    // TXCJ 20-series variants use a 20 mm repeat. The bridge thickness and corner radii vary by drawing.
    private static Shape Eu2040(Geometry geometry, double length) =>
        Eu20Rail(geometry, length, bays: 2, cornerRadius: 1.5, bridgeThickness: 2, diagonalThickness: 1.4,
            pocketNeck: 3.1, pocketShoulder: 5.9, slotNotch: 0.3);

    private static Shape Eu2060(Geometry geometry, double length) =>
        Eu20Rail(geometry, length, bays: 3, cornerRadius: 1, bridgeThickness: 2, diagonalThickness: 1.4,
            pocketNeck: 3.1, pocketShoulder: 5.9, slotNotch: 0.3);

    private static Shape Eu2080(Geometry geometry, double length) =>
        Eu20Rail(geometry, length, bays: 4, cornerRadius: 1, bridgeThickness: 1.8, diagonalThickness: 1.5,
            pocketNeck: 2.7, pocketShoulder: 6.3, slotNotch: 0);

    private static Shape Eu20Rail(Geometry geometry, double length, int bays, double cornerRadius,
        double bridgeThickness, double diagonalThickness, double pocketNeck, double pocketShoulder, double slotNotch)
    {
        const double pitch = 20, height = 20, bore = 5, side = 6.1;
        var waistHeight = pocketShoulder - (side - pocketNeck);
        // The diagonal wall is measured perpendicular to its 45° flank.
        var slotShoulder = 3.5 + (bridgeThickness - 2) + (diagonalThickness - 1.4) / Math.Sqrt(2);
        return new ProfileStock(geometry, length, bays * pitch, height, cornerRadius)
            .CutTSlots(Eu20Slots(bridgeThickness, slotShoulder, slotNotch), alongWidth: bays)
            .DrillThrough(bore, Row(bays, pitch))
            .CutRepeatedPocket(TaperedChamber(side, waistHeight, pocketNeck, pocketShoulder, height / 2 - bridgeThickness),
                Row(bays - 1, pitch))
            .Finish();
    }

    // GBYB-4-2040A. End slots have the 8.3 mm inner chamber from the detail.
    private static Shape Gb2040(Geometry geometry, double length)
    {
        const double pitch = 20, height = 20, throat = 4.3, lip = 1.5;
        return new ProfileStock(geometry, length, 2 * pitch, height, cornerRadius: 0.5)
            .CutTSlots(SteppedSlot(throat, lip, chamber: 6, step: 5.8, depth: 7), alongWidth: 2, alongHeight: 0)
            .CutTSlots(SteppedSlot(throat, lip, chamber: 8.3, step: 5.8, depth: 7), alongWidth: 0)
            .DrillThrough(3.2, Row(2, pitch))
            .DrillThrough(4, Corners(17, 7))
            .CutPocket(TaperedChamber(7, 2, 4.2, 4.8, height / 2 - lip))
            .Finish();
    }

    // TXCJ-H6-2525. Each corner bore has a diagonal relief.
    private static Shape Eu2525(Geometry geometry, double length)
    {
        const double size = 25, cornerPitch = 18, cornerDiameter = 4.2, reliefWidth = 1.7;
        var part = new ProfileStock(geometry, length, size, size, cornerRadius: 1)
            .CutTSlots(Eu20Slots())
            .CutFourLobedHoles(6.8, radius: 0.8, reach: 4.35, new Position())
            .DrillThrough(cornerDiameter, Corners(cornerPitch / 2, cornerPitch / 2));
        for (var turn = 0; turn < 4; turn++)
            part.CutRadialRelief(Rotate(new(cornerPitch / 2, cornerPitch / 2), turn),
                angleDeg: 225 + turn * 90, reach: 4.9, radius: reliefWidth / 2);
        return part.Finish();
    }

    // TXCK-H6 modular rails. Each additional 30 mm bay adds a slot pair, a bore and a chamber.
    private static Shape Eu3090(Geometry geometry, double length) =>
        Eu30Rail(geometry, length, bays: 3, bridgeThickness: 2);

    private static Shape Eu30120(Geometry geometry, double length) =>
        Eu30Rail(geometry, length, bays: 4, bridgeThickness: 2);

    private static Shape Eu30150(Geometry geometry, double length) =>
        Eu30Rail(geometry, length, bays: 5, bridgeThickness: 2.5);

    private static Shape Eu30Rail(Geometry geometry, double length, int bays, double bridgeThickness)
    {
        const double pitch = 30, cornerInset = 3.5, bore = 6.8, cornerBore = 4.2;
        var width = bays * pitch;
        return new ProfileStock(geometry, length, width, pitch, cornerRadius: 2)
            .CutTSlots(Eu30DrawingSlots(), alongWidth: bays)
            .CutFourLobedHoles(bore, radius: 0.55, reach: 4.45, Row(bays, pitch))
            .DrillThrough(cornerBore, Corners(width / 2 - cornerInset, pitch / 2 - cornerInset))
            .CutRepeatedPocket(ChamferedChamber(9.2, 4.4, 4.75, 8.85, pitch / 2 - bridgeThickness, 0.8),
                Row(bays - 1, pitch))
            .Finish();
    }

    // HA03-G-3090
    private static Shape Gb3090(Geometry geometry, double length)
    {
        const double pitch = 30, width = 90, height = 30, bridge = 2.2;
        return new ProfileStock(geometry, length, width, height, cornerRadius: 0.5)
            .CutRoundBottomSlots(throat: 6.2, lip: bridge, chamber: 10.5, depth: 10.5, radius: 7.5, alongWidth: 3)
            .DrillThrough(5, Row(3, pitch))
            .DrillThrough(6, Corners(width / 2 - 5, height / 2 - 5))
            .CutRepeatedPocket(FourWayChamber([new(10, 0), new(10, 3.1), new(8.1, 3.1),
                new(8.1, height / 2 - bridge), new(0, height / 2 - bridge)]), Row(2, pitch))
            .Finish();
    }

    // TXCM-H6 H4040/H4080.
    private static Shape EuH4040(Geometry geometry, double length) => Eu40Slot10(geometry, length, bays: 1);

    private static Shape EuH4080(Geometry geometry, double length) => Eu40Slot10(geometry, length, bays: 2);

    private static Shape Eu40Slot10(Geometry geometry, double length, int bays)
    {
        const double pitch = 40, cornerInset = 5, web = 3.5, bore = 10.2;
        var width = bays * pitch;
        var part = new ProfileStock(geometry, length, width, pitch, cornerRadius: 2)
            .CutTSlots(Slot10(), alongWidth: bays)
            .DrillThrough(5, Corners(width / 2 - cornerInset, pitch / 2 - cornerInset))
            .CutFourLobedHoles(bore, radius: 0.85, reach: 6.65, Row(bays, pitch));
        if (bays == 2)
        {
            double halfHeight = pitch / 2 - (web - 0.5);
            part.CutPocket(FourWayChamber([new(11, 0), new(11, 6.9),
                new(1.4, halfHeight - 0.6), new(0.5, halfHeight), new(0, halfHeight)]));
        }
        return part.Finish();
    }

    // TXCL-H6-4060. One slot on each face, with independent side and corner chambers.
    private static Shape Eu4060(Geometry geometry, double length)
    {
        const double width = 60, height = 40, wall = 1.8;
        var part = new ProfileStock(geometry, length, width, height, cornerRadius: 2)
            .CutTSlots(HookSlot(8.2, 4.5, 13.2, 2.5, 20.6, 8, 11.8, 12.4, notch: 0.3))
            .DrillThrough(6.8, new Position())
            .CutMirroredPocket([new(12.1, 9), new(18, 9), new(21.1, 12.1),
                new(width / 2 - wall, 12.1), new(width / 2 - wall, height / 2 - wall), new(12.1, height / 2 - wall)]);
        Position[] side = [new(6.9, 0), new(6.9, 5), new(10.4, 5), new(10.4, 7.2), new(15.9, 7.2), new(15.9, 0)];
        return part.CutPocket(ReflectY(side)).CutPocket(ReflectX(ReflectY(side))).Finish();
    }

    // TXCL-H6-40120 / TXCL-H6-40160 use the same 40 mm bore pitch.
    private static Shape Eu40120(Geometry geometry, double length) =>
        Eu40Rail(geometry, length, 3, wall: 2.1, cornerPocket: 6.4, lipHookWidth: 12.6,
            lipHookDepth: 2.1, pocketWidth: 25.2, pocketNeck: 15, pocketShoulder: 11, pocketWaist: 5.6);

    private static Shape Eu40160(Geometry geometry, double length) =>
        Eu40Rail(geometry, length, 4, wall: 1.8, cornerPocket: 7.3, lipHookWidth: 12,
            lipHookDepth: 1.8, pocketWidth: 24.6, pocketNeck: 16.6, pocketShoulder: 10.9, pocketWaist: 6.3);

    private static Shape Eu40Rail(Geometry geometry, double length, int bays, double wall, double cornerPocket,
        double lipHookWidth, double lipHookDepth, double pocketWidth, double pocketNeck, double pocketShoulder, double pocketWaist)
    {
        const double pitch = 40, cornerRadius = 4.5, cornerWall = 1.2;
        var width = bays * pitch;
        var centerInset = cornerWall + cornerPocket / 2;
        return new ProfileStock(geometry, length, width, pitch, cornerRadius)
            .CutTSlots(HookSlot(8.2, 4.5, lipHookWidth, lipHookDepth, 20.5, 8.1, 11.4, 12.5), alongWidth: bays)
            .DrillThrough(6.8, Row(bays, pitch))
            .CutRoundedPockets(cornerPocket, radius: 0.8, Corners(width / 2 - centerInset, pitch / 2 - centerInset))
            .CutRepeatedPocket(ChamferedChamber(pocketWidth / 2, pocketWaist, pocketNeck / 2, pocketShoulder,
                pitch / 2 - wall, 0.8), Row(bays - 1, pitch))
            .Finish();
    }

    // TXCQ-H6-40120YA
    private static Shape Gb40120(Geometry geometry, double length)
    {
        const double width = 120, height = 40, pitch = 40, cornerPitch = 107.25, cornerHeight = 27.5, web = 2.4;
        return new ProfileStock(geometry, length, width, height, cornerRadius: 0.3)
            .CutRoundBottomSlots(throat: 8.3, lip: 3.5, chamber: 15, depth: 14.6, radius: 10.2, alongWidth: 3)
            .DrillThrough(6.8, Row(3, pitch))
            .DrillThrough(9, Corners(cornerPitch / 2, cornerHeight / 2))
            .CutRepeatedPocket(ChamferedChamber(14.2, 4.4, 10.1, 7.9, height / 2 - web, 1.5), Row(2, pitch))
            .Finish();
    }

    // TXCN-H6-4545
    private static Shape Eu4545(Geometry geometry, double length) =>
        new ProfileStock(geometry, length, width: 45, height: 45, cornerRadius: 2.5)
            .CutTSlots(HookSlot(10.2, 4.4, 15.2, 2, 22.6, 9.7, 15, 13.5))
            .CutSerratedBores(10.2, outerRadius: 7.8, toothHalfAngle: 12.3, new Position())
            .CutRoundedPockets(8.4, radius: 1.5, Corners(16.9, 16.9))
            .Finish();

    // MISUMI LCF10-4560. This model has one slot per face, with two different chambers.
    private static Shape Eu4560(Geometry geometry, double length)
    {
        const double width = 60, height = 45, throat = 10.2, wall = 2;
        return new ProfileStock(geometry, length, width, height, cornerRadius: 2)
            .CutTSlots(HookSlot(throat, 4.4, 15, 2.3, 22, 10.3, 10.2, 13, mouthStep: false), alongHeight: 0)
            .CutTSlots(HookSlot(throat, 4.5, 12.8, 1.8, 21.6, 9.85, 4.9, 13, mouthStep: false), alongWidth: 0)
            .CutSerratedBores(10.2, outerRadius: 7.8, toothHalfAngle: 8.8, new Position())
            .CutMirroredPocket([new(width / 2 - wall, height / 2 - wall), new(13, height / 2 - wall),
                new(13, 12.5), new(10.05, 9.4), new(10.05, 1.1), new(15.55, 1.1),
                new(15.55, 9.15), new(19.7, 13), new(width / 2 - wall, 13)])
            .Finish();
    }

    // TXCN-H6-4590C
    private static Shape Eu4590(Geometry geometry, double length)
    {
        const double width = 90, height = 45, pitch = 45, wall = 1.3, slotThroat = 10.8, chamberWidth = 20.8, lip = 6.1;
        return new ProfileStock(geometry, length, width, height, cornerRadius: 2)
            .CutTSlots(BeveledSlot(slotThroat, 12.8, 1, lip, chamberWidth, 10.4, 14.6, 13.3), alongWidth: 2)
            .CutSerratedBores(10.3, outerRadius: 7.9, toothHalfAngle: 14, Row(2, pitch))
            .CutPocket(FourWayChamber([new(13.2, 0), new(13.2, 7.3), new(10.7, 10.2),
                new(10.7, 17.7), new(15, 17.7), new(15, height / 2 - wall), new(0, height / 2 - wall)]))
            .CutMirroredPocket([new(width / 2 - wall, height / 2 - wall), new(30.2, height / 2 - wall),
                new(30.2, 17.7), new(34.3, 17.7), new(34.3, 11.3), new(39.2, 11.3),
                new(39.2, 7.5), new(width / 2 - wall, 7.5)])
            .Finish();
    }

    // TXCY-H6-10-5050
    private static Shape Eu5050(Geometry geometry, double length)
    {
        const double size = 50, centerBore = 12, cornerBore = 10, cornerPitch = 35, web = 4;
        var part = new ProfileStock(geometry, length, size, size, cornerRadius: 3)
            .CutTSlots(Slot10())
            .DrillThrough(centerBore, new Position())
            .DrillThrough(cornerBore, Corners(cornerPitch / 2, cornerPitch / 2))
            .CutMirroredPocket([new(web / 2, 8.2), new(web / 2, 11.1), new(6.9, 11.1),
                new(13.4, 17.6), new(17.6, 13.4), new(11.1, 6.9), new(11.1, web / 2),
                new(8.2, web / 2), new(7.5, 4.2), new(4.2, 7.5)]);
        for (var turn = 0; turn < 4; turn++)
            part.CutRadialRelief(new Position(), turn * 90, reach: 6.9, radius: 0.6);
        return part.Finish();
    }

    // TXCY-H6-10-50100J. The two Ø12 circles open into their respective relief chambers.
    private static Shape Eu50100(Geometry geometry, double length)
    {
        const double width = 100, height = 50, pitch = 50, bridge = 5, cornerPitch = 85;
        var part = new ProfileStock(geometry, length, width, height, cornerRadius: 3)
            .CutTSlots(Slot10(), alongWidth: 2)
            .CutFourLobedHoles(8.5, radius: 0.85, reach: 5.55, Corners(cornerPitch / 2, 17.5))
            .CutPocket(FourWayChamber([new(16, 0), new(17, 4.2), new(19.1, 6.8), new(22.5, 8.9),
                new(22.3, 10.1), new(16.4, 10.4), new(11.1, 15.7), new(10.4, 18.4),
                new(8.9, height / 2 - bridge), new(0, height / 2 - bridge)]))
            .DrillThrough(12, Row(2, pitch));
        Position[] side = [new(30, 0), new(28.2, 5.5), new(29.9, 7.1), new(27.5, 8.9), new(27.6, 10.1),
            new(35.1, 10.1), new(35.1, 2.7), new(33.9, 2.5), new(32.1, 4.9), new(30.3, 3), new(30, 0)];
        return part.CutPocket(ReflectY(side)).CutPocket(ReflectX(ReflectY(side))).Finish();
    }

    // Wellste W-10-6060.
    private static Shape Eu6060Slot10(Geometry geometry, double length)
    {
        const double size = 60, outerRadius = 2.5, pocketLeg = 13.7, rib = 2.5;
        const double throat = 10.2, neckWidth = 12, chamber = 22.6, depth = 12.4;
        var outerWall = size / 2 - rib;
        var cornerInner = outerWall - pocketLeg;
        return new ProfileStock(geometry, length, size, size, outerRadius)
            .CutTSlots(BeveledSlot(throat, throat, 0, 4.4, chamber, 7.5, neckWidth, depth))
            .CutSerratedBores(10.2, outerRadius: 7.8, toothHalfAngle: 8.5, new Position())
            .CutMirroredPocket([new(cornerInner, outerWall), new(cornerInner, 21.7), new(21.7, cornerInner),
                new(outerWall, cornerInner), new(outerWall, outerWall)])
            .CutMirroredPocket([new(11.8, 19.6), new(19.6, 11.8), new(14.7, 7.2), new(14.7, 1.6),
                new(11.1, 1.6), new(9.4, 5.7), new(5.7, 9.4), new(1.6, 11.1), new(1.6, 14.7), new(7.2, 14.7)])
            .Finish();
    }

    // TXCK-H6-6090. The partition ties into the Ø25.6 / Ø22 central sleeve.
    private static Shape Eu6090(Geometry geometry, double length) =>
        Eu30DoubleRail(geometry, length, bays: 3, wall: 2, centralBore: 22, sleeveDiameter: 25.6);

    // TXCK-H6-60120. The middle chamber is separated by two 2 mm webs.
    private static Shape Eu60120(Geometry geometry, double length) =>
        Eu30DoubleRail(geometry, length, bays: 4, wall: 2.5, centralBore: 0, sleeveDiameter: 0);

    private static Shape Eu30DoubleRail(Geometry geometry, double length, int bays, double wall,
        double centralBore, double sleeveDiameter)
    {
        const double pitch = 30, height = 60, partition = 2, endWall = 2;
        var width = bays * pitch;
        var partitionX = bays == 3 ? partition / 2 : pitch / 2 + partition / 2;
        var outerChamberCenter = width / 2 - pitch;
        var roof = height / 2 - wall;
        var boreX = width / 2 - pitch / 2;
        var part = new ProfileStock(geometry, length, width, height, cornerRadius: 2)
            .CutTSlots(Eu30DrawingSlots(), alongWidth: bays, alongHeight: 2);
        var baseX = centralBore > 0 ? 0 : partitionX;
        Position[] side =
        [
            new(baseX, 0), new(baseX, 18.8), new(outerChamberCenter - 9.8, 18.8),
            new(outerChamberCenter - 4.8, 23.8), new(outerChamberCenter - 4.8, roof),
            new(outerChamberCenter + 4.8, roof), new(outerChamberCenter + 4.8, 23.8),
            new(outerChamberCenter + 9.2, 19.4), new(outerChamberCenter + 9.3, 13.8),
            new(boreX - 0.8, 13.8), new(boreX - 0.8, 9.3), new(width / 2 - 16.2, 9.3), new(width / 2 - 10.6, 9.2),
            new(width / 2 - 6.2, 4.8), new(width / 2 - endWall - (bays == 4 ? 0.5 : 0), 4.8),
            new(width / 2 - endWall - (bays == 4 ? 0.5 : 0), 0),
        ];
        if (centralBore > 0)
        {
            part.CutPocketWithSleeve(ReflectY(side), partitionX, sleeveDiameter);
            part.CutPocketWithSleeve(ReflectX(ReflectY(side)), -partitionX, sleeveDiameter);
            part.DrillThrough(centralBore, new Position());
        }
        else
        {
            part.CutPocket(ReflectY(side)).CutPocket(ReflectX(ReflectY(side)))
                .CutPocket(TaperedChamber(pitch / 2 - partition / 2, 18.8, 4.7, 23.8, roof, 9.8));
        }
        return part.DrillThrough(6.8, Corners(width / 2 - pitch / 2, pitch / 2)).Finish();
    }

    // TXCL-H6-8080
    private static Shape Eu8080(Geometry geometry, double length)
    {
        const double size = 80, pitch = 40, wall = 2.5;
        return new ProfileStock(geometry, length, size, size, cornerRadius: 4.5)
            .CutTSlots(HookSlot(8.2, 4.5, 13, 2.5, 20.6, 8.1, 11.8, 12.5, notch: 0.3), alongWidth: 2, alongHeight: 2)
            .CutFourLobedHoles(6.8, radius: 0.6, reach: 4.55, Corners(pitch / 2, pitch / 2))
            .CutRoundedPockets(6.2, radius: 0.8, Corners(34.8, 34.8))
            .CutPocket(FourfoldPocket(DiagonalQuarter(size / 2 - wall, arm: 7.3, slopeStart: 31,
                body: 12.3, bodyStart: 26, blend: 16, blendTip: 13.5)))
            .Finish();
    }

    // TXCQ-H6-8080
    private static Shape Gb8080(Geometry geometry, double length)
    {
        const double size = 80, pitch = 40, wall = 4.5, arm = 9.8, cornerWall = 3, cornerPocket = 7;
        var holeCenters = Corners(pitch / 2, pitch / 2);
        var cornerCenter = size / 2 - cornerWall - cornerPocket / 2;
        return new ProfileStock(geometry, length, size, size, cornerRadius: 1.5)
            .CutTSlots(SteppedSlot(8.3, lip: 4, chamber: 14.2, step: 11, depth: 14.2), alongWidth: 2, alongHeight: 2)
            .DrillThrough(6.8, holeCenters)
            .CutRoundedPockets(cornerPocket, radius: 0, Corners(cornerCenter, cornerCenter))
            .CutPocketAroundBosses(CrossChamber(size / 2 - wall, arm, slopeStart: 28,
                bossOuter: 23.7, bossInner: 14), bossDiameter: 14, holeCenters)
            .Finish();
    }

    // TXCL-H6-80120E. Ø22 is a separate bore, with a Ø26 outer sleeve.
    private static Shape Eu80120(Geometry geometry, double length)
    {
        const double width = 120, height = 80, pitch = 40, wall = 4, partition = 2.5;
        var part = new ProfileStock(geometry, length, width, height, cornerRadius: 2)
            .CutTSlots(LargeEu40Slot(), alongWidth: 3, alongHeight: 2)
            .DrillThrough(22, new Position())
            .CutFourLobedHoles(6.8, radius: 0.6, reach: 4.5, Corners(pitch, pitch / 2));
        Position[] half = [new(0, 0), new(0, 24.2), new(6.9, 24.2), new(13.8, 31), new(13.8, height / 2 - wall),
            new(26.2, height / 2 - wall), new(26.2, 31), new(33.4, 23.8), new(33.4, 16.8),
            new(34.6, 14.6), new(36.8, 13.4), new(43.8, 13.4), new(51, 6.2), new(width / 2 - wall, 6.2),
            new(width / 2 - wall, 0)];
        return part.CutPocketWithSleeve(ReflectY(half), partition / 2, 26)
            .CutPocketWithSleeve(ReflectX(ReflectY(half)), -partition / 2, 26)
            .Finish();
    }

    // TXCL-H6-80160E. Eight Ø6.8 reliefs meet the two side chambers.
    private static Shape Eu80160(Geometry geometry, double length)
    {
        const double width = 160, height = 80, pitch = 40, wall = 5, partition = 3, bore = 6.8;
        var roof = height / 2 - wall;
        var part = new ProfileStock(geometry, length, width, height, cornerRadius: 2)
            .CutTSlots(LargeEu40Slot(), alongWidth: 4, alongHeight: 2)
            .CutPocket(TaperedChamber(12.4, 24.8, 6.2, 31, roof))
            .DrillThrough(bore, Corners(pitch / 2, pitch / 2))
            .DrillThrough(bore, Corners(3 * pitch / 2, pitch / 2));
        Position[] half = [new(12.4 + partition, 0), new(12.4 + partition, 13.4), new(21, 13.4),
            new(21, 18.6), new(26.6, 18.6), new(26.6, 23.8), new(33.8, 31), new(33.8, roof),
            new(46.2, roof), new(46.2, 31), new(53.4, 23.8), new(53.4, 18.6),
            new(59.5, 18.6), new(59.5, 13.4), new(63.8, 13.4), new(71, 6.2),
            new(width / 2 - wall, 6.2), new(width / 2 - wall, 0)];
        return part.CutPocket(ReflectY(half)).CutPocket(ReflectX(ReflectY(half))).Finish();
    }

    // TXCN-H6-9090C
    private static Shape Eu9090(Geometry geometry, double length)
    {
        const double size = 90, pitch = 45, wall = 3;
        return new ProfileStock(geometry, length, size, size, cornerRadius: 2.5)
            .CutTSlots(HookSlot(10.2, 4, 14.3, 2.5, 21.6, 9.6, 15.8, 12.6, notch: 0.25),
                alongWidth: 2, alongHeight: 2)
            .CutSerratedBores(10, outerRadius: 7.8, toothHalfAngle: 12.1, Corners(pitch / 2, pitch / 2))
            .CutRoundedPockets(7.6, radius: 0.45, Corners(39.1, 39.1))
            .CutPocket(FourfoldPocket(DiagonalQuarter(size / 2 - wall, arm: 8.65, slopeStart: 34.1,
                body: 12.4, bodyStart: 30.4, blend: 18.8, blendTip: 14.6)))
            .Finish();
    }

    // TXCY-H6-10-100100J. Four Ø12 bores each have an outward diagonal relief.
    private static Shape Eu100100(Geometry geometry, double length)
    {
        const double size = 100, pitch = 50, wall = 6, cornerPitch = 85, bore = 12;
        var part = new ProfileStock(geometry, length, size, size, cornerRadius: 3)
            .CutTSlots(Slot10(), alongWidth: 2, alongHeight: 2)
            .CutFourLobedHoles(8.5, radius: 0.85, reach: 5.55, Corners(cornerPitch / 2, cornerPitch / 2))
            .DrillThrough(bore, Corners(pitch / 2, pitch / 2))
            .CutPocketAroundBosses(FourfoldPocket(DiagonalMirror(
                [new(size / 2 - wall, 0), new(size / 2 - wall, 5.2), new(43.1, 7.3), new(32.1, 18.3),
                    new(31.1, 18.3), new(31.1, 31.1)])), bossDiameter: 18.2, Corners(pitch / 2, pitch / 2));
        // Each outward opening forks around a symmetric diagonal. The fork is unmarked on the drawing.
        Position[] reliefHalf = [new(28, 28), new(29.7, 30.4), new(27.6, 31.8), new(27.5, 33.7),
            new(28.5, 35.3), new(34.4, 35.3), new(35.3, 35.3)];
        return part.CutMirroredPocket(DiagonalMirror(reliefHalf, close: true)).Finish();
    }

    private static Position[] Eu20Slots(double lip = 2, double shoulder = 3.5, double notch = 0.3) =>
        BeveledSlot(6.2, 7.2, 0.5, lip, 11, shoulder, 5.8, 6.1, notch);

    private static Position[] Eu30DrawingSlots() => BeveledSlot(8.2, 10.2, 0.9, 2, 16.5, 5.4, 8.8, 9.2);

    private static Position[] LargeEu40Slot() => BeveledSlot(8.2, 10.2, 1, 4.5, 20.6, 7.6, 11, 12.4, notch: 0.3);

    private static Position[] Slot10() => BeveledSlot(10.2, 12.2, 1, 4.5, 20.5, 7.3, 11.6, 11.6);

    private static Position[] BeveledSlot(double throat, double mouth, double mouthDepth, double lip, double chamber,
        double shoulder, double floor, double depth, double notch = 0)
    {
        var half = new List<Position> { new(mouth / 2, 0) };
        if (mouthDepth > 0)
        {
            half.Add(new(mouth / 2, -mouthDepth));
            half.Add(new(throat / 2, -mouthDepth));
        }
        half.AddRange([new(throat / 2, -lip), new(chamber / 2, -lip), new(chamber / 2, -shoulder), new(floor / 2, -depth)]);
        if (notch > 0)
            half.AddRange([new(0.5, -depth), new(0, -depth - notch)]);
        return half.ToArray();
    }

    private static Position[] HookSlot(double throat, double lip, double hookWidth, double hookDepth, double chamber,
        double shoulder, double floor, double depth, double notch = 0, bool mouthStep = true)
    {
        var half = new List<Position>();
        if (mouthStep)
            half.AddRange([new(throat / 2 + 1, 0), new(throat / 2 + 1, -1), new(throat / 2, -1)]);
        else
            half.Add(new(throat / 2, 0));
        half.AddRange([new(throat / 2, -lip), new(hookWidth / 2, -lip),
            new(hookWidth / 2, -hookDepth - 0.6), new(hookWidth / 2 + 0.65, -hookDepth),
            new(chamber / 2 - 0.4, -hookDepth), new(chamber / 2, -hookDepth - 0.4),
            new(chamber / 2, -shoulder), new(floor / 2, -depth)]);
        if (notch > 0)
            half.AddRange([new(0.5, -depth), new(0, -depth - notch)]);
        return half.ToArray();
    }

    private static Position[] Row(int count, double pitch) =>
        Enumerable.Range(0, count).Select(index => new Position((index - (count - 1) / 2d) * pitch, 0)).ToArray();

    private static Position[] ReflectX(IEnumerable<Position> points) =>
        points.Select(point => point with { X = -point.X }).ToArray();

    private static Position[] ReflectY(Position[] half) =>
        [..half, ..half.Reverse().Where(point => point.Y != 0).Select(point => point with { Y = -point.Y })];

    private static Position[] FourWayChamber(Position[] quadrant)
    {
        var upper = quadrant.Concat(ReflectX(quadrant.Reverse().Where(point => point.X != 0))).ToArray();
        return ReflectY(upper);
    }

    private static Position[] TaperedChamber(double halfWidth, double waistHeight, double neckWidth,
        double shoulderHeight, double roof, double? slopeStart = null)
    {
        var quadrant = new List<Position> { new(halfWidth, 0), new(halfWidth, waistHeight) };
        if (slopeStart is { } start)
            quadrant.Add(new(start, waistHeight));
        quadrant.AddRange([new(neckWidth, shoulderHeight), new(neckWidth, roof), new(0, roof)]);
        return FourWayChamber(quadrant.ToArray());
    }

    private static Position[] ChamferedChamber(double halfWidth, double waistHeight, double neckWidth,
        double shoulderHeight, double roof, double chamfer) =>
        FourWayChamber([new(halfWidth, 0), new(halfWidth, waistHeight), new(neckWidth, shoulderHeight),
            new(neckWidth, roof - chamfer), new(neckWidth - chamfer, roof), new(0, roof)]);

    private static Position[] CrossChamber(double reach, double arm, double slopeStart, double bossOuter, double bossInner) =>
        FourfoldPocket([new(reach, 0), new(reach, arm), new(slopeStart, arm), new(bossOuter, bossInner),
            new(bossOuter, bossOuter), new(bossInner, bossOuter), new(arm, slopeStart), new(arm, reach)]);

    private static Position[] DiagonalMirror(Position[] half, bool close = false)
    {
        var mirrored = half.Reverse().Skip(1);
        if (close)
            mirrored = mirrored.SkipLast(1);
        return [..half, ..mirrored.Select(point => new Position(point.Y, point.X)).Where(point => point != half[0])];
    }

    private static Position[] DiagonalQuarter(double reach, double arm, double slopeStart, double body,
        double bodyStart, double blend, double blendTip)
    {
        Position[] half = [new(reach, 0), new(reach, arm), new(slopeStart, arm),
            new(bodyStart, body), new(blend, body), new(blendTip, blendTip)];
        return DiagonalMirror(half, close: true);
    }
}

internal static class AluminumProfileSpecs
{
    internal const string EuSection = "eu_j4040ge";

    internal sealed record Section(string Id, string Series, string Model, string Drawing,
        double? CatalogAreaMm2, InspectionDimensions Inspection);

    internal sealed record InspectionDimensions(double Width, double Height, double Area,
        SlotGauge[] Slots, VoidGauge[] Voids);
    internal sealed record SlotGauge(double X, double Y, bool AlongX, double Width);
    internal sealed record VoidGauge(double X, double Y, double Width, string Kind, bool Lobed, double? LobeTip = null);

    internal static readonly Section[] All = BuildCatalog();

    internal static string[] Sections() => All.Select(section => section.Id).ToArray();

    internal static Section Resolve(string section, double lengthMm)
    {
        if (!(lengthMm is >= 50 and <= 6000))
            throw new ArgumentException("length_mm 须为 50–6000 mm 的有限数值。");
        return Resolve(section);
    }

    internal static Section Resolve(string section) =>
        All.FirstOrDefault(row => row.Id.Equals(section, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"截面可选 {string.Join("、", Sections())}。");

    internal static string LengthToken(double lengthMm) => lengthMm.ToString("R", CultureInfo.InvariantCulture);

    private static Section[] BuildCatalog()
    {
        static string Jlc(string path) => "https://static.jlcfa.com/Serial/T01/" + path;
        static double[] Row(int count, double pitch) =>
            Enumerable.Range(0, count).Select(i => (i - (count - 1) / 2.0) * pitch).ToArray();

        static SlotGauge[] Slots(double w, double h, int nx, int ny, double inset, double throat)
        {
            List<SlotGauge> list = [];
            if (nx > 0)
            {
                double y = h / 2 - inset, px = w / nx;
                foreach (var x in Row(nx, px)) { list.Add(new(x, y, true, throat)); list.Add(new(x, -y, true, throat)); }
            }
            if (ny > 0)
            {
                double x = w / 2 - inset, py = h / ny;
                foreach (var y in Row(ny, py)) { list.Add(new(-x, y, false, throat)); list.Add(new(x, y, false, throat)); }
            }
            return list.ToArray();
        }

        static VoidGauge[] Four(string kind, double x, double y, double w, bool lobed = false, double? tip = null) =>
            [new(x, y, w, kind, lobed, tip), new(-x, y, w, kind, lobed, tip), new(-x, -y, w, kind, lobed, tip), new(x, -y, w, kind, lobed, tip)];
        static VoidGauge[] AxRow(int n, double pitch, double w, bool lobed = false, double? tip = null) =>
            Row(n, pitch).Select(x => new VoidGauge(x, 0, w, "axial", lobed, tip)).ToArray();
        static VoidGauge[] AxCorners(double x, double y, double w, bool lobed = false, double? tip = null) =>
            Four("axial", x, y, w, lobed, tip);
        static VoidGauge[] Corner(double x, double y, double w) => Four("corner", x, y, w);
        static VoidGauge[] PkPair(double x, double w) => [new(-x, 0, w, "pocket", false), new(x, 0, w, "pocket", false)];
        static VoidGauge[] PkQuad(double x, double y, double w) => Four("pocket", x, y, w);
        static VoidGauge PkCenter(double w) => new(0, 0, w, "pocket", false);

        const string j30 = "TXCP/445884435456761858.pdf#page=", e30 = "TXCK/567253590805757953.pdf#page=3";
        const string e30b = "TXCK/584604997335797761.pdf#page=", e20 = "TXCJ/590069089875087361.pdf#page=";
        const string e40 = "TXCL/567242223730212866.pdf#page=", g40 = "TXCQ/567143731715907585.pdf#page=";
        const string e40h = "TXCM/567142877764435970.pdf#page=3", e45 = "TXCN/516784641255858178.pdf#page=";
        const string e50 = "TXCY/310943213554819073.pdf#page=1", e15b = "TXCE/455521764155035650.pdf#page=1";

        Section Make(string id, string series, string model, string drawing, double? catArea,
            double w, double h, double area, SlotGauge[] slots, params VoidGauge[] voids) =>
            new(id, series, model, drawing, catArea, new(w, h, area, slots, voids));

        return
        [
            Make("gb_2020", "国标20系列", "QY-4-2020G", "https://www.qiyu99.com/products/lxcqy4.html", null,
                20, 20, 159.6469, Slots(20, 20, 1, 1, 0.65, 4.3), [.. AxRow(1, 0, 3.3), .. Corner(7.1, 7.1, 4)]),
            Make("eu_2020", "欧标20系列", "TXCJ-H6-2020", Jlc(e20 + "1"), 172.64,
                20, 20, 172.7536, Slots(20, 20, 1, 1, 1.1, 6.2), AxRow(1, 0, 5)),
            Make("gb_3030", "国标30系列", "TXCP-6-3030Y", Jlc(j30 + "1"), 399,
                30, 30, 400.3193, Slots(30, 30, 1, 1, 1.25, 6.3), [.. AxRow(1, 0, 5), .. Corner(10, 10, 6)]),
            Make("eu_3030", "欧标30系列", "TXCK-H6-3030", Jlc(e30), 308.56,
                30, 30, 297.3709, Slots(30, 30, 1, 1, 1.25, 8.2), [.. AxRow(1, 0, 6.8, true, 5.1), .. Corner(11.5, 11.5, 4.2)]),
            Make("gb_3060", "国标30系列", "TXCP-6-3060Y", Jlc(j30 + "1"), 647.32,
                60, 30, 652.0593, Slots(60, 30, 2, 1, 1.25, 6.3), [.. AxRow(2, 30, 5), .. Corner(25, 10, 6), PkCenter(21.3)]),
            Make("eu_3060", "欧标30系列", "TXCK-H6-3060", Jlc(e30), 555.89,
                60, 30, 536.8231, Slots(60, 30, 2, 1, 1.25, 8.2), [.. AxRow(2, 30, 6.8, true, 5.1), .. Corner(26.5, 11.5, 4.2), PkCenter(18.5)]),
            Make("gb_4040", "国标40系列", "TXCQ-4040", Jlc("TXCQ/455532316537556993.pdf#page=1"), 681.84,
                40, 40, 663.9841, Slots(40, 40, 1, 1, 1.75, 8.5), [.. AxRow(1, 0, 8.8), .. Corner(13.5, 13.5, 9)]),
            Make("eu_j4040ge", "欧标40槽8系列", "TXCL-J4040GE", Jlc(e40 + "2"), 494.47,
                40, 40, 497.767, Slots(40, 40, 1, 1, 2, 8.2), [.. AxRow(1, 0, 6.8), .. PkQuad(15.1, 15.1, 6.8)]),
            Make("gb_4080", "国标40系列", "TXCQ-H6-4080", Jlc(g40 + "4"), 1176.34,
                80, 40, 1174.595, Slots(80, 40, 2, 1, 2, 8.3), [.. AxRow(2, 40, 6.8), .. PkQuad(33.5, 13.5, 8), PkCenter(28)]),
            Make("eu_4080", "欧标40槽8系列", "TXCL-H6-4080", Jlc(e40 + "3"), 1085.95,
                80, 40, 1059.0168, Slots(80, 40, 2, 1, 2.1, 8.2), [.. AxRow(2, 40, 6.8, true, 5.9), .. PkQuad(34.9, 14.8, 6.3), PkCenter(24.8)]),
            Make("gb_6060", "国标30系列", "TXCP-6-6060Y", Jlc(j30 + "2"), 1015.64,
                60, 60, 1018.5094, Slots(60, 60, 2, 2, 1.25, 6.3), [.. AxCorners(15, 15, 5), .. Corner(25, 25, 6), PkCenter(54)]),
            Make("eu_6060", "欧标30系列", "TXCK-H6-6060", Jlc(e30), 887.52,
                60, 60, 862.0326, Slots(60, 60, 2, 2, 1.25, 8.2), [.. AxCorners(15, 15, 6.8, true, 5.1), .. Corner(26.5, 26.5, 4.2), PkCenter(56)]),
            Make("eu_1515", "欧标15系列", "TXCE-H1-1515", Jlc("TXCE/509150451492470786.pdf#page=1"), 78.9,
                15, 15, 78.7086, Slots(15, 15, 1, 1, 0.95, 6.2), AxRow(1, 0, 3.3)),
            Make("eu_1530", "欧标15系列", "TXCE-H6-1530", Jlc(e15b), 241.2,
                30, 15, 239.7966, Slots(30, 15, 0, 1, 1.2, 6.5), AxRow(1, 0, 5, true, 4.1)),
            Make("eu_1540", "欧标15系列", "TXCE-H6-1540", Jlc(e15b), 345.6,
                40, 15, 345.3126, [new(0, 6.1, true, 8.2), new(-18.6, 0, false, 6.2), new(18.6, 0, false, 6.2)],
                new VoidGauge(-9.3, -3, 4.3, "axial", false), new VoidGauge(9.3, -3, 4.3, "axial", false)),
            Make("eu_2040", "欧标20系列", "TXCJ-H6-2040", Jlc(e20 + "1"), 297.99,
                40, 20, 298.4587, Slots(40, 20, 2, 1, 1.2, 6.2), [.. AxRow(2, 20, 5), PkCenter(12.2)]),
            Make("gb_2040", "国标20系列", "GBYB-4-2040A", "https://www.wrjgy.com/pro-detail?product_id=94", null,
                40, 20, 308.315, Slots(40, 20, 2, 1, 0.75, 4.3), [.. AxRow(2, 20, 3.2), .. Corner(17, 7, 4), PkCenter(14)]),
            Make("eu_2060", "欧标20系列", "TXCJ-H6-2060", Jlc(e20 + "1"), 423.34,
                60, 20, 425.1167, Slots(60, 20, 3, 1, 1.2, 6.2), [.. AxRow(3, 20, 5), .. PkPair(10, 12.2)]),
            Make("eu_2080", "欧标20系列", "TXCJ-H6-2080", Jlc(e20 + "2"), 548.68,
                80, 20, 548.6033, Slots(80, 20, 4, 1, 1.2, 6.2), [.. AxRow(4, 20, 5), .. PkPair(20, 12.2), PkCenter(12.2)]),
            Make("eu_2525", "欧标20系列", "TXCJ-H6-2525", Jlc(e20 + "2"), 295.37,
                25, 25, 292.5636, Slots(25, 25, 1, 1, 1.2, 6.2), [.. AxRow(1, 0, 6.8, true, 5.15), .. Corner(9, 9, 4.2)]),
            Make("eu_3090", "欧标30系列", "TXCK-H6-3090", Jlc(e30b + "4"), 803.23,
                90, 30, 806.1897, Slots(90, 30, 3, 1, 1.4, 8.2), [.. AxRow(3, 30, 6.8, true, 5.0), .. Corner(41.5, 11.5, 4.2), .. PkPair(15, 18.4)]),
            Make("gb_3090", "国标30系列", "HA03-G-3090", "https://public4read.oss-cn-shenzhen.aliyuncs.com/origin20201106/a1fe72a9f64ae8e332ef6dced7b0ba86.pdf#page=1", 896.3,
                90, 30, 901.0193, Slots(90, 30, 3, 1, 1.1, 6.2), [.. AxRow(3, 30, 5), .. Corner(40, 10, 6), .. PkPair(15, 20)]),
            Make("eu_30120", "欧标30系列", "TXCK-H6-30120", Jlc(e30b + "4"), 1049,
                120, 30, 1054.9018, Slots(120, 30, 4, 1, 1.4, 8.2), [.. AxRow(4, 30, 6.8, true, 5.0), .. Corner(56.5, 11.5, 4.2), .. PkPair(30, 18.4), PkCenter(18.4)]),
            Make("eu_30150", "欧标30系列", "TXCK-H6-30150", Jlc(e30b + "4"), 1292.83,
                150, 30, 1341.6138, Slots(150, 30, 5, 1, 1.4, 8.2), [.. AxRow(5, 30, 6.8, true, 5.0), .. Corner(71.5, 11.5, 4.2), .. PkPair(45, 18.4), .. PkPair(15, 18.4)]),
            Make("eu_h4040", "欧标40槽10系列", "TXCM-H6-H4040", Jlc(e40h), 722.17,
                40, 40, 723.8129, Slots(40, 40, 1, 1, 2.4, 10.2), [.. AxRow(1, 0, 10.2, true, 7.5), .. Corner(15, 15, 5)]),
            Make("eu_4060", "欧标40槽8系列", "TXCL-H6-4060", Jlc(e40 + "4"), 855.48,
                60, 40, 859.9096, Slots(60, 40, 1, 1, 2.4, 8.2), [.. AxRow(1, 0, 6.8), .. PkQuad(20, 14, 16.1), .. PkPair(11.5, 9)]),
            Make("eu_h4080", "欧标40槽10系列", "TXCM-H6-H4080", Jlc(e40h), 1324.1,
                80, 40, 1336.7492, Slots(80, 40, 2, 1, 2.4, 10.2), [.. AxRow(2, 40, 10.2, true, 7.5), .. Corner(35, 15, 5), PkCenter(22)]),
            Make("eu_40120", "欧标40槽8系列", "TXCL-H6-40120", Jlc(e40 + "3"), 1491.3,
                120, 40, 1491.6243, Slots(120, 40, 3, 1, 2.4, 8.2), [.. AxRow(3, 40, 6.8), .. PkPair(20, 25.2), .. PkQuad(55.6, 15.6, 6.4)]),
            Make("gb_40120", "国标40系列", "TXCQ-H6-40120YA", Jlc(g40 + "3"), 1385.61,
                120, 40, 1378.9414, Slots(120, 40, 3, 1, 1.75, 8.3), [.. AxRow(3, 40, 6.8), .. Corner(53.625, 13.75, 9), .. PkPair(20, 28.4)]),
            Make("eu_40160", "欧标40槽8系列", "TXCL-H6-40160", Jlc(e40 + "5"), 1769.62,
                160, 40, 1751.9075, Slots(160, 40, 4, 1, 2.4, 8.2), [.. AxRow(4, 40, 6.8), .. PkPair(40, 24.6), PkCenter(24.6), .. PkQuad(75.15, 15.15, 7.3)]),
            Make("eu_4545", "欧标45系列", "TXCN-H6-4545", Jlc(e45 + "1"), 595.7,
                45, 45, 582.3506, Slots(45, 45, 1, 1, 2.6, 10.2), [.. AxRow(1, 0, 10.2, true), .. PkQuad(16.9, 16.9, 8.4)]),
            Make("eu_4560", "欧标45槽10系列", "LCF10-4560", "https://www.misumi.com.cn/pdf/vona/P12_202005_04.pdf#page=1", null,
                60, 45, 935.0775, Slots(60, 45, 1, 1, 2.3, 10.2), [.. AxRow(1, 0, 10.2, true), .. PkQuad(20.5, 13.5, 15)]),
            Make("eu_4590", "欧标45系列", "TXCN-H6-4590C", Jlc(e45 + "2"), 943.03,
                90, 45, 934.6171, Slots(90, 45, 2, 1, 2.7, 10.8), [.. AxRow(2, 45, 10.3, true), .. Corner(39, 16, 9.4), PkCenter(26.4)]),
            Make("eu_5050", "欧标50槽10系列", "TXCY-H6-10-5050", Jlc(e50), 990.43,
                50, 50, 996.3303, Slots(50, 50, 1, 1, 2.5, 10.2), [.. AxRow(1, 0, 15, true), .. PkQuad(14.2, 13, 10.8794)]),
            Make("eu_50100", "欧标50槽10系列", "TXCY-H6-10-50100J", Jlc(e50), 2020.43,
                100, 50, 2028.843, Slots(100, 50, 2, 1, 2.5, 10.2), [PkCenter(32), .. PkPair(25, 12)]),
            Make("eu_6060_slot10", "欧标60槽10系列", "W-10-6060", "https://www.wellste.com/wp-content/uploads/2021/05/6060-aluminum-extrusion_Catalog.pdf#page=3", null,
                60, 60, 1426.025, Slots(60, 60, 1, 1, 2.2, 10.2), [.. AxRow(1, 0, 10.2, true), .. PkQuad(20.75, 21.5, 13.5), .. PkQuad(10.3, 11, 16.9066)]),
            Make("eu_6090", "欧标30系列", "TXCK-H6-6090", Jlc(e30b + "5"), 1265.98,
                90, 60, 1253.9606, Slots(90, 60, 3, 2, 1.4, 8.2), [.. AxRow(1, 0, 22), .. PkPair(28, 30.2)]),
            Make("eu_60120", "欧标30系列", "TXCK-H6-60120", Jlc(e30b + "5"), 1498.18,
                120, 60, 1487.2226, Slots(120, 60, 4, 2, 1.4, 8.2), [.. PkPair(36.75, 41.5), PkCenter(28)]),
            Make("eu_8080", "欧标40槽8系列", "TXCL-H6-8080", Jlc(e40 + "3"), 1717.87,
                80, 80, 1718.5993, Slots(80, 80, 2, 2, 2.4, 8.2), [.. AxCorners(20, 20, 6.8, true, 5.15), PkCenter(75), .. PkQuad(34.8, 34.8, 6.2)]),
            Make("gb_8080", "国标40系列", "TXCQ-H6-8080", Jlc(g40 + "4"), 1954.71,
                80, 80, 1945.2, Slots(80, 80, 2, 2, 2, 8.3), [.. AxCorners(20, 20, 6.8), .. Corner(33.5, 33.5, 7), PkCenter(71)]),
            Make("eu_80120", "欧标40槽8系列", "TXCL-H6-80120E", Jlc(e40 + "6"), 2863.59,
                120, 80, 2855.7877, Slots(120, 80, 3, 2, 2.4, 8.2), [.. AxRow(1, 0, 22), .. AxCorners(40, 20, 6.8, true, 5.1), .. PkPair(34.5, 43)]),
            Make("eu_80160", "欧标40槽8系列", "TXCL-H6-80160E", Jlc(e40 + "6"), 3739.33,
                160, 80, 3728.1941, Slots(160, 80, 4, 2, 2.4, 8.2), [.. PkPair(45.2, 59.6), PkCenter(24.8)]),
            Make("eu_9090", "欧标45系列", "TXCN-H6-9090C", Jlc(e45 + "2"), 2136.32,
                90, 90, 2149.6673, Slots(90, 90, 2, 2, 2.4, 10.2), [.. AxCorners(22.5, 22.5, 10, true), PkCenter(84), .. PkQuad(39.1, 39.1, 7.6)]),
            Make("eu_100100", "欧标50槽10系列", "TXCY-H6-10-100100J", Jlc(e50), 3301.35,
                100, 100, 3300.276, Slots(100, 100, 2, 2, 2.5, 10.2), [.. AxCorners(25, 25, 12, true), PkCenter(88), .. PkQuad(42.5, 42.5, 8.5)]),
        ];
    }
}
