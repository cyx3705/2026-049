namespace Compago.ModelApi;

// Lengths are in millimeters. Primitives stand on the XY plane and extend along +Z.
// The implementation owns the solids and keeps them available for the duration of the build.
public interface IGeometry<TSolid>
{
    TSolid HexPrism(double acrossFlats, double height);
    TSolid Cylinder(double diameter, double z, double height);
    TSolid Frustum(double bottomRadius, double topRadius, double height, double z = 0);
    TSolid Cut(TSolid stock, TSolid tool);
    TSolid Intersect(TSolid first, TSolid second);
    TSolid Fuse(TSolid first, TSolid second);
}
