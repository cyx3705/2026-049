#!/usr/bin/env bash
set -euo pipefail

if [[ $# != 3 ]]; then
    echo "Usage: $0 <OCCT-7.9.3 source directory> <Linux build directory> <runtime output directory>" >&2
    exit 2
fi
if [[ $(uname -s) != Linux || $(uname -m) != x86_64 ]]; then
    echo "Build the Compago Linux runtime on Linux x86_64." >&2
    exit 2
fi

source=$(realpath -- "$1")
build=$(realpath -m -- "$2")
runtime=$(realpath -m -- "$3")
engine=$(realpath -- "$(dirname -- "$0")/../../Compago.Engine")
sdk="$build/occt-sdk"

# These are the bridge's libraries. OCCT expands the list with their transitive toolkits.
toolkits='TKPrim TKBO TKOffset TKTopAlgo TKGeomAlgo TKFillet TKShHealing TKBRep TKMath TKLCAF TKXCAF TKDESTEP TKHLR TKMesh'
# OCCT exports its CMake configuration for Release. Optimize for package size.
cmake -S "$source" -B "$build/occt" \
    -DCMAKE_BUILD_TYPE=Release '-DCMAKE_CXX_FLAGS_RELEASE=-Os -DNDEBUG' \
    '-DCMAKE_C_FLAGS_RELEASE=-Os -DNDEBUG' -DINSTALL_DIR="$sdk" -DINSTALL_DIR_LAYOUT=Unix \
    -DCMAKE_INSTALL_PREFIX="$sdk" '-DCMAKE_INSTALL_RPATH=$ORIGIN' \
    -DBUILD_LIBRARY_TYPE=Shared -DBUILD_DOC_Overview=OFF \
    -DBUILD_MODULE_FoundationClasses=OFF -DBUILD_MODULE_ModelingData=OFF \
    -DBUILD_MODULE_ModelingAlgorithms=OFF -DBUILD_MODULE_Visualization=OFF \
    -DBUILD_MODULE_ApplicationFramework=OFF -DBUILD_MODULE_DataExchange=OFF \
    -DBUILD_MODULE_Draw=OFF "-DBUILD_ADDITIONAL_TOOLKITS=$toolkits" \
    -DUSE_FREETYPE=OFF -DUSE_XLIB=OFF -DUSE_OPENGL=OFF -DUSE_GLES2=OFF \
    -DUSE_TBB=OFF -DUSE_FREEIMAGE=OFF -DUSE_FFMPEG=OFF -DUSE_VTK=OFF
cmake --build "$build/occt" --parallel "${CMAKE_BUILD_PARALLEL_LEVEL:-$(nproc)}"
cmake --install "$build/occt" --strip

config=$(find "$sdk" -type f -name OpenCASCADEConfig.cmake -print -quit)
[[ -n $config ]] || { echo "OCCT did not install its CMake SDK." >&2; exit 1; }
cmake -S "$engine/native" -B "$build/bridge" -DCMAKE_BUILD_TYPE=Release \
    "-DOpenCASCADE_DIR=$(dirname -- "$config")"
cmake --build "$build/bridge" --parallel
cmake --install "$build/bridge" --prefix "$build/bridge-runtime" --strip

bridge="$build/bridge-runtime/libcompago_occt.so"
kernel=$(find "$sdk" -type f -name 'libTKernel.so.7.9.3' -print -quit)
[[ -n $kernel ]] || { echo "OCCT 7.9.3 shared libraries were not installed." >&2; exit 1; }
dependencies=$(LC_ALL=C LD_LIBRARY_PATH="$(dirname -- "$kernel")" ldd "$bridge")
if grep -q 'not found' <<< "$dependencies"; then
    printf '%s\n' "$dependencies" >&2
    exit 1
fi
mkdir -p -- "$runtime"
install -m 644 -- "$bridge" "$runtime/libcompago_occt.so"
while read -r name _ path _; do
    case "$name" in
        libTK*.so.7.9) install -m 644 -- "$path" "$runtime/$name" ;;
    esac
done <<< "$dependencies"

# Verify the copied files with no SDK path in the loader environment.
redistributed=$(env -u LD_LIBRARY_PATH LC_ALL=C ldd "$runtime/libcompago_occt.so")
while read -r name _ path _; do
    case "$name" in
        libTK*.so.7.9)
            [[ "$path" == "$runtime/$name" ]] || { echo "Unbundled OCCT dependency: $name" >&2; exit 1; }
            ;;
        linux-vdso.so.1|ld-linux-x86-64.so.2|*/ld-linux-x86-64.so.2|libc.so.6|libm.so.6|libgcc_s.so.1|libstdc++.so.6|libdl.so.2|libpthread.so.0|librt.so.1|"") ;;
        *) echo "Unexpected Linux runtime dependency: $name" >&2; exit 1 ;;
    esac
done <<< "$redistributed"
printf '%s\n' "$redistributed"
