#include <BRepAdaptor_Curve.hxx>
#include <BRepAdaptor_Surface.hxx>
#include <BRepAlgoAPI_Cut.hxx>
#include <BRepAlgoAPI_Common.hxx>
#include <BRepAlgoAPI_Fuse.hxx>
#include <BRepBuilderAPI_MakeFace.hxx>
#include <BRepBuilderAPI_MakePolygon.hxx>
#include <BRepBuilderAPI_MakeSolid.hxx>
#include <BRepBuilderAPI_Sewing.hxx>
#include <BRepBuilderAPI_Transform.hxx>
#include <BRepFilletAPI_MakeChamfer.hxx>
#include <BRepFilletAPI_MakeFillet.hxx>
#include <ShapeUpgrade_UnifySameDomain.hxx>
#include <TopExp.hxx>
#include <BRepBuilderAPI_MakeEdge.hxx>
#include <BRepBuilderAPI_MakeWire.hxx>
#include <BRepOffsetAPI_MakePipeShell.hxx>
#include <GC_MakeArcOfCircle.hxx>
#include <GeomAPI_Interpolate.hxx>
#include <Geom_BezierCurve.hxx>
#include <BRepBndLib.hxx>
#include <BRepCheck_Analyzer.hxx>
#include <BRepClass3d_SolidClassifier.hxx>
#include <BRepExtrema_DistShapeShape.hxx>
#include <BRepGProp.hxx>
#include <BRepLib.hxx>
#include <BRepMesh_IncrementalMesh.hxx>
#include <BRepOffsetAPI_ThruSections.hxx>
#include <BRepPrimAPI_MakeBox.hxx>
#include <BRepPrimAPI_MakeCylinder.hxx>
#include <BRepPrimAPI_MakeCone.hxx>
#include <BRepPrimAPI_MakePrism.hxx>
#include <BRepPrimAPI_MakeRevol.hxx>
#include <BRepPrimAPI_MakeSphere.hxx>
#include <BRepPrimAPI_MakeTorus.hxx>
#include <BRep_Tool.hxx>
#include <Bnd_Box.hxx>
#include <DESTEP_Parameters.hxx>
#include <GCPnts_QuasiUniformDeflection.hxx>
#include <GProp_GProps.hxx>
#include <HLRAlgo_Projector.hxx>
#include <HLRBRep_Algo.hxx>
#include <HLRBRep_HLRToShape.hxx>
#include <IntCurvesFace_ShapeIntersector.hxx>
#include <Poly_Triangulation.hxx>
#include <STEPCAFControl_Reader.hxx>
#include <STEPCAFControl_Writer.hxx>
#include <STEPControl_Reader.hxx>
#include <Standard_Failure.hxx>
#include <TCollection_AsciiString.hxx>
#include <TColgp_HArray1OfPnt.hxx>
#include <TCollection_ExtendedString.hxx>
#include <TDataStd_Name.hxx>
#include <TDF_Tool.hxx>
#include <TDocStd_Document.hxx>
#include <TopExp_Explorer.hxx>
#include <TopoDS.hxx>
#include <XCAFDoc_DocumentTool.hxx>
#include <XCAFDoc_ShapeTool.hxx>
#include <gp_Cylinder.hxx>
#include <gp_Lin.hxx>
#include <gp_Pln.hxx>
#include <Geom_CylindricalSurface.hxx>
#include <GCE2d_MakeSegment.hxx>
#include <Geom2d_TrimmedCurve.hxx>

#include <algorithm>
#include <array>
#include <cmath>
#include <cstdint>
#include <filesystem>
#include <fstream>
#include <limits>
#include <map>
#include <stdexcept>
#include <string>
#include <utility>
#include <vector>

#ifdef _WIN32
#define COMPAGO_API extern "C" __declspec(dllexport)
#else
#define COMPAGO_API extern "C" __attribute__((visibility("default")))
#endif

