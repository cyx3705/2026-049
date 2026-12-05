namespace Compago;

internal static class DeepGrooveBearing
{
    internal const string InnerRing = "InnerRing";
    internal const string OuterRing = "OuterRing";
    internal const string InnerAssembly = "InnerAssembly";
    internal const string RollingSet = "RollingSet";
    internal const string Ball = "Ball";

    internal static Assembly Build(Geometry g, string productName, double boreDiameterMm, double outsideDiameterMm,
        double widthMm, double chamferMm, double elementDiameterMm, int elementCount, string? closurePartName,
        bool useSeal, double? flangeDiameterMm, double? flangeWidthMm, double? reliefChamferMm)
    {
        var bore = boreDiameterMm / 2.0;
        var outside = outsideDiameterMm / 2.0;
        var pitch = (bore + outside) / 2;
        var middle = widthMm / 2.0;
        var ballRadius = elementDiameterMm / 2;
        var innerShoulder = pitch - (reliefChamferMm is null ? 0.48 : 0.64) * ballRadius;
        var outerShoulder = pitch + 0.48 * ballRadius;
        var groove = g.Torus(middle, pitch, 1.02 * ballRadius);

        var insideStock = BearingGeometry.Annulus(g, bore, innerShoulder, 0, widthMm);
        var r = chamferMm;
        insideStock = g.Cut(insideStock, g.Frustum(bore + r, bore, r));
        insideStock = g.Cut(insideStock, g.Frustum(bore, bore + r, r, widthMm - r));
        var innerRing = new Part(InnerRing, g.Cut(insideStock, groove));

        Shape outerStock = flangeDiameterMm is { } flangeDiameter && flangeWidthMm is { } flangeWidth
            ? FlangedStock(g, outsideDiameterMm, widthMm, chamferMm, flangeDiameter, flangeWidth, outerShoulder)
            : reliefChamferMm is { } reliefChamfer
                ? CounterboredStock(g, outsideDiameterMm, widthMm, chamferMm, reliefChamfer,
                    outerShoulder, ReliefRadius(pitch, ballRadius))
                : OrdinaryOuterStock(g, outsideDiameterMm, widthMm, chamferMm, outside, outerShoulder);

        var ball = new Part(Ball, g.Sphere(ballRadius));
        var balls = BearingGeometry.RollingRow(ball, elementCount, pitch, middle);
        var cage = BearingGeometry.WindowCage(g, elementCount, pitch, middle,
            ballRadius, 1.17 * ballRadius, 0.13 * ballRadius);
        var mount = new List<Occurrence> { new(innerRing), new(balls), new(cage) };
        if (closurePartName is { } name)
        {
            var thickness = widthMm * (useSeal ? 0.07 : 0.045);
            var lowerFace = widthMm * 0.06;
            var upperFace = widthMm - lowerFace - thickness;
            var capOutside = outerShoulder + 0.20 * ballRadius;
            var capInside = innerShoulder + 0.18 * ballRadius;
            var recessAllowance = 0.01 * ballRadius;
            foreach (var z in new[] { lowerFace, upperFace })
                outerStock = g.Cut(outerStock, g.Cylinder(2 * (capOutside + recessAllowance), z - recessAllowance,
                    thickness + 2 * recessAllowance));

            var cover = BearingGeometry.Annulus(g, capInside, capOutside, 0, thickness);
            if (useSeal)
            {
                var lip = BearingGeometry.Annulus(g, innerShoulder + recessAllowance, capInside + recessAllowance,
                    thickness / 4, thickness / 2);
                cover = g.Fuse(cover, lip);
            }
            var part = new Part(name, cover);
            mount.Add(new(part, new(Z: lowerFace)));
            mount.Add(new(part, new(Z: upperFace)));
        }
        var outer = new Occurrence(new Part(OuterRing, g.Cut(outerStock, groove)));
        if (reliefChamferMm is not null)
            return new(productName, outer, new(new Assembly(InnerAssembly, mount.ToArray())));

        mount.Insert(1, outer);
        return new(productName, mount.ToArray());
    }

    private static Shape OrdinaryOuterStock(Geometry g, double outsideDiameterMm, double widthMm, double chamferMm, double outside, double shoulder)
    {
        var r = chamferMm;
        var envelope = g.Fuse(g.Frustum(outside - r, outside, r), g.Cylinder(outsideDiameterMm, r, widthMm - 2 * r));
        envelope = g.Fuse(envelope, g.Frustum(outside, outside - r, r, widthMm - r));
        return g.Cut(envelope, g.Cylinder(2 * shoulder, -1, widthMm + 2));
    }

    private static Shape FlangedStock(Geometry g, double outsideDiameterMm, double widthMm, double chamferMm,
        double flangeDiameterMm, double flangeWidthMm,
        double shoulder)
    {
        var body = outsideDiameterMm / 2.0;
        var outer = flangeDiameterMm / 2;
        var start = widthMm - flangeWidthMm;
        var edge = Math.Min(chamferMm / 2, (outer - body) / 4);
        return g.RevolveProfile(
        [
            shoulder, 0, body - chamferMm, 0, body, chamferMm, body, start,
            outer, start, outer, widthMm - edge, outer - edge, widthMm, shoulder, widthMm,
        ]);
    }

    private static Shape CounterboredStock(Geometry g, double outsideDiameterMm, double widthMm, double chamferMm,
        double reliefChamferMm,
        double shoulder, double relief)
    {
        var outside = outsideDiameterMm / 2.0;
        var r1 = reliefChamferMm;
        var mid = widthMm / 2;
        return g.RevolveProfile(
        [
            shoulder, 0, outside - chamferMm, 0, outside, chamferMm, outside, widthMm - r1,
            outside - r1, widthMm, relief + r1, widthMm, relief, widthMm - r1, relief, mid,
            shoulder, mid,
        ]);
    }

    internal static double ReliefRadius(double pitch, double ballRadius) => pitch + 1.045 * ballRadius;
}

internal static class OpenBearing
{
    internal static (Assembly Model, Section Section) BuildFromSpec(Geometry geometry, BearingSpecs.Spec spec)
    {
        var dimensions = spec.Dimensions;
        var instrument = spec.Type == BearingSpecs.InstrumentPrecisionRoller;
        var section = dimensions.Nu is { } profile
            ? BuildCylindrical(geometry, boreDiameterMm: dimensions.Bore, outsideDiameterMm: dimensions.Outside,
                  widthMm: dimensions.Width, chamferMm: dimensions.Chamfer,
                  elementDiameterMm: dimensions.ElementDiameter, innerRaceDiameterMm: profile.InnerRaceDiameter,
                  outerFlangeBoreMm: profile.OuterFlangeBore, rollerLengthMm: profile.RollerLength,
                  lipFraction: instrument ? 0.07 : 0.12)
            : BuildAngular(geometry, boreDiameterMm: dimensions.Bore, outsideDiameterMm: dimensions.Outside,
                  widthMm: dimensions.Width, chamferMm: dimensions.Chamfer,
                  elementDiameterMm: dimensions.ElementDiameter, contactAngleDeg: dimensions.ContactAngle);
        return (Assemble(geometry, spec.ProductName, section,
            widthMm: dimensions.Width, elementDiameterMm: dimensions.ElementDiameter,
            elementCount: dimensions.ElementCount), section);
    }

    internal sealed record Section(Shape Inner, Shape Outer, Part Element, double Pitch, double HalfCage, double CageRim);

    private static Assembly Assemble(Geometry geometry, string productName, Section section, double widthMm,
        double elementDiameterMm, int elementCount)
    {
        var middle = widthMm / 2.0;
        var cage = BearingGeometry.WindowCage(geometry, elementCount, section.Pitch, middle,
            elementDiameterMm / 2, section.HalfCage, section.CageRim);
        var row = BearingGeometry.RollingRow(section.Element, elementCount, section.Pitch, middle);
        return new(productName,
            new(new Part("InnerRing", section.Inner)), new(new Part("OuterRing", section.Outer)), new(row), new(cage));
    }

    private static Section BuildAngular(Geometry geometry, double boreDiameterMm, double outsideDiameterMm,
        double widthMm, double chamferMm, double elementDiameterMm, double? contactAngleDeg)
    {
        var bore = boreDiameterMm / 2.0;
        var outside = outsideDiameterMm / 2.0;
        var pitch = (bore + outside) / 2;
        var middle = widthMm / 2.0;
        var radius = elementDiameterMm / 2;
        var chamfer = chamferMm;
        var innerHigh = pitch - 0.38 * radius;
        var innerLow = pitch - 0.90 * radius;
        var outerHigh = pitch + 0.38 * radius;
        var outerLow = pitch + 0.90 * radius;
        var inner = geometry.RevolveProfile(
        [
            bore + chamfer, 0, innerHigh, 0, innerHigh, middle + 0.10 * radius,
            innerLow, middle + 0.65 * radius, innerLow, widthMm, bore + chamfer, widthMm,
            bore, widthMm - chamfer, bore, chamfer,
        ]);
        var outer = geometry.RevolveProfile(
        [
            outerLow, 0, outside - chamfer, 0, outside, chamfer, outside, widthMm - chamfer,
            outside - chamfer, widthMm, outerHigh, widthMm, outerHigh, middle - 0.10 * radius,
            outerLow, middle - 0.65 * radius,
        ]);

        // Offset the raceway curvature centers along the nominal line of contact.
        var angle = contactAngleDeg!.Value * Math.PI / 180;
        var radialOffset = 0.03 * radius * Math.Cos(angle);
        var axialOffset = 0.03 * radius * Math.Sin(angle);
        inner = geometry.Cut(inner, geometry.Torus(middle + axialOffset, pitch + radialOffset, 1.04 * radius));
        outer = geometry.Cut(outer, geometry.Torus(middle - axialOffset, pitch - radialOffset, 1.04 * radius));
        return new(inner, outer, new("Ball", geometry.Sphere(radius)), pitch, 1.17 * radius, 0.13 * radius);
    }

