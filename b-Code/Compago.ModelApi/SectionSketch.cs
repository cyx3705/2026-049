namespace Compago;

internal sealed class SectionSketch
{
    private readonly List<double> edges = [];
    private readonly List<int> loopEnds = [];
    private (double X, double Y) first;
    private (double X, double Y) current;

    internal SectionSketch BeginLoop(double x, double y)
    {
        first = current = (x, y);
        return this;
    }

    internal SectionSketch LineTo(double x, double y)
    {
        edges.AddRange([current.X, current.Y, 0, 0, 0]);
        current = (x, y);
        return this;
    }

    internal SectionSketch ArcTo(double throughX, double throughY, double x, double y)
    {
        edges.AddRange([current.X, current.Y, 1, throughX, throughY]);
        current = (x, y);
        return this;
    }

    internal SectionSketch SpiralTo(double x, double y)
    {
        edges.AddRange([current.X, current.Y, 2, 0, 0]);
        current = (x, y);
        return this;
    }

    internal void CloseLoop()
    {
        if (current != first)
            LineTo(first.X, first.Y);
        loopEnds.Add(edges.Count / 5);
    }

    internal Shape Extrude(Geometry geometry, double length) =>
        geometry.SectionPrism(edges.ToArray(), loopEnds.ToArray(), length);

    internal Shape TwistExtrude(Geometry geometry, double pathRadius, double length, double signedLead)
    {
        if (loopEnds.Count != 1)
            throw new InvalidOperationException("Twist extrusion requires one closed outer loop.");
        return geometry.TwistPrism(edges.ToArray(), pathRadius, length, signedLead);
    }
}
