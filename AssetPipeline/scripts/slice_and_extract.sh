#!/usr/bin/env bash
set -euo pipefail

# Slice all 12 robot cells from AssetPipeline/raw_assets/animal_robots_12.jpg
# using offline concept-asset extract-backdrop (and extract_shark_water.py for Shark).
# Outputs reference cutouts to AssetPipeline/output/ref_extract/.

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PIPELINE_DIR="$(cd "${SCRIPT_DIR}/.." && pwd)"
SPEC="${PIPELINE_DIR}/specs/robot_cells.json"
RAW_SHEET="${PIPELINE_DIR}/raw_assets/animal_robots_12.jpg"
OUT_DIR="${PIPELINE_DIR}/output/ref_extract"
CONCEPT_ASSET="/home/slalglel/.local/bin/concept-asset"

mkdir -p "${OUT_DIR}"

if [[ ! -f "${RAW_SHEET}" ]]; then
  echo "ERROR: Missing source sheet: ${RAW_SHEET}" >&2
  exit 1
fi

python3 - "${SPEC}" "${RAW_SHEET}" "${OUT_DIR}" "${CONCEPT_ASSET}" "${SCRIPT_DIR}" <<'PY'
import json
import subprocess
import sys
from pathlib import Path

spec_path = Path(sys.argv[1])
raw_sheet = Path(sys.argv[2])
out_dir = Path(sys.argv[3])
concept_asset = sys.argv[4]
script_dir = Path(sys.argv[5])

spec = json.loads(spec_path.read_text(encoding="utf-8"))
for cell in spec["cells"]:
    cid = cell["id"]
    x0, y0, x1, y1 = cell["crop"]
    out_png = out_dir / f"{cid}.png"
    if cell.get("extractor") == "shark_water":
        cmd = [
            "python3",
            str(script_dir / "extract_shark_water.py"),
            str(raw_sheet),
            str(out_png),
            "--crop", str(x0), str(y0), str(x1), str(y1),
        ]
    else:
        cmd = [
            concept_asset,
            "extract-backdrop",
            str(raw_sheet),
            str(out_png),
            "--crop", str(x0), str(y0), str(x1), str(y1),
            "--bg-threshold", str(cell.get("bg_threshold", 24)),
            "--remove-floor-shadow",
            "--shadow-y-ratio", str(cell.get("shadow_y_ratio", 0.80)),
            "--defringe-radius", "2",
            "--pad", "4",
            "--pivot-mode", "bottom_center",
        ]
    print(f"[slice_and_extract] {cid} ({x0},{y0},{x1},{y1}) -> {out_png.name}")
    subprocess.run(cmd, check=True)

print(f"[slice_and_extract] Done. Extracted {len(spec['cells'])} cells into {out_dir}")
PY