namespace {

thread_local std::string errorText;

template<class Result, class Action>
Result checked(Result failure, Action action) noexcept
{
    try {
        return action();
    } catch (const Standard_Failure& error) {
        errorText = error.GetMessageString() ? error.GetMessageString() : "OCCT operation failed";
    } catch (const std::exception& error) {
        errorText = error.what();
    } catch (...) {
        errorText = "Unexpected native failure";
    }
    return failure;
}

void require(bool valid, const char* message)
{
    if (!valid) throw std::runtime_error(message);
}

TopoDS_Shape* ownedShape(const TopoDS_Shape& shape)
{
    require(!shape.IsNull(), "Operation returned an empty shape");
    return new TopoDS_Shape(shape);
}

TopoDS_Wire sketchWire(const double* edges, int start, int end)
{
    BRepBuilderAPI_MakeWire wire;
    for (int i = start; i < end; ++i) {
        const auto a = edges + 5 * i;
        const auto b = edges + 5 * (i + 1 == end ? start : i + 1);
        const gp_Pnt from(a[0], a[1], 0), to(b[0], b[1], 0);
        if (a[2] == 0) {
            wire.Add(BRepBuilderAPI_MakeEdge(from, to).Edge());
        } else if (a[2] == 1) {
            wire.Add(BRepBuilderAPI_MakeEdge(
                GC_MakeArcOfCircle(from, gp_Pnt(a[3], a[4], 0), to).Value()).Edge());
        } else {
            require(a[2] == 2, "Unsupported sketch edge");
            const double radius = std::hypot(a[0], a[1]);
            const double dr = std::hypot(b[0], b[1]) - radius;
            const double angle = std::atan2(a[1], a[0]);
            const double angleSpan = std::remainder(std::atan2(b[1], b[0]) - angle, 2 * std::acos(-1.0));
            constexpr int intervals = 12;
            const Handle(TColgp_HArray1OfPnt) points = new TColgp_HArray1OfPnt(1, intervals + 1);
            points->SetValue(1, from);
            points->SetValue(intervals + 1, to);
            for (int j = 1; j < intervals; ++j) {
                const double fraction = static_cast<double>(j) / intervals;
                const double r = radius + dr * fraction;
                const double t = angle + angleSpan * fraction;
                points->SetValue(j + 1, gp_Pnt(r * std::cos(t), r * std::sin(t), 0));
            }
            const auto tangent = [&](double r, double t) {
                return gp_Vec(dr * std::cos(t) - r * angleSpan * std::sin(t),
                    dr * std::sin(t) + r * angleSpan * std::cos(t), 0);
            };
            GeomAPI_Interpolate spiral(points, Standard_False, 1e-9);
            spiral.Load(tangent(radius, angle), tangent(radius + dr, angle + angleSpan));
            spiral.Perform();
            require(spiral.IsDone(), "Unable to interpolate spiral sketch edge");
            wire.Add(BRepBuilderAPI_MakeEdge(spiral.Curve()).Edge());
        }
    }
    require(wire.IsDone() && wire.Wire().Closed(), "Sketch loop is not closed");
    return wire.Wire();
}

struct Document {
    Handle(TDocStd_Document) doc = new TDocStd_Document("BinXCAF");
    Handle(XCAFDoc_ShapeTool) tool = XCAFDoc_DocumentTool::ShapeTool(doc->Main());
    std::vector<TDF_Label> definitions;
};

struct StepNode {
    std::string name;
    int parent;
    int definitionId;
    bool assembly;
    gp_XYZ position;
    double rotationZ;
    TopoDS_Shape shape;
};

struct StepTree {
    std::vector<StepNode> nodes;
    std::map<std::string, int> definitions;
};

struct ProjectedLines {
    std::vector<int> runs;
    std::vector<double> coordinates;
};

void collectProjection(const TopoDS_Shape& outline, double tolerance, bool hidden, ProjectedLines& result)
{
    if (outline.IsNull()) return;
    BRepLib::BuildCurves3d(outline);
    for (TopExp_Explorer edges(outline, TopAbs_EDGE); edges.More(); edges.Next()) {
        const auto edge = TopoDS::Edge(edges.Current());
        if (BRep_Tool::Degenerated(edge)) continue;
        BRepAdaptor_Curve curve(edge);
        const bool straight = curve.GetType() == GeomAbs_Line;
        GCPnts_QuasiUniformDeflection sampled;
        if (!straight) sampled.Initialize(curve, tolerance, GeomAbs_C0);
        const bool sampledCurve = !straight && sampled.IsDone() && sampled.NbPoints() >= 2;
        const int count = straight ? 2 : (sampledCurve ? sampled.NbPoints() : 65);
        require(result.coordinates.size() + 2ull * count <= 4000000, "STEP projection exceeds 2000000 points");
        const double first = curve.FirstParameter();
        const double last = curve.LastParameter();
        for (int index = 0; index < count; ++index) {
            const auto point = sampledCurve ? sampled.Value(index + 1) :
                curve.Value(first + (last - first) * index / (count - 1));
            require(std::isfinite(point.X()) && std::isfinite(point.Y()), "Non-finite STEP projection");
            result.coordinates.push_back(point.X());
            result.coordinates.push_back(point.Y());
        }
        result.runs.push_back(hidden ? -count : count);
    }
}

void visit(StepTree& tree, const Handle(XCAFDoc_ShapeTool)& tool, const TDF_Label& definition,
           const gp_Trsf& world, int parent)
{
    Handle(TDataStd_Name) name;
    require(definition.FindAttribute(TDataStd_Name::GetID(), name), "Unnamed STEP product");
    TCollection_AsciiString entry;
    TDF_Tool::Entry(definition, entry);
    const int id = tree.definitions.emplace(entry.ToCString(),
        static_cast<int>(tree.definitions.size())).first->second;
    const bool assembly = tool->IsAssembly(definition);
    const int index = static_cast<int>(tree.nodes.size());
    tree.nodes.push_back({TCollection_AsciiString(name->Get()).ToCString(),
        parent, id, assembly, world.TranslationPart(), std::atan2(world.Value(2, 1), world.Value(1, 1)),
        assembly ? TopoDS_Shape() : tool->GetShape(definition)});
    if (!assembly) return;

    TDF_LabelSequence children;
    require(tool->GetComponents(definition, children), "Missing STEP assembly components");
    for (int child = 1; child <= children.Length(); ++child) {
        const auto& occurrence = children.Value(child);
        TDF_Label referred;
        require(tool->GetReferredShape(occurrence, referred), "Invalid STEP occurrence");
        const auto pose = tool->GetLocation(occurrence).Transformation();
        gp_Trsf expectedPose;
        expectedPose.SetRotation(gp::OZ(), std::atan2(pose.Value(2, 1), pose.Value(1, 1)));
        for (int row = 1; row <= 3; ++row) {
            for (int column = 1; column <= 3; ++column) {
                require(std::abs(pose.Value(row, column) - expectedPose.Value(row, column)) < 1e-8,
                        "STEP occurrence must have a rigid Z-axis rotation and translation");
            }
        }
        visit(tree, tool, referred, world * pose, index);
    }
}

}  // namespace

COMPAGO_API const char* compago_error() noexcept { return errorText.c_str(); }
COMPAGO_API void compago_shape_free(TopoDS_Shape* shape) noexcept { delete shape; }
COMPAGO_API void compago_doc_free(Document* doc) noexcept { delete doc; }
COMPAGO_API void compago_tree_free(StepTree* tree) noexcept { delete tree; }

COMPAGO_API TopoDS_Shape* compago_read_render_shape(const char* path) noexcept
{
    return checked<TopoDS_Shape*>(nullptr, [&] {
        // Stream paths use the filesystem's native encoding on Windows.
        std::ifstream input(std::filesystem::u8path(path), std::ios::binary);
        require(input.is_open(), "Unable to open the STEP file");
        STEPControl_Reader reader;
        require(reader.ReadStream("render.step", input) == IFSelect_RetDone, "Unable to read STEP geometry");
        reader.SetSystemLengthUnit(1.0); // Millimetres per OCCT unit, regardless of the file's declared unit.
        require(reader.TransferRoots() > 0, "Unable to import STEP geometry");
        return ownedShape(reader.OneShape());
    });
}

COMPAGO_API int compago_render_bounds(const TopoDS_Shape* shape, double* minX, double* minY, double* minZ,
                                     double* maxX, double* maxY, double* maxZ) noexcept
{
    return checked(-1, [&] {
        Bnd_Box bounds;
        BRepBndLib::AddOptimal(*shape, bounds, false, false);
        require(!bounds.IsVoid() && !bounds.IsOpen(), "STEP geometry has no finite bounds");
        bounds.Get(*minX, *minY, *minZ, *maxX, *maxY, *maxZ);
        return 0;
    });
}

