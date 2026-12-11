# How the code is organised

This is a map for someone opening the source for the first time. For what the plugin does, read the
[README](README.md); for building it, [BUILDING.md](BUILDING.md).

The plugin is about 4,000 lines of C# in `src/`, plus tests in `tests/`. It was written with an AI coding
assistant (Claude Code) directed by a human; the commits say so. This document and the comments in the code are
there so that it is just as readable and changeable by a person.

## The idea in one paragraph

SimHub gives the plugin a telemetry frame about 60 times a second. The plugin copies the handful of values it
cares about and returns at once. A thread of its own then works out, about 60 times a second, what every LED of
every strip should show at this moment, and sends a strip a new frame only when its picture changed. Frames go
to WLED over its UDP realtime protocol, which shows exactly what it is sent and falls back to WLED's own effect
when the frames stop.

## From telemetry to light

```
 SimHub                                                                       WLED
   |                                                                            ^
   | GameData (huge)                                                            | UDP frames
   v                                                                            |
 TelemetryReader --> Telemetry --> SceneBuilder --> Scene --> Renderer --> WledSender
                     (small,        (remembers       (what      (which
                      immutable)     timing)          could      segment
                                        ^             be drawn)  shows what)
                                        |                           |
                                     Preview                     Effects
                                (Test / Identify)             (draws pixels)
```

| Step | Class | File | What it does |
|----|----|----|----|
| 1 | `TelemetryReader` | `TelemetryReader.cs` | Copies values out of SimHub's frame. The only code that touches SimHub's telemetry types. |
| 2 | `Telemetry` | `Telemetry.cs` | One frame, reduced to what the plugin can show. Never changed once made. |
| 3 | `SceneBuilder` | `Scene.cs` | Turns telemetry, or a preview, into a `Scene`. Applies flag priority, the green time limit and the short hold on ABS-like bursts. |
| 4 | `Scene` | `Scene.cs` | Everything that could be drawn at this tick, with how long each thing has been going on. |
| 5 | `Renderer` | `Renderer.cs` | For each segment, picks the layers that apply and has them drawn; joins the segments into one frame per strip; sends frames that changed. |
| 6 | `Effects` | `Effects.cs` | All the drawing. Pure functions from numbers to pixels. |
| 7 | `WledSender` | `WledSender.cs` | The UDP realtime protocol. |

Beside that pipeline:

| Class | File | What it does |
|----|----|----|
| `WledPlugin` | `WledPlugin.cs` | What SimHub loads. Glue: starts the render thread, feeds telemetry in, saves settings, switches profiles. |
| `Preview` | `Preview.cs` | The Test and Identify buttons: a request, plus the made-up data each test shows. |
| `WledSettings` | `Settings.cs`, `Profiles.cs` | The root of everything that is saved, and `Normalize()`, which repairs whatever was loaded. |
| `WledDeviceSettings`, `SegmentSettings` | `DeviceSettings.cs` | A strip and its segments. |
| `FlagSettings` and friends | `FeatureSettings.cs` | The settings of each feature. |
| `Numbers` | `Numbers.cs` | Keeping a number in a range, and telling a usable number from NaN or infinity. Used by every layer. |
| `SettingsControl` | `SettingsControl*.cs` | The settings screen, in four files. |
| `DebugLog` | `DebugLog.cs` | The optional log for reporting a problem: a file of its own, written only while switched on, with addresses and user folders taken out. |
| `Releases` | `Releases.cs` | The rules of updating: which published version is the newest, which download counts as a package, taking the plugin out of it. Pure, so the tests drive it. |
| `Updater` | `Updater.cs` | The update check and the install: asks the release list, downloads, swaps the plugin's file. Runs on a thread-pool thread. |
| `WledDiscovery` | `WledDiscovery.cs` | Finding devices (mDNS) and reading their name and LED count. |
| `Matrix` | `Matrix.cs` | A segment whose LEDs form a grid: which LED sits at which cell for each way a panel can be wired, and turning a line picture into columns. Pure, like `Effects`. |
| `MatrixEffects` | `MatrixEffects.cs` | The pictures only a matrix shows: gear with rev bar, checkered flag, tyres and damage, the spotter from above. Pure, like `Effects`. |
| `ColorPicker` | `ColorPicker.cs` | The colour picker of the settings screen, borrowed from a toolkit SimHub ships, with a fallback if it is not there. |
| `Legacy` | `Legacy.cs` | Leftovers of the plugin's old name, "WLED Flags": carrying its settings file over, and noticing its DLL. |

## Three threads, two shared things

| Thread | Runs | Must not |
|----|----|----|
| SimHub's data thread | `WledPlugin.DataUpdate` -> `TelemetryReader.Read` | Wait for anything, the debug log included. SimHub and every other plugin wait for it. |
| The plugin's render thread | `WledPlugin.RenderLoop` -> `Renderer.Tick` | Touch the user interface. |
| SimHub's UI thread | `SettingsControl` | Do network work directly (it uses `Task.Run` for discovery). |
| A thread-pool thread, now and then | `Updater.Check`, `Updater.Install` | Touch the user interface or the settings. It tells the screen through `Updater.Changed`. |

They share:

- **The latest `Telemetry`.** The data thread makes a new object for every frame and swaps it in; the render
  thread reads whichever is current. Because an object is never changed after it is published, there is no lock
  and no half-updated frame.
- **The settings.** The settings screen writes single values (a colour, a number, a tick) directly, and the
  render thread reads them on its next tick. Lists (devices, segments, flags, profiles) are different: changing
  one while another thread walks it would crash, so both sides hold `WledPlugin.SettingsLock` for that, and
  the render thread works from a copy of each list.

## The layer order

