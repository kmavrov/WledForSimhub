# Building WLED for SimHub

The plugin is one file, `WledForSimHub.dll`, built from the C# sources in `src/`. It is compiled against the
SimHub that is installed on the machine, and it needs nothing that SimHub does not already need. In particular,
no Visual Studio and no .NET SDK.

| | Linux | Windows |
|----|----|----|
| Command | `./build.sh` | `build.bat` |
| Build and install | `./build.sh install` | `build.bat install` |
| Uses | The C# compiler inside SimHub's Wine prefix | The MSBuild that ships with the .NET Framework |
| Result | `build/WledForSimHub.dll` | `build\WledForSimHub.dll` |
| Tried on | A real Linux machine, daily | Only under Wine so far, see [below](#what-has-been-tried) |

After installing, restart SimHub. The first time, SimHub announces a new plugin: enable it and tick **Show in
left menu**. The version you are running is shown at the top of the plugin's settings screen.

## Linux

### What you need

- SimHub installed in a Wine prefix. The script's defaults fit
  [linux-simracing-utils](https://github.com/srounce/linux-simracing-utils) installed in
  `~/linux-simracing-utils`.
- The .NET Framework 4.8 in that prefix. SimHub needs it too, so it is normally already there.
- `bash`, `sed`, `grep` and `pgrep`, which every desktop distribution has.

### Build

```bash
git clone https://github.com/kmavrov/WledForSimhub.git
cd WledForSimHub
./build.sh            # compile only
./build.sh install    # compile and copy into the SimHub folder
```

`install` is safe while SimHub is running: the file is replaced by a rename, and the running SimHub keeps using
the old build until it is restarted.

### Other setups

If SimHub is not where the script expects, say so with environment variables:

| Variable | Meaning | Default |
|----|----|----|
| `LSU_DIR` | The linux-simracing-utils folder | `~/linux-simracing-utils` |
| `SIMHUB_PREFIX` | The Wine prefix SimHub is installed in | `$LSU_DIR/pfx` |
| `SIMHUB_DIR` | The SimHub folder, written as a Windows path | `C:\Program Files (x86)\SimHub` |
| `WINE` | The Wine binary to run the compiler with | `$LSU_DIR/bin/wine`, else `wine` on the PATH |

For example, with SimHub in a prefix of its own and the system Wine:

```bash
SIMHUB_PREFIX="$HOME/.wine-simhub" WINE=/usr/bin/wine ./build.sh install
```

Use the same Wine build that the prefix is normally run with. Running a prefix with a different Wine version
makes Wine update the prefix, which is not always reversible.

### Things that go wrong

**`version mismatch` from Wine, or the script prints "this prefix is in use by ..."**
A Wine program can only talk to a Wine server of its own build. If SimHub is already running in the prefix under
a different Wine than the one the script would pick, the script notices and uses the running one instead. That
is expected and harmless; the note is there so you know which Wine did the work.

**`Metadata file ... could not be found`**
SimHub's files were missing at that moment. This happens when a SimHub update is installing. Wait for it to
finish and build again.

**`No C# compiler in ...`**
The prefix has no .NET Framework 4.8. Install it into the prefix the way your SimHub setup does, for example
with `winetricks dotnet48`.

## Windows

### What you need

- SimHub installed. Its installer sets the `SIMHUB_INSTALL_PATH` environment variable, which the build uses to
  find it.
- The .NET Framework 4.8, which SimHub also needs and which is part of Windows 10 and 11.
- Git, or a downloaded copy of the sources.

### Build

In a Command Prompt, in the folder with the sources:

```bat
build.bat
```

This runs `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe` on `WledForSimHub.csproj` and writes
`build\WledForSimHub.dll`.

To install, **close SimHub first**, because Windows will not replace a DLL that is in use. Then either copy
`build\WledForSimHub.dll` into the SimHub folder yourself, or run:

```bat
build.bat install
```

SimHub is normally under `C:\Program Files (x86)`, which needs administrator rights to write to. Start the
Command Prompt with **Run as administrator** for the install step.

### Visual Studio

`WledForSimHub.csproj` opens in Visual Studio 2019 or newer with the ".NET desktop development" workload and
the .NET Framework 4.8 targeting pack. Build with Ctrl+Shift+B. To debug, set the project's debug action to
"Start external program" and point it at `SimHubWPF.exe`.

The project pins the language to C# 5. Leave it there: the Linux build uses a compiler that understands nothing
newer, so syntax such as string interpolation, `?.` or `nameof` would build on Windows and break on Linux.

### Other setups

| To change | Do this |
|----|----|
| Where SimHub is | Set `SIMHUB_INSTALL_PATH` to its folder, or pass `/p:SimHubDir=D:\SimHub\` to MSBuild |
| Where `install` copies to | Pass `/p:InstallDir=...` to MSBuild |
| Debug build | Pass `/p:Configuration=Debug` to MSBuild |

`build.bat` only chooses between the Build and Install targets. For the options above, call MSBuild directly:

```bat
%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe WledForSimHub.csproj /t:Install /p:SimHubDir=D:\SimHub\
```

### Things that go wrong

**`SimHub was not found in ...`**
`SIMHUB_INSTALL_PATH` is not set, or points somewhere else. Open a new Command Prompt after installing SimHub,
or set the variable yourself.

**Warning MSB3644, "The reference assemblies for framework .NETFramework,Version=v4.8 were not found"**
Harmless. The machine has the .NET Framework itself but not its developer pack, so MSBuild uses the installed
framework instead. Installing the ".NET Framework 4.8 Developer Pack" makes the warning go away.

**Warning MSB3247, "Found conflicts between different versions of the same dependent assembly"**
Harmless. SimHub's own libraries ask for other versions of a few assemblies than the ones on the machine,
`System.IO.Compression` among them. The .NET Framework settles that by itself when the plugin runs.

**`Access to the path ... is denied` or `The process cannot access the file` during install**
The Command Prompt is not running as administrator, or SimHub is still running.

## Both platforms

### The version check

Both builds stop with "Version mismatch" if the version in `src/AssemblyInfo.cs` and the newest entry in
`CHANGELOG.md` disagree. Every change bumps both in the same commit; see the Development section of the README.

### Why two build routes

The Linux route calls the compiler directly because that is all a Wine prefix reliably offers. The Windows route
goes through a project file so that the same file serves the command line and Visual Studio. Both compile the
same `src\*.cs` against the same SimHub DLLs, and both produce a DLL that depends only on SimHub and the .NET
Framework.

The settings screen is written in code rather than XAML for the same reason: the bare compiler cannot compile
XAML.

### Tests

```bash
./test.sh
```

This builds the plugin, compiles the tests in `tests/` against it and runs them under Wine. It draws into memory
and uses a stand-in for the network, so nothing is sent to a WLED device and SimHub does not need to be running.
The last line says how many checks passed; the exit code is the number that failed. There is no Windows script
for the tests yet.

`build.sh` and `test.sh` share `tools/wine-env.sh`, which finds SimHub, the compiler and the right Wine.

### What has been tried

- **Linux:** `build.sh` is how every version so far has been built, on CachyOS with linux-simracing-utils. The
  `SIMHUB_PREFIX`, `SIMHUB_DIR` and `WINE` settings have been exercised on that same machine only.
- **Windows:** `build.bat` and the project file have been run under Wine's command prompt with the .NET
  Framework's own MSBuild, including the install target, the version check and the missing-SimHub error. They
  have **not** been run on a real Windows machine or opened in Visual Studio yet. If something there does not
  match this document, the document is what is wrong.