COMPAGO_API int compago_write_preview_mesh(const TopoDS_Shape* shape, const char* path) noexcept
{
    return checked(-1, [&] {
        const BRepMesh_IncrementalMesh mesher(*shape, 0.2, false, 0.38, true);
        require(mesher.IsDone(), "Unable to tessellate STEP geometry");
        std::ofstream output(std::filesystem::u8path(path), std::ios::binary);
        require(output.is_open(), "Unable to open the preview mesh");
        // Binary STL uses an 80-byte header and a little-endian triangle count.
        const char header[80] = "Compago OCCT preview mesh (millimetres)";
        std::uint32_t count = 0;
        output.write(header, sizeof(header));
        output.write(reinterpret_cast<const char*>(&count), sizeof(count));
        const std::uint16_t attributes = 0;
        for (TopExp_Explorer faces(*shape, TopAbs_FACE); faces.More(); faces.Next()) {
            const auto face = TopoDS::Face(faces.Current());
            TopLoc_Location location;
            const auto mesh = BRep_Tool::Triangulation(face, location);
            if (mesh.IsNull()) continue;
            const auto transform = location.Transformation();
            for (int index = 1; index <= mesh->NbTriangles(); ++index) {
                int a, b, c;
                mesh->Triangle(index).Get(a, b, c);
                if (face.Orientation() == TopAbs_REVERSED) std::swap(b, c);
                const auto first = mesh->Node(a).Transformed(transform);
                const auto second = mesh->Node(b).Transformed(transform);
                const auto third = mesh->Node(c).Transformed(transform);
                const auto cross = gp_Vec(first, second).Crossed(gp_Vec(first, third));
                if (cross.SquareMagnitude() < 1e-20) continue;
                const auto normal = cross.Normalized();
                const std::array<float, 12> data {
                    static_cast<float>(normal.X()), static_cast<float>(normal.Y()), static_cast<float>(normal.Z()),
                    static_cast<float>(first.X()), static_cast<float>(first.Y()), static_cast<float>(first.Z()),
                    static_cast<float>(second.X()), static_cast<float>(second.Y()), static_cast<float>(second.Z()),
                    static_cast<float>(third.X()), static_cast<float>(third.Y()), static_cast<float>(third.Z())
                };
                require(++count <= 2000000, "Preview mesh exceeds 2000000 triangles");
                output.write(reinterpret_cast<const char*>(data.data()), sizeof(float) * data.size());
                output.write(reinterpret_cast<const char*>(&attributes), sizeof(attributes));
            }
        }
        require(count > 0, "STEP geometry has no preview triangles");
        output.seekp(sizeof(header));
        output.write(reinterpret_cast<const char*>(&count), sizeof(count));
        output.close();
        require(output.good(), "Unable to write the preview mesh");
        return 0;
    });
}

COMPAGO_API ProjectedLines* compago_project_lines(const TopoDS_Shape* shape, double nx, double ny, double nz,
                                                 double ux, double uy, double uz, int hidden) noexcept
{
    return checked<ProjectedLines*>(nullptr, [&] {
        Bnd_Box bounds;
        BRepBndLib::AddOptimal(*shape, bounds, false, false);
        require(!bounds.IsVoid() && !bounds.IsOpen(), "STEP geometry has no finite bounds");
        const gp_Pnt low = bounds.CornerMin();
        const gp_Pnt high = bounds.CornerMax();
        const double diagonal = low.Distance(high);
        require(std::isfinite(diagonal) && diagonal > 0, "STEP geometry has no finite extent");
        const gp_Pnt center((low.XYZ() + high.XYZ()) * 0.5);

        Handle(HLRBRep_Algo) algorithm = new HLRBRep_Algo();
        algorithm->Add(*shape);
        algorithm->Projector(HLRAlgo_Projector(gp_Ax2(center, gp_Dir(nx, ny, nz), gp_Dir(ux, uy, uz))));
        algorithm->Update();
        algorithm->Hide();
        HLRBRep_HLRToShape drawing(algorithm);
        ProjectedLines result;
        const double tolerance = diagonal / 4000;
        if (hidden) {
            collectProjection(drawing.HCompound(), tolerance, true, result);
            collectProjection(drawing.OutLineHCompound(), tolerance, true, result);
        }
        collectProjection(drawing.VCompound(), tolerance, false, result);
        collectProjection(drawing.OutLineVCompound(), tolerance, false, result);
        return new ProjectedLines(std::move(result));
    });
}

COMPAGO_API void compago_projection_free(ProjectedLines* lines) noexcept { delete lines; }

COMPAGO_API int compago_projection_data(const ProjectedLines* lines, const int** runs, const double** points) noexcept
{
    *runs = lines->runs.data();
    *points = lines->coordinates.data();
    return static_cast<int>(lines->runs.size());
}

COMPAGO_API int compago_bounds_xy(const TopoDS_Shape* shape, double* x, double* y) noexcept
{
    return checked(-1, [&] {
        Bnd_Box box;
        BRepBndLib::AddOptimal(*shape, box, false, false);
        const auto span = box.CornerMax().XYZ() - box.CornerMin().XYZ();
        *x = span.X();
        *y = span.Y();
        return 0;
    });
}

COMPAGO_API TopoDS_Shape* compago_finish_rims(const TopoDS_Shape* shape, double distance, int round) noexcept
{
    return checked<TopoDS_Shape*>(nullptr, [&] {
        ShapeUpgrade_UnifySameDomain unify(*shape, true, true, false);
        unify.Build();
        const auto stock = unify.Shape();
        BRepFilletAPI_MakeFillet fillet(stock);
        BRepFilletAPI_MakeChamfer chamfer(stock);
        TopTools_IndexedMapOfShape edges;
        TopExp::MapShapes(stock, TopAbs_EDGE, edges);
        for (int i = 1; i <= edges.Extent(); ++i) {
            auto edge = TopoDS::Edge(edges(i));
            Bnd_Box bounds;
            BRepBndLib::AddOptimal(edge, bounds, false, false);
            if (bounds.CornerMax().Z() - bounds.CornerMin().Z() > 1e-6) continue;
            if (round) fillet.Add(distance, edge);
            else chamfer.Add(distance, edge);
        }
        return ownedShape(round ? fillet.Shape() : chamfer.Shape());
    });
}

COMPAGO_API TopoDS_Shape* compago_polygon_prism(const double* xyz, int count,
                                                double dx, double dy, double dz) noexcept
{
    return checked<TopoDS_Shape*>(nullptr, [&] {
        require(xyz && count >= 9 && count % 3 == 0, "Invalid prism section");
        BRepBuilderAPI_MakePolygon wire;
        for (int i = 0; i < count; i += 3)
            wire.Add(gp_Pnt(xyz[i], xyz[i+1], xyz[i+2]));
        wire.Close();
        const auto face = BRepBuilderAPI_MakeFace(wire.Wire()).Face();
        return ownedShape(BRepPrimAPI_MakePrism(face, gp_Vec(dx, dy, dz)).Shape());
    });
}

