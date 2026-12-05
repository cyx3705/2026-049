using static Compago.FastenerScrew;

namespace Compago;

internal static class FastenerScrewStep
{
    internal static object WriteVerifiedStep(ScrewSpecs.Spec spec, string path)
    {
        using var geometry = new OcctGeometry();
        using var document = new StepDocument();
        var row = spec.Dimensions;
        var screw = BuildFromSpec(geometry, spec);
        Native.Check(Native.DefinePart(document, spec.ProductName, screw));
        Native.Check(Native.Write(document, path));

        using var readback = new StepTree(path);
        var nodes = readback.ReadNodes();
        if (nodes is not [{ IsAssembly: false } product] || product.Path != spec.ProductName)
            throw new InvalidOperationException("The screw STEP product identity did not survive export.");
        using var shape = readback.ShapeAt(product.Index);
        var (volume, bottom, top) = shape.Measure();
        var diameter = shape.DiameterAt(-spec.ShankLength / 2);
        var length = spec.IncludesHead ? top - bottom : -bottom;
        Match(length, (double)spec.Length, "nominal length");
        Match(diameter, row.Diameter, "shank diameter");
        Match(top, row.Height, "head height");

        double? headDiameter = null;
        double? headFlats = null;
        if (row.HeadDiameter > 0)
        {
            Native.Check(Native.WidthY(shape, out var width));
            Match(width, row.HeadDiameter, "head outside diameter");
            headDiameter = Round(width);
        }
        if (row.SocketDepth > 0)
            VerifySocket(shape, row);
        else
        {
            Native.Check(Native.FlatsY(shape, out var flats));
            Match(flats, row.Flats, "head width across flats");
            headFlats = Round(flats);
        }

        return new
        {
            head = row.Head.Id, head_name = row.Head.Title, standard = row.Head.Standard,
            dimensions_reference = row.Head.Reference, size = row.Size, designation = spec.Designation,
            diameter_mm = row.Diameter, pitch_mm = row.Pitch, nominal_length_mm = spec.Length,
            length_includes_head = spec.IncludesHead, head_height_mm = row.Height,
            head_outside_diameter_mm = headDiameter, head_across_flats_mm = headFlats,
            hex_socket_across_flats_mm = row.SocketDepth > 0 ? (double?)row.Flats : null,
            hex_socket_depth_mm = row.SocketDepth > 0 ? (double?)row.SocketDepth : null,
            flange_bearing_diameter_mm = row.BearingDiameter > 0 ? (double?)row.BearingDiameter : null,
            thread_length_mm = spec.ThreadLength is { } threadLength ? (double?)Round(threadLength) : null,
            thread_representation = "nominal-major-diameter-envelope",
            readback = new
            {
                diameter_mm = Round(diameter), nominal_length_mm = Round(length), overall_length_mm = Round(top - bottom),
                head_height_mm = Round(top), head_outside_diameter_mm = headDiameter, head_across_flats_mm = headFlats,
                hex_socket_verified = row.SocketDepth > 0, volume_mm3 = Round(volume), solid_count = 1,
            },
        };
    }

    private static void VerifySocket(Shape shape, ScrewSpecs.Row row)
    {
        const double probe = 0.005;
        var floor = row.Height - row.SocketDepth;
        var y = row.Flats / 2;
        if (Native.Check(Native.Contains(shape, 0, 0, floor - probe)) != 1
            || Native.Check(Native.Contains(shape, 0, 0, floor + probe)) != 0
            || Native.Check(Native.Contains(shape, 0, y - probe, floor + probe)) != 0
            || Native.Check(Native.Contains(shape, 0, y + probe, floor + probe)) != 1)
            throw new InvalidOperationException("The STEP hex socket width or depth did not survive export.");
    }

    private static double Round(double value) => Math.Round(value, 6);

    private static void Match(double actual, double expected, string label)
    {
        if (Math.Abs(actual - expected) > 1e-5)
            throw new InvalidOperationException($"STEP {label}: expected {expected}, read {actual}.");
    }
}
