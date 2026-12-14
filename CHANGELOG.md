# Changelog

All notable changes to this project are recorded here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project follows
[Semantic Versioning](https://semver.org/); the README's Development section says how the rules are applied
while the version is below 1.0.0.

Versions 0.1.0 to 0.8.0 were numbered after the fact, when versioning was introduced in 0.9.0.

The repository's history starts at 0.12.1: earlier versions are described here but are not available as tags
or downloads.

## [0.15.1] - 2026-12-14

### Fixed
- Gear indicator: the gear no longer touches the rev bar where the panel has room. On a panel whose bar is more
  than one row, such as 16 x 16, the bar gives up a row to leave a gap; a spare row now goes between the bar
  and the gear instead of below the gear. Panels with no row to spare, such as 8 x 8, look as before.

### Changed
- README: pictures of every feature, drawn by the plugin's own code, and the matrix displays on several panel
  sizes.

## [0.15.0] - 2026-12-11

### Added
- Matrix segments: a segment can be an LED matrix, given as columns and rows. It shows every feature a strip
  shows, across its width with each column lit from top to bottom. Four wiring options cover panels that are
  not set up in WLED's own 2D configuration, and Identify shows a green top row, a red left column and a white
  corner to check them.
- Gear indicator, on a matrix: the gear as large as the panel allows, under a bar of rev lights; the gear
  changes colour at the shift point.
- Tyres and damage, on a matrix: the car from above, with a tyre in each corner coloured by wear and the body
  between them coloured by damage.
- The spotter on a matrix is a view from above: your car in the middle and the car alongside on its side, ahead
  of you or behind.
- A checkered flag on a matrix is drawn as squares in both directions.
- Debug log: a tick box on the plugin's page starts a log of what the plugin does, and "Copy report" puts the
  versions, the setup and the last lines of it on the clipboard for an issue on GitHub. It is off by default,
  switches itself off when SimHub restarts, and leaves out device addresses, names and user folders.
- The sections of the settings page fold away: a click on a title hides or shows that section, two buttons
  fold or unfold them all, and the page remembers what was folded.

## [0.14.0] - 2026-12-11

### Added
- Updates from inside SimHub: the plugin's page says when a newer version has been published, and one button
  downloads it, puts it in place and restarts SimHub. The download is checked against the checksum of its
  release and must be this plugin in the announced version before anything is replaced. The check reads the
  public release list on GitHub once when SimHub starts and can be switched off; nothing is downloaded until
  the button is pressed.

## [0.13.0] - 2026-12-11

### Added
- Race start lights: segments with "Start lights" ticked mirror the game's start sequence. The segment is
  divided into one block per light and the blocks come on as the lights do; when the lights go out the whole
  segment shows a "go" colour for two seconds. The two colours and the time are settings. During the start
  it takes over from flags, rev lights and the rest of the segment.
- Lap result flash: a flash as you cross the line when the lap was your best of the session (green) or your
  best ever with this car on this track (purple).
- Sector colours: three blocks that light up as each sector is completed, purple for your best time in that
  sector, green when faster than the same sector of your best lap, amber when slower.
- Pedal bars: throttle and brake as two bars growing from the middle of a segment.
- Wheel lock and wheelspin: a flash over part of the segment when a wheel locks under braking or spins under
  power, with the difference that counts as a setting.
- G-force ball: a dot that moves along the segment with the sideways G-force.
- Speed glow: the whole segment in a colour between two, by speed.

### Changed
- The code no longer repeats itself where it did: clamping and number checks, the rows and buttons of the
  settings screen, the overlays, and the bars that grow from the middle (delta, gap and pedal bars) each
  have one shared building block. Nothing a user sees has changed because of it.

## [0.12.1] - 2026-12-10

### Fixed
- In the settings screen the label "Traction control" was partly hidden behind its colour picker. The label
  column of every flag and state row is wider now, so the pickers sit further right and stay lined up.
- The links in the README, the build instructions and this changelog pointed at a private server and did not
  open for anyone else. They point at the public repository on GitHub now.

## [0.12.0] - 2026-12-10

### Added
- Impact lights: segments with "Impact" ticked flash like an emergency vehicle when the car's G-force reaches
  a limit, which is what a crash or a hard hit does. The limit (10 G by default), how long the lights carry on
  after the hit (3 seconds), the two colours and the effect can all be changed. They take over the segment
  from everything else, the pit limiter included.
- A Strobe effect, available for every flag and state: the two halves of the segment take turns
  double-flashing, the first in the main colour and the second in the second colour. Blue and blue is the
  default for the impact lights; blue and red looks like a police car.

### Fixed
- A Test of ABS, traction control or the spotter now ends exactly when its time is up. It used to stay on for
  the short hold time that is meant for real signals only.

## [0.11.0] - 2026-12-10

### Added
- A colour picker for every colour in the settings screen, in place of the plain swatch. Clicking it opens a
  palette of sixteen colours chosen for LED strips, the standard colours, the ones used recently, and an
  Advanced tab for any colour. The `#RRGGBB` box stays next to it for exact values.
- A picked colour is applied at once, so it can be adjusted while a test is running, and saved when the picker
  closes.

### Changed
- The build now references the Xceed WPF Toolkit that ships with SimHub. The plugin is still a single DLL. If a
  SimHub install does not have that library, the settings screen shows the plain swatch as before.

## [0.10.1] - 2026-12-10

### Changed
- The entry in SimHub's left menu is "WLED Connector" instead of "WLED". The plugin is an independent add-on,
  and the bare name could be taken for something from the WLED project itself.
- The settings screen says, next to the version, that the plugin is not affiliated with WLED or SimHub.

## [0.10.0] - 2026-12-10

**The plugin has a new name: WLED for SimHub.** It began as "WLED Flags", when flags were all it showed.

### Changed
- **Name.** The plugin is "WLED for SimHub" in SimHub's plugin list and "WLED" in the left menu. The repository
  is now `WledForSimHub`; the old address redirects.
- **DLL.** The file is `WledForSimHub.dll` (was `WledFlagsPlugin.dll`). **When updating, delete the old
  `WledFlagsPlugin.dll` from the SimHub folder**, or SimHub loads both plugins and both drive your strips.
  `build.sh install` and `build.bat install` delete it for you. If it is left behind, the plugin says so at the
  top of its settings screen and in SimHub's log.
- **Settings file.** SimHub now stores the settings as `WledPlugin.GeneralSettings.json`. On first start the
  settings from `WledFlagsPlugin.GeneralSettings.json` are copied over, so nothing has to be set up again. The
  old file is left in place.
- **SimHub properties (breaking).** The prefix changed from `WledFlagsPlugin` to `WledPlugin`:
  `WledPlugin.ActiveFlag`, `WledPlugin.ActiveProfile`, `WledPlugin.Version`. Dashboards and formulas that use
  the old names need editing.
- Release downloads are named `WledForSimHub-<version>.zip`.
- In the source, the namespace is `WledForSimHub`, the plugin class `WledPlugin` and the settings class
  `WledSettings`.

Entries below this one use the names of their time.

## [0.9.4] - 2026-12-10

No change to how the plugin behaves.

### Added
- The project is now under the MIT licence: `LICENSE` added, named in the README and in the DLL's file
  properties, and included in the release zip.

## [0.9.3] - 2026-12-10

A code review and clean-up to make the source easier for people to read and change. The plugin is meant to
behave as before; the differences that can be noticed are listed under Changed.

### Added
- A test suite in `tests/`, run with `./test.sh`: 169 checks covering settings (including files from older
  versions), all drawing, the renderer's layer order, segments, and taking and releasing of strips, and reading
  telemetry out of SimHub's own data types.
- `ARCHITECTURE.md`: a map of the code, the threads and what they share, the layer order, the rules that keep
  old settings files loading, and the steps for adding a feature.

### Changed
- The 1,000-line plugin class is split by responsibility: `TelemetryReader` and `Telemetry` (reading the game),
  `SceneBuilder` and `Scene` (what could be drawn now), `Renderer` (which segment shows what, and sending),
  `Preview` (Test and Identify). The plugin class itself is now glue.
- Telemetry is handed to the render thread as one unchanging object per frame instead of some thirty separate
  values, so the renderer can no longer see a mix of two frames.
- The settings and the settings screen are split into files by topic; loading settings is a sequence of small
  named steps instead of one long method.
- Settings screen: the feature sections are in the same order as the README. The ticks under Shows are in the
  same order as well.
- Settings file: the order of the entries changed. Nothing was added, removed or renamed, and older files load
  as before.
- Values from the game are no longer rounded to whole thousandths before use. A rev bar or gap bar can change
  by one LED a moment earlier or later than in 0.9.2.
- An unexpected error while reading a telemetry frame is now contained instead of reaching SimHub.

## [0.9.2] - 2026-12-10

No change to the plugin itself.

### Added
- Releases now ship the built plugin: `release.sh` packages `WledFlagsPlugin-<version>.zip` (the DLL, README,
  changelog and install notes) with a SHA-256 file, and publishes it as a release with that version's changelog
  entry as the notes. Versions below 1.0.0 are marked as pre-releases.

### Changed
- README: installing is now "download the zip from the releases page", with building from source as the
  alternative.

## [0.9.1] - 2026-12-10

No change to the plugin itself.

### Added
- Windows build: `build.bat` and `WledFlagsPlugin.csproj`, which build with the MSBuild that ships with the
  .NET Framework and also open in Visual Studio. Run under Wine only so far, not on a real Windows machine.
- `BUILDING.md`: build instructions for Linux and Windows, settings for unusual installs, and what to do when a
  build fails.
- `build.sh` settings `SIMHUB_PREFIX`, `SIMHUB_DIR` and `WINE` for SimHub installs outside
  linux-simracing-utils, and clear messages when the prefix, SimHub or the compiler cannot be found.

### Changed
- `build.sh` uses the 32-bit compiler when a prefix has no 64-bit one.

## [0.9.0] - 2026-12-10

### Added
- Version number, following Semantic Versioning. It is shown at the top of the settings screen, written to
  SimHub's log at start, and published as the property `WledFlagsPlugin.Version`.
- This changelog.
- `build.sh` refuses to build when the version in `src/AssemblyInfo.cs` and the newest entry here disagree.

### Changed
- README rewritten: features at a glance, requirements, install, quick start, concepts, a reference for every
  feature, general settings, properties, troubleshooting, build and development notes.

## [0.8.0] - 2026-12-10

### Added
- Profiles: segment layouts per game or car, switched automatically when the game or car changes. The active
  profile's name is published as `WledFlagsPlugin.ActiveProfile`.
- DRS available, DRS open and push-to-pass, each with its own colours, effect and area.

## [0.7.0] - 2026-12-10

### Added
- Idle: a resting look per segment while the game runs and nothing else is showing.
- Low fuel warning, by laps of fuel left or by SimHub's own per-car fuel alert.
- Car tracker: separate colours for cars lapping you, backmarkers and cars of another class.
- Spotter: option to grow the light as the car alongside gets closer.
- Delta to best lap bar, against the session best or the all-time best.
- Gap bars for the cars one place ahead and behind in the standings.

### Fixed
- `build.sh` failed with a Wine version mismatch when SimHub was running in the prefix under a different Wine
  build. It now builds with whichever Wine build is serving the prefix.

## [0.6.0] - 2026-12-10

### Added
- Segments: a strip can be split into segments that each have their own range, direction, brightness and
  choice of what to show. Identify works per segment as well as per device.

### Changed
- Settings file: the LED range, Reverse and the Shows ticks moved from the device to its segments. Settings
  from earlier versions are converted into one segment per device on first load.

## [0.5.0] - 2026-12-10

### Added
- Spotter: one end of the strip lights up while a car is alongside, drawn over everything except the pit
  limiter.

## [0.4.0] - 2026-12-10

### Added
- Car tracker: the strip as a map of the lap, with a dot per car coloured by whether it is ahead of or behind
  you in the standings. Start/finish marker, centred mode, option to hide cars in the pits.
- Car tracker limits: nearest N cars ahead and behind on the road, and a time gap beyond which cars are hidden.

## [0.3.0] - 2026-12-10

### Added
- ABS and traction control: a quick flash over part of the strip, on top of the rev lights. Short bursts are
  held for 150 ms so they stay visible.

## [0.2.0] - 2026-12-10

### Added
- Rev lights: a bar with three colour zones and a shift flash, using SimHub's redline for the car.
- Pit limiter effect.
- Choice per device of what it shows.

### Changed
- The render thread now draws every tick and sends only the frames that changed, instead of each effect
  reporting when its picture changes.

## [0.1.0] - 2026-12-10

### Added
- Track flags from SimHub telemetry shown on WLED strips over the UDP realtime protocol: green, yellow, blue,
  white, orange, black and checkered, with a priority order and a time limit for green.
- Effects: solid, flash, pulse, chase, alternate and checkered, with two colours per flag.
- Per-device brightness, LED range, reverse and Identify.
- Device discovery over mDNS, and reading the name and LED count from the device.
- Test buttons for trying everything without a game.
- Property `WledFlagsPlugin.ActiveFlag`.
- `build.sh`, which builds with the C# compiler inside the SimHub Wine prefix.

[0.15.0]: https://github.com/kmavrov/WledForSimhub/releases/tag/v0.15.0
[0.14.0]: https://github.com/kmavrov/WledForSimhub/releases/tag/v0.14.0
[0.13.0]: https://github.com/kmavrov/WledForSimhub/releases/tag/v0.13.0
[0.12.1]: https://github.com/kmavrov/WledForSimhub/releases/tag/v0.12.1
