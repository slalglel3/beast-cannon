#!/usr/bin/env bash
set -euo pipefail

# Slice reference bottom HUD concept components via concept-asset (extract-backdrop + slice-9)
# AND generate crisp high-res eco-mecha HUD sprites, icons, weather icons, and props.

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PIPELINE_DIR="$(cd "${SCRIPT_DIR}/.." && pwd)"
RAW_HUD="${PIPELINE_DIR}/raw_assets/hud_concept_bottom.jpg"
HUD_OUT="${PIPELINE_DIR}/output/hud"
SLICED_DIR="${HUD_OUT}/sliced"
CONCEPT_ASSET="/home/slalglel/.local/bin/concept-asset"

mkdir -p "${SLICED_DIR}/panel_9patch" "${SLICED_DIR}/slot_9patch"

if [[ -f "${RAW_HUD}" ]]; then
  echo "[slice_hud_elements] Extracting bottom variant reference crops..."
  "${CONCEPT_ASSET}" extract-backdrop "${RAW_HUD}" "${SLICED_DIR}/ref_gear_dpad.png" \
    --crop 18 330 278 568 --bg-threshold 20 --defringe-radius 2 --pad 2 || true
  "${CONCEPT_ASSET}" extract-backdrop "${RAW_HUD}" "${SLICED_DIR}/ref_power_gauge.png" \
    --crop 266 354 756 466 --bg-threshold 20 --defringe-radius 2 --pad 2 || true
  "${CONCEPT_ASSET}" extract-backdrop "${RAW_HUD}" "${SLICED_DIR}/ref_orb.png" \
    --crop 742 326 1004 566 --bg-threshold 20 --defringe-radius 2 --pad 2 || true
  "${CONCEPT_ASSET}" extract-backdrop "${RAW_HUD}" "${SLICED_DIR}/ref_slot.png" \
    --crop 277 468 349 540 --bg-threshold 20 --defringe-radius 1 --pad 1 || true
fi

echo "[slice_hud_elements] Generating crisp high-res eco-mecha HUD, icons, weather, and props..."
python3 "${SCRIPT_DIR}/generate_hud_and_props.py" --pipeline-dir "${PIPELINE_DIR}"

echo "[slice_hud_elements] Running concept-asset slice-9 on generated panels & action slots..."
"${CONCEPT_ASSET}" slice-9 "${HUD_OUT}/panel_9patch.png" 24 24 24 24 "${SLICED_DIR}/panel_9patch"
"${CONCEPT_ASSET}" slice-9 "${HUD_OUT}/action_slot_frame.png" 22 22 22 22 "${SLICED_DIR}/slot_9patch"

echo "[slice_hud_elements] Complete."