    private static Section BuildCylindrical(Geometry geometry, double boreDiameterMm, double outsideDiameterMm,
        double widthMm, double chamferMm, double elementDiameterMm, double innerRaceDiameterMm,
        double outerFlangeBoreMm, double rollerLengthMm, double lipFraction)
    {
        var bore = boreDiameterMm / 2.0;
        var outside = outsideDiameterMm / 2.0;
        var radius = elementDiameterMm / 2;
        var chamfer = chamferMm;
        var innerRace = innerRaceDiameterMm / 2;
        var rollerClearance = 0.012 * radius;
        var pitch = innerRace + radius + rollerClearance;
        var outerRace = pitch + radius + rollerClearance;
        var flange = outerFlangeBoreMm / 2;
        var lipWidth = lipFraction * widthMm;
        var inner = geometry.RevolveProfile(
        [
            bore + chamfer, 0, innerRace, 0, innerRace, widthMm, bore + chamfer, widthMm,
            bore, widthMm - chamfer, bore, chamfer,
        ]);
        var outer = geometry.RevolveProfile(
        [
            flange, 0, outside - chamfer, 0, outside, chamfer, outside, widthMm - chamfer,
            outside - chamfer, widthMm, flange, widthMm, flange, widthMm - lipWidth,
            outerRace, widthMm - lipWidth, outerRace, lipWidth, flange, lipWidth,
        ]);
        var roller = geometry.Cylinder(elementDiameterMm, -rollerLengthMm / 2, rollerLengthMm);
        return new(inner, outer, new("Roller", roller), pitch,
            rollerLengthMm / 2 + 0.040 * widthMm, 0.022 * widthMm);
    }
}

internal static class DoubleRowBearing
{
    internal static (Assembly Model, Section Section) BuildFromSpec(Geometry geometry, BearingSpecs.Spec spec)
    {
        var dimensions = spec.Dimensions;
        var section = spec.Type switch
        {
            BearingSpecs.SelfAligningBall => BuildBalls(geometry, boreDiameterMm: dimensions.Bore,
                outsideDiameterMm: dimensions.Outside, widthMm: dimensions.Width,
                chamferMm: dimensions.Chamfer,
                elementDiameterMm: dimensions.ElementDiameter,
                elementCount: dimensions.ElementCount,
                contactAngleDeg: dimensions.ContactAngle,
                race: BallRace.SelfAligning),
            BearingSpecs.SphericalRoller => BuildRollers(geometry, boreDiameterMm: dimensions.Bore,
                outsideDiameterMm: dimensions.Outside, widthMm: dimensions.Width,
                chamferMm: dimensions.Chamfer,
                elementDiameterMm: dimensions.ElementDiameter,
                elementCount: dimensions.ElementCount,
                barrelLengthMm: dimensions.BarrelLength!.Value),
            BearingSpecs.DoubleRowAngularContactBall => BuildBalls(geometry, boreDiameterMm: dimensions.Bore,
                outsideDiameterMm: dimensions.Outside,
                widthMm: dimensions.Width, chamferMm: dimensions.Chamfer,
                elementDiameterMm: dimensions.ElementDiameter,
                elementCount: dimensions.ElementCount,
                contactAngleDeg: dimensions.ContactAngle,
                race: BallRace.Angular),
            BearingSpecs.DoubleRowDeepGrooveBall => BuildBalls(geometry, boreDiameterMm: dimensions.Bore,
                outsideDiameterMm: dimensions.Outside,
                widthMm: dimensions.Width, chamferMm: dimensions.Chamfer,
                elementDiameterMm: dimensions.ElementDiameter,
                elementCount: dimensions.ElementCount,
                contactAngleDeg: dimensions.ContactAngle,
                race: BallRace.DeepGroove),
            BearingSpecs.CylindricalRollerNn or BearingSpecs.CylindricalRollerNnu
                when dimensions.DoubleCylinder is { } cylinderProfile
                => BuildCylindricalRollers(geometry, boreDiameterMm: dimensions.Bore,
                       outsideDiameterMm: dimensions.Outside, widthMm: dimensions.Width,
                       chamferMm: dimensions.Chamfer, elementDiameterMm: dimensions.ElementDiameter,
                       elementCount: dimensions.ElementCount, innerRaceDiameterMm: cylinderProfile.Fw,
                       outerRaceDiameterMm: cylinderProfile.Ew, innerFlanges: cylinderProfile.InnerFlanges),
            _ => throw new ArgumentOutOfRangeException(nameof(spec)),
        };
        return (Assemble(spec.ProductName, section), section);
    }

    internal static readonly double RaceClearance = 0.045;
    internal enum BallRace { SelfAligning, Angular, DeepGroove }

    internal sealed record Section(Part InnerRing, Part OuterRing, Assembly RollingSet, Part[] Cages,
        double Pitch, double RowOffset, double? SphericalRadius = null, double? CylindricalRollerLength = null);

    private static Assembly Assemble(string productName, Section section)
    {
        List<Occurrence> components = [new(section.InnerRing), new(section.OuterRing), new(section.RollingSet)];
        components.AddRange(section.Cages.Select(cage => new Occurrence(cage)));
        return new(productName, components.ToArray());
    }

    private static Section BuildBalls(Geometry g, double boreDiameterMm, double outsideDiameterMm, double widthMm,
        double chamferMm, double elementDiameterMm, int elementCount, double? contactAngleDeg, BallRace race)
    {
        var bore = boreDiameterMm / 2.0;
        var outside = outsideDiameterMm / 2.0;
        var pitch = (bore + outside) / 2;
        var mid = widthMm / 2;
        var offset = (race == BallRace.Angular ? 0.225 : 0.233) * widthMm;
        var radius = elementDiameterMm / 2;
        var lower = mid - offset;
        var upper = mid + offset;
        var chamfer = chamferMm;
        Shape inner;
        Shape outer;
        double? sphere = null;
        if (race == BallRace.Angular)
        {
            var innerHigh = pitch - 0.37 * radius;
            var innerLow = pitch - 0.92 * radius;
            var outerHigh = pitch + 0.37 * radius;
            var outerLow = pitch + 0.92 * radius;
            inner = g.RevolveProfile(
            [
                bore + chamfer, 0, innerHigh, 0, innerHigh, lower + 0.12 * radius,
                innerLow, lower + 0.62 * radius, innerLow, upper - 0.62 * radius,
                innerHigh, upper - 0.12 * radius, innerHigh, widthMm, bore + chamfer, widthMm,
                bore, widthMm - chamfer, bore, chamfer,
            ]);
            outer = g.RevolveProfile(
            [
                outerLow, 0, outside - chamfer, 0, outside, chamfer, outside, widthMm - chamfer,
                outside - chamfer, widthMm, outerLow, widthMm, outerLow, upper - 0.62 * radius,
                outerHigh, upper - 0.12 * radius, outerHigh, lower + 0.12 * radius, outerLow, lower + 0.62 * radius,
            ]);
            var shift = 0.050 * radius;
            var (sin, cos) = Math.SinCos(contactAngleDeg!.Value * Math.PI / 180);
            foreach (var side in new[] { -1, 1 })
            {
                var z = mid + side * offset;
                // In an O arrangement the inner contacts face the two ends and the outer contacts face the center.
                inner = g.Cut(inner, g.Torus(z - side * shift * sin, pitch + shift * cos, radius + shift + RaceClearance));
                outer = g.Cut(outer, g.Torus(z + side * shift * sin, pitch - shift * cos, radius + shift + RaceClearance));
            }
        }
        else
        {
            inner = InnerStock(g, boreDiameterMm, widthMm, chamferMm, pitch - 0.44 * radius);
            inner = g.Cut(inner, g.Torus(lower, pitch, radius + RaceClearance));
            inner = g.Cut(inner, g.Torus(upper, pitch, radius + RaceClearance));
            if (race == BallRace.SelfAligning)
            {
                sphere = Math.Sqrt(pitch * pitch + offset * offset) + radius + RaceClearance;
                outer = SphericalOuter(g, boreDiameterMm, outsideDiameterMm, widthMm, chamferMm, sphere.Value);
            }
            else
            {
                outer = OuterStock(g, outsideDiameterMm, widthMm, chamferMm, pitch + 0.44 * radius);
                outer = g.Cut(outer, g.Torus(lower, pitch, radius + RaceClearance));
                outer = g.Cut(outer, g.Torus(upper, pitch, radius + RaceClearance));
            }
        }

        var ball = new Part("Ball", g.Sphere(radius));
        var rows = new Assembly("RollingSet", new(RollingRow("LowerRow", ball, elementCount, pitch, lower)),
            new(RollingRow("UpperRow", ball, elementCount, pitch, upper)));
        var lowerCage = BearingGeometry.WindowCage(g, elementCount, pitch, lower, radius, radius + 0.31, 0.22);
        var upperCage = BearingGeometry.WindowCage(g, elementCount, pitch, upper, radius, radius + 0.31, 0.22);
        if (race == BallRace.DeepGroove)
            return new(new("InnerRing", inner), new("OuterRing", outer), rows,
                [new("LowerCage", lowerCage.Shape), new("UpperCage", upperCage.Shape)], pitch, offset);
        var webStart = lower + radius + 0.13;
        var webEnd = upper - radius - 0.13;
        var web = BearingGeometry.Annulus(g, pitch - 0.19 * radius, pitch + 0.19 * radius, webStart, webEnd - webStart);
        var cage = g.Fuse(g.Fuse(lowerCage.Shape, web), upperCage.Shape);

        return new(new("InnerRing", inner), new("OuterRing", outer), rows, [new("Cage", cage)], pitch, offset, sphere);
    }