// Each edge is [start X, start Y, curve type, arc midpoint X, arc midpoint Y].
// The ends array gives the exclusive edge index of each closed loop.
COMPAGO_API TopoDS_Shape* compago_section_prism(const double* edges, const int* ends,
                                               int loopCount, double length) noexcept
{
    return checked<TopoDS_Shape*>(nullptr, [&] {
        require(edges && ends && loopCount > 0 && length > 0, "Invalid extrusion section");
        auto start = 0;
        BRepBuilderAPI_MakeFace face;
        for (int loop = 0; loop < loopCount; ++loop) {
            const auto end = ends[loop];
            require(end - start >= 2, "Insufficient edges in extrusion loop");
            const auto wire = sketchWire(edges, start, end);
            if (loop == 0)
                face = BRepBuilderAPI_MakeFace(gp_Pln(gp::XOY()), wire);
            else
                face.Add(wire);
            start = end;
        }
        require(face.IsDone() && BRepCheck_Analyzer(face.Face()).IsValid(), "Invalid extrusion face");
        return ownedShape(BRepPrimAPI_MakePrism(face.Face(), gp_Vec(0, 0, length)).Shape());
    });
}

COMPAGO_API int compago_section_chord(const TopoDS_Shape* shape, double x, double y, double z,
                                     int alongX, double limit, double* width) noexcept
{
    return checked(-1, [&] {
        const gp_Pnt center(x, y, z);
        BRepClass3d_SolidClassifier classifier(*shape, center, 1e-7);
        require(classifier.State() == TopAbs_OUT, "The extrusion gauge lies outside the opening");
        IntCurvesFace_ShapeIntersector intersections;
        intersections.Load(*shape, 1e-7);
        intersections.Perform(gp_Lin(center, alongX ? gp::DX() : gp::DY()), -limit, limit);
        require(intersections.IsDone(), "Cannot intersect the extrusion gauge");
        auto left = -std::numeric_limits<double>::infinity();
        auto right = std::numeric_limits<double>::infinity();
        for (int i = 1; i <= intersections.NbPnt(); ++i) {
            const auto distance = intersections.WParameter(i);
            if (distance < 0)
                left = std::max(left, distance);
            else
                right = std::min(right, distance);
        }
        require(std::isfinite(left) && std::isfinite(right), "The extrusion gauge does not meet both walls");
        *width = right - left;
        return 0;
    });
}

COMPAGO_API TopoDS_Shape* compago_reorient(const TopoDS_Shape* shape, double ax, double ay, double az,
                                           double angle, double x, double y, double z) noexcept
{
    return checked<TopoDS_Shape*>(nullptr, [&] {
        gp_Trsf pose;
        pose.SetRotation(gp_Ax1(gp::Origin(), gp_Dir(ax, ay, az)), angle);
        pose.SetTranslationPart(gp_Vec(x, y, z));
        // Bake the transform into part geometry. XCAF placements are reserved for assembly instances.
        return ownedShape(BRepBuilderAPI_Transform(*shape, pose, true).Shape());
    });
}

// Sweep a half-disk along tangent cubic segments in the XZ plane. The first tangent is +Z.
COMPAGO_API TopoDS_Shape* compago_sweep_half_disk(const double* xz, int count, double radius) noexcept
{
    return checked<TopoDS_Shape*>(nullptr, [&] {
        require(xz && count >= 8 && (count - 2) % 6 == 0 && radius > 0, "Invalid sweep path");
        BRepBuilderAPI_MakeWire spine;
        for (int i = 0; i + 7 < count; i += 6) {
            TColgp_Array1OfPnt poles(1, 4);
            for (int j = 0; j < 4; ++j)
                poles.SetValue(j + 1, gp_Pnt(xz[i+2*j], 0, xz[i+2*j+1]));
            spine.Add(BRepBuilderAPI_MakeEdge(new Geom_BezierCurve(poles)).Edge());
        }
        const gp_Pnt a(xz[0], -radius, xz[1]), b(xz[0], radius, xz[1]), mid(xz[0]+radius, 0, xz[1]);
        BRepBuilderAPI_MakeWire section;
        section.Add(BRepBuilderAPI_MakeEdge(GC_MakeArcOfCircle(a, mid, b).Value()).Edge());
        section.Add(BRepBuilderAPI_MakeEdge(b, a).Edge());
        BRepOffsetAPI_MakePipeShell pipe(spine.Wire());
        pipe.SetMode(gp_Dir(0, 1, 0));
        pipe.Add(section.Wire());
        pipe.Build();
        require(pipe.IsDone() && pipe.MakeSolid(), "Half-disk sweep failed");
        return ownedShape(pipe.Shape());
    });
}

COMPAGO_API TopoDS_Shape* compago_box(double x, double y, double z, double dx, double dy, double dz) noexcept
{
    return checked<TopoDS_Shape*>(nullptr, [&] {
        return ownedShape(BRepPrimAPI_MakeBox(gp_Pnt(x, y, z), dx, dy, dz).Shape());
    });
}

COMPAGO_API TopoDS_Shape* compago_cylinder(double x, double y, double z, double diameter, double height) noexcept
{
    return checked<TopoDS_Shape*>(nullptr, [&] {
        return ownedShape(BRepPrimAPI_MakeCylinder(gp_Ax2(gp_Pnt(x, y, z), gp::DZ()),
                                                  diameter / 2, height).Shape());
    });
}

COMPAGO_API TopoDS_Shape* compago_sphere(double radius, double z) noexcept
{
    return checked<TopoDS_Shape*>(nullptr, [&] {
        return ownedShape(BRepPrimAPI_MakeSphere(gp_Pnt(0, 0, z), radius).Shape());
    });
}

COMPAGO_API int compago_minimum_bore(const TopoDS_Shape* shape, double zMin, double zMax, double* diameter) noexcept
{
    return checked(-1, [&] {
        require(shape && diameter && zMin < zMax, "Invalid bore measurement");
        const auto axis = BRepBuilderAPI_MakeEdge(gp_Pnt(0, 0, zMin-1), gp_Pnt(0, 0, zMax+1)).Edge();
        BRepExtrema_DistShapeShape gap(*shape, axis);
        require(gap.IsDone(), "Could not measure bore");
        *diameter = 2 * gap.Value();
        return 0;
    });
}

