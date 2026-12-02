#include "bearing.hpp"

#include <Standard_Failure.hxx>
#include <Standard_Version.hxx>

#include <cmath>
#include <exception>
#include <fstream>
#include <iomanip>
#include <iostream>
#include <stdexcept>
#include <string>

namespace {

using bearing049::BuildResult;
namespace fs = std::filesystem;

void report(std::ostream& out, const std::string& label, const BuildResult& result)
{
    out << label << '\n'
        << std::fixed << std::setprecision(6)
        << "  shaft_journal_mm:   " << result.shaftDiameter << '\n'
        << "  inner_ring_bore_mm: " << result.innerBoreDiameter << '\n'
        << "  shaft_fit_clearance_mm: " << result.innerBoreDiameter - result.shaftDiameter << '\n'
        << "  outer_ring_od_mm:   " << result.outerRingDiameter << '\n'
        << "  housing_bore_mm:    " << result.housingSeatDiameter << '\n'
        << "  housing_fit_clearance_mm: " << result.housingSeatDiameter - result.outerRingDiameter << '\n'
        << "  shaft_world_z_mm:   " << result.shaftOriginZ << '\n'
        << "  shaft_volume_mm3:   " << result.shaftVolume << '\n'
        << "  inner_ring_volume_mm3: " << result.innerRingVolume << '\n'
        << "  initial_max_mate_residual_mm: " << result.initialJointPointResidual << '\n'
        << std::scientific << std::setprecision(6)
        << "  solved_max_mate_residual_mm:   " << result.jointPointResidual << '\n'
        << "  solved_max_direction_error:   " << result.jointDirectionResidual << '\n'
        << "  max_interference_mm3: " << result.maximumInterference << '\n'
        << std::fixed << std::setprecision(6)
        << "  verified_revolute_travel_rad: " << result.rotorYawTravel << '\n'
        << "  step_readback: " << result.assemblyCount << " assembly nodes; "
        << result.leafCount << " solid occurrences; " << result.uniquePartCount << " part definitions\n";
}

void verify(const fs::path& directory)
{
    fs::create_directories(directory);
    const auto initial = bearing049::build(20, directory / "bearing-d20.step");
    const auto rebuilt = bearing049::build(25, directory / "bearing-d25.step");
    if (std::abs(rebuilt.shaftDiameter - initial.shaftDiameter - 5.0) > bearing049::fitTolerance
        || std::abs(rebuilt.innerBoreDiameter - initial.innerBoreDiameter - 5.0) > bearing049::fitTolerance
        || std::abs(rebuilt.shaftOriginZ - initial.shaftOriginZ + 2.0) > bearing049::fitTolerance
        || rebuilt.shaftVolume <= initial.shaftVolume
        || rebuilt.innerRingVolume >= initial.innerRingVolume) {
        throw std::runtime_error("Dimension change did not rebuild both solids and solve the new shaft position");
    }

    std::ofstream file(directory / "verification.txt");
    file << "Project 049 / OCCT " << OCC_VERSION_COMPLETE << " / OndselSolver\n";
    report(file, "Baseline D20 (bearing-d20.step)", initial);
    report(file, "Rebuilt D25 (bearing-d25.step)", rebuilt);
    file << "PASS: both builds solved, validated, exported as AP242 and read back.\n";
    file.close();
    if (!file) {
        throw std::runtime_error("Could not save verification.txt");
    }
    report(std::cout, "D20", initial);
    report(std::cout, "D25", rebuilt);
    std::cout << "PASS: rebuild and STEP round-trip\n";
}

template<class Character>
int run(int argc, Character** argv)
{
    try {
        if (argc == 3 && fs::path(argv[1]) == "--verify") {
            verify(fs::path(argv[2]));
            return 0;
        }
        if (argc == 5 && fs::path(argv[1]) == "--diameter" && fs::path(argv[3]) == "--out") {
            std::size_t consumed = 0;
            const auto value = fs::path(argv[2]).string();
            const double diameter = std::stod(value, &consumed);
            if (consumed != value.size()) {
                throw std::runtime_error("Invalid diameter");
            }
            const fs::path output(argv[4]);
            if (output.has_parent_path()) {
                fs::create_directories(output.parent_path());
            }
            report(std::cout, "Custom build", bearing049::build(diameter, output));
            return 0;
        }
        std::cerr << "Usage: bearing049 --verify <directory>\n"
                  << "       bearing049 --diameter <mm> --out <path.step>\n";
        return 2;
    } catch (const Standard_Failure& error) {
        std::cerr << "OCCT error: " << error.GetMessageString() << '\n';
    } catch (const std::exception& error) {
        std::cerr << "Error: " << error.what() << '\n';
    }
    return 1;
}

}  // namespace

#ifdef _MSC_VER
int wmain(int argc, wchar_t** argv) { return run(argc, argv); }
#else
int main(int argc, char** argv) { return run(argc, argv); }
#endif
