#!/usr/bin/env bash
# Builds the MoonlightPeaks Hairstyle Pack Blender add-on into kit/dist/, one zip per platform.
# Usage: bash build_addon.sh [path/to/blender]
set -euo pipefail
cd "$(dirname "$0")"
BLENDER="${1:-/Applications/Blender.app/Contents/MacOS/Blender}"
PILLOW=13.0.0
mkdir -p hairstyle_pack/wheels dist
for platform in macosx_11_0_arm64 macosx_10_13_x86_64 win_amd64 manylinux_2_28_x86_64; do
  python3 -m pip download "pillow==$PILLOW" --only-binary=:all: --python-version 3.13 \
    --platform "$platform" --no-deps -d hairstyle_pack/wheels -q
done
"$BLENDER" --command extension build --split-platforms --source-dir hairstyle_pack --output-dir dist
