#!/usr/bin/env bash
# Draws the pictures of the README: what each feature looks like on a strip or a panel.
# The frames come from the plugin's own drawing code, run under Wine with the Test
# buttons' made-up data; Python with Pillow turns them into docs/images/*.gif and *.png.
# Nothing is sent to any WLED device.
#
#   ./pictures.sh
#
# Uses the same settings as build.sh (LSU_DIR, SIMHUB_PREFIX, SIMHUB_DIR, WINE).
set -euo pipefail
cd "$(dirname "$0")"
. tools/wine-env.sh
./build.sh

mkdir -p build/pictures docs/images
cp build/WledForSimHub.dll "$SIMHUB_UNIX/Newtonsoft.Json.dll" "$SIMHUB_UNIX/GameReaderCommon.dll" build/pictures/

"$WINE" "$FW\\csc.exe" /nologo /warn:4 '/out:build\pictures\Frames.exe' \
  '/r:build\pictures\WledForSimHub.dll' '/r:build\pictures\Newtonsoft.Json.dll' '/r:build\pictures\GameReaderCommon.dll' \
  'tools\pictures\Frames.cs'

"$WINE" 'build\pictures\Frames.exe' 'build\pictures\frames.txt'
python3 tools/pictures/draw.py build/pictures/frames.txt docs/images