    private static Section BuildRollers(Geometry g, double boreDiameterMm, double outsideDiameterMm, double widthMm,
        double chamferMm, double elementDiameterMm, int elementCount, double barrelLengthMm)
    {
        var pitch = (boreDiameterMm + outsideDiameterMm) / 4.0;
        var mid = widthMm / 2;
        var offset = 0.236 * widthMm;
        var radius = elementDiameterMm / 2;
        var length = barrelLengthMm;
        var distance = Math.Sqrt(pitch * pitch + offset * offset);
        var crown = distance + radius;
        var inner = InnerStock(g, boreDiameterMm, widthMm, chamferMm, pitch - 0.61 * radius);
        var outer = SphericalOuter(g, boreDiameterMm, outsideDiameterMm, widthMm, chamferMm, crown + RaceClearance);
        var cages = new List<Part>(2);
        var rows = new List<Occurrence>(2);
        foreach (var side in new[] { -1, 1 })
        {
            var z = mid + side * offset;
            var tilt = Math.Atan2(-side * offset, pitch);
            var (sin, cos) = Math.SinCos(tilt);
            inner = g.Cut(inner, g.Torus(mid + side * 2 * offset, 2 * pitch, crown + RaceClearance));
            var barrel = g.Barrel(radius, EndRadius(crown, distance, length / 2), length);
            var element = new Part("BarrelRoller", g.Reorient(barrel, 0, 1, 0, tilt));
            rows.Add(new(RollingRow(side < 0 ? "LowerRow" : "UpperRow", element, elementCount, pitch, z, orient: true)));

            var cageHalf = length / 2 + 0.50;
            var wall = 0.13 * radius;
            var lowRadius = pitch - cageHalf * sin / cos;
            var highRadius = pitch + cageHalf * sin / cos;
            var cage = g.RevolveProfile(
            [
                lowRadius - wall, z - cageHalf, lowRadius + wall, z - cageHalf,
                highRadius + wall, z + cageHalf, highRadius - wall, z + cageHalf,
            ]);
            var cavityLength = length + 0.22;
            var pocket = g.Barrel(radius + 0.11, EndRadius(crown, distance, cavityLength / 2) + 0.11, cavityLength);
            pocket = g.Reorient(pocket, 0, 1, 0, tilt);
            for (int index = 0; index < elementCount; index++)
            {
                var angle = index * Math.Tau / elementCount;
                cage = g.Cut(cage, g.Reorient(pocket, 0, 0, 1, angle,
                    pitch * Math.Cos(angle), pitch * Math.Sin(angle), z));
            }
            cages.Add(new(side < 0 ? "LowerCage" : "UpperCage", cage));
        }
        return new(new("InnerRing", inner), new("OuterRing", outer), new("RollingSet", rows.ToArray()),
            cages.ToArray(), pitch, offset, crown + RaceClearance);
    }

    private static Section BuildCylindricalRollers(Geometry g, double boreDiameterMm, double outsideDiameterMm,
        double widthMm, double chamferMm, double elementDiameterMm, int elementCount, double innerRaceDiameterMm,
        double outerRaceDiameterMm, bool innerFlanges)
    {
        var bore = boreDiameterMm / 2.0;
        var outside = outsideDiameterMm / 2.0;
        var lowRace = innerRaceDiameterMm / 2;
        var highRace = outerRaceDiameterMm / 2;
        var pitch = (lowRace + highRace) / 2;
        var radius = elementDiameterMm / 2;
        var r = chamferMm;
        var width = widthMm;
        var middle = width / 2;
        var end = 0.063 * width;
        var halfRib = 0.055 * width;
        var lower = (end + middle - halfRib) / 2;
        var upper = width - lower;
        var ribHeight = 0.57 * radius;
        var lowRib = lowRace + ribHeight;
        var highRib = highRace - ribHeight;
        Shape inner, outer;
        if (innerFlanges)
        {
            inner = g.RevolveProfile(
            [
                bore + r, 0, lowRib, 0, lowRib, end, lowRace, end,
                lowRace, middle - halfRib, lowRib, middle - halfRib,
                lowRib, middle + halfRib, lowRace, middle + halfRib,
                lowRace, width - end, lowRib, width - end, lowRib, width,
                bore + r, width, bore, width - r, bore, r,
            ]);
            outer = OuterStock(g, outsideDiameterMm, widthMm, chamferMm, highRace);
        }
        else
        {
            inner = InnerStock(g, boreDiameterMm, widthMm, chamferMm, lowRace);
            outer = g.RevolveProfile(
            [
                highRib, 0, outside - r, 0, outside, r, outside, width - r,
                outside - r, width, highRib, width, highRib, width - end, highRace, width - end,
                highRace, middle + halfRib, highRib, middle + halfRib,
                highRib, middle - halfRib, highRace, middle - halfRib, highRace, end, highRib, end,
            ]);
        }

        var length = 0.345 * width;
        var roller = new Part("CylindricalRoller", g.Cylinder(elementDiameterMm, -length / 2, length));
        var rows = new Assembly("RollingSet", new(RollingRow("LowerRow", roller, elementCount, pitch, lower)),
            new(RollingRow("UpperRow", roller, elementCount, pitch, upper)));
        var lowerCage = BearingGeometry.WindowCage(g, elementCount, pitch, lower, radius, length / 2 + 0.30, 0.25);
        var upperCage = BearingGeometry.WindowCage(g, elementCount, pitch, upper, radius, length / 2 + 0.30, 0.25);
        return new(new("InnerRing", inner), new("OuterRing", outer), rows,
            [new("LowerCage", lowerCage.Shape), new("UpperCage", upperCage.Shape)], pitch, middle - lower,
            CylindricalRollerLength: length);
    }

    // The roller axis is tangent to a sphere through its center. This crown follows the shared outer race.
    internal static double EndRadius(double crown, double distance, double halfLength) =>
        Math.Sqrt(crown * crown - halfLength * halfLength) - distance;

    private static Assembly RollingRow(string name, Part element, int elementCount, double pitch, double z,
        bool orient = false) =>
        new(name, Enumerable.Range(0, elementCount).Select(index =>
        {
            var angle = index * Math.Tau / elementCount;
            return new Occurrence(element, new(pitch * Math.Cos(angle), pitch * Math.Sin(angle), z, orient ? angle : 0));
        }).ToArray());

    private static Shape InnerStock(Geometry g, double boreDiameterMm, double widthMm, double chamferMm,
        double shoulder)
    {
        var bore = boreDiameterMm / 2.0;
        var r = chamferMm;
        return g.RevolveProfile(
        [
            bore + r, 0, shoulder, 0, shoulder, widthMm, bore + r, widthMm,
            bore, widthMm - r, bore, r,
        ]);
    }

    private static Shape SphericalOuter(Geometry g, double boreDiameterMm, double outsideDiameterMm, double widthMm,
        double chamferMm, double sphere) =>
        g.Cut(OuterStock(g, outsideDiameterMm, widthMm, chamferMm, boreDiameterMm / 2.0), g.Sphere(sphere, widthMm / 2));

    private static Shape OuterStock(Geometry g, double outsideDiameterMm, double widthMm, double chamferMm,
        double stockBore)
    {
        var outside = outsideDiameterMm / 2.0;
        var r = chamferMm;
        return g.RevolveProfile(
        [
            stockBore, 0, outside - r, 0, outside, r, outside, widthMm - r,
            outside - r, widthMm, stockBore, widthMm,
        ]);
    }
}

