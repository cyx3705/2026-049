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
