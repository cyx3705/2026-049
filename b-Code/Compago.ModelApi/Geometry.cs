using Compago.ModelApi;

namespace Compago;

internal readonly record struct SketchEdge(double X, double Y, (double X, double Y)? Through)
{
    internal static SketchEdge LineAt(double x, double y) => new(x, y, null);
    internal static SketchEdge ArcAt(double x, double y, double throughX, double throughY) =>
        new(x, y, (throughX, throughY));
}

internal abstract class Shape : IDisposable
{
    public abstract void Dispose();
}

internal abstract class Geometry : IDisposable, IGeometry<Shape>
{
    internal abstract Shape FinishRims(Shape stock, double distance, bool round = false);
    internal abstract Shape SweepHalfDisk(ReadOnlySpan<double> xz, double radius);
    internal abstract Shape Prism(ReadOnlySpan<double> xyz, double dx, double dy, double dz);
    internal abstract Shape SectionPrism(ReadOnlySpan<double> edges, ReadOnlySpan<int> loopEnds, double length);
    internal abstract Shape Reorient(Shape shape, double ax, double ay, double az, double angle,
        double x = 0, double y = 0, double z = 0);
    internal abstract Shape Box(double x, double y, double z, double dx, double dy, double dz);
    internal abstract Shape Cylinder(double diameter, double z, double height, double x = 0, double y = 0);
    internal abstract Shape Sphere(double radius, double z = 0);
    internal abstract Shape Barrel(double middleRadius, double endRadius, double length);
    internal abstract Shape RevolveProfile(ReadOnlySpan<double> section);
    internal abstract Shape RevolveMeridian(double axisOffset, ReadOnlySpan<SketchEdge> contour);
    internal abstract Shape RingPlate(SketchEdge[][] loops, double thickness);
    internal abstract Shape RoundWireHelix(double radius, double wireRadius, double pitch, double turns);
    internal abstract Shape TwistPrism(ReadOnlySpan<double> edges, double pathRadius, double length, double signedLead);
    internal abstract Shape HelicalRing(double innerRadius, double outerRadius, double thickness, double rise, double gapRadians);
    internal abstract Shape HexPrism(double acrossFlats, double height, double z = 0);
    internal abstract Shape Frustum(double bottomRadius, double topRadius, double height, double z = 0);
    internal abstract Shape Intersect(Shape first, Shape second);
    internal abstract Shape Torus(double z, double major, double minor);
    internal abstract Shape Cut(Shape stock, Shape tool);
    internal abstract Shape Fuse(Shape first, Shape second);
    internal abstract Shape UnifyFaces(Shape shape);

    Shape IGeometry<Shape>.HexPrism(double acrossFlats, double height) => HexPrism(acrossFlats, height);
    Shape IGeometry<Shape>.Cylinder(double diameter, double z, double height) => Cylinder(diameter, z, height);
    Shape IGeometry<Shape>.Frustum(double bottomRadius, double topRadius, double height, double z) =>
        Frustum(bottomRadius, topRadius, height, z);
    Shape IGeometry<Shape>.Cut(Shape stock, Shape tool) => Cut(stock, tool);
    Shape IGeometry<Shape>.Intersect(Shape first, Shape second) => Intersect(first, second);
    Shape IGeometry<Shape>.Fuse(Shape first, Shape second) => Fuse(first, second);

    public abstract void Dispose();
}