internal static class CatalogBearing
{
    internal static (Assembly Model, Section Section) BuildFromSpec(Geometry geometry, BearingSpecs.Spec spec)
    {
        var dimensions = spec.Dimensions;
        var section = spec.Type switch
        {
            BearingSpecs.TaperedRoller when dimensions.Taper is { } taperProfile
                => BuildTapered(geometry, boreDiameterMm: dimensions.Bore, outsideDiameterMm: dimensions.Outside,
                       widthMm: dimensions.Width, chamferMm: dimensions.Chamfer,
                       elementDiameterMm: dimensions.ElementDiameter, elementCount: dimensions.ElementCount,
                       coneWidthMm: taperProfile.ConeWidth, cupWidthMm: taperProfile.CupWidth),
            BearingSpecs.ThrustBall when dimensions.Thrust is { } thrustProfile
                => BuildThrust(geometry, boreDiameterMm: dimensions.Bore, outsideDiameterMm: dimensions.Outside,
                       widthMm: dimensions.Width, chamferMm: dimensions.Chamfer,
                       elementDiameterMm: dimensions.ElementDiameter, elementCount: dimensions.ElementCount,
                       housingWasherBoreMm: thrustProfile.HousingWasherBore,
                       shaftWasherOutsideMm: thrustProfile.ShaftWasherOutside),
            BearingSpecs.NeedleRoller when dimensions.Needle is { } needleProfile
                => BuildNeedle(geometry, boreDiameterMm: dimensions.Bore, outsideDiameterMm: dimensions.Outside,
                       widthMm: dimensions.Width, chamferMm: dimensions.Chamfer,
                       elementDiameterMm: dimensions.ElementDiameter, elementCount: dimensions.ElementCount,
                       innerRaceDiameterMm: needleProfile.InnerRaceDiameter,
                       rollerLengthMm: needleProfile.RollerLength),
            _ => throw new ArgumentOutOfRangeException(nameof(spec)),
        };
        return (Assemble(spec.ProductName, section), section);
    }

    internal sealed record Section(Part Inner, Part Outer, Assembly RollingSet, Part Cage,
        string BoundaryStandard, string ElementType, double? RollerLength = null);

    private static Assembly Assemble(string productName, Section section)
    {
        return new(productName,
            new(section.Inner), new(section.Outer), new(section.RollingSet), new(section.Cage));
    }

    internal static readonly double RollerTilt = 10 * Math.PI / 180;
    // The cone, cup, and rollers converge toward a shared apex on the bearing axis.
    internal static double TaperSlope(double pitch, double radius) => radius * Math.Sin(RollerTilt) / pitch;

    private static Section BuildTapered(Geometry g, double boreDiameterMm, double outsideDiameterMm, double widthMm,
        double chamferMm, double elementDiameterMm, int elementCount, double coneWidthMm, double cupWidthMm)
    {
        var bore = boreDiameterMm / 2.0;
        var outside = outsideDiameterMm / 2.0;
        var pitch = (bore + outside) / 2;
        var middle = widthMm / 2;
        var radius = elementDiameterMm / 2;
        var length = 0.60 * widthMm;
        var innerStart = widthMm - coneWidthMm;
        var chamfer = chamferMm;
        var lowerRibEnd = innerStart + 0.065 * coneWidthMm;
        var upperRibStart = widthMm - 0.12 * coneWidthMm;
        var (sin, cos) = Math.SinCos(RollerTilt);
        var inner = g.RevolveProfile(
        [
            bore + chamfer, innerStart,
            RaceRadius(innerStart, -1) + 0.24 * radius, innerStart,
            RaceRadius(lowerRibEnd, -1) + 0.24 * radius, lowerRibEnd,
            RaceRadius(lowerRibEnd, -1), lowerRibEnd,
            RaceRadius(upperRibStart, -1), upperRibStart,
            RaceRadius(upperRibStart, -1) + 0.60 * radius, upperRibStart,
            RaceRadius(widthMm, -1) + 0.60 * radius, widthMm,
            bore + chamfer, widthMm, bore, widthMm - chamfer, bore, innerStart + chamfer,
        ]);
        var outer = g.RevolveProfile(
        [
            RaceRadius(0, 1), 0, outside - chamfer, 0, outside, chamfer,
            outside, cupWidthMm - chamfer, outside - chamfer, cupWidthMm,
            RaceRadius(cupWidthMm, 1), cupWidthMm,
        ]);
        var roller = new Part("TaperedRoller", Roller(length, 0));
        var cageLow = middle - 0.40 * widthMm;
        var cageHigh = middle + 0.39 * widthMm;
        var lowerCageRadius = pitch + (cageLow - middle) * sin / cos;
        var upperCageRadius = pitch + (cageHigh - middle) * sin / cos;
        var halfWall = 0.16 * radius;
        var cage = g.RevolveProfile(
        [
            lowerCageRadius - halfWall, cageLow, lowerCageRadius + halfWall, cageLow,
            upperCageRadius + halfWall, cageHigh, upperCageRadius - halfWall, cageHigh,
        ]);
        var pocket = Roller(length + 0.40, 0.10);
        var occurrences = new Occurrence[elementCount];
        for (int index = 0; index < elementCount; index++)
        {
            var angle = index * Math.Tau / elementCount;
            var position = new Position(pitch * Math.Cos(angle), pitch * Math.Sin(angle), middle, angle);
            occurrences[index] = new(roller, position);
            cage = g.Cut(cage, g.Reorient(pocket, 0, 0, 1, angle, position.X, position.Y, position.Z));
        }
        return new(new("Cone", inner), new("Cup", outer), new("RollingSet", occurrences), new("Cage", cage),
            "ISO 355:2019", "tapered_roller", length);

        // Compute the conical race generatrices from the corresponding sides of the tilted roller.
        double RaceRadius(double z, int side) => TaperRaceRadius(pitch, middle, radius, z, side);

        Shape Roller(double height, double clearance)
        {
            var delta = height / 2 * TaperSlope(pitch, radius);
            return g.Reorient(g.Frustum(radius - delta + clearance, radius + delta + clearance, height, -height / 2),
                0, 1, 0, RollerTilt);
        }
    }

    internal static double TaperRaceRadius(double pitch, double middle, double radius, double z, int side)
    {
        var (sin, cos) = Math.SinCos(RollerTilt);
        var raceRadius = radius + 0.035;
        var slope = TaperSlope(pitch, raceRadius);
        var axial = (z - middle + side * raceRadius * sin) / (cos - side * slope * sin);
        return pitch + axial * sin + side * (raceRadius + axial * slope) * cos;
    }

    private static Section BuildThrust(Geometry g, double boreDiameterMm, double outsideDiameterMm, double widthMm,
        double chamferMm, double elementDiameterMm, int elementCount, double housingWasherBoreMm,
        double shaftWasherOutsideMm)
    {
        var bore = boreDiameterMm / 2.0;
        var outside = outsideDiameterMm / 2.0;
        var housingBore = housingWasherBoreMm / 2;
        var shaftOutside = shaftWasherOutsideMm / 2;
        var radius = elementDiameterMm / 2;
        var pitch = (housingBore + shaftOutside) / 2;
        var middle = widthMm / 2;
        var lowerFace = middle - 0.71 * radius;
        var upperFace = middle + 0.71 * radius;
        var r = chamferMm;
        var groove = g.Torus(middle, pitch, 1.025 * radius);
        var shaft = g.Cut(g.RevolveProfile(
        [
            bore, upperFace, shaftOutside, upperFace, shaftOutside, widthMm - r,
            shaftOutside - r, widthMm, bore + r, widthMm, bore, widthMm - r,
        ]), groove);
        var housing = g.Cut(g.RevolveProfile(
        [
            housingBore + r, 0, outside - r, 0, outside, r, outside, lowerFace,
            housingBore, lowerFace, housingBore, r,
        ]), groove);

        var cage = BearingGeometry.Annulus(g, pitch - 1.24 * radius, pitch + 1.24 * radius,
            middle - 0.17 * radius, 0.34 * radius);
        for (int index = 0; index < elementCount; index++)
        {
            var angle = index * Math.Tau / elementCount;
            cage = g.Cut(cage, g.Cylinder(2.07 * radius, middle - radius, 2 * radius,
                pitch * Math.Cos(angle), pitch * Math.Sin(angle)));
        }

        var balls = BearingGeometry.RollingRow(new("Ball", g.Sphere(radius)), elementCount, pitch, middle);
        return new(new("ShaftWasher", shaft), new("HousingWasher", housing), balls, new("Cage", cage),
            "ISO 104:2015", "ball");
    }

