#include "bearing.hpp"

#include <BRepAdaptor_Surface.hxx>
#include <BRepAlgoAPI_Common.hxx>
#include <BRepAlgoAPI_Cut.hxx>
#include <BRepAlgoAPI_Fuse.hxx>
#include <BRepBndLib.hxx>
#include <BRepCheck_Analyzer.hxx>
#include <BRepGProp.hxx>
#include <BRepPrimAPI_MakeBox.hxx>
#include <BRepPrimAPI_MakeCylinder.hxx>
#include <BRepPrimAPI_MakeSphere.hxx>
#include <BRepPrimAPI_MakeTorus.hxx>
#include <Bnd_Box.hxx>
#include <DESTEP_Parameters.hxx>
#include <GProp_GProps.hxx>
#include <STEPCAFControl_Reader.hxx>
#include <STEPCAFControl_Writer.hxx>
#include <TCollection_AsciiString.hxx>
#include <TDataStd_Name.hxx>
#include <TDF_Tool.hxx>
#include <TDocStd_Document.hxx>
#include <TopExp_Explorer.hxx>
#include <TopoDS.hxx>
#include <XCAFDoc_DocumentTool.hxx>
#include <XCAFDoc_ShapeTool.hxx>
#include <gp_Ax2.hxx>
#include <gp_Cylinder.hxx>
#include <gp_Pnt.hxx>
#include <gp_Vec.hxx>

#include <algorithm>
#include <cmath>
#include <limits>
#include <map>
#include <set>
#include <stdexcept>
#include <string>
#include <vector>