// Five values per edge: start radius and height, arc flag, optional arc midpoint.
COMPAGO_API TopoDS_Shape* compago_revolve_meridian(const double* segments, int count) noexcept
{
    return checked<TopoDS_Shape*>(nullptr, [&] {
        require(segments && count >= 3, "Invalid meridian");
        BRepBuilderAPI_MakeWire wire;
        for (int i = 0; i < count; ++i) {
            const double* a = segments + 5 * i;
            const double* b = segments + 5 * ((i + 1) % count);
            gp_Pnt start(a[0], 0, a[1]), end(b[0], 0, b[1]);
            if (a[2] == 0)
                wire.Add(BRepBuilderAPI_MakeEdge(start, end).Edge());
            else
                wire.Add(BRepBuilderAPI_MakeEdge(GC_MakeArcOfCircle(start, gp_Pnt(a[3], 0, a[4]), end).Value()).Edge());
        }
        require(wire.IsDone() && wire.Wire().Closed(), "Meridian is not closed");
        const auto face = BRepBuilderAPI_MakeFace(wire.Wire()).Face();
        return ownedShape(BRepPrimAPI_MakeRevol(face, gp_Ax1(gp::Origin(), gp::DZ())).Shape());
    });
}

COMPAGO_API TopoDS_Shape* compago_barrel(double middleRadius, double endRadius, double length) noexcept
{
    return checked<TopoDS_Shape*>(nullptr, [&] {
        require(middleRadius > endRadius && endRadius > 0 && length > 0, "Invalid barrel dimensions");
        const double half = length / 2;
        const gp_Pnt bottom(0, 0, -half), top(0, 0, half);
        const gp_Pnt lower(endRadius, 0, -half), upper(endRadius, 0, half);
        const gp_Pnt crown(middleRadius, 0, 0);
        BRepBuilderAPI_MakeWire wire;
        wire.Add(BRepBuilderAPI_MakeEdge(bottom, lower).Edge());
        wire.Add(BRepBuilderAPI_MakeEdge(GC_MakeArcOfCircle(lower, crown, upper).Value()).Edge());
        wire.Add(BRepBuilderAPI_MakeEdge(upper, top).Edge());
        wire.Add(BRepBuilderAPI_MakeEdge(top, bottom).Edge());
        const auto face = BRepBuilderAPI_MakeFace(wire.Wire()).Face();
        return ownedShape(BRepPrimAPI_MakeRevol(face, gp::OZ()).Shape());
    });
}

COMPAGO_API TopoDS_Shape* compago_revolve_profile(const double* section, int length) noexcept
{
    return checked<TopoDS_Shape*>(nullptr, [&] {
        require(section && length >= 6 && length % 2 == 0, "Invalid radial section");
        BRepBuilderAPI_MakePolygon wire;
        for (int i = 0; i < length; i += 2) {
            require(std::isfinite(section[i]) && section[i] > 0 && std::isfinite(section[i + 1]),
                    "Invalid radial section point");
            wire.Add(gp_Pnt(section[i], 0, section[i + 1]));
        }
        wire.Close();
        const auto face = BRepBuilderAPI_MakeFace(wire.Wire()).Face();
        return ownedShape(BRepPrimAPI_MakeRevol(face, gp_Ax1(gp::Origin(), gp::DZ())).Shape());
    });
}

// Planar ToolBox profiles use exact lines and three-point circular arcs.
// A signed edge count starts each contour (positive outer, negative hole).
COMPAGO_API TopoDS_Shape* compago_ring_plate(const double* data, int length, double height) noexcept
{
    return checked<TopoDS_Shape*>(nullptr, [&] {
        require(data && length > 0 && height > 0, "Invalid plate section");
        BRepBuilderAPI_MakeFace face;
        for (int k = 0; k < length;) {
            const int count = static_cast<int>(data[k++]);
            require(count != 0 && std::abs(count) <= (length-k)/7, "Invalid plate loop");
            BRepBuilderAPI_MakeWire wire;
            for (int i = 0; i < std::abs(count); ++i, k += 7) {
                gp_Pnt a(data[k+1], data[k+2], 0), b(data[k+5], data[k+6], 0);
                if (data[k] == 1)
                    wire.Add(BRepBuilderAPI_MakeEdge(a, b).Edge());
                else
                    wire.Add(BRepBuilderAPI_MakeEdge(GC_MakeArcOfCircle(a, gp_Pnt(data[k+3], data[k+4], 0), b).Value()).Edge());
            }
            require(wire.IsDone() && wire.Wire().Closed(), "Unclosed plate loop");
            if (count > 0) face = BRepBuilderAPI_MakeFace(gp_Pln(gp::XOY()), wire.Wire(), Standard_True);
            else face.Add(wire.Wire());
        }
        require(face.IsDone(), "Invalid plate face");
        return ownedShape(BRepPrimAPI_MakePrism(face.Face(), gp_Vec(0, 0, height)).Shape());
    });
}

COMPAGO_API TopoDS_Shape* compago_round_wire_helix(double radius, double wireRadius, double pitch, double turns) noexcept
{
    return checked<TopoDS_Shape*>(nullptr, [&] {
        require(radius > wireRadius && wireRadius > 0 && pitch > 2*wireRadius && turns > 1, "Invalid wire helix");
        const double angle = 2*std::acos(-1.0)*turns;
        const Handle(Geom_CylindricalSurface) cylinder = new Geom_CylindricalSurface(gp_Ax3(gp::XOY()), radius);
        const auto helix = GCE2d_MakeSegment(gp_Pnt2d(0, wireRadius), gp_Pnt2d(-angle, wireRadius+turns*pitch)).Value();
        auto edge = BRepBuilderAPI_MakeEdge(helix, cylinder).Edge();
        BRepLib::BuildCurves3d(edge, 1e-7);
        auto spine = BRepBuilderAPI_MakeWire(edge).Wire();
        gp_Ax2 section(gp_Pnt(radius, 0, wireRadius), gp_Dir(0, -angle*radius, turns*pitch));
        const gp_Circ circle(section, wireRadius);
        const double pi = std::acos(-1.0);
        BRepBuilderAPI_MakeWire profileBuilder;
        profileBuilder.Add(BRepBuilderAPI_MakeEdge(circle, 0, pi).Edge());
        profileBuilder.Add(BRepBuilderAPI_MakeEdge(circle, pi, 2*pi).Edge());
        const auto profile = profileBuilder.Wire();
        BRepOffsetAPI_MakePipeShell pipe(spine);
        pipe.SetMode(Standard_True);
        pipe.SetTolerance(1e-6, 1e-6, 1e-4);
        pipe.Add(profile);
        pipe.Build();
        require(pipe.IsDone() && pipe.MakeSolid(), "Unable to sweep wire helix");
        auto solid = TopoDS::Solid(pipe.Shape());
        require(BRepLib::OrientClosedSolid(solid), "Wire helix is not closed");
        return ownedShape(solid);
    });
}


