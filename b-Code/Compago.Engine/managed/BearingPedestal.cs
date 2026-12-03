namespace Compago;

internal readonly record struct Position(double X = 0, double Y = 0, double Z = 0, double RotationZ = 0)
{
    public static Position operator +(Position parent, Position local)
    {
        var (sin, cos) = Math.SinCos(parent.RotationZ);
        return new(parent.X + local.X * cos - local.Y * sin,
            parent.Y + local.X * sin + local.Y * cos, parent.Z + local.Z, parent.RotationZ + local.RotationZ);
    }
}

internal abstract class Definition(string name)
{
    internal string Name { get; } = name;
}

internal sealed class Part(string name, Shape shape) : Definition(name)
{
    internal Shape Shape { get; } = shape;
}

internal sealed class Assembly(string name, params Occurrence[] components) : Definition(name)
{
    internal IReadOnlyList<Occurrence> Components { get; } = components;
}

internal readonly record struct Occurrence(Definition Definition, Position Local = default);

public readonly record struct BearingParameters(double ShaftDiameterMm, double BearingSpacingMm)
{
    internal void Validate()
    {
        if (!(ShaftDiameterMm >= 18 && ShaftDiameterMm <= 26))
            throw new ArgumentOutOfRangeException(nameof(ShaftDiameterMm), "Shaft diameter must be 18–26 mm.");
        if (!(BearingSpacingMm >= 32 && BearingSpacingMm <= 140))
            throw new ArgumentOutOfRangeException(nameof(BearingSpacingMm), "Bearing spacing must be 32–140 mm.");
    }
}

internal sealed class Geometry : IDisposable
{
    private readonly List<Shape> shapes = [];
    internal Shape FinishRims(Shape stock, double distance, bool round = false) =>
        Own(Native.FinishRims(stock, distance, round ? 1 : 0));

    internal unsafe Shape SweepHalfDisk(ReadOnlySpan<double> xz, double radius)
    {
        fixed (double* path = xz)
            return Own(Native.SweepHalfDisk(path, xz.Length, radius));
    }

    internal unsafe Shape Prism(ReadOnlySpan<double> xyz, double dx, double dy, double dz)
    {
        fixed (double* points = xyz)
            return Own(Native.PolygonPrism(points, xyz.Length, dx, dy, dz));
    }

    internal Shape Reorient(Shape shape, double ax, double ay, double az, double angle,
        double x = 0, double y = 0, double z = 0) =>
        Own(Native.Reorient(shape, ax, ay, az, angle, x, y, z));

    internal Shape Box(double x, double y, double z, double dx, double dy, double dz) =>
        Own(Native.Box(x, y, z, dx, dy, dz));
    internal Shape Cylinder(double diameter, double z, double height, double x = 0, double y = 0) =>
        Own(Native.Cylinder(x, y, z, diameter, height));
    internal Shape Sphere(double radius, double z = 0) => Own(Native.Sphere(radius, z));
    internal Shape Barrel(double middleRadius, double endRadius, double length) =>
        Own(Native.Barrel(middleRadius, endRadius, length));
    internal unsafe Shape RevolveProfile(ReadOnlySpan<double> section)
    {
        fixed (double* points = section)
            return Own(Native.RevolveProfile(points, section.Length));
    }
    internal unsafe Shape RevolveMeridian(ReadOnlySpan<double> segments)
    {
        fixed (double* points = segments)
            return Own(Native.RevolveMeridian(points, segments.Length / 5));
    }

    internal Shape RingPlate(double[][][] loops, double thickness)
    {
        var data = new List<double>();
        for (int i=0; i<loops.Length; ++i)
        {
            var loop = loops[i];
            data.Add(i == 0 ? loop.Length : -loop.Length);
            for (int j=0; j<loop.Length; ++j)
            {
                var point = loop[j];
                var next = loop[(j+1) % loop.Length];
                data.AddRange([point.Length == 2 ? 1 : 2, point[0], point[1],
                    point.Length == 4 ? point[2] : 0, point.Length == 4 ? point[3] : 0, next[0], next[1]]);
            }
        }
        return RingPlate(data.ToArray(), thickness);
    }

    internal unsafe Shape RingPlate(double[] data, double height)
    {
        fixed (double* edges = data) return Own(Native.RingPlate(edges, data.Length, height));
    }

    internal Shape RoundWireHelix(double radius, double wireRadius, double pitch, double turns) =>
        Own(Native.RoundWireHelix(radius, wireRadius, pitch, turns));