    private static Section BuildNeedle(Geometry g, double boreDiameterMm, double outsideDiameterMm, double widthMm,
        double chamferMm, double elementDiameterMm, int elementCount, double innerRaceDiameterMm,
        double rollerLengthMm)
    {
        var bore = boreDiameterMm / 2.0;
        var outside = outsideDiameterMm / 2.0;
        var shaftRace = innerRaceDiameterMm / 2;
        var radius = elementDiameterMm / 2;
        var pitch = shaftRace + radius + 0.02;
        var outerRace = pitch + radius + 0.02;
        var flange = pitch - 0.52 * radius;
        var middle = widthMm / 2;
        var lipWidth = (widthMm - rollerLengthMm) / 2 - 1.1;
        var r = chamferMm;
        var inner = g.RevolveProfile(
        [
            bore + r, 0, shaftRace - r, 0, shaftRace, r, shaftRace, widthMm - r,
            shaftRace - r, widthMm, bore + r, widthMm, bore, widthMm - r, bore, r,
        ]);
        var outer = g.RevolveProfile(
        [
            flange, 0, outside - r, 0, outside, r, outside, widthMm - r, outside - r, widthMm,
            flange, widthMm, flange, widthMm - lipWidth,
            outerRace, widthMm - lipWidth, outerRace, lipWidth, flange, lipWidth,
        ]);
        var needle = new Part("Needle", g.Cylinder(elementDiameterMm, -rollerLengthMm / 2, rollerLengthMm));
        var rolling = BearingGeometry.RollingRow(needle, elementCount, pitch, middle);
        var cage = BearingGeometry.WindowCage(g, elementCount, pitch, middle,
            radius, rollerLengthMm / 2 + 0.56, 0.28);
        return new(new("InnerRing", inner), new("OuterRing", outer), rolling, cage,
            "ISO 1206:2023", "needle_roller", rollerLengthMm);
    }
}

internal static class RadialNeedleBearing
{
    internal static readonly double RacewayClearance = 0.025;

    internal static (Assembly Model, string RollingName, string CageName, string? RingName,
        double Middle, double LipWidth, double RaceRadius, double LipRadius) Build(
        Geometry geometry, string productName, string? ringKind, double boreDiameterMm, double outsideDiameterMm,
        double widthMm, double chamferMm, double elementDiameterMm, int elementCount, double needleLength)
    {
        var rollerRadius = elementDiameterMm / 2;
        var pitch = boreDiameterMm / 2 + rollerRadius;
        var middle = widthMm / 2;
        var outerRadius = outsideDiameterMm / 2.0;
        var raceRadius = pitch + rollerRadius + RacewayClearance;
        var lipRadius = pitch - 0.34 * rollerRadius;
        var lipWidth = ringKind == "drawn_cup" ? outerRadius - raceRadius : 0.075 * widthMm;
        var rolling = BearingGeometry.RollingRow(
            new("Needle", geometry.Cylinder(elementDiameterMm, -needleLength / 2, needleLength)),
            elementCount, pitch, middle);
        var cageHalf = ringKind is null ? middle : needleLength / 2 + 0.38;
        var cage = BearingGeometry.WindowCage(geometry, elementCount, pitch, middle, rollerRadius, cageHalf, 0.28);
        var ring = ringKind switch
        {
            "machined" => new Part("OuterRing", MachinedRing(geometry, outerRadius, raceRadius, lipRadius,
                widthMm, lipWidth, chamferMm)),
            "drawn_cup" => new Part("Cup", DrawnCup(geometry, outerRadius, raceRadius, lipRadius, widthMm, lipWidth)),
            _ => null,
        };
        Assembly model = ring is null
            ? new(productName, new(rolling), new(cage))
            : new(productName, new(ring), new(rolling), new(cage));
        return (model, rolling.Name, cage.Name, ring?.Name, middle, lipWidth, raceRadius, lipRadius);
    }

    private static Shape MachinedRing(Geometry geometry, double outside, double race, double lip,
        double width, double lipWidth, double chamfer) =>
        geometry.RevolveProfile(
        [
            lip, 0, outside - chamfer, 0, outside, chamfer, outside, width - chamfer,
            outside - chamfer, width, lip, width, lip, width - lipWidth,
            race, width - lipWidth, race, lipWidth, lip, lipWidth,
        ]);

    private static Shape DrawnCup(Geometry geometry, double outside, double race, double lip,
        double width, double wall)
    {
        // A continuous thin wall with equal thickness around the four circular bends.
        var bend = 1.4 * wall;
        var bendCenterRadius = outside - bend;
        var outerDiagonal = bend / Math.Sqrt(2);
        var innerDiagonal = (bend - wall) / Math.Sqrt(2);
        return geometry.RevolveMeridian(0,
        [
            SketchEdge.LineAt(lip, 0),
            SketchEdge.ArcAt(bendCenterRadius, 0, bendCenterRadius + outerDiagonal, bend - outerDiagonal),
            SketchEdge.LineAt(outside, bend),
            SketchEdge.ArcAt(outside, width - bend, bendCenterRadius + outerDiagonal, width - bend + outerDiagonal),
            SketchEdge.LineAt(bendCenterRadius, width),
            SketchEdge.LineAt(lip, width),
            SketchEdge.LineAt(lip, width - wall),
            SketchEdge.ArcAt(bendCenterRadius, width - wall, bendCenterRadius + innerDiagonal, width - bend + innerDiagonal),
            SketchEdge.LineAt(race, width - bend),
            SketchEdge.ArcAt(race, bend, bendCenterRadius + innerDiagonal, bend - innerDiagonal),
            SketchEdge.LineAt(bendCenterRadius, wall),
            SketchEdge.LineAt(lip, wall),
        ]);
    }
}

internal static class ThrustRollerBearing
{
    internal static (Assembly Model, Section Section) BuildFromSpec(Geometry g, BearingSpecs.Spec spec)
    {
        var row = spec.Dimensions;
        var section = row.FlatThrust is { } flat
            ? BuildFlat(g, boreDiameterMm: row.Bore, outsideDiameterMm: row.Outside, widthMm: row.Width,
                  chamferMm: row.Chamfer, elementDiameterMm: row.ElementDiameter, elementCount: row.ElementCount,
                  washerThicknessMm: flat.WasherThickness, housingBoreMm: flat.HousingBore,
                  shaftOutsideDiameterMm: flat.ShaftOutside, rollerTrackInsideMm: flat.RollerTrackInside,
                  rollerTrackOutsideMm: flat.RollerTrackOutside,
                  useUniversalWashers: flat.UniversalWasher is not null)
            : BuildSpherical(g, boreDiameterMm: row.Bore, outsideDiameterMm: row.Outside, widthMm: row.Width,
                  chamferMm: row.Chamfer, elementDiameterMm: row.ElementDiameter, elementCount: row.ElementCount,
                  housingShoulderMm: row.SphericalThrust!.HousingShoulder,
                  housingHeightMm: row.SphericalThrust!.HousingHeight,
                  shaftOutsideDiameterMm: row.SphericalThrust!.ShaftOutside,
                  shaftHeightMm: row.SphericalThrust!.ShaftHeight,
                  rollerLengthMm: row.SphericalThrust!.RollerLength);
        return (Assemble(spec.ProductName, section, elementCount: row.ElementCount), section);
    }

    internal static readonly double SphericalClearance = 0.065;
    internal static readonly double SphericalTilt = 56 * Math.PI / 180;
    internal sealed record Section(Shape Shaft, Shape Housing, Part Cage, Part Element, double Pitch, double Middle,
        double Length, double Tilt, double? RaceRadius = null, double? RaceCenterZ = null);

    private static Assembly Assemble(string productName, Section section, int elementCount)
    {
        var positions = Enumerable.Range(0, elementCount).Select(index =>
        {
            var angle = index * Math.Tau / elementCount;
            return new Occurrence(section.Element, Pose(section.Pitch, section.Middle, angle));
        }).ToArray();
        return new(productName,
            new(new Part("ShaftWasher", section.Shaft)), new(new Part("HousingWasher", section.Housing)),
            new(new Assembly("RollingSet", positions)), new(section.Cage));
    }

    private static Section BuildFlat(Geometry g, double boreDiameterMm, double outsideDiameterMm, double widthMm,
        double chamferMm, double elementDiameterMm, int elementCount, double washerThicknessMm,
        double housingBoreMm, double shaftOutsideDiameterMm, double rollerTrackInsideMm,
        double rollerTrackOutsideMm, bool useUniversalWashers)
    {
        var bore = boreDiameterMm / 2.0;
        var outside = outsideDiameterMm / 2.0;
        var plate = washerThicknessMm;
        var r = chamferMm;
        var pitch = (rollerTrackInsideMm + rollerTrackOutsideMm) / 4;
        var length = (rollerTrackOutsideMm - rollerTrackInsideMm) / 2;
        var gap = widthMm - 2 * plate;
        if (Math.Abs(gap - elementDiameterMm) > 1e-5)
            throw new InvalidOperationException($"Bearing catalog stack height: expected {elementDiameterMm}, calculated {gap}.");
        var mid = widthMm / 2;
        var shaft = FlatWasher(g, bore, shaftOutsideDiameterMm / 2, widthMm - plate, plate, r);
        var housing = FlatWasher(g, housingBoreMm / 2, outside, 0, plate, r);
        var needle = useUniversalWashers;
        var element = new Part(needle ? "ThrustNeedle" : "ThrustRoller",
            g.Reorient(g.Cylinder(elementDiameterMm, -length / 2, length), 0, 1, 0, Math.PI / 2));
        var cageThickness = (needle ? 0.43 : 0.52) * elementDiameterMm;
        var cage = BearingGeometry.Annulus(g, bore, outside, mid - cageThickness / 2, cageThickness);
        const double pocketClearance = 0.08;
        var radius = elementDiameterMm / 2;
        var window = g.Box(-length / 2 - pocketClearance, -radius - pocketClearance, -gap / 2,
            length + 2 * pocketClearance, elementDiameterMm + 2 * pocketClearance, gap);
        cage = CutWindows(g, cage, window, elementCount, pitch, mid);
        return new(shaft, housing, new("Cage", cage), element, pitch, mid, length, Math.PI / 2);
    }

