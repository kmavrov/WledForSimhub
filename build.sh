#!/usr/bin/env bash
# Builds WledForSimHub.dll on Linux with the .NET Framework C# compiler that already
# lives in the Wine prefix SimHub is installed in. No .NET SDK is needed. See BUILDING.md.
#
#   ./build.sh            compile to build/WledForSimHub.dll
#   ./build.sh install    compile, then copy the DLL into the SimHub folder
#
# Settings, all optional (environment variables):
#   LSU_DIR        linux-simracing-utils folder            default: ~/linux-simracing-utils
#   SIMHUB_PREFIX  Wine prefix SimHub is installed in      default: $LSU_DIR/pfx
#   SIMHUB_DIR     SimHub folder as Windows sees it        default: C:\Program Files (x86)\SimHub
#   WINE           Wine binary to run the compiler with    default: $LSU_DIR/bin/wine, else "wine"
set -euo pipefail
cd "$(dirname "$0")"
. tools/wine-env.sh

# The version is kept in two places that must agree: the code and the changelog.
code_version="$(sed -n 's/.*AssemblyInformationalVersion("\([^"]*\)").*/\1/p' src/AssemblyInfo.cs)"
log_version="$(sed -n 's/^## \[\([0-9][^]]*\)\].*/\1/p' CHANGELOG.md | head -n 1)"
if [ -z "$code_version" ] || [ "$code_version" != "$log_version" ]; then
  echo "Version mismatch: src/AssemblyInfo.cs says '$code_version', the newest CHANGELOG.md entry is '$log_version'." >&2
  echo "Bump the version and add a changelog entry in the same commit as the change." >&2
  exit 1
fi

mkdir -p build

# The source files are written in C# 5 on purpose: that is what this compiler supports.
"$WINE" "$FW\\csc.exe" /nologo /target:library /optimize+ /warn:4 \
  '/out:build\WledForSimHub.dll' \
  "/r:$SIMHUB\\SimHub.Plugins.dll" \
  "/r:$SIMHUB\\GameReaderCommon.dll" \
  "/r:$SIMHUB\\SimHub.Logging.dll" \
  "/r:$SIMHUB\\log4net.dll" \
  "/r:$SIMHUB\\Newtonsoft.Json.dll" \
  "/r:$SIMHUB\\Xceed.Wpf.Toolkit.dll" \
  "/r:$FW\\WPF\\PresentationCore.dll" \
  "/r:$FW\\WPF\\PresentationFramework.dll" \
  "/r:$FW\\WPF\\WindowsBase.dll" \
  "/r:$FW\\System.Xaml.dll" \
  "/r:$FW\\System.IO.Compression.dll" \
  'src\*.cs'

echo "Built build/WledForSimHub.dll $code_version"

if [ "${1:-}" = "install" ]; then
  # Copy next to the target and rename over it. A running SimHub keeps the old file
  # mapped; overwriting it in place could crash it, a rename cannot.
  cp build/WledForSimHub.dll "$SIMHUB_UNIX/WledForSimHub.dll.new"
  mv -f "$SIMHUB_UNIX/WledForSimHub.dll.new" "$SIMHUB_UNIX/WledForSimHub.dll"
  # Up to 0.9.4 the plugin was called WLED Flags. Left in place, SimHub would load both.
  if [ -f "$SIMHUB_UNIX/WledFlagsPlugin.dll" ]; then
    rm -f "$SIMHUB_UNIX/WledFlagsPlugin.dll"
    echo "Removed the old WledFlagsPlugin.dll (the plugin's name before 0.10.0)."
  fi
  echo "Installed to $SIMHUB_UNIX"
  echo "Restart SimHub to load the new build."
fi
