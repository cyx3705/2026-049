namespace Compago;

internal static class Screw
{
    internal static Shape Build(Geometry geometry, ScrewSpecs.Spec spec)
    {
        var row = spec.Dimensions;
        var radius = row.Diameter / 2;
        var endChamfer = row.Pitch / 4;
        var shaft = geometry.Cylinder(row.Diameter, -spec.ShankLength + endChamfer, spec.ShankLength - endChamfer);
        var tip = geometry.Frustum(radius - endChamfer, radius, endChamfer, -spec.ShankLength);
        var screw = geometry.Fuse(geometry.Fuse(shaft, tip), MakeHead(geometry, row));
        if (row.SocketDepth > 0)
        {
            var socket = geometry.HexPrism(row.Flats, row.SocketDepth + 1, row.Height - row.SocketDepth);
            screw = geometry.Cut(screw, socket);
        }
        return screw;
    }

    internal static object WriteVerifiedStep(ScrewSpecs.Spec spec, string path)
    {
        using var geometry = new Geometry();
        using var document = new StepDocument();
        var row = spec.Dimensions;
        var screw = Build(geometry, spec);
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

    private static Shape MakeHead(Geometry geometry, ScrewSpecs.Row row)
    {
        var height = row.Height;
        var outerRadius = row.HeadDiameter / 2;
        switch (row.Head.Id)
        {
            case "cap":
                var bevel = Math.Min(row.Pitch / 2, (row.HeadDiameter - row.Flats * 2 / Math.Sqrt(3)) / 4);
                return geometry.Fuse(geometry.Cylinder(row.HeadDiameter, 0, height - bevel),
                    geometry.Frustum(outerRadius, outerRadius - bevel, bevel, height - bevel));
            case "countersunk":
                // The 90-degree cone meets the measured head diameter below a short cylindrical rim.
                var shankRadius = row.Diameter / 2;
                var coneHeight = outerRadius - shankRadius;
                return geometry.Fuse(geometry.Frustum(shankRadius, outerRadius, coneHeight),
                    geometry.Cylinder(row.HeadDiameter, coneHeight, height - coneHeight));
            case "round":
                var landRadius = row.CrownLandDiameter / 2;
                var center = (height * height + landRadius * landRadius - outerRadius * outerRadius) / (2 * height);
                var sphereRadius = Math.Sqrt(center * center + outerRadius * outerRadius);
                return geometry.Intersect(geometry.Sphere(sphereRadius, center),
                    geometry.Cylinder(row.HeadDiameter, 0, height));
        }

        var hex = geometry.HexPrism(row.Flats, height);
        var topRadius = row.Flats / 2;
        hex = geometry.Intersect(hex, geometry.Frustum(topRadius + Math.Sqrt(3) * height, topRadius, height));
        if (row.FlangeRim == 0)
            return hex;

        var bearingRadius = row.BearingDiameter / 2;
        var chamfer = Math.Min(row.FlangeRim / 3, outerRadius - bearingRadius);
        var rim = geometry.Fuse(geometry.Frustum(bearingRadius, outerRadius, chamfer),
            geometry.Cylinder(row.HeadDiameter, chamfer, row.FlangeRim - chamfer));
        var shoulder = geometry.Frustum(outerRadius, topRadius, (outerRadius - topRadius) / Math.Sqrt(3), row.FlangeRim);
        return geometry.Fuse(hex, geometry.Fuse(rim, shoulder));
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
