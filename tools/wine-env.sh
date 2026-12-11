# Shared by build.sh and test.sh: works out where SimHub and the C# compiler are, and
# which Wine to run them with. Meant to be sourced, not run. See BUILDING.md.
#
# Sets:   WINEPREFIX  SIMHUB (Windows path)  SIMHUB_UNIX  FW (Windows path of the
#         .NET Framework folder)  WINE
# Reads:  LSU_DIR  SIMHUB_PREFIX  SIMHUB_DIR  WINE

fail() { echo "$*" >&2; exit 1; }

LSU_DIR="${LSU_DIR:-$HOME/linux-simracing-utils}"
export WINEPREFIX="${SIMHUB_PREFIX:-$LSU_DIR/pfx}"
export WINEDEBUG=-all

SIMHUB="${SIMHUB_DIR:-C:\\Program Files (x86)\\SimHub}"
SIMHUB="${SIMHUB%\\}"
# The same folder as Linux sees it: C:\a\b -> <prefix>/drive_c/a/b
simhub_rest="${SIMHUB#[A-Za-z]:\\}"
SIMHUB_UNIX="$WINEPREFIX/drive_c/${simhub_rest//\\//}"

[ -d "$WINEPREFIX/drive_c" ] || fail "No Wine prefix at $WINEPREFIX. Set SIMHUB_PREFIX to the prefix SimHub is installed in."
[ -f "$SIMHUB_UNIX/SimHub.Plugins.dll" ] || fail "SimHub was not found in $SIMHUB_UNIX. Set SIMHUB_DIR to its folder, written as a Windows path."

# 64-bit compiler when the prefix has it, otherwise the 32-bit one. Either builds the same DLL.
FW=''
for candidate in Framework64 Framework; do
  if [ -f "$WINEPREFIX/drive_c/windows/Microsoft.NET/$candidate/v4.0.30319/csc.exe" ]; then
    FW="C:\\windows\\Microsoft.NET\\$candidate\\v4.0.30319"
    break
  fi
done
[ -n "$FW" ] || fail "No C# compiler in $WINEPREFIX. The prefix needs the .NET Framework 4.8, which SimHub itself also needs."

# Which Wine: the one asked for, else the one bundled with linux-simracing-utils, else
# whatever "wine" is on the PATH.
if [ -z "${WINE:-}" ]; then
  if [ -x "$LSU_DIR/bin/wine" ]; then WINE="$LSU_DIR/bin/wine"; else WINE="$(command -v wine || true)"; fi
fi
[ -n "$WINE" ] && [ -x "$WINE" ] || fail "No Wine binary found. Set WINE to the one this prefix is normally run with."

# But if something is already running in this prefix under another Wine build (SimHub
# started from a launcher that uses the system Wine, for example), only that same build
# can talk to its wineserver.
for pid in $(pgrep -u "$(id -u)" -x wineserver 2>/dev/null || true); do
  if tr '\0' '\n' < "/proc/$pid/environ" 2>/dev/null | grep -qx "WINEPREFIX=$WINEPREFIX"; then
    running="$(dirname "$(readlink "/proc/$pid/exe")")/wine"
    if [ -x "$running" ] && [ "$(readlink -f "$running")" != "$(readlink -f "$WINE")" ]; then
      [ -n "${WINE_NOTE_SHOWN:-}" ] || echo "Note: this prefix is in use by $running, using that instead of $WINE." >&2
      export WINE_NOTE_SHOWN=1
      WINE="$running"
    fi
  fi
done
