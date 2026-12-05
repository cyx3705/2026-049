#!/usr/bin/env bash
set -euo pipefail

if [[ $# != 2 ]]; then
    echo "Usage: $0 <Compago.nupkg> <output directory>" >&2
    exit 2
fi
if [[ $(uname -s) != Linux || $(uname -m) != x86_64 ]]; then
    echo "Verify the Compago Linux candidate on Linux x86_64." >&2
    exit 2
fi

output=$(realpath -m -- "$2")
mkdir -p -- "$output"
package=$(mktemp -d "$output/package.XXXXXX")
python3 -m zipfile -e "$1" "$package"
engine="$package/engine"
step="$package/eu-40-slot8-M6.step"
report="$package/eu-40-slot8-M6.json"
env -u LD_LIBRARY_PATH dotnet "$engine/Compago.Engine.dll" \
    --build-profile-t-nut-report eu 40 8 6 "$step" "$report"
env -u LD_LIBRARY_PATH dotnet "$engine/Compago.Engine.dll" \
    --mesh-step "$step" "$package/eu-40-slot8-M6.stl"
python3 - "$report" <<'PY'
import json
import sys
from pathlib import Path

report = json.loads(Path(sys.argv[1]).read_text(encoding="utf-8"))
measured = report["readback"]
expected = {
    "solid_count": 1,
    "length_mm": 19.5,
    "width_mm": 8,
    "height_mm": 8,
    "bore_envelope_mm": 6,
}
if report["model"] != "t-nut-eu-40-slot8-M6" or any(
    measured[key] != value for key, value in expected.items()
):
    raise SystemExit(f"Unexpected STEP readback: {report}")
print(f"PASS {report['model']}: {measured}")
PY
