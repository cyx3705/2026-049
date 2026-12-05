namespace Compago;

public readonly record struct BearingParameters(double ShaftDiameterMm, double BearingSpacingMm);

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

    internal static void WriteStep(Assembly root, string path) => StepWriter.Write(root, path);

    public void Dispose()
    {
        disposed = true;
        geometry.Dispose();
    }
}

public static class BearingPedestal
{
    public static BearingModel Build(BearingParameters parameters)
    {
        var geometry = new OcctGeometry();
        try
        {
            return new(geometry, TwinBearingSupport.Build(geometry, parameters.ShaftDiameterMm, parameters.BearingSpacingMm));
        }
        catch
        {
            geometry.Dispose();
            throw;
        }
    }
}
