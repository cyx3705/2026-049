cmake_minimum_required(VERSION 3.24)
project(OpenBearingCAD VERSION 0.1.0 LANGUAGES CXX)

find_package(OpenCASCADE 7.9.3 EXACT CONFIG REQUIRED COMPONENTS
    FoundationClasses ModelingData ModelingAlgorithms
    Visualization ApplicationFramework DataExchange)

set(ONDSEL_ROOT "" CACHE PATH "Optional prefix of an installed OndselSolver SDK")
if(ONDSEL_ROOT)
    find_path(ONDSEL_INCLUDE_DIR OndselSolver/ASMTAssembly.h
        PATHS "${ONDSEL_ROOT}/include" NO_DEFAULT_PATH REQUIRED)
    find_library(ONDSEL_LIBRARY OndselSolver
        PATHS "${ONDSEL_ROOT}/lib" "${ONDSEL_ROOT}/lib64" NO_DEFAULT_PATH REQUIRED)
    add_library(OndselSolver UNKNOWN IMPORTED)
    set_target_properties(OndselSolver PROPERTIES
        IMPORTED_LOCATION "${ONDSEL_LIBRARY}"
        INTERFACE_INCLUDE_DIRECTORIES "${ONDSEL_INCLUDE_DIR}")
else()
    include(FetchContent)
    set(ondsel_archive "${CMAKE_CURRENT_SOURCE_DIR}/third_party/OndselSolver-4be80e.tar.gz")
    if(NOT EXISTS "${ondsel_archive}")
        set(ondsel_archive "https://codeload.github.com/FreeCAD/OndselSolver/tar.gz/4be80eef02a3486cda0d78f3ccbb308d207a9639")
    endif()
    FetchContent_Declare(ondsel
        URL "${ondsel_archive}"
        URL_HASH SHA256=701a5b6814114d3bd358700b4308e0c75c8fe86d24400d5accde0f3c11e3580a
        DOWNLOAD_EXTRACT_TIMESTAMP FALSE)
    FetchContent_MakeAvailable(ondsel)
    target_include_directories(OndselSolver SYSTEM INTERFACE "${ondsel_SOURCE_DIR}")
endif()

add_executable(bearing049 src/main.cpp src/bearing.cpp src/solver.cpp)
target_compile_features(bearing049 PRIVATE cxx_std_17)
target_include_directories(bearing049 SYSTEM PRIVATE "${OpenCASCADE_INCLUDE_DIR}")
target_compile_definitions(bearing049 PRIVATE NOMINMAX)
target_link_libraries(bearing049 PRIVATE
    OndselSolver TKPrim TKBO TKTopAlgo TKBRep TKMath TKLCAF TKXCAF TKDESTEP)
if(MSVC)
    target_compile_options(bearing049 PRIVATE /W4 /utf-8 /permissive-)
else()
    target_compile_options(bearing049 PRIVATE -Wall -Wextra -Wpedantic)
endif()

include(CTest)
if(BUILD_TESTING)
    add_test(NAME bearing049_rebuild_and_step_roundtrip
        COMMAND bearing049 --verify "${CMAKE_CURRENT_BINARY_DIR}/verification")
endif()