COMPAGO_API TopoDS_Shape* compago_twist_prism(const double* edges, int edgeCount,
    double pathRadius, double length, double signedLead) noexcept
{
    return checked<TopoDS_Shape*>(nullptr, [&] {
        require(edges && edgeCount >= 2 && pathRadius > 0 && length > 0 && signedLead != 0,
                "Invalid twist extrusion dimensions");
        const auto section = sketchWire(edges, 0, edgeCount);
        const auto sweep = [&](double span) {
            const double angle = 2 * std::acos(-1.0) * span / signedLead;
            const Handle(Geom_CylindricalSurface) cylinder = new Geom_CylindricalSurface(gp_Ax3(gp::XOY()), pathRadius);
            const auto helix = GCE2d_MakeSegment(gp_Pnt2d(0, 0), gp_Pnt2d(angle, span)).Value();
            auto edge = BRepBuilderAPI_MakeEdge(helix, cylinder).Edge();
            require(BRepLib::BuildCurve3d(edge, 1e-7, GeomAbs_C1, 14, 72), "Unable to construct helical path");
            const auto spine = BRepBuilderAPI_MakeWire(edge).Wire();
            BRepOffsetAPI_MakePipeShell pipe(spine);
            pipe.SetMode(Standard_True);
            pipe.SetTolerance(1e-6, 1e-6, 1e-5);
            pipe.SetMaxSegments(108);
            pipe.Add(section, TopExp::FirstVertex(edge), Standard_False, Standard_False);
            pipe.Build();
            require(pipe.IsDone() && pipe.MakeSolid(), "Unable to twist extrusion section");
            auto solid = TopoDS::Solid(pipe.Shape());
            require(BRepLib::OrientClosedSolid(solid), "Twisted extrusion is not closed");
            return solid;
        };

        // Keep the helical faces short for STEP intersection and reuse whole turns.
        const double span = 4 * std::abs(signedLead);
        if (length <= span)
            return ownedShape(sweep(length));

        const double spans = length / span;
        require(std::isfinite(spans) && spans <= static_cast<double>(std::numeric_limits<int>::max() - 1),
                "Twist extrusion length is out of range");
        int repeats = static_cast<int>(std::floor(spans + 1e-10));
        double remaining = length - repeats * span;
        if (remaining > 1e-8 && remaining < std::abs(signedLead) / 8) {
            // Join a very short remainder to the preceding span so its end faces remain distinct.
            --repeats;
            remaining += span;
        }
        if (repeats == 0)
            return ownedShape(sweep(length));
        const auto standard = sweep(span);
        BRepBuilderAPI_Sewing shell(2e-5);
        const auto add = [&](const TopoDS_Solid& solid, double z, double height, bool first, bool last) {
            gp_Trsf placement;
            placement.SetTranslation(gp_Vec(0, 0, z));
            for (TopExp_Explorer faces(solid, TopAbs_FACE); faces.More(); faces.Next()) {
                const auto face = TopoDS::Face(faces.Current());
                const BRepAdaptor_Surface surface(face);
                if (surface.GetType() == GeomAbs_Plane) {
                    const auto plane = surface.Plane();
                    if (std::abs(plane.Axis().Direction().Z()) > 1 - 1e-7) {
                        const double endZ = plane.Location().Z();
                        if ((!first && std::abs(endZ) < 1e-5) || (!last && std::abs(endZ - height) < 1e-5))
                            continue;
                    }
                }
                shell.Add(BRepBuilderAPI_Transform(face, placement, false).Shape());
            }
        };
        const bool hasRemainder = remaining > 1e-8;
        for (int i = 0; i < repeats; ++i)
            add(standard, i * span, span, i == 0, i == repeats - 1 && !hasRemainder);
        if (hasRemainder)
            add(sweep(remaining), repeats * span, remaining, false, true);

        shell.Perform();
        const auto result = shell.SewedShape();
        require(!result.IsNull() && result.ShapeType() == TopAbs_SHELL, "Unable to sew twisted extrusion");
        BRepBuilderAPI_MakeSolid builder(TopoDS::Shell(result));
        auto solid = builder.Solid();
        require(BRepLib::OrientClosedSolid(solid), "Twisted extrusion is not closed");
        return ownedShape(solid);
    });
}

// Return signed distances to distinct face intersections on a bounded line.
COMPAGO_API int compago_line_distances(const TopoDS_Shape* shape, double x, double y, double z,
    double dx, double dy, double dz, double low, double high, double* distances, int capacity) noexcept
{
    return checked(-1, [&] {
        IntCurvesFace_ShapeIntersector intersections;
        intersections.Load(*shape, 1e-7);
        intersections.Perform(gp_Lin(gp_Pnt(x, y, z), gp_Dir(dx, dy, dz)), low, high);
        require(intersections.IsDone(), "Cannot intersect section line");
        std::vector<double> values;
        for (int i = 1; i <= intersections.NbPnt(); ++i)
            values.push_back(intersections.WParameter(i));
        std::sort(values.begin(), values.end());
        int count = 0;
        for (double value : values) {
            if (count > 0 && std::abs(distances[count - 1] - value) < 1e-6) continue;
            require(count < capacity, "Too many section line intersections");
            distances[count++] = value;
        }
        return count;
    });
}

COMPAGO_API TopoDS_Shape* compago_helical_ring(double innerRadius, double outerRadius,
                                               double thickness, double rise, double gapRadians) noexcept
{
    return checked<TopoDS_Shape*>(nullptr, [&] {
        const double turn = 2 * std::acos(-1.0);
        require(innerRadius > 0 && outerRadius > innerRadius && thickness > 0 && rise > 0
                && gapRadians > 0 && gapRadians < turn, "Invalid helical ring dimensions");
        constexpr int stations = 32;
        BRepOffsetAPI_ThruSections loft(true, false, 1e-7);
        loft.CheckCompatibility(false);
        for (int station = 0; station <= stations; ++station) {
            const double fraction = static_cast<double>(station) / stations;
            const double angle = gapRadians / 2 + (turn - gapRadians) * fraction;
            const double x = std::cos(angle), y = std::sin(angle), z = rise * fraction;
            BRepBuilderAPI_MakePolygon section;
            section.Add(gp_Pnt(x * innerRadius, y * innerRadius, z));
            section.Add(gp_Pnt(x * outerRadius, y * outerRadius, z));
            section.Add(gp_Pnt(x * outerRadius, y * outerRadius, z + thickness));
            section.Add(gp_Pnt(x * innerRadius, y * innerRadius, z + thickness));
            section.Close();
            require(section.IsDone(), "Cannot construct the helical ring profile");
            loft.AddWire(section.Wire());
        }
        loft.Build();
        require(loft.IsDone(), "OCCT helical ring loft failed");
        return ownedShape(loft.Shape());
    });
}