`Renderer.DrawSegment` is the layer order written as code. For one segment:

1. The impact lights take the whole segment.
2. Otherwise the pit limiter takes the whole segment.
3. Otherwise the race start lights take the whole segment.
4. Otherwise the lap result flash takes the whole segment.
5. Otherwise a flag takes the whole segment.
6. Otherwise one base is drawn, the first that applies: rev lights, car tracker, delta bar, gap bars, sector
   colours, pedal bars, G-force ball, speed glow, idle.
7. Overlays are drawn on the base, each over its own area: fuel, DRS / push-to-pass, wheel lock / wheelspin,
   ABS / TC.
8. The spotter is drawn last, over the flag, the base and the overlays.

A matrix segment goes through `Renderer.DrawMatrix` instead, which keeps the same order with the matrix's own
pictures where it has them: the spotter's view from above first, then the takeovers and the flag (a checkered
one as squares), then the gear or the car with its tyres and damage, and last whatever a strip would show,
turned into columns.

A segment only takes part in a layer if it has that feature ticked under Shows (`SegmentSettings.ShowFlags` and
so on). If nothing applies, the segment draws nothing; if that is true of every segment of a strip, the strip is
handed back to WLED.

## Settings and old files

`WledSettings` is saved by SimHub as one JSON file. Three rules keep old files loading:

- **Never renumber** the enums that are saved by number (`TrackFlag`, `FlagEffect`, `AssistArea`).
- **Leave lists `null` in constructors** and create them in `Normalize()`. JSON.net appends to a list that
  already has entries, which would duplicate them on every load.
- **Replace, do not remove.** When a setting is superseded, keep the old field so it can still be read, convert
  it in `Normalize()` (or `EnsureSegments()`), and stop writing it with a `ShouldSerialize...` method. The old
  `Flash` switch on flags and the device-level range from before segments are examples.

`tests/SettingsTests.cs` loads settings files as old versions wrote them (`tests/fixtures/`) and checks nothing
is lost. Add a fixture whenever the format changes.

## Adding a feature

Say the game reports something new and a segment should be able to show it. In order:

1. **Read it.** Add a field to `Telemetry` and fill it in `TelemetryReader.Read`. If it is costly to collect,
   make it optional like the car positions (`Renderer.WantsTrack`).
2. **Put it in the scene.** Add fields to `Scene` and set them in `SceneBuilder`, from the telemetry or from a
   test. Add a `TestKind`, map it in `Preview.FeatureOf`, and put any made-up test data in `Preview`.
3. **Let a segment choose it.** Add a value to `Feature`, a `Show...` field to `SegmentSettings`, and one line
   in its `Ticks` table, which ties the two together.
4. **Give it settings.** A look (`FlagSettings`, or `AssistSettings` if it covers an area) or a class of its own
   in `FeatureSettings.cs`; a field on `WledSettings`; a default and range checks in `Normalize()`.
5. **Draw it.** Reuse `Effects.Render` or `Effects.Overlay` if it is a look; write a new `Effects.Render...`
   if it needs a picture of its own. Range and "is this number usable" checks come from `Numbers`.
6. **Give it a layer.** Call the drawing from `Renderer.DrawBase`, `DrawOverlays` or `DrawSegment`, in the place
   that gives it the right priority.
7. **Show it in the settings screen.** A `Build...` method in `SettingsControl.Features.cs`, built from the
   shared blocks in `SettingsControl.cs` (`Row`, `StateRow`, `NumberRow`, `ColorEditor`, `Toggle`,
   `ColorField`, `TestButton`, `Note`); a line in the constructor; and an entry in `ShowsChoices`.
8. **Test it** (`tests/`), then update the README, the changelog and the version, as described in the README's
   Development section.

## Tests

`./test.sh` builds the plugin and runs everything in `tests/` under Wine. Nothing is sent to a real device.

| File | Covers |
|----|----|
| `SettingsTests.cs` | Defaults, repairing damaged values, loading files from older versions, splitting segments, profiles |
| `EffectsTests.cs` | Every effect and picture, compared with pictures written as text |
| `MatrixTests.cs` | Which LED sits where for every wiring option, and the pictures made for a grid: gear, checkered flag, tyres, damage, spotter |
| `RendererTests.cs` | Layer order, segments sharing a strip, when a strip is taken and handed back, sending only what changed, Test and Identify |
| `TelemetryReaderTests.cs` | That the reader picks the right fields out of SimHub's own data types and copes with missing data |
| `DebugLogTests.cs` | That the debug log is silent until switched on, what it leaves out, and what a report says |
| `UpdaterTests.cs` | Which release counts as newer, what is accepted as a package, and what an install does to the plugin's file, with made-up releases and a temporary folder |

The tests cannot cover what needs SimHub running: what a particular game actually reports, the settings screen,
and the network. Those are checked by hand, with the Test buttons and in a game.

## Constraints worth knowing

- **C# 5 only, no XAML.** The Linux build uses the compiler inside a Wine prefix, which supports nothing newer.
  So: no string interpolation, `?.`, `nameof`, expression-bodied members, `out var` or pattern matching, and the
  settings screen is built in code.
- **One DLL, no dependencies of its own.** Everything referenced is part of SimHub or the .NET Framework.
  One reference is to a third-party library that SimHub merely happens to ship, the Xceed WPF Toolkit, for the
  colour picker. A later SimHub could drop it, so `ColorPicker.cs` is the only file allowed to mention it and it
  degrades to a plain swatch when the library cannot be loaded. Treat any other borrowed library the same way.
- **`Environment.TickCount` is the clock.** It is a 32-bit millisecond counter that wraps, so times are always
  compared by subtracting (`now - then >= limit`), never with `<` or `>` on the raw values.
