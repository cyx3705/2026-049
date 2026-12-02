#pragma once

#include <gp_Trsf.hxx>

#include <array>
#include <cstddef>
#include <filesystem>

namespace bearing049 {

inline constexpr double pi = 3.14159265358979323846;
inline constexpr int ballCount = 8;
inline constexpr double fitTolerance = 1e-5;

struct Dimensions {
    double shaftDiameter;
    double journalLength;
    double innerBoreDiameter;
    static constexpr double bearingOuterDiameter = 52.0;
    static constexpr double housingSeatDiameter = 52.04;
    static constexpr double seatZ = 12.0;
    static constexpr double ringWidth = 16.0;
    static constexpr double ballPitchRadius = 20.0;
    static constexpr double ballRadius = 2.6;
    static constexpr double raceRadius = 2.62;

    explicit Dimensions(double diameter);
};

enum class Body : std::size_t { Base, Housing, OuterRing, InnerRing, Shaft, RollingSet, Count, Ground };
using Poses = std::array<gp_Trsf, static_cast<std::size_t>(Body::Count)>;

struct Solution {
    Poses poses;
    double maxPointResidual;
    double maxDirectionResidual;
    double initialMaxPointResidual;
    double shaftYaw;

    const gp_Trsf& pose(Body body) const { return poses.at(static_cast<std::size_t>(body)); }
};

Solution solve(const Dimensions& dimensions, double rotorYaw);

struct BuildResult {
    double shaftDiameter;
    double innerBoreDiameter;
    double outerRingDiameter;
    double housingSeatDiameter;
    double shaftVolume;
    double innerRingVolume;
    double shaftOriginZ;
    double jointPointResidual;
    double jointDirectionResidual;
    double initialJointPointResidual;
    double rotorYawTravel;
    double maximumInterference;
    int assemblyCount;
    int leafCount;
    int uniquePartCount;
};

BuildResult build(double diameter, const std::filesystem::path& output);

}  // namespace bearing049