COMPAGO_API TopoDS_Shape* compago_hex_prism(double acrossFlats, double height, double z) noexcept
{
    return checked<TopoDS_Shape*>(nullptr, [&] {
        const double flat = acrossFlats / 2;
        const double corner = acrossFlats / std::sqrt(3.0);
        BRepBuilderAPI_MakePolygon wire;
        for (const auto& point : {gp_Pnt(corner, 0, z), gp_Pnt(corner / 2, flat, z),
                 gp_Pnt(-corner / 2, flat, z), gp_Pnt(-corner, 0, z),
                 gp_Pnt(-corner / 2, -flat, z), gp_Pnt(corner / 2, -flat, z)})
            wire.Add(point);
        wire.Close();
        const auto face = BRepBuilderAPI_MakeFace(wire.Wire()).Face();
        return ownedShape(BRepPrimAPI_MakePrism(face, gp_Vec(0, 0, height)).Shape());
    });
}

COMPAGO_API TopoDS_Shape* compago_frustum(double bottomRadius, double topRadius, double height, double z) noexcept
{
    return checked<TopoDS_Shape*>(nullptr, [&] {
        const gp_Ax2 axis(gp_Pnt(0, 0, z), gp::DZ());
        return ownedShape(BRepPrimAPI_MakeCone(axis, bottomRadius, topRadius, height).Shape());
    });
}

COMPAGO_API TopoDS_Shape* compago_intersect(const TopoDS_Shape* a, const TopoDS_Shape* b) noexcept
{
    return checked<TopoDS_Shape*>(nullptr, [&] {
        BRepAlgoAPI_Common operation(*a, *b);
        require(operation.IsDone() && !operation.HasErrors(), "OCCT intersection failed");
        return ownedShape(operation.Shape());
    });
}

COMPAGO_API int compago_width_y(const TopoDS_Shape* shape, double* width) noexcept
{
    return checked(-1, [&] {
        Bnd_Box box;
        BRepBndLib::AddOptimal(*shape, box, false, false);
        *width = box.CornerMax().Y() - box.CornerMin().Y();
        return 0;
    });
}

COMPAGO_API int compago_contains(const TopoDS_Shape* shape, double x, double y, double z) noexcept
{
    return checked(-1, [&] {
        TopExp_Explorer solids(*shape, TopAbs_SOLID);
        require(solids.More(), "No solid to classify");
        const BRepClass3d_SolidClassifier classifier(solids.Current(), gp_Pnt(x, y, z), 1e-7);
        return classifier.State() == TopAbs_IN ? 1 : 0;
    });
}

COMPAGO_API int compago_flats_y(const TopoDS_Shape* shape, double* width) noexcept
{
    return checked(-1, [&] {
        double low = std::numeric_limits<double>::infinity(), high = -low;
        for (TopExp_Explorer faces(*shape, TopAbs_FACE); faces.More(); faces.Next()) {
            const BRepAdaptor_Surface surface(TopoDS::Face(faces.Current()));
            if (surface.GetType() != GeomAbs_Plane) continue;
            const auto plane = surface.Plane();
            if (std::abs(std::abs(plane.Axis().Direction().Y()) - 1.0) > 1e-8) continue;
            low = std::min(low, plane.Location().Y());
            high = std::max(high, plane.Location().Y());
        }
        require(low < 0 && high > 0, "Missing opposite wrench flats");
        *width = high - low;
        return 0;
    });
}

COMPAGO_API int compago_conical_faces(const TopoDS_Shape* shape) noexcept
{
    return checked(-1, [&] {
        int count = 0;
        for (TopExp_Explorer faces(*shape, TopAbs_FACE); faces.More(); faces.Next()) {
            const BRepAdaptor_Surface surface(TopoDS::Face(faces.Current()));
            if (surface.GetType() == GeomAbs_Cone) ++count;
        }
        return count;
    });
}

COMPAGO_API TopoDS_Shape* compago_torus(double z, double major, double minor) noexcept
{
    return checked<TopoDS_Shape*>(nullptr, [&] {
        return ownedShape(BRepPrimAPI_MakeTorus(gp_Ax2(gp_Pnt(0, 0, z), gp::DZ()), major, minor).Shape());
    });
}

COMPAGO_API TopoDS_Shape* compago_cut(const TopoDS_Shape* a, const TopoDS_Shape* b) noexcept
{
    return checked<TopoDS_Shape*>(nullptr, [&] {
        BRepAlgoAPI_Cut operation(*a, *b);
        require(operation.IsDone() && !operation.HasErrors(), "OCCT cut failed");
        return ownedShape(operation.Shape());
    });
}

COMPAGO_API TopoDS_Shape* compago_fuse(const TopoDS_Shape* a, const TopoDS_Shape* b) noexcept
{
    return checked<TopoDS_Shape*>(nullptr, [&] {
        BRepAlgoAPI_Fuse operation(*a, *b);
        require(operation.IsDone() && !operation.HasErrors(), "OCCT fuse failed");
        return ownedShape(operation.Shape());
    });
}

COMPAGO_API TopoDS_Shape* compago_unify_faces(const TopoDS_Shape* shape) noexcept
{
    return checked<TopoDS_Shape*>(nullptr, [&] {
        ShapeUpgrade_UnifySameDomain operation(*shape, true, true, false);
        operation.Build();
        return ownedShape(operation.Shape());
    });
}

