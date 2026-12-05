using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Compago;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "compago_revolve_meridian")]
    internal static unsafe partial nint RevolveMeridian(double* segments, int count);

    [LibraryImport(Library, EntryPoint = "compago_minimum_bore")]
    internal static partial int MinimumBore(ShapeHandle shape, double zMin, double zMax, out double diameter);

    [LibraryImport(Library, EntryPoint = "compago_washer_tooth_count")]
    internal static partial int WasherToothCount(ShapeHandle shape, out int count);

    [LibraryImport(Library, EntryPoint = "compago_ring_volume")]
    internal static partial int RingVolume(ShapeHandle shape, out double volume);

    [LibraryImport(Library, EntryPoint = "compago_ring_plate")]
    internal static unsafe partial nint RingPlate(double* data, int length, double height);

    [LibraryImport(Library, EntryPoint = "compago_round_wire_helix")]
    internal static partial nint RoundWireHelix(double radius, double wireRadius, double pitch, double turns);

    [LibraryImport(Library, EntryPoint = "compago_twist_prism")]
    internal static unsafe partial nint TwistPrism(double* edges, int edgeCount, double pathRadius, double length, double signedLead);

    [LibraryImport(Library, EntryPoint = "compago_line_distances")]
    internal static unsafe partial int LineDistances(ShapeHandle shape, double x, double y, double z,
        double dx, double dy, double dz, double low, double high, double* distances, int capacity);

    private const string Library = "compago_occt";
    [LibraryImport(Library, EntryPoint = "compago_bounds_xy")]
    internal static partial int BoundsXY(ShapeHandle shape, out double x, out double y);
    [LibraryImport(Library, EntryPoint = "compago_finish_rims")]
    internal static partial nint FinishRims(ShapeHandle shape, double distance, int round);

    [LibraryImport(Library, EntryPoint = "compago_sweep_half_disk")]
    internal static unsafe partial nint SweepHalfDisk(double* xz, int count, double radius);

    [LibraryImport(Library, EntryPoint = "compago_polygon_prism")]
    internal static unsafe partial nint PolygonPrism(double* xyz, int count, double dx, double dy, double dz);

    [LibraryImport(Library, EntryPoint = "compago_section_prism")]
    internal static unsafe partial nint SectionPrism(double* edges, int* loopEnds, int loopCount, double length);

    [LibraryImport(Library, EntryPoint = "compago_section_chord")]
    internal static partial int SectionChord(ShapeHandle shape, double x, double y, double z, int alongX,
        double limit, out double width);

    [LibraryImport(Library, EntryPoint = "compago_reorient")]
    internal static partial nint Reorient(ShapeHandle shape, double ax, double ay, double az, double angle,
        double x, double y, double z);

    internal static int Check(int result) => result >= 0 ? result : throw Error();
    internal static nint Check(nint result) => result != 0 ? result : throw Error();
    private static InvalidOperationException Error() =>
        new(Marshal.PtrToStringUTF8(ErrorText()) ?? "OCCT operation failed");

    [LibraryImport(Library, EntryPoint = "compago_error")]
    private static partial nint ErrorText();

    [LibraryImport(Library, EntryPoint = "compago_shape_free")]
    internal static partial void FreeShape(nint shape);

    [LibraryImport(Library, EntryPoint = "compago_box")]
    internal static partial nint Box(double x, double y, double z, double dx, double dy, double dz);

    [LibraryImport(Library, EntryPoint = "compago_cylinder")]
    internal static partial nint Cylinder(double x, double y, double z, double diameter, double height);

    [LibraryImport(Library, EntryPoint = "compago_sphere")]
    internal static partial nint Sphere(double radius, double z);

    [LibraryImport(Library, EntryPoint = "compago_barrel")]
    internal static partial nint Barrel(double middleRadius, double endRadius, double length);

    [LibraryImport(Library, EntryPoint = "compago_revolve_profile")]
    internal static unsafe partial nint RevolveProfile(double* section, int length);

    [LibraryImport(Library, EntryPoint = "compago_helical_ring")]
    internal static partial nint HelicalRing(double innerRadius, double outerRadius, double thickness,
        double rise, double gapRadians);

    [LibraryImport(Library, EntryPoint = "compago_hex_prism")]
    internal static partial nint HexPrism(double acrossFlats, double height, double z);

    [LibraryImport(Library, EntryPoint = "compago_frustum")]
    internal static partial nint Frustum(double bottomRadius, double topRadius, double height, double z);

    [LibraryImport(Library, EntryPoint = "compago_intersect")]
    internal static partial nint Intersect(ShapeHandle first, ShapeHandle second);

    [LibraryImport(Library, EntryPoint = "compago_width_y")]
    internal static partial int WidthY(ShapeHandle shape, out double width);

    [LibraryImport(Library, EntryPoint = "compago_contains")]
    internal static partial int Contains(ShapeHandle shape, double x, double y, double z);

    [LibraryImport(Library, EntryPoint = "compago_flats_y")]
    internal static partial int FlatsY(ShapeHandle shape, out double width);

    [LibraryImport(Library, EntryPoint = "compago_conical_faces")]
    internal static partial int ConicalFaces(ShapeHandle shape);

    [LibraryImport(Library, EntryPoint = "compago_torus")]
    internal static partial nint Torus(double z, double major, double minor);

    [LibraryImport(Library, EntryPoint = "compago_cut")]
    internal static partial nint Cut(ShapeHandle stock, ShapeHandle tool);

    [LibraryImport(Library, EntryPoint = "compago_fuse")]
    internal static partial nint Fuse(ShapeHandle first, ShapeHandle second);

    [LibraryImport(Library, EntryPoint = "compago_unify_faces")]
    internal static partial nint UnifyFaces(ShapeHandle shape);

    [LibraryImport(Library, EntryPoint = "compago_measure")]
    internal static partial int Measure(ShapeHandle shape, out double volume, out double zMin, out double zMax);

    [LibraryImport(Library, EntryPoint = "compago_diameter")]
    internal static partial int Diameter(ShapeHandle shape, double z, out double diameter);

    [LibraryImport(Library, EntryPoint = "compago_doc_create")]
    internal static partial nint CreateDocument();

    [LibraryImport(Library, EntryPoint = "compago_doc_free")]
    internal static partial void FreeDocument(nint document);

    [LibraryImport(Library, EntryPoint = "compago_doc_definition", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int DefineAssembly(StepDocument doc, string name, nint noShape);

    [LibraryImport(Library, EntryPoint = "compago_doc_definition", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int DefinePart(StepDocument doc, string name, ShapeHandle shape);

    [LibraryImport(Library, EntryPoint = "compago_doc_insert_z")]
    internal static partial int Insert(StepDocument doc, int parent, int child, double x, double y, double z, double rotationZ = 0);

    [LibraryImport(Library, EntryPoint = "compago_step_write", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int Write(StepDocument doc, string path);

    [LibraryImport(Library, EntryPoint = "compago_step_read", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial nint Read(string path);

    [LibraryImport(Library, EntryPoint = "compago_tree_free")]
    internal static partial void FreeTree(nint tree);

    [LibraryImport(Library, EntryPoint = "compago_tree_count")]
    internal static partial int NodeCount(StepTree tree);

    [LibraryImport(Library, EntryPoint = "compago_tree_node_pose")]
    internal static partial int ReadNode(StepTree tree, int index, out nint name, out int parent,
        out int definitionId, out int assembly, out double x, out double y, out double z, out double rotationZ);

    [LibraryImport(Library, EntryPoint = "compago_tree_shape")]
    internal static partial nint ReadShape(StepTree tree, int index);
}

internal sealed class ShapeHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    internal ShapeHandle(nint value) : base(ownsHandle: true) => SetHandle(Native.Check(value));

    public static implicit operator ShapeHandle(Shape shape) => ((OcctShape)shape).Handle;

    protected override bool ReleaseHandle()
    {
        Native.FreeShape(handle);
        return true;
    }
}

internal sealed class OcctShape(nint value) : Shape
{
    internal ShapeHandle Handle { get; } = new(value);
    public override void Dispose() => Handle.Dispose();
}

internal static class OcctShapeMeasurements
{
    internal static (double Volume, double ZMin, double ZMax) Measure(this Shape shape)
    {
        Native.Check(Native.Measure(shape, out var volume, out var zMin, out var zMax));
        return (volume, zMin, zMax);
    }

    internal static double DiameterAt(this Shape shape, double z)
    {
        Native.Check(Native.Diameter(shape, z, out var diameter));
        return diameter;
    }
}

internal sealed class StepDocument : SafeHandleZeroOrMinusOneIsInvalid
{
    internal StepDocument() : base(ownsHandle: true) => SetHandle(Native.Check(Native.CreateDocument()));

    protected override bool ReleaseHandle()
    {
        Native.FreeDocument(handle);
        return true;
    }
}

internal sealed class StepTree : SafeHandleZeroOrMinusOneIsInvalid
{
    internal StepTree(string path) : base(ownsHandle: true) => SetHandle(Native.Check(Native.Read(path)));

    internal List<StepNode> ReadNodes()
    {
        int count = Native.NodeCount(this);
        var list = new List<StepNode>(count);
        for (int i = 0; i < count; ++i)
        {
            Native.Check(Native.ReadNode(this, i, out var name, out int parent, out int id,
                out int assembly, out double x, out double y, out double z, out double rotationZ));
            var label = Marshal.PtrToStringUTF8(name) ?? throw new InvalidOperationException("Missing STEP name");
            var path = parent < 0 ? label : $"{list[parent].Path}/{label}";
            list.Add(new(i, path, id, assembly != 0, new(x, y, z, rotationZ)));
        }
        return list;
    }

    internal Shape ShapeAt(int index) => new OcctShape(Native.ReadShape(this, index));

    protected override bool ReleaseHandle()
    {
        Native.FreeTree(handle);
        return true;
    }
}

internal readonly record struct StepNode(int Index, string Path, int DefinitionId, bool IsAssembly, Position World);
