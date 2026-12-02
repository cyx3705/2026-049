namespace Compago;

internal static class SealModel
{
    internal static unsafe object WriteVerifiedStep(SealSpecs.Row row, string path)
    {
        var contour = SealSpecs.Meridian(row);
        var segments = new double[5 * contour.Length];
        for (int i = 0; i < contour.Length; i++)
        {
            var p = contour[i];
            int k = 5 * i;
            segments[k] = row.GrooveRadius + p[0];
            segments[k + 1] = p[1];
            if (p.Length == 4)
            {
                segments[k + 2] = 1;
                segments[k + 3] = row.GrooveRadius + p[2];
                segments[k + 4] = p[3];
            }
        }

        nint handle;
        fixed (double* points = segments) handle = Native.RevolveMeridian(points, contour.Length);
        using var solid = new Shape(handle);
        using var doc = new StepDocument();
        Native.Check(Native.DefinePart(doc, row.Name, solid));
        Native.Check(Native.Write(doc, path));
        using var tree = new StepTree(path);
        var node = tree.ReadNodes().Single();
        if (node.IsAssembly || node.Path != row.Name) throw new InvalidDataException("密封圈实体名称或层级不符。");
        using var shape = tree.ShapeAt(node.Index);
        var (volume, lo, hi) = shape.Measure();
        var designVolume = solid.Measure().Volume;
        if (!(volume > 0) || Math.Abs(volume-designVolume) > Math.Max(.001, designVolume * 1e-6))
            throw new InvalidDataException("密封圈 STEP 体积不符。");
        Native.Check(Native.BoundsXY(shape, out double width, out double depth));
        Native.Check(Native.MinimumBore(shape, lo, hi, out double bore));
        var dimensions = row.Dimensions;
        var (measured, expected) = row.Type switch
        {
            "FA" or "FB" or "FC" or "Y_rod" => (bore, dimensions["lip"]),
            "Y_piston" => (width, dimensions["lip"]),
            _ => (width, dimensions["outer"])
        };
        if (Math.Abs(measured - expected) > .003)
            throw new InvalidDataException($"密封接触直径回读 {measured:G8}，目录值 {expected:G8}。");
        if ((row.Type is "FA" or "FB") && Math.Abs(width-dimensions["land"]) > .003)
            throw new InvalidDataException("防尘圈安装外圆尺寸不符。");
        if ((row.Type is "Y_rod" or "Y_piston" or "G" or "S") && Math.Abs(hi-lo-dimensions["h"]) > .003)
            throw new InvalidDataException("密封圈自由高度与尺寸表不符。");
        var height = contour.Max(p => p[1]);
        if (Math.Abs(lo) > .001 || Math.Abs(hi-height) > .001 || Math.Abs(width-depth) > .002)
            throw new InvalidDataException("密封圈 STEP 轴向端面或旋转外径不符。");

        // Probe both sides of every design edge on the imported solid. This also tests lips and recesses.
        for (int i = 0; i < contour.Length; i++)
        {
            var a = contour[i];
            var b = contour[(i + 1) % contour.Length];
            var r = row.GrooveRadius + (a.Length == 4 ? a[2] : (a[0]+b[0])/2);
            var z = a.Length == 4 ? a[3] : (a[1]+b[1])/2;
            var dr = b[0]-a[0];
            var dz = b[1]-a[1];
            var span = Math.Sqrt(dr*dr+dz*dz);
            var offset = Math.Min(.006,span/20)/span;
            var plus = Native.Check(Native.Contains(shape,r+dz*offset,0,z-dr*offset));
            var minus = Native.Check(Native.Contains(shape,r-dz*offset,0,z+dr*offset));
            if (plus == minus) throw new InvalidDataException($"密封截面第 {i+1} 段未通过 STEP 内外探测。");
        }
        return new { type=row.Type, size=row.Size, standard=row.Standard, dimensions=row.Dimensions,
            solid_count=1, axial_height_mm=hi-lo, outside_diameter_mm=width, minimum_bore_mm=bore, volume_mm3=volume,
            meridian_edges_verified=contour.Length };
    }
}
