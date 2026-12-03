namespace Compago;

internal static class HexNut
{
    private const string MetalBody = "MetalBody";
    private const string NylonInsert = "NylonInsert";
    private const double Tolerance = 1e-5;

    internal static object WriteVerifiedStep(HexNutSpecs.Spec spec, string path)
    {
        using var geometry = new Geometry();
        var height = (double)spec.Thickness;
        var acrossFlats = (double)spec.AcrossFlats;
        var nominal = (double)spec.Diameter;
        using var document = new StepDocument();
        var name = spec.ProductName;
        var insert = spec.MetalHeight is { } metalHeight
            ? WriteNylonAssembly(geometry, document, spec, (double)metalHeight)
            : null;
        if (insert is null)
        {
            var nut = BuildMetalBody(geometry, spec);
            Native.Check(Native.DefinePart(document, name, nut));
        }
        Native.Check(Native.Write(document, path));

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

    internal static Shape BuildMetalBody(Geometry geometry, HexNutSpecs.Spec spec)
    {
        var flats = (double)spec.AcrossFlats;
        var height = (double)spec.Thickness;
        var stock = spec.Flange is { } flange
            ? FlangedStock(geometry, flats, height, flange)
            : HexStock(geometry, flats, height, spec.HasExternalChamfer, spec.HasExternalChamfer);
        return DrillEnvelope(geometry, stock, (double)spec.Diameter, height);
    }

    private static Shape HexStock(Geometry geometry, double flats, double height, bool bottom, bool top)
    {
        var stock = geometry.HexPrism(flats, height);
        var radius = flats / 2;
        // The 30-degree external chamfer trims the hex corners at an end face.
        var expanded = radius + Math.Sqrt(3) * height;
        if (bottom)
            stock = geometry.Intersect(stock, geometry.Frustum(radius, expanded, height));
        if (top)
            stock = geometry.Intersect(stock, geometry.Frustum(expanded, radius, height));
        return stock;
    }

    private static Shape FlangedStock(Geometry geometry, double flats, double height, HexNutSpecs.FlangeDimensions flange)
    {
        var hex = HexStock(geometry, flats, height, bottom: false, top: true);
        var rimRadius = (double)flange.OutsideDiameter / 2;
        var bearingRadius = (double)flange.BearingDiameter / 2;
        var rimZ = (double)flange.RimThickness;
        var bottomCut = Math.Min(rimZ / 3, rimRadius - bearingRadius);
        var lower = geometry.Frustum(bearingRadius, rimRadius, bottomCut);
        var rim = geometry.Cylinder((double)flange.OutsideDiameter, bottomCut, rimZ - bottomCut);
        var upper = geometry.Frustum(rimRadius, flats / 2, (rimRadius - flats / 2) / Math.Sqrt(3), rimZ);
        return geometry.Fuse(hex, geometry.Fuse(geometry.Fuse(lower, rim), upper));
    }

    private sealed record InsertDimensions(double Z, double Height, double Diameter);

    private static InsertDimensions WriteNylonAssembly(Geometry geometry, StepDocument doc, HexNutSpecs.Spec spec, double hexHeight)
    {
        var height = (double)spec.Thickness;
        var flats = (double)spec.AcrossFlats;
        var bore = (double)spec.Diameter;
        var collarHeight = height - hexHeight;
        // The published envelope sets total and threaded heights; the collar and seat are an assembly representation.
        var collarDiameter = flats * 0.94;
        var insert = new InsertDimensions(hexHeight + collarHeight * 0.35, collarHeight * 0.65,
            bore + (collarDiameter - bore) * 0.55);
        var hex = HexStock(geometry, flats, hexHeight, bottom: true, top: true);
        var collar = geometry.Frustum(flats / 2, collarDiameter / 2, collarHeight, hexHeight);
        var metal = DrillEnvelope(geometry, geometry.Fuse(hex, collar), bore, height);
        metal = geometry.Cut(metal, geometry.Cylinder(insert.Diameter, insert.Z, insert.Height + 1));
        var ring = DrillEnvelope(geometry, geometry.Cylinder(insert.Diameter, 0, insert.Height), bore, insert.Height);
        var product = Native.Check(Native.DefineAssembly(doc, spec.ProductName, 0));
        var metalId = Native.Check(Native.DefinePart(doc, MetalBody, metal));
        var insertId = Native.Check(Native.DefinePart(doc, NylonInsert, ring));
        Native.Check(Native.Insert(doc, product, metalId, 0, 0, 0));
        Native.Check(Native.Insert(doc, product, insertId, 0, 0, insert.Z));
        return insert;
    }

    private static Shape DrillEnvelope(Geometry geometry, Shape stock, double diameter, double height) =>
        geometry.Cut(stock, geometry.Cylinder(diameter, -1, height + 2));

    private static double Round(double value) => Math.Round(value, 6);

    private static void Match(double actual, double expected, string dimension)
    {
        if (Math.Abs(actual - expected) > Tolerance)
            throw new InvalidOperationException($"STEP {dimension}: expected {expected}, read {actual}.");
    }
}