// Some small external teeth have completely rounded valleys and no planar flank.
COMPAGO_API int compago_washer_tooth_count(const TopoDS_Shape* shape, int* count) noexcept
{
    return checked(-1, [&] {
        int planarFlanks = 0;
        std::vector<gp_Pnt> valleyCenters;
        for (TopExp_Explorer it(*shape, TopAbs_FACE); it.More(); it.Next()) {
            BRepAdaptor_Surface surface(TopoDS::Face(it.Current()));
            if (surface.GetType() == GeomAbs_Plane && std::abs(surface.Plane().Axis().Direction().Z()) < 1e-6)
                ++planarFlanks;
            if (surface.GetType() != GeomAbs_Cylinder) continue;
            auto location = surface.Cylinder().Axis().Location();
            gp_Pnt center(location.X(), location.Y(), 0);
            if (std::hypot(center.X(), center.Y()) > 1e-4 &&
                std::none_of(valleyCenters.begin(), valleyCenters.end(),
                    [&](const gp_Pnt& known) { return center.Distance(known) < 1e-4; }))
                valleyCenters.push_back(center);
        }
        require(planarFlanks % 2 == 0, "Incomplete washer tooth flanks");
        *count = planarFlanks ? planarFlanks / 2 : static_cast<int>(valleyCenters.size());
        return 0;
    });
}

COMPAGO_API int compago_ring_volume(const TopoDS_Shape* shape, double* volume) noexcept
{
    return checked(-1, [&] {
        GProp_GProps properties;
        BRepGProp::VolumeProperties(*shape, properties, 1.e-7, true);
        *volume = properties.Mass();
        return 0;
    });
}

COMPAGO_API int compago_measure(const TopoDS_Shape* shape, double* volume, double* lowerZ, double* upperZ) noexcept
{
    return checked(-1, [&] {
        require(BRepCheck_Analyzer(*shape).IsValid(), "Invalid B-rep");
        TopExp_Explorer solids(*shape, TopAbs_SOLID);
        require(solids.More(), "No solid in the B-rep");
        solids.Next();
        require(!solids.More(), "Expected one solid in the B-rep");
        GProp_GProps properties;
        BRepGProp::VolumeProperties(*shape, properties, true);
        require(properties.Mass() > 0, "Expected positive solid volume");
        Bnd_Box box;
        BRepBndLib::AddOptimal(*shape, box, false, false);
        *volume = properties.Mass();
        *lowerZ = box.CornerMin().Z();
        *upperZ = box.CornerMax().Z();
        return 0;
    });
}

COMPAGO_API int compago_diameter(const TopoDS_Shape* shape, double z, double* diameter) noexcept
{
    return checked(-1, [&] {
        double smallest = std::numeric_limits<double>::infinity();
        for (TopExp_Explorer faces(*shape, TopAbs_FACE); faces.More(); faces.Next()) {
            const BRepAdaptor_Surface surface(TopoDS::Face(faces.Current()));
            if (surface.GetType() != GeomAbs_Cylinder) continue;
            const auto axis = surface.Cylinder().Axis();
            if (std::hypot(axis.Location().X(), axis.Location().Y()) > 1e-6
                || std::abs(std::abs(axis.Direction().Z()) - 1.0) > 1e-6) continue;
            Bnd_Box box;
            BRepBndLib::AddOptimal(faces.Current(), box, false, false);
            if (z >= box.CornerMin().Z() - 1e-7 && z <= box.CornerMax().Z() + 1e-7)
                smallest = std::min(smallest, 2 * surface.Cylinder().Radius());
        }
        require(std::isfinite(smallest), "No coaxial cylindrical face at the inspection section");
        *diameter = smallest;
        return 0;
    });
}

COMPAGO_API Document* compago_doc_create() noexcept
{
    return checked<Document*>(nullptr, [] { return new Document; });
}

COMPAGO_API int compago_doc_definition(Document* doc, const char* name, const TopoDS_Shape* shape) noexcept
{
    return checked(-1, [&] {
        const auto label = shape ? doc->tool->AddShape(*shape, false) : doc->tool->NewShape();
        TDataStd_Name::Set(label, TCollection_ExtendedString(name, true));
        doc->definitions.push_back(label);
        return static_cast<int>(doc->definitions.size()) - 1;
    });
}

COMPAGO_API int compago_doc_insert_z(Document* doc, int parent, int child,
                                  double x, double y, double z, double rotationZ) noexcept
{
    return checked(-1, [&] {
        gp_Trsf pose;
        pose.SetRotation(gp::OZ(), rotationZ);
        pose.SetTranslationPart(gp_Vec(x, y, z));
        const auto label = doc->tool->AddComponent(doc->definitions.at(parent),
            doc->definitions.at(child), TopLoc_Location(pose));
        require(!label.IsNull(), "XCAF insertion failed");
        return 0;
    });
}

COMPAGO_API int compago_step_write(Document* doc, const char* path) noexcept
{
    return checked(-1, [&] {
        doc->tool->UpdateAssemblies();
        STEPCAFControl_Writer writer;
        DESTEP_Parameters parameters;
        parameters.WriteSchema = DESTEP_Parameters::WriteMode_StepSchema_AP242DIS;
        require(writer.Transfer(doc->doc, parameters), "STEP transfer failed");
        require(writer.Write(path) == IFSelect_RetDone, "STEP write failed");
        return 0;
    });
}

COMPAGO_API StepTree* compago_step_read(const char* path) noexcept
{
    return checked<StepTree*>(nullptr, [&] {
        Document doc;
        STEPCAFControl_Reader reader;
        require(reader.ReadFile(path) == IFSelect_RetDone && reader.Transfer(doc.doc),
                "STEP round-trip reader failed");
        TDF_LabelSequence roots;
        doc.tool->GetFreeShapes(roots);
        require(roots.Length() == 1, "Expected one STEP root product");
        StepTree tree;
        visit(tree, doc.tool, roots.Value(1), gp_Trsf(), -1);
        return new StepTree(std::move(tree));
    });
}

COMPAGO_API int compago_tree_count(const StepTree* tree) noexcept
{
    return static_cast<int>(tree->nodes.size());
}

COMPAGO_API int compago_tree_node_pose(const StepTree* tree, int index, const char** name,
                                int* parent, int* id, int* assembly, double* x, double* y, double* z,
                                double* rotationZ) noexcept
{
    return checked(-1, [&] {
        const auto& node = tree->nodes.at(index);
        *name = node.name.c_str();
        *parent = node.parent;
        *id = node.definitionId;
        *assembly = node.assembly ? 1 : 0;
        *x = node.position.X();
        *y = node.position.Y();
        *z = node.position.Z();
        *rotationZ = node.rotationZ;
        return 0;
    });
}

COMPAGO_API TopoDS_Shape* compago_tree_shape(const StepTree* tree, int index) noexcept
{
    return checked<TopoDS_Shape*>(nullptr, [&] { return ownedShape(tree->nodes.at(index).shape); });
}
