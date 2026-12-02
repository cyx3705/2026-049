#include "bearing.hpp"

#include <OndselSolver/ASMTAssembly.h>
#include <OndselSolver/ASMTFixedJoint.h>
#include <OndselSolver/ASMTMarker.h>
#include <OndselSolver/ASMTPart.h>
#include <OndselSolver/ASMTRevoluteJoint.h>
#include <OndselSolver/CREATE.h>

#include <gp_Pnt.hxx>
#include <gp_Quaternion.hxx>
#include <gp_Vec.hxx>

#include <algorithm>
#include <cmath>
#include <stdexcept>
#include <string>

namespace bearing049 {
namespace {

struct Reference {
    Body body;
    const char* name;
    double z;
};

struct Mate {
    const char* name;
    Reference a;
    Reference b;
    bool revolute = false;
};

struct Residual {
    double point = 0;
    double direction = 0;
};

constexpr const char* bodyNames[] = {"Base", "Housing", "OuterRing", "InnerRing", "Shaft", "RollingSet"};
constexpr std::size_t bodyNamesSize = sizeof(bodyNames) / sizeof(*bodyNames);
static_assert(bodyNamesSize == static_cast<std::size_t>(Body::Count));

gp_Trsf poseFromPart(MbD::ASMTPart& part)
{
    double x, y, z, qx, qy, qz, qw;
    part.getPosition3D(x, y, z);
    part.getQuarternions(qw, qx, qy, qz);
    gp_Trsf pose;
    pose.SetRotation(gp_Quaternion(qx, qy, qz, qw));
    pose.SetTranslationPart(gp_Vec(x, y, z));
    return pose;
}

std::string addMarker(MbD::ASMTSpatialContainer& owner, const Reference& ref)
{
    auto marker = MbD::CREATE<MbD::ASMTMarker>::With();
    marker->setName(ref.name);
    marker->setPosition3D(0, 0, ref.z);
    owner.addMarker(marker);
    const std::string prefix = "/BearingSeat/";
    return ref.body == Body::Ground ? prefix + ref.name
         : prefix + bodyNames[static_cast<std::size_t>(ref.body)] + "/" + ref.name;
}

Residual residuals(const std::array<Mate, 6>& mates, const Poses& poses)
{
    const auto pose = [&poses](const Reference& ref) {
        return ref.body == Body::Ground ? gp_Trsf() : poses.at(static_cast<std::size_t>(ref.body));
    };
    Residual errors;
    for (const auto& mate : mates) {
        const auto a = pose(mate.a);
        const auto b = pose(mate.b);
        const auto ap = gp_Pnt(0, 0, mate.a.z).Transformed(a);
        const auto bp = gp_Pnt(0, 0, mate.b.z).Transformed(b);
        errors.point = std::max(errors.point, ap.Distance(bp));
        const gp_Vec z(0, 0, 1);
        const gp_Vec x(1, 0, 0);
        errors.direction = std::max(errors.direction, (z.Transformed(a) - z.Transformed(b)).Magnitude());
        if (!mate.revolute) {
            errors.direction = std::max(errors.direction, (x.Transformed(a) - x.Transformed(b)).Magnitude());
        }
    }
    return errors;
}

}  // namespace

Solution solve(const Dimensions& d, double rotorYaw)
{
    const std::array<Mate, 6> mates{{
        {"GroundBase", {Body::Ground, "origin", 0}, {Body::Base, "mount", 0}},
        {"FlangeOnBase", {Body::Base, "base_top", 0}, {Body::Housing, "flange_bottom", 0}},
        {"OuterRingSeat", {Body::Housing, "seat_shoulder", d.seatZ},
                          {Body::OuterRing, "outer_lower_face", 0}},
        {"BearingRevolute", {Body::OuterRing, "outer_race_axis", d.ringWidth / 2},
                           {Body::InnerRing, "inner_race_axis", d.ringWidth / 2}, true},
        {"ShaftShoulderSeat", {Body::InnerRing, "inner_upper_face", d.ringWidth},
                             {Body::Shaft, "shaft_shoulder", d.journalLength}},
        {"RollingSetSnapshot", {Body::OuterRing, "pitch_plane", d.ringWidth / 2},
                               {Body::RollingSet, "pitch_origin", 0}},
    }};

    auto assembly = MbD::CREATE<MbD::ASMTAssembly>::With();
    assembly->setName("BearingSeat");
    assembly->setDebug(false);

    std::array<std::shared_ptr<MbD::ASMTPart>, bodyNamesSize> parts;
    const std::array<gp_Vec, bodyNamesSize> initialPositions{{
        {0.25, -0.50, 1.0}, {-1.0, 0.6, 2.0}, {1.2, 0.75, 10.0},
        {-0.8, 0.9, 14.0}, {1.0, -1.3, 3.0}, {-0.6, 0.4, 21.0},
    }};
    Poses initial;
    for (std::size_t i = 0; i < parts.size(); ++i) {
        auto part = MbD::CREATE<MbD::ASMTPart>::With();
        part->setName(bodyNames[i]);
        const auto& position = initialPositions[i];
        part->setPosition3D(position.X(), position.Y(), position.Z());
        const bool rotates = i == static_cast<std::size_t>(Body::InnerRing)
                          || i == static_cast<std::size_t>(Body::Shaft);
        const gp_Quaternion yaw(gp_Vec(0, 0, 1), rotates ? rotorYaw : 0.0);
        part->setQuarternions(yaw.W(), yaw.X(), yaw.Y(), yaw.Z());
        initial[i] = poseFromPart(*part);
        assembly->addPart(part);
        parts[i] = std::move(part);
    }

    const auto markerPath = [&](const Reference& ref) {
        MbD::ASMTSpatialContainer& owner = ref.body == Body::Ground
            ? static_cast<MbD::ASMTSpatialContainer&>(*assembly)
            : *parts.at(static_cast<std::size_t>(ref.body));
        return addMarker(owner, ref);
    };
    for (const auto& mate : mates) {
        std::shared_ptr<MbD::ASMTJoint> joint;
        if (mate.revolute) {
            joint = MbD::CREATE<MbD::ASMTRevoluteJoint>::With();
        } else {
            joint = MbD::CREATE<MbD::ASMTFixedJoint>::With();
        }
        joint->setName(mate.name);
        joint->setMarkerI(markerPath(mate.a));
        joint->setMarkerJ(markerPath(mate.b));
        assembly->addJoint(joint);
    }

    // Initial-position solution from the solver. The scene is rebuilt for each dimension and yaw.
    assembly->runPreDrag();

    Solution solved{};
    for (std::size_t i = 0; i < parts.size(); ++i) {
        solved.poses[i] = poseFromPart(*parts[i]);
    }
    const auto initialError = residuals(mates, initial);
    const auto error = residuals(mates, solved.poses);
    solved.maxPointResidual = error.point;
    solved.maxDirectionResidual = error.direction;
    solved.initialMaxPointResidual = initialError.point;
    const auto shaftX = gp_Vec(1, 0, 0).Transformed(solved.pose(Body::Shaft));
    solved.shaftYaw = std::atan2(shaftX.Y(), shaftX.X());
    if (!(initialError.point > 0.5 && error.point < fitTolerance && error.direction < fitTolerance)) {
        throw std::runtime_error("Ondsel mate residual above tolerance");
    }
    return solved;
}

}  // namespace bearing049