    private static Shape FlatWasher(Geometry g, double bore, double outside, double z, double height, double chamfer)
    {
        if (chamfer == 0)
            return BearingGeometry.Annulus(g, bore, outside, z, height);
        var high = z + height;
        return g.RevolveProfile(
        [
            bore + chamfer, z, outside - chamfer, z, outside, z + chamfer, outside, high - chamfer,
            outside - chamfer, high, bore + chamfer, high, bore, high - chamfer, bore, z + chamfer,
        ]);
    }

    private static Section BuildSpherical(Geometry g, double boreDiameterMm, double outsideDiameterMm,
        double widthMm, double chamferMm, double elementDiameterMm, int elementCount, double housingShoulderMm,
        double housingHeightMm, double shaftOutsideDiameterMm, double shaftHeightMm, double rollerLengthMm)
    {
        var bore = boreDiameterMm / 2.0;
        var outside = outsideDiameterMm / 2.0;
        var shoulder = housingShoulderMm / 2.0;
        var shaftOutside = shaftOutsideDiameterMm / 2.0;
        var pitch = (shoulder + shaftOutside) / 2;
        var mid = 0.43 * widthMm;
        var centerZ = mid + pitch * Math.Tan(SphericalTilt);
        var distance = Math.Sqrt(pitch * pitch + (centerZ - mid) * (centerZ - mid));
        var radius = elementDiameterMm / 2;
        var crown = distance + radius;
        var race = crown + SphericalClearance;
        var length = rollerLengthMm;
        var r = chamferMm;

        var housing = g.RevolveProfile(
        [
            shoulder + r, 0, outside - r, 0, outside, r, outside, housingHeightMm - r / 2,
            outside - r / 2, housingHeightMm, shoulder, housingHeightMm, shoulder, r,
        ]);
        housing = g.Cut(housing, g.Sphere(race, centerZ));

        var low = widthMm - shaftHeightMm;
        var neck = bore + 0.17 * (shaftOutside - bore);
        var shaft = g.RevolveProfile(
        [
            bore + r, low, neck, low,
            shaftOutside, low + 0.43 * shaftHeightMm,
            shaftOutside, widthMm - r, shaftOutside - r, widthMm,
            bore + r, widthMm, bore, widthMm - r, bore, low + r,
        ]);
        // In a meridian, the two barrel contact arcs are reflections across its tilted roller axis.
        // Revolving the upper arc gives a toroidal relief in the shaft washer.
        shaft = g.Cut(shaft, g.Torus(2 * mid - centerZ, 2 * pitch, race));

        var element = new Part("BarrelThrustRoller", MakeBarrel(length, 0));
        var (sin, cos) = Math.SinCos(SphericalTilt);
        var cageHalf = length * cos / 2 + 1.10;
        var slope = sin / cos;
        var wall = 0.12 * radius;
        var lowRadius = pitch - cageHalf * slope;
        var highRadius = pitch + cageHalf * slope;
        var cage = g.RevolveProfile(
        [
            lowRadius - wall, mid - cageHalf, lowRadius + wall, mid - cageHalf,
            highRadius + wall, mid + cageHalf, highRadius - wall, mid + cageHalf,
        ]);
        cage = CutWindows(g, cage, MakeBarrel(length + 0.50, 0.16), elementCount, pitch, mid);
        return new(shaft, housing, new("Cage", cage), element, pitch, mid, length, SphericalTilt, race, centerZ);

        Shape MakeBarrel(double rollerLength, double clearance) =>
            g.Reorient(g.Barrel(radius + clearance,
                CrownRadius(crown, distance, rollerLength / 2) + clearance, rollerLength), 0, 1, 0, SphericalTilt);
    }

    private static Shape CutWindows(Geometry g, Shape cage, Shape tool, int count, double pitch, double z)
    {
        for (int i = 0; i < count; i++)
        {
            var pos = Pose(pitch, z, i * Math.Tau / count);
            cage = g.Cut(cage, g.Reorient(tool, 0, 0, 1, pos.RotationZ, pos.X, pos.Y, z));
        }
        return cage;
    }

    private static Position Pose(double radius, double z, double angle) =>
        new(radius * Math.Cos(angle), radius * Math.Sin(angle), z, angle);

    internal static double CrownRadius(double crown, double distance, double axial) =>
        Math.Sqrt(crown * crown - axial * axial) - distance;
}

internal static class BearingSpecs
{
    internal const string DeepGrooveBall = "deep_groove_ball";
    internal const string AngularContactBall = "angular_contact_ball";
    internal const string CylindricalRoller = "cylindrical_roller";
    internal const string TaperedRoller = "tapered_roller";
    internal const string ThrustBall = "thrust_ball";
    internal const string NeedleRoller = "needle_roller";
    internal const string NeedleRollerRna = "needle_roller_rna";
    internal const string NeedleRollerHk = "needle_roller_hk";
    internal const string NeedleRollerK = "needle_roller_k";
    internal const string SelfAligningBall = "self_aligning_ball";
    internal const string SphericalRoller = "spherical_roller";
    internal const string DoubleRowAngularContactBall = "double_row_angular_contact_ball";
    internal const string ThrustCylindricalRoller = "thrust_cylindrical_roller";
    internal const string ThrustNeedleRoller = "thrust_needle_roller";
    internal const string ThrustSphericalRoller = "thrust_spherical_roller";
    internal const string DoubleRowDeepGrooveBall = "double_row_deep_groove_ball";
    internal const string CylindricalRollerNn = "cylindrical_roller_nn";
    internal const string CylindricalRollerNnu = "cylindrical_roller_nnu";
    internal const string FlangedMiniatureBall = "flanged_miniature_ball";
    internal const string InstrumentPrecisionBall = "instrument_precision_ball";
    internal const string InstrumentPrecisionRoller = "instrument_precision_roller";
    internal const string MagnetoE = "magneto_e";
    internal const string MagnetoEn = "magneto_en";
    private const string NskEngineering = "https://www.nsk.com/engineering/";
    private const string IsoInstrument = "https://www.iso.org/standard/43723.html";
    private const string NskMagnetoTable = "https://www.nsk.com/content/dam/nsk/common/catalogs/ctrgPdf/bearings/e1103c_partc.pdf#page=26";
    private const string NtnPrecisionCatalog = "https://www.ntn-snr.com/sites/default/files/2023-04/2260E-all.pdf#page=139";
    private const string SkfAxkCatalog = "https://cdn.skfmediahub.skf.com/api/public/"
        + "09468794f5d8f85a/pdf_preview_medium/09468794f5d8f85a_pdf_preview_medium.pdf#page=912";
    private const string SkfThrustSpherical = "https://cdn.skfmediahub.skf.com/api/public/"
        + "0901d196807026e8/pdf_preview_medium/0901d196807026e8_pdf_preview_medium.pdf#page=127";
    private const string SkfRollingCatalog = "https://cdn.skfmediahub.skf.com/api/public/"
        + "0901d196802809de/pdf_preview_medium/0901d196802809de_pdf_preview_medium.pdf";
    private const string SkfSphericalRoller = "https://cdn.skfmediahub.skf.com/api/public/"
        + "0901d196807026e8/pdf_preview_medium/0901d196807026e8_pdf_preview_medium.pdf#page=164";
    private const string TimkenTapered = "https://cad.timken.com/item/tapered-roller-bearings-ts-tapered-single-/"
        + "tapered-roller-bearings-ts-tapered-single-metric/";
    private const string NskThrust = "https://www.nsk.com/engineering/";
    private const string SkfNeedle = "https://www.skf.com/binaries/pub12/Images/"
        + "0901d196803e7d9e-Catalogue---Needle-roller-bearings-06003-EN_tcm_12-271146.pdf#page=126";
    private const string ProductPages = "https://www.nsk.com/engineering/products/bearings/ball-bearings/"
        + "deep-groove-ball-bearings/single-row-deep-groove-ball-bearings/";

    internal sealed record SizeRow(string BasicDesignation, double Bore, int Outside, double Width, double Chamfer,
        int ElementCount, double ElementDiameter, string? Reference = null,
        double? ContactAngle = null, NuSection? Nu = null, TaperSection? Taper = null,
        ThrustSection? Thrust = null, NeedleSection? Needle = null, double? BarrelLength = null,
        FlatThrustSection? FlatThrust = null, SphericalThrustSection? SphericalThrust = null,
        DoubleCylinderSection? DoubleCylinder = null, OuterFlangeSection? OuterFlange = null,
        MagnetoSection? Magneto = null)
    {
        internal string Size => FormattableString.Invariant($"{Bore}x{Outside}x{Width}");
        internal string ProductReference => Reference ?? $"{ProductPages}{BasicDesignation}-apn.html";
    }

