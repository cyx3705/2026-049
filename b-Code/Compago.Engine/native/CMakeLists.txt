cmake_minimum_required(VERSION 3.22)
project(CompagoOcct LANGUAGES CXX)

find_package(OpenCASCADE 7.9.3 EXACT CONFIG REQUIRED COMPONENTS
    FoundationClasses ModelingData ModelingAlgorithms
    Visualization ApplicationFramework DataExchange)

add_library(compago_occt SHARED bridge.cpp)
target_compile_features(compago_occt PRIVATE cxx_std_17)
target_include_directories(compago_occt SYSTEM PRIVATE "${OpenCASCADE_INCLUDE_DIR}")
target_compile_definitions(compago_occt PRIVATE NOMINMAX)
target_link_libraries(compago_occt PRIVATE TKPrim TKBO TKOffset TKTopAlgo TKGeomAlgo TKFillet TKShHealing TKBRep TKMath TKLCAF TKXCAF TKDESTEP TKHLR TKMesh)
if(MSVC)
    target_compile_options(compago_occt PRIVATE /W4 /utf-8)
else()
    target_compile_options(compago_occt PRIVATE -Wall -Wextra -Wpedantic)
endif()

if(CMAKE_SYSTEM_NAME STREQUAL "Linux")
    set_target_properties(compago_occt PROPERTIES INSTALL_RPATH "$ORIGIN")
    install(TARGETS compago_occt LIBRARY DESTINATION .)
endif()
