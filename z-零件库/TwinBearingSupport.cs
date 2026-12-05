namespace Compago;

internal static class TwinBearingSupport
{
    private const double LowerSeatZ = 12;
    private const double RingWidth = 16;
    private const double PitchRadius = 20;
    private const double ClearanceBore = 38;

    internal static Assembly Build(Geometry g, double shaftDiameterMm, double bearingSpacingMm)
    {
        if (!(shaftDiameterMm >= 18 && shaftDiameterMm <= 26))
            throw new ArgumentOutOfRangeException(nameof(shaftDiameterMm), "Shaft diameter must be 18–26 mm.");
        if (!(bearingSpacingMm >= 32 && bearingSpacingMm <= 140))
            throw new ArgumentOutOfRangeException(nameof(bearingSpacingMm), "Bearing spacing must be 32–140 mm.");

        // All locations are measured along the shaft's +Z axis in millimetres.
        double spacing = bearingSpacingMm;
        double lowerSeatTop = LowerSeatZ + RingWidth;
        double upperSeat = LowerSeatZ + spacing;
        double shaftShoulder = upperSeat + RingWidth;
        double housingTop = shaftShoulder + 4;
        double shaftOrigin = -8 - 0.4 * (shaftDiameterMm - 20);
        double journalLength = shaftShoulder - shaftOrigin;

        var basePlate = new Part("BasePlate", DrillMountingPattern(g,
            g.Cut(g.Box(-50, -45, -10, 100, 90, 10), g.Cylinder(ClearanceBore, -11, 12)), -11, 12));

        var housing = g.Fuse(g.Box(-40, -40, 0, 80, 80, 8), g.Cylinder(66, 8, housingTop - 8));
        housing = g.Cut(housing, g.Cylinder(ClearanceBore, -1, housingTop + 2));
        housing = g.Cut(housing, g.Cylinder(52.04, -1, lowerSeatTop + 1));
        housing = g.Cut(housing, g.Cylinder(52.04, upperSeat, housingTop - upperSeat + 1));
        var housingPart = new Part("FlangedHousing", DrillMountingPattern(g, housing, -1, 10));

        var outerRing = new Part("OuterRing", MakeRing(g, 52, 44));
        var innerRing = new Part("InnerRing", MakeRing(g, 36, shaftDiameterMm + 0.02));
        var shaft = new Part("SteppedShaft", g.Fuse(
            g.Cylinder(shaftDiameterMm, 0, journalLength),
            g.Cylinder(30, journalLength, 15)));
        var ball = new Part("Ball", g.Sphere(2.6));

        var stator = new Assembly("HousingModule",
            new(housingPart), new(outerRing, new(Z: LowerSeatZ)), new(outerRing, new(Z: upperSeat)));
        var rotor = new Assembly("RotorModule", new(innerRing), new(innerRing, new(Z: spacing)),
            new(shaft, new(Z: shaftOrigin - LowerSeatZ)));
        var rollingSet = new Assembly("RollingSet",
            new(BallRow("LowerBearingBalls", ball)),
            new(BallRow("UpperBearingBalls", ball), new(Z: spacing)));
        return new("BearingPedestal", new(basePlate), new(stator),
            new(rotor, new(Z: LowerSeatZ)), new(rollingSet, new(Z: LowerSeatZ + RingWidth / 2)));
    }

    private static Shape DrillMountingPattern(Geometry g, Shape stock, double z, double depth)
    {
        foreach (double x in new[] { -28.0, 28.0 })
            foreach (double y in new[] { -28.0, 28.0 })
                stock = g.Cut(stock, g.Cylinder(7, z, depth, x, y));

        return stock;
    }

    private static Shape MakeRing(Geometry g, double outside, double bore)
    {
        var ring = g.Cut(g.Cylinder(outside, 0, RingWidth), g.Cylinder(bore, -1, RingWidth + 2));
        return g.Cut(ring, g.Torus(RingWidth / 2, PitchRadius, 2.62));
    }

    private static Assembly BallRow(string name, Part ball)
    {
        var balls = new Occurrence[8];
        for (int i = 0; i < balls.Length; ++i)
        {
            double angle = i * Math.Tau / balls.Length;
            balls[i] = new(ball, new(PitchRadius * Math.Cos(angle), PitchRadius * Math.Sin(angle)));
        }
        return new(name, balls);
    }
}
