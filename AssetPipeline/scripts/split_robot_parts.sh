#!/usr/bin/env bash
set -euo pipefail

# Offline part-splitting & rig manifest helper for Beast Cannon robots.
# Uses concept-asset split-parts whenever polygon specs exist in specs/split_parts/<id>.json,
# otherwise validates high-res pre-separated parts in output/robots/<id>/.

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PIPELINE_DIR="$(cd "${SCRIPT_DIR}/.." && pwd)"
PARTS_SPEC_DIR="${PIPELINE_DIR}/specs/split_parts"
PIVOTS_DIR="${PIPELINE_DIR}/specs/pivots"
REF_DIR="${PIPELINE_DIR}/output/ref_extract"
ROBOTS_DIR="${PIPELINE_DIR}/output/robots"
CONCEPT_ASSET="/home/slalglel/.local/bin/concept-asset"

mkdir -p "${PARTS_SPEC_DIR}" "${PIVOTS_DIR}" "${ROBOTS_DIR}"

count_split=0
count_ready=0

shopt -s nullglob
for spec_file in "${PARTS_SPEC_DIR}"/*.json; do
  rid="$(basename "${spec_file}" .json)"
  src_png="${ROBOTS_DIR}/${rid}/full.png"
  if [[ ! -f "${src_png}" ]]; then
    src_png="${REF_DIR}/${rid}.png"
  fi
  if [[ ! -f "${src_png}" ]]; then
    echo "[split_robot_parts] skip ${rid} (missing source PNG)"
    continue
  fi
  out_part_dir="${ROBOTS_DIR}/${rid}/parts"
  mkdir -p "${out_part_dir}"
  args=(
    split-parts "${src_png}"
    --spec-json "${spec_file}"
    --out-dir "${out_part_dir}"
    --tight-crop
    --pad 3
    --pivot-mode center
    --manifest-out "${out_part_dir}/parts_manifest.json"
  )
  if [[ -f "${PIVOTS_DIR}/${rid}.json" ]]; then
    args+=(--pivots-json "${PIVOTS_DIR}/${rid}.json")
  fi
  echo "[split_robot_parts] splitting ${rid} -> ${out_part_dir}"
  "${CONCEPT_ASSET}" "${args[@]}"
  count_split=$((count_split + 1))
done

for rdir in "${ROBOTS_DIR}"/*/; do
  [[ -d "${rdir}" ]] || continue
  rid="$(basename "${rdir}")"
  parts=""
  for p in full.png body.png turret.png head_part.png; do
    if [[ -f "${rdir}${p}" ]]; then
      parts="${parts}${p} "
    fi
  done
  if [[ -n "${parts}" ]]; then
    echo "[split_robot_parts] ready ${rid}: ${parts}"
    count_ready=$((count_ready + 1))
  fi
done

echo "[split_robot_parts] Summary: split_specs_run=${count_split}, robots_ready=${count_ready}"