    internal sealed record NuSection(double InnerRaceDiameter, double OuterFlangeBore, double RollerLength);
    internal sealed record TaperSection(double ConeWidth, double CupWidth);
    internal sealed record ThrustSection(double HousingWasherBore, double ShaftWasherOutside);
    internal sealed record NeedleSection(double InnerRaceDiameter, double RollerLength);
    internal sealed record FlatThrustSection(double WasherThickness, double HousingBore, double ShaftOutside,
        double RollerTrackInside, double RollerTrackOutside, string? UniversalWasher = null);
    internal sealed record SphericalThrustSection(double HousingShoulder, double HousingHeight,
        double ShaftOutside, double ShaftHeight, double RollerLength);
    internal sealed record DoubleCylinderSection(double Fw, double Ew, bool InnerFlanges);
    internal sealed record OuterFlangeSection(double Diameter, double Width);
    internal sealed record MagnetoSection(double ReliefChamfer, int OutsideToleranceUm);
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

    // ISO 355 boundary and ring widths from Timken. Roller geometry is representative.
    private static readonly SizeRow[] TaperedSizes =
    [
        new("30204", 20, 47, 15.25, 1, 15, 4.8, TimkenTapered + "30204", Taper: new(14, 12)),
        new("30205", 25, 52, 16.25, 1, 17, 5.0, TimkenTapered + "30205", Taper: new(15, 13)),
        new("30206", 30, 62, 17.25, 1, 18, 5.5, TimkenTapered + "30206", Taper: new(16, 14)),
    ];

    // ISO 104 boundary dimensions and washer diameters from NSK. Balls are representative.
    private static readonly SizeRow[] ThrustSizes =
    [
        new("51104", 20, 35, 10, 0.3, 14, 4.5, NskThrust + "51104-tb-sd.html", Thrust: new(21, 35)),
        new("51105", 25, 42, 11, 0.6, 16, 5.0, NskThrust + "51105-tb-sd.html", Thrust: new(26, 42)),
        new("51106", 30, 47, 11, 0.6, 18, 5.0, NskThrust + "51106-tb-sd.html", Thrust: new(32, 47)),
    ];

    // ISO 1206, SKF NA 49 open bearings with machined rings and an inner ring.
    private static readonly SizeRow[] NeedleSizes =
    [
        new("NA 4904", 20, 37, 17, 0.3, 21, 3, SkfNeedle, Needle: new(25, 12)),
        new("NA 4905", 25, 42, 17, 0.3, 25, 3, SkfNeedle, Needle: new(30, 12)),
        new("NA 4906", 30, 47, 17, 0.3, 29, 3, SkfNeedle, Needle: new(35, 12)),
    ];

    // RNA uses Fw rather than a ring bore. The three SKF RNA 49 envelopes and reference rollers.
    private static readonly SizeRow[] RnaSizes =
    [
        RadialNeedle("RNA 4903", 22, 30, 13, 0.3, 24, 2.5, 9.2, SkfRna),
        RadialNeedle("RNA 4904", 25, 37, 17, 0.3, 25, 3, 12, SkfRna),
        RadialNeedle("RNA 4905", 30, 42, 17, 0.3, 29, 3, 12, SkfRna),
    ];

    private static readonly SizeRow[] HkSizes =
    [
        RadialNeedle("HK 2012", 20, 26, 12, 0, 24, 2.25, 9.2, SkfHk),
        RadialNeedle("HK 2512", 25, 32, 12, 0, 26, 2.7, 9.2, SkfHk),
        RadialNeedle("HK 3012", 30, 37, 12, 0, 30, 2.7, 9.2, SkfHk),
    ];

    private static readonly SizeRow[] KSizes =
    [
        RadialNeedle("K 20X24X13", 20, 24, 13, 0, 26, 2, 10, SkfK),
        RadialNeedle("K 25X30X17", 25, 30, 17, 0, 26, 2.5, 14, SkfK),
        RadialNeedle("K 30X35X17", 30, 35, 17, 0, 30, 2.5, 14, SkfK),
    ];

    private const string SkfRna = "https://cdn.skfmediahub.skf.com/api/public/0901d196807026e8/pdf_preview_medium/0901d196807026e8_pdf_preview_medium.pdf#page=224";
    private const string SkfHk = "https://cdn.skfmediahub.skf.com/api/public/0901d196807026e8/pdf_preview_medium/0901d196807026e8_pdf_preview_medium.pdf#page=209";
    private const string SkfK = "https://www.skf.com/binaries/pub12/Images/0901d196803e7d9e-Catalogue---Needle-roller-bearings-06003-EN_tcm_12-271146.pdf#page=68";

    private static SizeRow RadialNeedle(string designation, double fw, int outside, double width, double chamfer,
        int count, double diameter, double length, string reference) =>
        new(designation, fw, outside, width, chamfer, count, diameter, reference, Needle: new(fw, length));

    // SKF ISO 15 catalogue dimensions. The element count and diameter are per-row reference geometry.
    private static readonly SizeRow[] SelfAligningBallSizes =
    [
        new("1204 ETN9", 20, 47, 14, 1, 19, 4.5, SkfRollingCatalog + "#page=453"),
        new("1205 ETN9", 25, 52, 15, 1, 20, 4.8, SkfRollingCatalog + "#page=454"),
        new("1206 ETN9", 30, 62, 16, 1, 21, 5.3, SkfRollingCatalog + "#page=454"),
    ];

    private static readonly SizeRow[] SphericalRollerSizes =
    [
        new("22205 E", 25, 52, 18, 1, 17, 5.3, SkfSphericalRoller, BarrelLength: 6.3),
        new("22206 E", 30, 62, 20, 1, 18, 6.2, SkfSphericalRoller, BarrelLength: 7.2),
        new("22207 E", 35, 72, 23, 1.1, 18, 7.3, SkfSphericalRoller, BarrelLength: 8.2),
    ];

    private static readonly SizeRow[] DoubleAngularSizes =
    [
        new("3204 A", 20, 47, 20.6, 1, 15, 5.8, SkfRollingCatalog + "#page=426", ContactAngle: 30),
        new("3205 A", 25, 52, 20.6, 1, 16, 6.2, SkfRollingCatalog + "#page=426", ContactAngle: 30),
        new("3206 A", 30, 62, 23.8, 1, 17, 7.1, SkfRollingCatalog + "#page=426", ContactAngle: 30),
    ];

    // 811 catalogue envelope, washer faces and K-series roller height. Track layout is a reference.
    private static readonly SizeRow[] ThrustCylindricalSizes =
    [
        new("81104 TN", 20, 35, 10, 0.3, 14, 4.5, SkfRollingCatalog + "#page=890",
            FlatThrust: new(2.75, 21, 34, 22.5, 32.5)),
        new("81105 TN", 25, 42, 11, 0.6, 16, 5, SkfRollingCatalog + "#page=890",
            FlatThrust: new(3, 26, 41, 27.5, 39.5)),
        new("81106 TN", 30, 47, 11, 0.6, 19, 5, SkfRollingCatalog + "#page=890",
            FlatThrust: new(3, 31, 46, 32.5, 44.5)),
    ];

    // The complete AXK + 2 x AS option is 1 + 2 + 1 mm. Ea/Eb guide the modelled needle track.
    private static readonly SizeRow[] ThrustNeedleSizes =
    [
        new("AXK 2035", 20, 35, 4, 0, 28, 2, SkfAxkCatalog, FlatThrust: new(1, 20, 35, 22, 34, "AS 2035")),
        new("AXK 2542", 25, 42, 4, 0, 34, 2, SkfAxkCatalog, FlatThrust: new(1, 25, 42, 29, 41, "AS 2542")),
        new("AXK 3047", 30, 47, 4, 0, 40, 2, SkfAxkCatalog, FlatThrust: new(1, 30, 47, 34, 46, "AS 3047")),
    ];

    // SKF boundary table; the E-design washer profile and barrel details are representative.
    private static readonly SizeRow[] ThrustSphericalSizes =
    [
        new("29412 E", 60, 130, 42, 1.5, 20, 11, SkfThrustSpherical,
            SphericalThrust: new(85.5, 21, 112, 27, 17)),
        new("29413 E", 65, 140, 45, 2, 21, 11.7, SkfThrustSpherical,
            SphericalThrust: new(91.5, 22, 120, 29.5, 18.2)),
        new("29414 E", 70, 150, 48, 2, 22, 12.5, SkfThrustSpherical,
            SphericalThrust: new(99, 23.8, 129, 31, 19.4)),
    ];

    // SKF catalogue boundary dimensions. Ball rows use reference geometry.
    private static readonly SizeRow[] DoubleDeepGrooveSizes =
    [
        new("4204 ATN9", 20, 47, 18, 1, 15, 5.8, SkfRollingCatalog + "#page=336"),
        new("4205 ATN9", 25, 52, 18, 1, 16, 6.2, SkfRollingCatalog + "#page=336"),
        new("4206 ATN9", 30, 62, 20, 1, 17, 7.0, SkfRollingCatalog + "#page=336"),
    ];