    internal Shape HelicalRing(double innerRadius, double outerRadius, double thickness, double rise, double gapRadians) =>
        Own(Native.HelicalRing(innerRadius, outerRadius, thickness, rise, gapRadians));
    internal Shape HexPrism(double acrossFlats, double height, double z = 0) => Own(Native.HexPrism(acrossFlats, height, z));
    internal Shape Frustum(double bottomRadius, double topRadius, double height, double z = 0) =>
        Own(Native.Frustum(bottomRadius, topRadius, height, z));
    internal Shape Intersect(Shape first, Shape second) => Own(Native.Intersect(first, second));
    internal Shape Torus(double z, double major, double minor) => Own(Native.Torus(z, major, minor));
    internal Shape Cut(Shape stock, Shape tool) => Own(Native.Cut(stock, tool));
    internal Shape Fuse(Shape first, Shape second) => Own(Native.Fuse(first, second));
    internal Shape UnifyFaces(Shape shape) => Own(Native.UnifyFaces(shape));

    private Shape Own(nint handle)
    {
        var shape = new Shape(handle);
        shapes.Add(shape);
        return shape;
    }

    public void Dispose()
    {
        foreach (Shape shape in shapes)
            shape.Dispose();
        shapes.Clear();
    }
}

public sealed class BearingModel : IDisposable
{
    private readonly Geometry geometry;
    private bool disposed;
    internal Assembly Root { get; }

    internal BearingModel(Geometry geometry, Assembly root)
    {
        this.geometry = geometry;
        Root = root;
    }

    public void WriteStep(string path)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        WriteStep(Root, path);
    }

    internal static void WriteStep(Assembly root, string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        using var doc = new StepDocument();
        var definitions = new Dictionary<Definition, int>();
        WriteDefinition(root);
        Native.Check(Native.Write(doc, path));

        int WriteDefinition(Definition definition)
        {
            if (definitions.TryGetValue(definition, out int prior))
                return prior;

            int id = Native.Check(definition is Part part
                ? Native.DefinePart(doc, part.Name, part.Shape)
                : Native.DefineAssembly(doc, definition.Name, 0));
            definitions.Add(definition, id);
            if (definition is Assembly assembly)
            {
                foreach (var instance in assembly.Components)
                {
                    var position = instance.Local;
                    Native.Check(Native.Insert(doc, id, WriteDefinition(instance.Definition),
                        position.X, position.Y, position.Z, position.RotationZ));
                }
            }
            return id;
        }
    }

    public void Dispose()
    {
        disposed = true;
        geometry.Dispose();
    }
}

public static class BearingPedestal
{
    private const double LowerSeatZ = 12;
    private const double RingWidth = 16;
    private const double PitchRadius = 20;
    private const double ClearanceBore = 38;

    public static BearingModel Build(BearingParameters parameters)
    {
        parameters.Validate();
        var g = new Geometry();
        try
        {
            // All locations are measured along the shaft's +Z axis in millimetres.
            double spacing = parameters.BearingSpacingMm;
            double lowerSeatTop = LowerSeatZ + RingWidth;
            double upperSeat = LowerSeatZ + spacing;
            double shaftShoulder = upperSeat + RingWidth;
            double housingTop = shaftShoulder + 4;
            double shaftOrigin = -8 - 0.4 * (parameters.ShaftDiameterMm - 20);
            double journalLength = shaftShoulder - shaftOrigin;

            var basePlate = new Part("BasePlate", DrillMountingPattern(g,
                g.Cut(g.Box(-50, -45, -10, 100, 90, 10), g.Cylinder(ClearanceBore, -11, 12)), -11, 12));

            var housing = g.Fuse(g.Box(-40, -40, 0, 80, 80, 8), g.Cylinder(66, 8, housingTop - 8));
            housing = g.Cut(housing, g.Cylinder(ClearanceBore, -1, housingTop + 2));
            housing = g.Cut(housing, g.Cylinder(52.04, -1, lowerSeatTop + 1));
            housing = g.Cut(housing, g.Cylinder(52.04, upperSeat, housingTop - upperSeat + 1));
            var housingPart = new Part("FlangedHousing", DrillMountingPattern(g, housing, -1, 10));

            var outerRing = new Part("OuterRing", MakeRing(g, 52, 44));
            var innerRing = new Part("InnerRing", MakeRing(g, 36, parameters.ShaftDiameterMm + 0.02));
            var shaft = new Part("SteppedShaft", g.Fuse(
                g.Cylinder(parameters.ShaftDiameterMm, 0, journalLength),
                g.Cylinder(30, journalLength, 15)));
            var ball = new Part("Ball", g.Sphere(2.6));

            var stator = new Assembly("HousingModule",
                new(housingPart), new(outerRing, new(Z: LowerSeatZ)), new(outerRing, new(Z: upperSeat)));
            var rotor = new Assembly("RotorModule", new(innerRing), new(innerRing, new(Z: spacing)),
                new(shaft, new(Z: shaftOrigin - LowerSeatZ)));
            var rollingSet = new Assembly("RollingSet",
                new(BallRow("LowerBearingBalls", ball)),
                new(BallRow("UpperBearingBalls", ball), new(Z: spacing)));
            return new(g, new("BearingPedestal", new(basePlate), new(stator),
                new(rotor, new(Z: LowerSeatZ)), new(rollingSet, new(Z: LowerSeatZ + RingWidth / 2))));
        }
        catch
        {
            g.Dispose();
            throw;
        }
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
