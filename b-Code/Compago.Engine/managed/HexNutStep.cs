namespace Compago;

internal static class HexNutStep
{
    private const double Tolerance = 1e-5;
    private const string MetalBody = "MetalBody";
    private const string NylonInsert = "NylonInsert";

    internal static object WriteVerifiedStep(HexNutSpecs.Spec spec, string path)
    {
        using var geometry = new OcctGeometry();
        var height = (double)spec.Thickness;
        var acrossFlats = (double)spec.AcrossFlats;
        var nominal = (double)spec.Diameter;
        var (metal, insert) = HexNut.Build<Shape>(geometry,
            acrossFlatsMm: acrossFlats,
            thicknessMm: height,
            holeDiameterMm: nominal,
            chamferEnds: spec.HasExternalChamfer,
            flangeOutsideDiameterMm: (double?)spec.Flange?.OutsideDiameter,
            flangeBearingDiameterMm: (double?)spec.Flange?.BearingDiameter,
            flangeRimThicknessMm: (double?)spec.Flange?.RimThickness,
            nylonMetalHeightMm: (double?)spec.MetalHeight);
        var name = spec.ProductName;
        Definition model = insert is null ? new Part(name, metal) : new Assembly(name,
            new(new Part(MetalBody, metal)), new(new Part(NylonInsert, insert.Solid), new(Z: insert.Z)));
        StepWriter.Write(model, path);

        using var readback = new StepTree(path);
        var nodes = readback.ReadNodes();
        var product = nodes[0];
        if (product.Path != name || product.IsAssembly != (insert is not null) || nodes.Count != (insert is null ? 1 : 3))
            throw new InvalidOperationException("The STEP product identity did not survive export.");
        var body = insert is null ? product : nodes.Single(node => node.Path == $"{name}/{MetalBody}");
        using var shape = readback.ShapeAt(body.Index);
        var (volume, minZ, maxZ) = shape.Measure();
        var bore = shape.DiameterAt((double)(spec.MetalHeight ?? spec.Thickness) / 2);
        Native.Check(Native.FlatsY(shape, out var flats));
        var actualHeight = maxZ - minZ;
        Match(actualHeight, height, "nut height");
        Match(bore, nominal, "nominal bore");
        Match(flats, acrossFlats, "width across flats");
        var conicalFaces = Native.Check(Native.ConicalFaces(shape));
        if (spec.HasExternalChamfer != (conicalFaces > 0))
            throw new InvalidOperationException("The STEP external chamfer differs from the selected nut specification.");

        double? flangeDiameter = null;
        if (spec.Flange is { } flangeSpec)
        {
            Native.Check(Native.WidthY(shape, out var width));
            Match(width, (double)flangeSpec.OutsideDiameter, "flange outside diameter");
            flangeDiameter = Round(width);
        }

        object? insertReadback = null;
        if (insert is not null)
        {
            var ringNode = nodes.Single(node => node.Path == $"{name}/{NylonInsert}");
            using var ring = readback.ShapeAt(ringNode.Index);
            var (ringVolume, ringMin, ringMax) = ring.Measure();
            var ringHeight = ringMax - ringMin;
            Native.Check(Native.WidthY(ring, out var ringOutside));
            Match(ringOutside, insert.Diameter, "nylon insert outside diameter");
            Match(ring.DiameterAt(ringHeight / 2), nominal, "nylon insert bore envelope");
            Match(ringHeight, insert.Height, "nylon insert height");
            Match(ringNode.World.Z + ringMin, insert.Z, "nylon insert seat height");
            Match(ringNode.World.Z + ringMax, maxZ, "nylon insert top");
            Match(shape.DiameterAt(insert.Z + insert.Height / 2), ringOutside, "metal seat bore");
            volume += ringVolume;
            insertReadback = new { height_mm = Round(ringHeight), outside_diameter_mm = Round(ringOutside),
                seat_z_mm = Round(ringNode.World.Z + ringMin), volume_mm3 = Round(ringVolume) };
        }

        return new
        {
            standard = spec.Standard, dimensions_reference = spec.DimensionsReference,
            type = spec.Type, size = spec.Size, product_grade = spec.Grade,
            thread = spec.Thread, thread_series = spec.Type == "micro" ? "miniature" : spec.Fine ? "fine" : "coarse",
            diameter_mm = spec.Diameter, pitch_mm = spec.Pitch, thickness_mm = spec.Thickness,
            across_flats_mm = spec.AcrossFlats, external_chamfer = spec.HasExternalChamfer,
            flange_outside_diameter_mm = spec.Flange?.OutsideDiameter,
            flange_bearing_diameter_mm = spec.Flange?.BearingDiameter,
            flange_rim_thickness_mm = spec.Flange?.RimThickness,
            metal_thread_height_mm = spec.MetalHeight,
            thread_representation = "nominal-major-diameter-envelope",
            readback = new
            {
                thickness_mm = Round(actualHeight), across_flats_mm = Round(flats),
                bore_envelope_mm = Round(bore), volume_mm3 = Round(volume), solid_count = insert is null ? 1 : 2,
                external_chamfer_faces = conicalFaces,
                flange_outside_diameter_mm = flangeDiameter, nylon_insert = insertReadback,
            },
        };
    }

    private static double Round(double value) => Math.Round(value, 6);

    private static void Match(double actual, double expected, string dimension)
    {
        if (Math.Abs(actual - expected) > Tolerance)
            throw new InvalidOperationException($"STEP {dimension}: expected {expected}, read {actual}.");
    }
}
