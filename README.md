# WLED for SimHub

A [SimHub](https://www.simhubdash.com/) plugin that shows racing telemetry on [WLED](https://kno.wled.ge/) LED
strips: track flags, rev lights, pit limiter, a spotter, a live map of the cars on track and more. It talks to
WLED over the network, so it works with any WLED device and needs no extra hardware or firmware.

**Status:** pre-release (0.x). Everything has been checked with the built-in Test buttons and automated checks of
the drawing code, but most features have not yet been driven in a real session. See [CHANGELOG.md](CHANGELOG.md)
for what each version added.

## Contents

- [Features](#features)
- [Requirements](#requirements)
- [Install](#install)
- [Updating](#updating)
- [Quick start](#quick-start)
- [Concepts](#concepts): devices, segments, what a segment shows, profiles
- [Feature reference](#feature-reference)
- [General settings](#general-settings)
- [SimHub properties](#simhub-properties)
- [How it talks to WLED](#how-it-talks-to-wled)
- [Troubleshooting](#troubleshooting)
- [Reporting a problem](#reporting-a-problem)
- [Building from source](#building-from-source)
- [Development](#development): how the code is organised, tests, versioning, changelog
- [Licence](#licence)

## Features

| Feature | What you see | Needs from the game |
|----|----|----|
| [Flags](#flags) | Green, yellow, blue, white, orange, black and checkered, each with its own colours and effect | Flag state |
| [Pit limiter](#pit-limiter) | A distinct effect while the limiter is on | Pit limiter state |
| [Race start lights](#race-start-lights) | The start sequence, light by light, then green for go | Start lights |
| [Impact lights](#impact-lights) | Blue lights flashing like an emergency vehicle after a crash or a hard hit | G-forces |
| [Rev lights](#rev-lights) | A bar that grows with RPM and flashes at the shift point | RPM |
| [ABS / traction control](#abs--traction-control) | A quick flash on part of the strip while they intervene | ABS / TC activity |
| [Spotter](#spotter) | One end of the strip lights up while a car is alongside | Cars alongside |
| [DRS / push-to-pass](#drs--push-to-pass) | Available, open, and push-to-pass in use | DRS / P2P state |
| [Fuel warning](#fuel-warning) | A pulse when only a few laps of fuel are left | Fuel level |
| [Car tracker](#car-tracker) | The strip as a map of the lap with a dot per car | Opponent positions |
| [Delta to best lap](#delta-to-best-lap) | A bar from the middle: green while gaining, red while losing | Lap delta |
| [Gap bars](#gap-to-the-cars-ahead-and-behind) | How close the cars one place ahead and behind are | Opponent gaps |
| [Lap result flash](#lap-result-flash) | A flash at the line for a session best or an all-time best lap | Lap times |
| [Sector colours](#sector-colours) | Three blocks that show how each sector went | Sector times |
| [Pedal bars](#pedal-bars) | Throttle and brake as two bars | Pedals |
| [Wheel lock / wheelspin](#wheel-lock--wheelspin) | A flash when a wheel locks under braking or spins under power | Wheel speeds |
| [G-force ball](#g-force-ball) | A dot that moves with the sideways G-force | Accelerations |
| [Speed glow](#speed-glow) | The segment changes colour with speed | Speed |
| [Gear indicator](#gear-indicator) | On a matrix: the gear, with the rev lights as a bar above it | Gear, RPM |
| [Tyres and damage](#tyres-and-damage) | On a matrix: the car from above, tyres coloured by wear and the body by damage | Tyre wear, damage |
| [Idle](#idle) | A resting look while the game runs and nothing else is showing | Nothing |

Around those:

- **Segments:** split one strip into parts that each behave like a separate device.
- **Profiles:** different layouts per game or car, switched automatically.
- **Effects:** solid, flash, pulse, chase, alternate, checkered and strobe, with two colours each.
- **No lasting changes to WLED:** when the plugin has nothing to show, the strip goes back to whatever it was
  doing.

Not every game reports everything. A feature whose data the game does not provide simply never appears.

The pictures in this README are not photos. They are drawn by the plugin's own code, from what its Test buttons
show on a strip of 30 LEDs or on a panel, so colours and timing are what the plugin sends; a real strip is
brighter and less even.

## Requirements

- SimHub 9.x. Developed against 9.13.
- One or more WLED devices on the same network. Developed against WLED 0.14 and 0.15.
- In WLED, **Receive UDP realtime** enabled (Config > Sync Interfaces). It is on by default.

SimHub can run on Windows, or on Linux under Wine. Development so far has been on Linux with
[linux-simracing-utils](https://github.com/srounce/linux-simracing-utils).

## Install

1. Download `WledForSimHub-<version>.zip` from the
   [releases page](https://github.com/kmavrov/WledForSimhub/releases). The newest release is at the top.
2. Close SimHub.
3. Copy `WledForSimHub.dll` from the zip into the SimHub program folder, next to `SimHubWPF.exe`. That is
   normally `C:\Program Files (x86)\SimHub`; under Wine it is the same path inside the prefix's `drive_c`.
4. Start SimHub. It announces a new plugin: enable it and tick **Show in left menu**.

To update, use the button on the plugin's page (see [Updating](#updating)), or replace the file the same way.
Settings are kept.

**Updating from 0.9.4 or older**, when the plugin was called "WLED Flags": also delete `WledFlagsPlugin.dll` from
the SimHub folder, or SimHub loads both. Your settings carry over by themselves. The SimHub properties have a
new prefix, `WledPlugin` instead of `WledFlagsPlugin`. The installed version is shown at the top of the
plugin's settings screen.

Each release also has a `.sha256` file to check the download against. You can build the plugin yourself instead:
see [Building from source](#building-from-source).

## Updating

The top of the plugin's page in SimHub says whether a newer version has been published.

- **Update and restart SimHub** downloads the new version, puts it in place of the installed one and restarts
  SimHub, which loads it. Settings are kept. If SimHub does not restart by itself, restart it by hand.
- **Release notes** opens the page of the new version in the browser.
- **Check for updates** asks again at any time.
- **Check for updates when SimHub starts** switches the automatic check off or on. It is on by default.

What it does, exactly:

- The check reads the list of releases of this project from GitHub (`api.github.com`), once per SimHub start
  and when you press the button. The request names the plugin and its version, and nothing else.
- Nothing is downloaded or replaced until you press **Update and restart SimHub**.
- The download is held against the SHA-256 checksum GitHub lists for it, and the file inside must be this
  plugin in the announced version. Otherwise nothing is replaced and the page says why. The checksum catches a
  damaged or swapped download; it does not prove who published the release.
- The running file is renamed to `WledForSimHub.dll.old` and deleted at the next start.
- A release without a downloadable package shows only **Release notes**; install it by hand as described under
  [Install](#install).

## Quick start

1. Open **WLED Connector** in SimHub's left menu. That is how the plugin is listed there.
2. Under **Devices**, click **Discover devices**. Strips found on the network are added switched off. If nothing
   is found, click **Add manually**, type the address, and click **Read from device** to fetch the LED count.
3. Tick **On** for each strip the plugin should use. **Identify** runs a white chase on a strip so you can tell
   which one it is.
4. Each strip starts as one segment that shows flags. Press **Test** next to a flag to see it.
5. To show more, tick boxes under **Shows**, or click **Add segment** to split the strip and give each part its
   own job.

Every feature has a **Test** button that previews it without a game running.

## Concepts

### Devices and segments

A **device** is one WLED strip: its address, number of LEDs, on/off switch and brightness.

Each device is split into one or more **segments**, and every segment behaves like a device of its own. A new
device starts with one segment covering the whole strip.

| Segment setting | Meaning |
|----|----|
| First LED / Count | The range of LEDs, counting from 0. Count 0 means "to the end of the strip". |
| Reverse | Draw from the far end. Everything described as "start" and "end" below follows it. |
| Brightness % | Multiplied by the device brightness and the master brightness. |
| Matrix | Columns and rows, when the segment is an LED matrix instead of a strip. See [Matrix segments](#matrix-segments). |
| Shows | Which features this segment displays. |
| Identify | A white chase on this segment only. |

- **Add segment** adds one after the last. If the last segment runs to the end of the strip, it is cut in half
  to make room, so the button works as "split". A new segment shows nothing until you tick something.
- Segments may leave gaps or overlap. LEDs in no segment stay dark while the plugin has the strip. Where
  segments overlap, the later one is drawn on top.
- The strip is handed back to WLED only when **none** of its segments has anything to show. While one segment is
  lit, the others are dark rather than running WLED's own effect. An [Idle](#idle) segment avoids the strip
  switching back and forth.

### Matrix segments

A segment can be an LED matrix: a panel of LEDs in columns and rows. Give it its size under **Matrix**, as
**Columns** and **Rows**. Leave both at 0 for a strip.

- The segment needs at least columns x rows LEDs. If it has fewer, it is treated as a strip. LEDs of the segment
  beyond the grid stay dark.
- A matrix shows every feature a strip shows. What a strip shows along its length, a matrix shows across its
  width, with every column lit from top to bottom. **Reverse** mirrors it left to right.
- Some things are drawn as real pictures on a matrix: the [gear indicator](#gear-indicator),
  [tyres and damage](#tyres-and-damage), the [spotter](#spotter) as a view from above, and a checkered
  [flag](#flags). The spotter view goes over everything; the gear or the car takes the place of the strip
  displays (rev lights, bars and so on) when the segment has them ticked.
- **Wiring.** If the panel is set up in WLED's own 2D configuration, leave the four wiring boxes unticked: WLED
  then presents the panel row by row from the top left. Otherwise tick what matches the panel: **From right**
  and **From bottom** say where its first LED is, **In columns** that the LEDs run up and down instead of
  across, **Zig-zag** that every second row (or column) runs the other way.
- **Identify** on a matrix shows a green top row, a red left column and a white top left corner. If the panel
  shows anything else, the wiring boxes do not match it yet.

One device can hold strips and matrices side by side, as separate segments.

<img src="docs/images/matrix-rev-lights-16x16.gif" alt="Rev lights on a 16 x 16 panel, shown as columns"> <img src="docs/images/matrix-checkered-16x16.gif" alt="A checkered flag on a 16 x 16 panel"> <img src="docs/images/matrix-spotter-16x16.gif" alt="The spotter on a 16 x 16 panel: a car passing on the left, then on the right">

From left to right: rev lights as columns, a checkered flag, and the spotter view from above.

Panels need not be square. The checkered flag and the spotter on 8 x 8 and on 32 x 8:

<img src="docs/images/matrix-checkered-8x8.gif" alt="A checkered flag on a 8 x 8 panel"> <img src="docs/images/matrix-spotter-8x8.gif" alt="The spotter on a 8 x 8 panel"> <img src="docs/images/matrix-checkered-32x8.gif" alt="A checkered flag on a 32 x 8 panel"> <img src="docs/images/matrix-spotter-32x8.gif" alt="The spotter on a 32 x 8 panel">

### What a segment shows

Each segment has a tick under **Shows** for every feature. A device's first segment starts with Flags ticked;
everything else is off until you tick it.

When several things apply to one segment at the same moment, they are layered in this order:

1. The **impact lights** take the whole segment.
2. Otherwise the **pit limiter** takes the whole segment.
3. Otherwise the **race start lights** take the whole segment.
4. Otherwise the **lap result flash** takes the whole segment.
5. Otherwise a **flag** takes the whole segment.
6. Otherwise one **base** is drawn, the first of these that applies: rev lights, car tracker, delta bar, gap
   bars, sector colours, pedal bars, G-force ball, speed glow, idle.
7. On top of the base, each over its own area: fuel warning, DRS / push-to-pass, wheel lock / wheelspin,
   ABS / TC.
8. The **spotter** is drawn last, over flags, the base and its overlays, but not over the impact lights or
   the pit limiter.

The bases each want a whole segment, so give them separate segments. A typical layout is one strip with rev
lights in the middle and flags on a short segment at each end.

Features in step 7 and 8 cover an **area** of the segment:

| Area | Covers |
|----|----|
| Start | The first part of the segment |
| End | The last part |
| BothEnds | Both the first and the last part |
| Full | The whole segment |

### Profiles

A profile remembers how every device is split into segments and what each segment shows. Colours, effects and
limits are shared by all profiles.

- Each profile can name a **game** and some text the **car** name must contain.
- With **Switch automatically** on, a change of game or car selects the profile that names that game and car,
  else one that names the game, else the first profile with no game.
- A profile picked by hand stays active until the game or car changes again.
- **New** copies the active profile. **New for this game and car** also fills in what you are driving, which is
  shown after "Now:".
- Edits to segments always go into the active profile.
- Layouts are remembered per device address. A device whose address changes keeps the segments it has when you
  switch to a profile that has not seen the new address.

### Effects

Flags, the pit limiter, impact lights, idle and the area features each have a main colour, a second colour and
an effect.
Every colour has a picker: click the swatch for a palette of colours that work well on LEDs, or open its
Advanced tab to choose any colour. The box next to it takes an exact value typed or pasted as `#RRGGBB`. A
picked colour shows on the strip at once, so you can press Test and adjust it while watching.

| Effect | What it does | On a strip |
|----|----|----|
| Solid | Main colour only | <img src="docs/images/effect-solid.png" alt="Solid" width="360"> |
| Flash | Switches between the two colours | <img src="docs/images/effect-flash.gif" alt="Flash" width="360"> |
| Pulse | Fades smoothly between the two colours | <img src="docs/images/effect-pulse.gif" alt="Pulse" width="360"> |
| Chase | Blocks of the main colour travelling along the segment | <img src="docs/images/effect-chase.gif" alt="Chase" width="360"> |
| Alternate | Two halves that swap colours | <img src="docs/images/effect-alternate.gif" alt="Alternate" width="360"> |
| Checkered | Small blocks that swap colours | <img src="docs/images/effect-checkered.gif" alt="Checkered" width="360"> |
| Strobe | The two halves take turns double-flashing, the first in the main colour and the second in the second colour, like an emergency vehicle | <img src="docs/images/effect-strobe.gif" alt="Strobe" width="360"> |

## Feature reference

### Flags

![The flags on a strip, one after another: green, yellow, blue, white, orange, black and checkered](docs/images/flags.gif)

SimHub reports seven flags: green, yellow, blue, white, orange, black and checkered. Each can be switched off
and has its own colours and effect.

- If several are active, the most important one is shown: black, checkered, yellow, blue, orange, white, green.
- **Green** is shown for 5 seconds and then released, because many games report green for the whole session. Set
  the duration to 0 to keep it on for as long as the game reports it.
- **Black** defaults to a white flash, since black light cannot be seen.
- On a [matrix segment](#matrix-segments) a flag with the checkered effect is drawn as squares in both
  directions, like the real flag.

### Pit limiter

![The pit limiter on a strip](docs/images/pit-limiter.gif)

One colour pair and effect, shown while the pit limiter is on. The default is magenta alternating halves; no
flag uses magenta, so it cannot be mistaken for one.

### Race start lights

![Five red start lights coming on one by one, then green for go](docs/images/start-lights.gif)

Mirrors the game's start lights. The segment is divided into one block per light, with a dark LED between
blocks when there is room, and the blocks come on as the lights do. When the lights go out, the whole segment
shows the go colour for a moment and then returns to what it normally shows.

| Setting | Default | Meaning |
|----|----|----|
| Lights | Red | Colour of a light that is on |
| Go | Green | Colour of the whole segment when the race starts |
| Show the go colour for | 2 seconds | 0 leaves it out |

- The number of lights is the game's. Five are assumed when the game does not say.
- The go colour only appears right after the lights were seen coming on, so joining a running race or
  coming back from a pause does not show it.
- During the start it takes over from flags, rev lights and everything below them on the segment. Only the
  impact lights and the pit limiter come first.

### Impact lights

![Impact lights on a strip](docs/images/impact.gif)

Flashes the segment when the car's G-force reaches a limit, which is what a crash or a hard hit does, and
carries on for a few seconds afterwards.

| Setting | Default | Meaning |
|----|----|----|
| Colours and effect | Blue and blue, Strobe | The default looks like an ambulance. Make the second colour red for a police car. Any effect can be chosen. |
| Flash at this G-force or more | 100 (10 G) | In tenths of a G |
| Keep flashing for | 3 seconds | Counted from the moment the G-force drops below the limit again |

- The G-force is the push forwards, backwards and sideways together. Braking and cornering count, so set the
  limit above what the car reaches on its own: about 2 G for a GT car, 5 or 6 for a fast single-seater.
- The vertical part is left out, so kerbs and bumps do not set it off.
- For games that do not report accelerations, SimHub's own figure is used, which it works out from the change
  in speed. A jump back to the pits can look like a hit to that figure.
- The lights take over the segment from everything else, the pit limiter included.

### Lap result flash

![A green flash for a session best lap, then a purple one for an all-time best](docs/images/lap-result.gif)

Flashes the segment as you cross the line when the lap was a best, and shows nothing for any other lap.

| Look | Default | When |
|----|----|----|
| Session best | Green flash | Your best lap of this session |
| All-time best | Purple flash | Your best lap ever with this car on this track; wins when both are true |

- It is shown for 3 seconds by default, and for that time takes over from flags and what is below them.
- Each look has its own colours, effect and on/off switch.
- The first timed lap of a session is always a session best.

### Rev lights

![Rev lights filling the strip up to the shift point](docs/images/rev-lights.gif)

A bar that grows with RPM: green for the first half, amber for the next 30%, red for the last 20%. At the shift
point the whole bar flashes in the shift colour.

- The bar starts at 70% of the redline and is full at 97%. Both are adjustable.
- The redline comes from SimHub's car settings, per gear when the car has it, otherwise from the game's maximum
  RPM. Tuning a car in SimHub carries over.
- **Fill from both ends** grows the bar from both ends towards the middle.
- While you drive, the segment stays dark below the starting RPM.

### ABS / traction control

![ABS, then traction control, flashing at one end of the strip](docs/images/assists.gif)

A quick flash while ABS or traction control is intervening. By default ABS is orange at the start of the segment
and TC is cyan at the end, each covering 25%, flashing every 80 ms.

- They are drawn on top of the base, so they can share a segment with rev lights.
- A burst is shown for at least 150 ms, so a single-frame intervention is still visible.
- Flags and the pit limiter hide them.

### Spotter

![The spotter: a car on the left, then a car on the right](docs/images/spotter.gif)

Lights one end of the segment in red while a car is alongside: the start for a car on the left, the end for a
car on the right, 30% each by default. Each side has its own colours, effect and area, so the sides can be
swapped if the strip runs the other way.

- **Grow as the car gets closer** (off by default) starts the light at a fifth of its size and grows it to full
  size as the car closes in, between two distances you set. The distance is whatever the game reports through
  SimHub, assumed to be metres; this has not been confirmed in a game yet. A game that reports no distance gets
  the full size.
- On a [matrix segment](#matrix-segments) the spotter is a view from above instead: your car in the middle of
  the panel, and the car alongside on its side, further up when it is ahead and further down when it is behind.
  It takes the whole panel while a car is alongside. Where the other car sits is worked out from the distance
  and angle the game reports, taking the angle as degrees with 0 straight ahead; this has not been confirmed in
  a game yet. A game that reports neither shows the car level with yours.

### DRS / push-to-pass

![DRS available, DRS open, then push-to-pass](docs/images/drs.gif)

Three states, each with its own colours, effect and area:

- **DRS available:** a green pulse at the end of the segment.
- **DRS open:** solid green in the same place, replacing the pulse while it lasts.
- **Push-to-pass:** solid violet at the start of the segment.

Flags and the pit limiter hide them.

### Fuel warning

![The fuel warning on a strip](docs/images/fuel.gif)

A pulse, orange-red by default, for as long as fuel is low.

- Low means SimHub's estimate of laps left is at or below the limit you set (2 by default). Set the limit to 0 to
  follow SimHub's own per-car fuel alert instead.
- Its default area is Full, so give it a small segment of its own, or pick Start or End to share one.
- SimHub needs a lap or two of driving before it has an estimate.
- Flags and the pit limiter hide it.

### Car tracker

![The car tracker: your car in white driving a lap through six other cars](docs/images/tracker.gif)

The segment becomes a map of the lap, with one dot per car at its position around the track.

| Dot | Default colour |
|----|----|
| You | White, three LEDs wide |
| Car ahead of you in the standings | Red |
| Car behind you in the standings | Blue |
| Car a lap or more ahead: it is lapping you | Magenta |
| Car a lap or more behind: a backmarker | Dim grey |
| Car of another class | Dim amber |
| Start/finish line | Dim white marker |

- When cars share an LED the most important one wins: you, a car lapping you, cars ahead, cars behind,
  backmarkers, other classes.
- The start/finish marker can be moved along the segment, so the map can be lined up with how the strip is
  mounted.
- **Keep me centred** holds your car in the middle and slides the lap past it. That suits a straight strip;
  leave it off for a strip laid out as a loop.
- **Cars to show ahead / behind** keeps only the nearest N cars each way on the road (0 = all).
- **Time limit** hides cars more than this many seconds away from you (60 by default, 0 = no limit). A car whose
  gap the game does not report is still shown.
- Cars in the pits are hidden by default. The lapped and class markings, and other cars altogether, can be
  switched off.

The colours follow the race standings, while the "cars to show" limits count the nearest cars on the road. A car
just in front of you on the road can therefore be coloured as a backmarker.

### Delta to best lap

![The delta bar swinging between a gain and a loss](docs/images/delta.gif)

A bar that grows from the middle of the segment: green towards the end while you are gaining on your best lap,
red towards the start while you are losing. It is full at one second by default.

- The reference is the best lap of the session, or the all-time best if you prefer.
- Nothing is shown until a reference lap exists.

### Gap to the cars ahead and behind

![The gap bars for the car ahead and the car behind](docs/images/gap.gif)

A simpler alternative to the car tracker. You are the LED in the middle of the segment, with a bar each side.

- The bar towards the end of the segment (green) is the car one place ahead of you. It appears when the gap
  drops below three seconds and fills its half as you reach its bumper.
- The bar towards the start (red) is the car one place behind, growing as it catches you.
- "Ahead" and "behind" are places in the standings. The three-second scale and the colours are adjustable.

### Sector colours

![Three sector blocks lighting one after another](docs/images/sectors.gif)

The segment is divided into three blocks, one per sector. A block lights up when its sector is completed:

| Colour | Default | Meaning |
|----|----|----|
| Your best | Purple | Your best time in that sector |
| Faster | Green | Faster than the same sector of your best lap |
| Slower | Amber | Slower than the same sector of your best lap |

- For the first 5 seconds of a lap, the lap just finished stays on show, so the last sector can be seen.
- Until a sector is completed in a lap, there is nothing to show and the segment falls through to what comes
  next.

### Pedal bars

![Throttle in green, then brake in red, growing from the middle](docs/images/pedals.gif)

Throttle and brake as two bars from a marker in the middle of the segment: throttle in green towards the end,
brake in red towards the start. Tick Reverse on the segment to swap the sides.

### Wheel lock / wheelspin

![A wheel lock in pink, then wheelspin in yellow](docs/images/wheel-slip.gif)

A flash over an area of the segment, like ABS / TC and with the same tempo and area size. By default a locked
wheel is pink at the start of the segment and wheelspin is yellow at the end.

- **Lock:** while you brake, a wheel is turning clearly slower than the fastest one.
- **Wheelspin:** under power, a wheel is turning clearly faster than the slowest one.
- "Clearly" is 15% by default. Raise it if tight corners set it off.
- The wheels are compared with each other, so it does not matter what unit a game reports them in. A
  four-wheel-drive car spinning all its wheels equally is not seen.
- They are drawn on top of the base, and hidden by a flag or the pit limiter.

### G-force ball

![The G-force ball moving from side to side](docs/images/g-ball.gif)

A dot that rests in the middle of the segment and moves towards one end as the sideways G-force grows. It is 3
LEDs wide and reaches the end at 3 G by default. Which way is left depends on the game: tick Reverse on the
segment if it moves the wrong way.

### Speed glow

![The speed glow going from blue at a standstill to red at top speed](docs/images/speed.gif)

The whole segment in a colour between two, by speed: blue standing still, red at 300 km/h by default. It is the
last display before idle, so it suits a segment that shows nothing else.

### Gear indicator

<img src="docs/images/matrix-gear-3x6.gif" alt="The gear indicator on a 3 x 6 panel"> <img src="docs/images/matrix-gear-5x8.gif" alt="The gear indicator on a 5 x 8 panel"> <img src="docs/images/matrix-gear-8x8.gif" alt="The gear indicator on a 8 x 8 panel"> <img src="docs/images/matrix-gear-16x16.gif" alt="The gear indicator on a 16 x 16 panel"> <img src="docs/images/matrix-gear-32x8.gif" alt="The gear indicator on a 32 x 8 panel">

The same test on five panels, as columns x rows: 3 x 6, 5 x 8, 8 x 8, 16 x 16 and 32 x 8.

For [matrix segments](#matrix-segments) with **Gear** ticked. The gear is drawn as large as the panel allows: a
digit, R or N. Along the top runs a bar of rev lights, in the colours and with the start and shift points of the
[rev lights](#rev-lights) section; at the shift point the bar flashes and the gear takes its shift colour, blue by
default. The bar can be switched off.

The smallest panels that work, as columns x rows:

| What it shows | Smallest size | LEDs |
|---------------|---------------|------|
| Gear only, with the bar switched off | 3 x 5 | 15 |
| Gear and rev bar | 3 x 6 | 18 |
| The larger digit, gear only | 5 x 7 | 35 |
| The larger digit and rev bar | 5 x 8 | 40 |

A smaller panel shows no gear, only the bar. At 3 columns the bar has just three steps, so there the gear changing
colour is the real shift light. The digit doubles in size from 10 columns and 14 rows below the bar. The bar
takes one row for every 8 rows of the panel, and gives one of several rows up when the gear would otherwise
touch it, as on 16 x 16. With a one-row bar and no row to spare, as on 8 x 8, the gear sits right under the bar.

### Tyres and damage

<img src="docs/images/matrix-car-8x8.gif" alt="Tyres wearing, then the body turning red with damage, on a 8 x 8 panel"> <img src="docs/images/matrix-car-16x16.gif" alt="Tyres wearing, then the body turning red with damage, on a 16 x 16 panel"> <img src="docs/images/matrix-car-32x8.gif" alt="Tyres wearing, then the body turning red with damage, on a 32 x 8 panel">

Tyres wearing, then damage, on panels of 8 x 8, 16 x 16 and 32 x 8.

For [matrix segments](#matrix-segments). The panel shows the car from above:

- With **Tyres** ticked, a tyre in each corner, from green when new to red when worn. By default a tyre is fully
  red at 40% tread left. It reads the tyre wear SimHub reports, taking 100 as a new tyre.
- With **Damage** ticked, the body between the tyres, from dim grey without damage to red for a wreck. It follows
  the worst-hit part of the car. What counts as damage differs from game to game.

The gear indicator takes their place on a segment that shows it too. None of this has been checked in a game yet.

### Idle

![The idle look: dim white](docs/images/idle.png)

The resting look of a segment while the game is running, paused or not, and it has nothing else to show: dim
white by default, with its own colours and effect.

A strip with an idle segment stays with the plugin for the whole session instead of dropping back to WLED's own
effect between events.

## General settings

| Setting | Meaning |
|----|----|
| Show game telemetry on WLED devices | Master switch. The Test and Identify buttons work even when it is off. |
| Effect tempo (ms) | Speed of flash, alternate and checkered; pulse and chase scale with it. |
| Green flag duration (s) | How long green is shown. 0 = for as long as the game reports it. |
| Master brightness (%) | Multiplied by each device's and segment's own brightness. |

The update line above these settings is described under [Updating](#updating).

Every section of the page folds away with a click on its title, and opens again the same way. **Fold all
sections** leaves only the titles, **Unfold all** opens everything. The page remembers what was folded.

ABS / TC and the spotter have their own, faster tempo in the ABS / traction control section.

## SimHub properties

For use in dashboards and formulas:

| Property | Value |
|----|----|
| `WledPlugin.ActiveFlag` | The flag being shown: `None`, `Green`, `Yellow`, `Blue`, `White`, `Orange`, `Black` or `Checkered` |
| `WledPlugin.ActiveProfile` | Name of the active profile |
| `WledPlugin.Version` | Version of the plugin |

## How it talks to WLED

The plugin uses WLED's **UDP realtime protocol** (DRGB, and DNRGB for strips over 490 LEDs) on port 21324.

- While the plugin sends frames, it owns the strip. When it stops, WLED returns to whatever effect or preset it
  was running. Nothing on the device is saved or changed.
- If SimHub stops unexpectedly, the strip recovers by itself after 2 seconds.
- Realtime mode takes over the **whole** strip. That is why LEDs outside the plugin's segments go dark while it
  is showing something.
- Device discovery uses mDNS, and **Read from device** reads the name and LED count from WLED's JSON API. These
  are the only other requests the plugin sends to devices.

The only thing the plugin contacts outside your network is GitHub, for the update check: see
[Updating](#updating).

## Troubleshooting

**The Test button does nothing.**
The status line under the device list says why. Usually no segment on a switched-on device has that feature
ticked under Shows, or the device itself is not ticked On.

**Test works for one strip but not another.**
Check the address with **Read from device**. Check that Receive UDP realtime is enabled in that device's WLED
settings and that its UDP port is 21324.

**Discover devices finds nothing.**
Discovery relies on mDNS, which does not cross routers or some guest and isolated Wi-Fi networks. Add the device
by address instead.

**Tests work but nothing happens in the game.**
Check that SimHub itself is receiving data from the game, for example on one of its dashboards. Check that the
master switch at the top of the plugin's screen is on. Remember that not every game reports every signal.

**The strip goes dark between events.**
That is realtime mode holding the strip while another segment is lit, or a base such as rev lights below its
starting RPM. Tick Idle on the segment to give it a resting look.

**Left and right, or start and end, are the wrong way round.**
Tick Reverse on the segment, or swap the areas of the two sides.

**On Linux, tests work but the game gives no data.**
SimHub must be started through the linux-simracing-utils launcher, which also starts the telemetry bridge. The
menu entry that the SimHub installer creates starts it under the system Wine without the bridge.

## Reporting a problem

Problems are reported as issues on the [project's GitHub page](https://github.com/kmavrov/WledForSimhub/issues).
A debug report answers most of the first questions:

1. On the plugin's page in SimHub, tick **Debug log**.
2. Make the problem happen again.
3. Press **Copy report** and paste it into the issue.

- The debug log is off by default and switches itself off again whenever SimHub restarts.
- While it is on, the plugin writes to `WledForSimHub.log` in SimHub's `Logs` folder: the versions, the devices
  and segments with their sizes and what they show, which values the game reports, and what the plugin shows,
  each only when it changes. **Open log folder** opens that folder.
- Device addresses, device and segment names, and user folders are left out, since the report goes on a public
  page. Read it through before posting all the same. The game and car names are in it.
- The file is limited to about 2 MB; an older part is kept beside it as `WledForSimHub.old.log`.
- The report is the top of that picture plus the last 300 lines of the log.

## Building from source

The plugin builds against the SimHub installed on your machine and needs no Visual Studio or .NET SDK.

| | Linux (SimHub under Wine) | Windows |
|----|----|----|
| Build | `./build.sh` | `build.bat` |
| Build and install | `./build.sh install` | `build.bat install` |

The result is `build/WledForSimHub.dll`. [BUILDING.md](BUILDING.md) has the requirements, the settings for
installs in unusual places, Visual Studio notes and what to do when a build fails.

The Linux route is how every version so far has been built. The Windows route has only been run under Wine, not
yet on a real Windows machine.

The sources are limited to **C# 5** and the settings screen is built in code rather than XAML, because the
compiler available inside a Wine prefix supports nothing more. Avoid string interpolation, `?.`, `nameof` and
expression-bodied members.

### Project layout

| Path | Contents |
|----|----|
| `src/` | The plugin. [ARCHITECTURE.md](ARCHITECTURE.md) explains how its files fit together. |
| `tests/` | Tests for the settings, the drawing code, the renderer and the updater. Run with `./test.sh`. |
| `build.sh`, `test.sh`, `tools/` | Build and test scripts for Linux |
| `pictures.sh`, `tools/pictures/`, `docs/images/` | The pictures in this README and the script that draws them |
| `build.bat`, `WledForSimHub.csproj` | Build for Windows, and the Visual Studio project |
| `BUILDING.md` | Build instructions for both |
| `CHANGELOG.md` | What changed in each version |
| `LICENSE` | The MIT licence |

## Development

The code was written with an AI coding assistant (Claude Code) directed by a human, and the commit history says
so. It is meant to be read and changed by people all the same: start with [ARCHITECTURE.md](ARCHITECTURE.md),
which maps the code and lists the steps for adding a feature.

### Versioning

The project follows [Semantic Versioning](https://semver.org/). The version lives in `src/AssemblyInfo.cs` and is
shown at the top of the settings screen and in SimHub's log.

What counts as the public interface is the **settings file**, the **SimHub properties** and how the plugin
behaves towards WLED.

| Change | While 0.x | From 1.0.0 |
|----|----|----|
| Bug fix, no new settings | Patch | Patch |
| New feature or setting; older settings files still load | Minor | Minor |
| Older settings files no longer load, a property is removed or renamed | Minor, called out in the changelog | Major |

1.0.0 will be the first version whose features have all been driven in a real session. Until then, releases are
marked as pre-releases.

### With every change

Run `./test.sh` before committing; it builds the plugin and runs the tests. Each feature or fix is one commit
that also does the first three of these, and is then tagged and published:

1. Bumps the version in `src/AssemblyInfo.cs`.
2. Adds an entry at the top of `CHANGELOG.md`.
3. Updates this README: the feature table, the feature reference, and any of Concepts, General settings,
   SimHub properties or Troubleshooting that it touches.
   When what a feature draws has changed, `./pictures.sh` redraws the pictures; it needs Python with Pillow.
4. Is tagged `vX.Y.Z`.
5. Is published on the releases page with the built plugin attached.

Both builds refuse to run if the version in `src/AssemblyInfo.cs` and the newest version in `CHANGELOG.md`
disagree.

### Settings compatibility

- Enums stored in the settings file (`TrackFlag`, `FlagEffect`, `AssistArea`) are saved by number. Never
  renumber them.
- Lists in the settings classes are left `null` by constructors and filled in `Normalize()`, because JSON.net
  appends to lists that are already populated.
- A setting that is replaced stays readable: keep the old field, convert it in `Normalize()`, and stop writing it
  with a `ShouldSerialize…` method.

## Licence

[MIT](LICENSE). You may use, change and redistribute the plugin, including commercially, as long as the
copyright notice and licence text stay with it. It comes with no warranty.

SimHub and WLED are separate projects with their own licences; this plugin is not affiliated with either.
