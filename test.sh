#!/usr/bin/env bash
# Builds the plugin, then compiles and runs the tests in tests/ under Wine.
# Nothing is sent to any WLED device: the tests draw into memory and use a fake sender.
#
#   ./test.sh
#
# Uses the same settings as build.sh (LSU_DIR, SIMHUB_PREFIX, SIMHUB_DIR, WINE).
set -euo pipefail
cd "$(dirname "$0")"
. tools/wine-env.sh
./build.sh

mkdir -p build/tests
# The tests run outside SimHub, so the two SimHub libraries they touch are copied next
# to them. build/ is not committed.
cp build/WledForSimHub.dll "$SIMHUB_UNIX/Newtonsoft.Json.dll" "$SIMHUB_UNIX/GameReaderCommon.dll" build/tests/

"$WINE" "$FW\\csc.exe" /nologo /warn:4 '/out:build\tests\Tests.exe' \
  '/r:build\tests\WledForSimHub.dll' '/r:build\tests\Newtonsoft.Json.dll' '/r:build\tests\GameReaderCommon.dll' \
  "/r:$FW\\System.IO.Compression.dll" \
  'tests\*.cs'

"$WINE" 'build\tests\Tests.exe'