    // The paired cylindrical-bore NTN 49 variants share the published boundary and Fw/Ew envelopes.
    private static readonly SizeRow[] NnSizes = DoubleCylinderSizes(innerFlanges: true);
    private static readonly SizeRow[] NnuSizes = DoubleCylinderSizes(innerFlanges: false);

    private static SizeRow[] DoubleCylinderSizes(bool innerFlanges)
    {
        var prefix = innerFlanges ? "NN" : "NNU";
        return
        [
            Size("4920", 100, 140, 113, 129, 36),
            Size("4921", 105, 145, 118, 134, 40),
            Size("4922", 110, 150, 123, 139, 40),
        ];

        SizeRow Size(string series, int bore, int outside, double fw, double ew, int count) =>
            new(prefix + series, bore, outside, 40, 1.1, count, (ew - fw) / 2 - 0.08, NtnPrecisionCatalog,
                DoubleCylinder: new(fw, ew, innerFlanges));
    }

    // NSK open metric models with the GB/T 7218-series cylindrical-body and flange dimensions.
    private static readonly SizeRow[] FlangedMiniatureSizes =
    [
        new("F682X", 2.5, 6, 1.8, 0.08, 8, 0.8, NskEngineering + "f682x-esm-md-wf.html", OuterFlange: new(7.1, 0.5)),
        new("F684", 4, 9, 2.5, 0.1, 7, 1.588, NskEngineering + "f684-esm-md-wf.html", OuterFlange: new(10.3, 0.6)),
        new("F685", 5, 11, 3, 0.15, 8, 1.588, NskEngineering + "f685-esm-md-wf.html", OuterFlange: new(12.5, 0.8)),
    ];

    // ISO 1224-1 Table 1, open metric non-flanged ball bearings. The labels include the Toolbox size key.
    private static readonly SizeRow[] InstrumentBallSizes =
    [
        new("ISO1224-170602", 0.6, 2, 0.8, 0.05, 8, 0.42, IsoInstrument),
        new("ISO1224-182506", 2.5, 6, 1.8, 0.08, 10, 1.05, IsoInstrument),
        new("ISO1224-180409", 4, 9, 2.5, 0.1, 10, 1.50, IsoInstrument),
    ];

    // Toolbox ISO Instrument Roller size rows. ISO 1224-1 ball-bearing compliance is not implied.
    private static readonly SizeRow[] InstrumentRollerSizes =
    [
        InstrumentRollerSize("170602", 0.6, 2, 0.8, 0.05, 8, 0.35, 0.64),
        InstrumentRollerSize("182506", 2.5, 6, 1.8, 0.08, 10, 0.87, 1.44),
        InstrumentRollerSize("180409", 4, 9, 2.5, 0.1, 12, 1.25, 2.0),
    ];

    private static SizeRow InstrumentRollerSize(string key, double bore, int outside, double width,
        double chamfer, int count, double diameter, double length)
    {
        var pitch = (bore + outside) / 4;
        var radius = diameter / 2;
        return new("TB-IR-" + key, bore, outside, width, chamfer, count, diameter,
            Nu: new(2 * (pitch - 1.012 * radius), 2 * (pitch + 0.40 * radius), length));
    }

    private static readonly SizeRow[] MagnetoESizes = MagnetoSizes("E");
    private static readonly SizeRow[] MagnetoEnSizes = MagnetoSizes("EN");

    private static SizeRow[] MagnetoSizes(string series) =>
    [
        new(series + "4", 4, 16, 5, 0.15, 10, 2.70, NskMagnetoTable, Magneto: new(0.10, 8)),
        new(series + "8", 8, 24, 7, 0.30, 12, 3.55, NskMagnetoTable, Magneto: new(0.15, 9)),
        new(series + "10", 10, 28, 8, 0.30, 12, 4.00, NskMagnetoTable, Magneto: new(0.15, 9)),
    ];

    private static readonly Family[] Families =
    [
        new(DeepGrooveBall, "深沟球轴承", "DeepGrooveBallBearing", "NSK", DeepGrooveSizes, Closures),
        new(AngularContactBall, "单列角接触球轴承", "AngularContactBallBearing", "SKF", AngularSizes, [Open]),
        new(CylindricalRoller, "NU 型圆柱滚子轴承", "NuCylindricalRollerBearing", "SKF", NuSizes, [Open]),
        new(TaperedRoller, "单列圆锥滚子轴承", "TaperedRollerBearing", "Timken", TaperedSizes, [Open]),
        new(ThrustBall, "单向推力球轴承", "ThrustBallBearing", "NSK", ThrustSizes, [Open]),
        new(NeedleRoller, "带内圈单列滚针轴承", "NeedleRollerBearing", "SKF", NeedleSizes, [Open]),
        new(NeedleRollerRna, "RNA 无内圈滚针轴承", "RnaNeedleRollerBearing", "SKF", RnaSizes, [Open]),
        new(NeedleRollerHk, "HK 冲压外圈滚针轴承", "HkNeedleRollerBearing", "SKF", HkSizes, [Open]),
        new(NeedleRollerK, "K 向心滚针与保持架组件", "KNeedleRollerAndCage", "SKF", KSizes, [Open]),
        new(SelfAligningBall, "调心球轴承", "SelfAligningBallBearing", "SKF", SelfAligningBallSizes, [Open]),
        new(SphericalRoller, "调心滚子轴承", "SphericalRollerBearing", "SKF", SphericalRollerSizes, [Open]),
        new(DoubleRowAngularContactBall, "双列角接触球轴承", "DoubleRowAngularContactBallBearing", "SKF", DoubleAngularSizes, [Open]),
        new(ThrustCylindricalRoller, "推力圆柱滚子轴承", "CylindricalRollerThrustBearing", "SKF", ThrustCylindricalSizes, [Open]),
        new(ThrustNeedleRoller, "推力滚针轴承（双 AS 垫圈）", "NeedleRollerThrustBearing", "SKF", ThrustNeedleSizes, [Open]),
        new(ThrustSphericalRoller, "推力调心滚子轴承", "SphericalRollerThrustBearing", "SKF", ThrustSphericalSizes, [Open]),
        new(DoubleRowDeepGrooveBall, "双列向心球轴承", "DoubleRowDeepGrooveBallBearing", "SKF", DoubleDeepGrooveSizes, [Open]),
        new(CylindricalRollerNn, "NN 型双列圆柱滚子轴承", "NnDoubleRowCylindricalRollerBearing", "NTN", NnSizes, [Open]),
        new(CylindricalRollerNnu, "NNU 型双列圆柱滚子轴承", "NnuDoubleRowCylindricalRollerBearing", "NTN", NnuSizes, [Open]),
        new(FlangedMiniatureBall, "凸缘外圈微型向心球轴承", "FlangedMiniatureBallBearing", "NSK", FlangedMiniatureSizes, [Open]),
        new(InstrumentPrecisionBall, "公制仪表精密球轴承", "InstrumentPrecisionBallBearing", "ISO 1224-1", InstrumentBallSizes, [Open]),
        new(InstrumentPrecisionRoller, "仪表精密圆柱滚子轴承", "InstrumentPrecisionRollerBearing", "SOLIDWORKS Toolbox · ISO", InstrumentRollerSizes, [Open]),
        new(MagnetoE, "Magneto E 可分离球轴承", "MagnetoBallBearing", "NSK", MagnetoESizes, [Open]),
        new(MagnetoEn, "Magneto EN 可分离球轴承", "MagnetoBallBearing", "NSK", MagnetoEnSizes, [Open]),
    ];

    internal static string[] Types() => Families.Select(family => family.Type).ToArray();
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

internal static class BearingGeometry
{
    internal static Shape Annulus(Geometry geometry, double inner, double outer, double z, double width) =>
        geometry.Cut(geometry.Cylinder(2 * outer, z, width), geometry.Cylinder(2 * inner, z - 1, width + 2));

    internal static Assembly RollingRow(Part element, int count, double pitch, double middle) =>
        new("RollingSet", Enumerable.Range(0, count)
            .Select(index => new Occurrence(element, Around(pitch, middle, index * Math.Tau / count)))
            .ToArray());

    internal static Part WindowCage(Geometry geometry, int count, double pitch, double middle,
        double elementRadius, double cageHalf, double rimWidth)
    {
        var inner = pitch - 0.19 * elementRadius;
        var outer = pitch + 0.19 * elementRadius;
        var bottom = middle - cageHalf;
        var cage = Annulus(geometry, inner, outer, bottom, rimWidth);
        for (int index = 0; index < count; index++)
        {
            var center = Around(pitch, bottom + rimWidth / 2, (index + 0.5) * Math.Tau / count);
            var bridge = geometry.Cylinder(0.24 * elementRadius, center.Z, 2 * cageHalf - rimWidth, center.X, center.Y);
            cage = geometry.Fuse(cage, bridge);
        }
        cage = geometry.Fuse(cage, Annulus(geometry, inner, outer, middle + cageHalf - rimWidth, rimWidth));
        return new("Cage", cage);
    }

    private static Position Around(double pitch, double z, double angle) =>
        new(pitch * Math.Cos(angle), pitch * Math.Sin(angle), z);
}