namespace bearing049 {
namespace {

constexpr double throughDiameter = 38.0;
constexpr double innerRaceDiameter = 36.0;
constexpr double outerRaceBore = 44.0;
constexpr double positiveVolumeTolerance = 1e-5;

struct Part {
    const char* name;
    TopoDS_Shape shape;
    gp_Trsf pose;
};

struct AssemblyInspection {
    int assemblyCount = 0;
    int leafCount = 0;
    std::set<std::string> definitions;
    std::map<std::string, std::vector<Part>> leaves;
    std::map<std::string, int> assemblies;
};

void require(bool ok, const std::string& message)
{
    if (!ok) {
        throw std::runtime_error(message);
    }
}

gp_Trsf translation(double x, double y, double z)
{
    gp_Trsf t;
    t.SetTranslation(gp_Vec(x, y, z));
    return t;
}

TopoDS_Shape cylinder(double diameter, double z, double height, double x = 0, double y = 0)
{
    return BRepPrimAPI_MakeCylinder(
        gp_Ax2(gp_Pnt(x, y, z), gp_Dir(0, 0, 1)), diameter / 2, height).Shape();
}

TopoDS_Shape cut(const TopoDS_Shape& part, const TopoDS_Shape& tool)
{
    BRepAlgoAPI_Cut op(part, tool);
    require(op.IsDone() && !op.HasErrors(), "OCCT cut failed");
    return op.Shape();
}

TopoDS_Shape fuse(const TopoDS_Shape& a, const TopoDS_Shape& b)
{
    BRepAlgoAPI_Fuse op(a, b);
    require(op.IsDone() && !op.HasErrors(), "OCCT fuse failed");
    return op.Shape();
}

TopoDS_Shape drillMountingPattern(TopoDS_Shape part, double z, double height)
{
    for (double x : {-28.0, 28.0}) {
        for (double y : {-28.0, 28.0}) {
            part = cut(part, cylinder(7.0, z, height, x, y));
        }
    }
    return part;
}

TopoDS_Shape makeBase()
{
    auto plate = BRepPrimAPI_MakeBox(gp_Pnt(-50, -45, -10), 100, 90, 10).Shape();
    return drillMountingPattern(cut(plate, cylinder(throughDiameter, -11, 12)), -11, 12);
}

TopoDS_Shape makeHousing()
{
    auto flange = BRepPrimAPI_MakeBox(gp_Pnt(-40, -40, 0), 80, 80, 8).Shape();
    auto housing = fuse(flange, cylinder(66.0, 8, 24));
    housing = cut(housing, cylinder(throughDiameter, -1, 34));
    housing = cut(housing, cylinder(Dimensions::housingSeatDiameter, Dimensions::seatZ, 21));
    return drillMountingPattern(housing, -1, 10);
}

TopoDS_Shape makeRing(double outside, double bore)
{
    auto ring = cut(cylinder(outside, 0, Dimensions::ringWidth),
                    cylinder(bore, -1, Dimensions::ringWidth + 2));
    const auto track = BRepPrimAPI_MakeTorus(
        gp_Ax2(gp_Pnt(0, 0, Dimensions::ringWidth / 2), gp_Dir(0, 0, 1)),
        Dimensions::ballPitchRadius, Dimensions::raceRadius).Shape();
    return cut(ring, track);
}

double volume(const TopoDS_Shape& shape)
{
    GProp_GProps props;
    BRepGProp::VolumeProperties(shape, props, true);
    return props.Mass();
}

void checkPart(const Part& part)
{
    require(!part.shape.IsNull() && BRepCheck_Analyzer(part.shape).IsValid(),
            std::string(part.name) + ": invalid B-rep");
    TopExp_Explorer solid(part.shape, TopAbs_SOLID);
    require(solid.More() && volume(part.shape) > 0,
            std::string(part.name) + ": missing positive-volume solid");
    solid.Next();
    require(!solid.More(), std::string(part.name) + ": expected one solid");
}

double axialCylinder(const TopoDS_Shape& shape, double z, bool smallest)
{
    double result = smallest ? std::numeric_limits<double>::infinity() : 0;
    for (TopExp_Explorer face(shape, TopAbs_FACE); face.More(); face.Next()) {
        BRepAdaptor_Surface surface(TopoDS::Face(face.Current()));
        if (surface.GetType() != GeomAbs_Cylinder) {
            continue;
        }
        const auto axis = surface.Cylinder().Axis();
        if (std::hypot(axis.Location().X(), axis.Location().Y()) > fitTolerance
            || std::abs(std::abs(axis.Direction().Z()) - 1.0) > fitTolerance) {
            continue;
        }
        Bnd_Box bounds;
        BRepBndLib::Add(face.Current(), bounds, false);
        if (z < bounds.CornerMin().Z() || z > bounds.CornerMax().Z()) {
            continue;
        }
        const double diameter = 2 * surface.Cylinder().Radius();
        result = smallest ? std::min(result, diameter) : std::max(result, diameter);
    }
    require(std::isfinite(result) && result > 0, "No coaxial cylinder at inspection section");
    return result;
}

double maximumInterference(const std::vector<Part>& parts)
{
    std::vector<TopoDS_Shape> world;
    std::vector<Bnd_Box> boxes;
    for (const auto& part : parts) {
        world.push_back(part.shape.Moved(TopLoc_Location(part.pose)));
        Bnd_Box box;
        BRepBndLib::Add(world.back(), box, false);
        boxes.push_back(box);
    }

    double maximum = 0;
    for (std::size_t i = 0; i < parts.size(); ++i) {
        for (std::size_t j = i + 1; j < parts.size(); ++j) {
            if (boxes[i].IsOut(boxes[j])) {
                continue;
            }
            BRepAlgoAPI_Common common(world[i], world[j]);
            require(common.IsDone() && !common.HasErrors(),
                    std::string("Interference check failed for ") + parts[i].name + "/" + parts[j].name);
            const double overlap = std::abs(volume(common.Shape()));
            require(overlap <= positiveVolumeTolerance,
                    std::string("Positive-volume interference: ") + parts[i].name + "/" + parts[j].name);
            maximum = std::max(maximum, overlap);
        }
    }
    return maximum;
}

std::string labelName(const TDF_Label& label)
{
    Handle(TDataStd_Name) name;
    require(label.FindAttribute(TDataStd_Name::GetID(), name), "Unnamed STEP product");
    return TCollection_AsciiString(name->Get()).ToCString();
}

void visit(const Handle(XCAFDoc_ShapeTool)& tool, const TDF_Label& definition, const gp_Trsf& pose,
           const std::string& parent, AssemblyInspection& tree)
{
    const auto name = labelName(definition);
    const auto path = parent + "/" + name;
    if (!tool->IsAssembly(definition)) {
        ++tree.leafCount;
        TCollection_AsciiString entry;
        TDF_Tool::Entry(definition, entry);
        tree.definitions.insert(entry.ToCString());
        tree.leaves[path].push_back({nullptr, tool->GetShape(definition), pose});
        return;
    }

    ++tree.assemblyCount;
    TDF_LabelSequence children;
    require(tool->GetComponents(definition, children), "Missing STEP assembly components");
    tree.assemblies.emplace(path, children.Length());
    for (int i = 1; i <= children.Length(); ++i) {
        const auto& occurrence = children.Value(i);
        TDF_Label target;
        require(tool->GetReferredShape(occurrence, target), "STEP component is not an occurrence");
        visit(tool, target, pose * tool->GetLocation(occurrence).Transformation(), path, tree);
    }
}

void checkRoundTripPart(const AssemblyInspection& tree, const std::string& path,
                        const Part& expected)
{
    const auto found = tree.leaves.find(path);
    require(found != tree.leaves.end(), "STEP leaf missing: " + path);
    const auto matches = [&expected](const Part& actual) {
        return gp_Pnt(0, 0, 0).Transformed(actual.pose)
                   .Distance(gp_Pnt(0, 0, 0).Transformed(expected.pose)) < fitTolerance
            && (gp_Vec(1, 0, 0).Transformed(actual.pose) - gp_Vec(1, 0, 0).Transformed(expected.pose))
                   .Magnitude() < fitTolerance
            && (gp_Vec(0, 0, 1).Transformed(actual.pose) - gp_Vec(0, 0, 1).Transformed(expected.pose))
                   .Magnitude() < fitTolerance
            && !actual.shape.IsNull() && BRepCheck_Analyzer(actual.shape).IsValid()
            && std::abs(volume(actual.shape) - volume(expected.shape)) < 1e-4;
    };
    require(std::any_of(found->second.begin(), found->second.end(), matches),
            "STEP pose or solid changed: " + path);
}

AssemblyInspection writeAndReadStep(const std::filesystem::path& output,
                                    const std::vector<Part>& parts, const Solution& solved)
{
    Handle(TDocStd_Document) doc = new TDocStd_Document("BinXCAF");
    auto tool = XCAFDoc_DocumentTool::ShapeTool(doc->Main());
    const auto assembly = [&tool](const char* name) {
        auto label = tool->NewShape();
        TDataStd_Name::Set(label, name);
        return label;
    };
    const auto root = assembly("BearingPedestal");
    const auto support = assembly("HousingModule");
    const auto rotor = assembly("RotorModule");
    const auto rollingSet = assembly("RollingSet");
    const auto supportPose = solved.pose(Body::Housing);
    const auto rotorPose = solved.pose(Body::InnerRing);
    const auto rollingPose = solved.pose(Body::RollingSet);
    tool->AddComponent(root, support, TopLoc_Location(supportPose));
    tool->AddComponent(root, rotor, TopLoc_Location(rotorPose));
    tool->AddComponent(root, rollingSet, TopLoc_Location(rollingPose));

    const auto addPart = [&tool](const TDF_Label& parent, const Part& part, const gp_Trsf& parentPose) {
        auto label = tool->AddShape(part.shape, false);
        TDataStd_Name::Set(label, part.name);
        tool->AddComponent(parent, label, TopLoc_Location(parentPose.Inverted() * part.pose));
        return label;
    };
    addPart(root, parts[0], gp_Trsf());
    addPart(support, parts[1], supportPose);
    addPart(support, parts[2], supportPose);
    addPart(rotor, parts[3], rotorPose);
    addPart(rotor, parts[4], rotorPose);
    const auto ball = addPart(rollingSet, parts[5], rollingPose);
    for (std::size_t i = 6; i < parts.size(); ++i) {
        tool->AddComponent(rollingSet, ball, TopLoc_Location(rollingPose.Inverted() * parts[i].pose));
    }
    tool->UpdateAssemblies();

    STEPCAFControl_Writer writer;
    DESTEP_Parameters parameters;
    parameters.WriteSchema = DESTEP_Parameters::WriteMode_StepSchema_AP242DIS;
    const auto utf8 = output.u8string();
    const std::string path(utf8.begin(), utf8.end());
    require(writer.Transfer(doc, parameters), "AP242 transfer failed");
    require(writer.Write(path.c_str()) == IFSelect_RetDone, "AP242 write failed");

    Handle(TDocStd_Document) restored = new TDocStd_Document("BinXCAF");
    STEPCAFControl_Reader reader;
    require(reader.ReadFile(path.c_str()) == IFSelect_RetDone && reader.Transfer(restored),
            "AP242 round-trip reader failed");
    auto readTool = XCAFDoc_DocumentTool::ShapeTool(restored->Main());
    TDF_LabelSequence roots;
    readTool->GetFreeShapes(roots);
    require(roots.Length() == 1, "STEP must retain exactly one root assembly");

    AssemblyInspection tree;
    visit(readTool, roots.Value(1), gp_Trsf(), "", tree);
    const std::string rootPath = "/BearingPedestal";
    const std::map<std::string, int> expectedAssemblies{
        {rootPath, 4}, {rootPath + "/HousingModule", 2},
        {rootPath + "/RotorModule", 2}, {rootPath + "/RollingSet", ballCount}};
    require(tree.assemblies == expectedAssemblies && tree.assemblyCount == 4
            && tree.leafCount == 5 + ballCount && tree.definitions.size() == 6,
            "STEP assembly tree, occurrence count, or reused definitions changed");
    const std::array<std::string, 5> parentPaths{
        rootPath, rootPath + "/HousingModule", rootPath + "/HousingModule",
        rootPath + "/RotorModule", rootPath + "/RotorModule"};
    for (std::size_t i = 0; i < parentPaths.size(); ++i) {
        checkRoundTripPart(tree, parentPaths[i] + "/" + parts[i].name, parts[i]);
    }
    const auto ballPath = rootPath + "/RollingSet/Ball";
    require(tree.leaves.at(ballPath).size() == ballCount, "STEP lost repeated ball occurrences");
    for (std::size_t i = 5; i < parts.size(); ++i) {
        checkRoundTripPart(tree, ballPath, parts[i]);
    }
    return tree;
}

}  // namespace

Dimensions::Dimensions(double diameter)
    : shaftDiameter(diameter), journalLength(30.0 + 0.4 * (diameter - 20.0)),
      innerBoreDiameter(diameter + 0.02)
{
    require(std::isfinite(diameter) && diameter >= 18.0 && diameter <= 26.0,
            "Shaft diameter must be between 18 and 26 mm");
}

BuildResult build(double diameter, const std::filesystem::path& output)
{
    const Dimensions d(diameter);
    const auto solved = solve(d, 0.25);
    const auto turned = solve(d, 0.85);
    const double travel = std::abs(std::remainder(turned.shaftYaw - solved.shaftYaw, 2 * pi));
    require(travel > 0.45 && travel < 0.75, "Revolute joint did not retain shaft rotation");
    const double shaftZ = solved.pose(Body::Shaft).TranslationPart().Z();
    require(std::abs(shaftZ - (d.seatZ + d.ringWidth - d.journalLength)) < fitTolerance,
            "Solved shaft shoulder is not seated");

    const auto shaft = fuse(cylinder(d.shaftDiameter, 0, d.journalLength),
                            cylinder(30.0, d.journalLength, 15));
    std::vector<Part> parts{
        {"BasePlate", makeBase(), solved.pose(Body::Base)},
        {"FlangedHousing", makeHousing(), solved.pose(Body::Housing)},
        {"OuterRing", makeRing(d.bearingOuterDiameter, outerRaceBore), solved.pose(Body::OuterRing)},
        {"InnerRing", makeRing(innerRaceDiameter, d.innerBoreDiameter), solved.pose(Body::InnerRing)},
        {"SteppedShaft", shaft, solved.pose(Body::Shaft)},
    };
    const auto ball = BRepPrimAPI_MakeSphere(d.ballRadius).Shape();
    for (int i = 0; i < ballCount; ++i) {
        const double angle = 2 * pi * i / ballCount;
        parts.push_back({"Ball", ball, solved.pose(Body::RollingSet) * translation(
            d.ballPitchRadius * std::cos(angle), d.ballPitchRadius * std::sin(angle), 0)});
    }
    for (const auto& part : parts) {
        checkPart(part);
    }

    const double shaftDia = axialCylinder(parts[4].shape, 8, true);
    const double innerDia = axialCylinder(parts[3].shape, 2, true);
    const double outerDia = axialCylinder(parts[2].shape, 2, false);
    const double housingDia = axialCylinder(parts[1].shape, 16, true);
    require(std::abs(shaftDia - d.shaftDiameter) < fitTolerance
            && std::abs(innerDia - shaftDia - 0.02) < fitTolerance
            && std::abs(housingDia - outerDia - 0.04) < fitTolerance,
            "Measured B-rep shaft or housing fit is outside its design clearance");

    const double overlap = maximumInterference(parts);
    const auto tree = writeAndReadStep(output, parts, solved);
    return {shaftDia, innerDia, outerDia, housingDia, volume(shaft), volume(parts[3].shape),
            shaftZ, solved.maxPointResidual, solved.maxDirectionResidual, solved.initialMaxPointResidual,
            travel, overlap, tree.assemblyCount, tree.leafCount, static_cast<int>(tree.definitions.size())};
}

}  // namespace bearing049
