namespace Compago;

internal sealed class OcctGeometry : Geometry
{
    private readonly List<Shape> shapes = [];
    internal override Shape FinishRims(Shape stock, double distance, bool round) =>
        Own(Native.FinishRims(stock, distance, round ? 1 : 0));

    internal override unsafe Shape SweepHalfDisk(ReadOnlySpan<double> xz, double radius)
    {
        fixed (double* path = xz)
            return Own(Native.SweepHalfDisk(path, xz.Length, radius));
    }

    internal override unsafe Shape Prism(ReadOnlySpan<double> xyz, double dx, double dy, double dz)
    {
        fixed (double* points = xyz)
            return Own(Native.PolygonPrism(points, xyz.Length, dx, dy, dz));
    }

    internal override unsafe Shape SectionPrism(ReadOnlySpan<double> edges, ReadOnlySpan<int> loopEnds, double length)
    {
        fixed (double* points = edges)
        fixed (int* ends = loopEnds)
            return Own(Native.SectionPrism(points, ends, loopEnds.Length, length));
    }

    internal override Shape Reorient(Shape shape, double ax, double ay, double az, double angle,
        double x, double y, double z) =>
        Own(Native.Reorient(shape, ax, ay, az, angle, x, y, z));

    internal override Shape Box(double x, double y, double z, double dx, double dy, double dz) =>
        Own(Native.Box(x, y, z, dx, dy, dz));
    internal override Shape Cylinder(double diameter, double z, double height, double x, double y) =>
        Own(Native.Cylinder(x, y, z, diameter, height));
    internal override Shape Sphere(double radius, double z) => Own(Native.Sphere(radius, z));
    internal override Shape Barrel(double middleRadius, double endRadius, double length) =>
        Own(Native.Barrel(middleRadius, endRadius, length));
    internal override unsafe Shape RevolveProfile(ReadOnlySpan<double> section)
    {
        fixed (double* points = section)
            return Own(Native.RevolveProfile(points, section.Length));
    }
    internal override Shape RevolveMeridian(double axisOffset, ReadOnlySpan<SketchEdge> contour)
    {
        var segments = new double[5 * contour.Length];
        for (int i = 0; i < contour.Length; i++)
        {
            var edge = contour[i];
            int start = 5 * i;
            segments[start] = axisOffset + edge.X;
            segments[start + 1] = edge.Y;
            if (edge.Through is { } through)
            {
                segments[start + 2] = 1;
                segments[start + 3] = axisOffset + through.X;
                segments[start + 4] = through.Y;
            }
        }

        return RevolveMeridian(segments);
    }

    private unsafe Shape RevolveMeridian(ReadOnlySpan<double> segments)
    {
        fixed (double* points = segments)
            return Own(Native.RevolveMeridian(points, segments.Length / 5));
    }

    internal override Shape RingPlate(SketchEdge[][] loops, double thickness)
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
                data.AddRange([point.Through.HasValue ? 2 : 1, point.X, point.Y,
                    point.Through?.X ?? 0, point.Through?.Y ?? 0, next.X, next.Y]);
            }
        }
        return RingPlate(data.ToArray(), thickness);
    }

    private unsafe Shape RingPlate(double[] data, double height)
    {
        fixed (double* edges = data) return Own(Native.RingPlate(edges, data.Length, height));
    }

    internal override Shape RoundWireHelix(double radius, double wireRadius, double pitch, double turns) =>
        Own(Native.RoundWireHelix(radius, wireRadius, pitch, turns));

    internal override unsafe Shape TwistPrism(ReadOnlySpan<double> edges, double pathRadius, double length, double signedLead)
    {
        fixed (double* profile = edges)
            return Own(Native.TwistPrism(profile, edges.Length / 5, pathRadius, length, signedLead));
    }

    internal override Shape HelicalRing(double innerRadius, double outerRadius, double thickness, double rise, double gapRadians) =>
        Own(Native.HelicalRing(innerRadius, outerRadius, thickness, rise, gapRadians));
    internal override Shape HexPrism(double acrossFlats, double height, double z) => Own(Native.HexPrism(acrossFlats, height, z));
    internal override Shape Frustum(double bottomRadius, double topRadius, double height, double z) =>
        Own(Native.Frustum(bottomRadius, topRadius, height, z));
    internal override Shape Intersect(Shape first, Shape second) => Own(Native.Intersect(first, second));
    internal override Shape Torus(double z, double major, double minor) => Own(Native.Torus(z, major, minor));
    internal override Shape Cut(Shape stock, Shape tool) => Own(Native.Cut(stock, tool));
    internal override Shape Fuse(Shape first, Shape second) => Own(Native.Fuse(first, second));
    internal override Shape UnifyFaces(Shape shape) => Own(Native.UnifyFaces(shape));

    private Shape Own(nint handle)
    {
        var shape = new OcctShape(handle);
        shapes.Add(shape);
        return shape;
    }

    public override void Dispose()
    {
        foreach (Shape shape in shapes)
            shape.Dispose();
        shapes.Clear();
    }
}
