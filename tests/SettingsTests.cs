// Loading, repairing and migrating settings, segments and profiles.
//
// The fixtures are settings files as older versions wrote them. If one of these
// tests fails after a change to the settings classes, people's saved settings would
// have been lost or altered on update.

using System;
using System.IO;
using Newtonsoft.Json;
using WledForSimHub;

namespace WledForSimHub.Tests
{
    public static class SettingsTests
    {
        public static void Run()
        {
            Defaults();
            OldFlashSwitch();
            RangeFromBeforeSegments();
            DamagedValues();
            Splitting();
            Profiles();
            RenamedPlugin();
        }

        private static void RenamedPlugin()
        {
            Check.Group("Updating from WLED Flags (the plugin's name up to 0.9.4)");
            string folder = Path.Combine(Path.GetTempPath(), "wled-for-simhub-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string oldFile = Path.Combine(folder, Legacy.OldSettingsFile);
                string newFile = Path.Combine(folder, Legacy.NewSettingsFile);

                Check.That("nothing to carry over on a fresh install", !Legacy.CarryOverSettings(folder) && !File.Exists(newFile));

                File.WriteAllText(oldFile, File.ReadAllText(Path.Combine("tests", "fixtures", "settings-0.1.json")));
                Check.That("old settings are copied to the new name", Legacy.CarryOverSettings(folder) && File.Exists(newFile));
                Check.That("the old file is left in place", File.Exists(oldFile));
                Check.That("and they load", Load(File.ReadAllText(newFile)).Devices.Count == 2);

                File.WriteAllText(newFile, "{}");
                Check.That("settings saved under the new name are never overwritten", !Legacy.CarryOverSettings(folder) && File.ReadAllText(newFile) == "{}");

                Check.That("no old plugin file: no warning", !Legacy.OldPluginStillInstalled(folder));
                File.WriteAllText(Path.Combine(folder, Legacy.OldDllName), "");
                Check.That("an old plugin file left behind is noticed", Legacy.OldPluginStillInstalled(folder));
                Check.That("a missing folder is not an error", !Legacy.CarryOverSettings(Path.Combine(folder, "nowhere")) && !Legacy.OldPluginStillInstalled(Path.Combine(folder, "nowhere")));
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        private static WledSettings Load(string json)
        {
            WledSettings settings = JsonConvert.DeserializeObject<WledSettings>(json) ?? new WledSettings();
            settings.Normalize();
            return settings;
        }

        private static WledSettings LoadFixture(string name)
        {
            return Load(File.ReadAllText(Path.Combine("tests", "fixtures", name)));
        }

        /// <summary>Saving and loading again must not change anything, or settings would drift on every start.</summary>
        private static bool SurvivesSaveAndLoad(WledSettings settings)
        {
            string saved = JsonConvert.SerializeObject(settings);
            return JsonConvert.SerializeObject(Load(saved)) == saved;
        }

        private static void Defaults()
        {
            Check.Group("Settings: an empty file gives working defaults");
            WledSettings s = Load("{}");
            Check.That("one entry per flag", s.Flags.Count == 7);
            Check.That("the matrix displays have their settings, and are off on a segment until ticked",
                s.Gear != null && s.Tyres != null && s.Damage != null && s.Tyres.WornPercent == 40
                && !new SegmentSettings().ShowGear && !new SegmentSettings().ShowTyres && !new SegmentSettings().ShowDamage);
            WledSettings grid = Load("{\"Devices\":[{\"Host\":\"192.0.2.1\",\"LedCount\":64,\"Segments\":[{\"MatrixWidth\":9999,\"MatrixHeight\":-4}]}]}");
            Check.That("a matrix size out of range is brought back into it",
                grid.Devices[0].Segments[0].MatrixWidth == Matrix.MaxSide && grid.Devices[0].Segments[0].MatrixHeight == 0);
            Check.That("a segment is a strip unless told otherwise",
                new SegmentSettings().MatrixWidth == 0 && !new SegmentSettings().IsMatrix(64));
            Check.That("every section of the settings screen is unfolded", s.ClosedSections.Count == 0 && s.IsSectionOpen("FLAGS"));
            s.SetSectionOpen("FLAGS", false);
            s.SetSectionOpen("FLAGS", false);
            Check.That("a folded section is remembered once, and the others stay open",
                !s.IsSectionOpen("FLAGS") && s.ClosedSections.Count == 1 && s.IsSectionOpen("IDLE"));
            Check.That("folded sections survive saving and loading",
                !Load(JsonConvert.SerializeObject(s)).IsSectionOpen("FLAGS"));
            s.SetSectionOpen("FLAGS", true);
            Check.That("unfolding forgets it again", s.IsSectionOpen("FLAGS") && s.ClosedSections.Count == 0);
            Check.That("yellow flashes, green is solid, checkered is checkered",
                s.Find(TrackFlag.Yellow).Effect == FlagEffect.Flash
                && s.Find(TrackFlag.Green).Effect == FlagEffect.Solid
                && s.Find(TrackFlag.Checkered).Effect == FlagEffect.Checkered);
            Check.That("every feature has its settings", s.PitLimiter != null && s.Idle != null && s.RevLights != null
                && s.Tracker != null && s.Delta != null && s.Gap != null && s.Abs != null && s.Tc != null && s.Fuel != null
                && s.SpotterLeft != null && s.SpotterRight != null && s.DrsAvailable != null && s.DrsActive != null && s.PushToPass != null);
            Check.That("the newer displays and looks all exist", s.Sectors != null && s.Pedals != null && s.GBall != null && s.Speed != null
                && s.LapSessionBest != null && s.LapAllTimeBest != null && s.WheelLock != null && s.WheelSpin != null);
            Check.That("lap result: green for a session best, purple for an all-time best, for three seconds",
                s.LapSessionBest.Color == "#00FF00" && s.LapAllTimeBest.Color == "#B000FF" && s.LapFlashSeconds == 3);
            Check.That("start lights: red lights, green go for two seconds", s.StartLights != null && s.StartLights.Enabled
                && s.StartLights.Color == "#FF0000" && s.StartLights.GoColor == "#00FF00" && s.StartLights.GoSeconds == 2);
            Check.That("impact lights: a blue strobe at 10 G, held for three seconds", s.Impact != null && s.Impact.Effect == FlagEffect.Strobe
                && s.Impact.Color == "#0000FF" && s.Impact.Color2 == "#0000FF" && s.Impact.ThresholdTenths == 100 && s.Impact.HoldSeconds == 3);
            Check.That("one profile, and it is active", s.Profiles.Count == 1 && s.ActiveProfile == s.Profiles[0].Name);
            Check.That("a file containing only 'null' also works", Load("null").Flags.Count == 7);
            Check.That("survives save and load", SurvivesSaveAndLoad(s));
        }

        private static void OldFlashSwitch()
        {
            Check.Group("Settings: a file from version 0.1 (flags had an on/off Flash switch)");
            WledSettings s = LoadFixture("settings-0.1.json");
            Check.That("both devices kept", s.Devices.Count == 2 && s.Devices[1].Host == "192.0.2.11" && s.Devices[1].LedCount == 156);
            Check.That("device on/off kept", !s.Devices[0].Enabled && s.Devices[1].Enabled);
            Check.That("master brightness kept", s.BrightnessPercent == 70);
            Check.That("Flash true became the Flash effect", s.Find(TrackFlag.Yellow).Effect == FlagEffect.Flash);
            Check.That("Flash false became Solid", s.Find(TrackFlag.Green).Effect == FlagEffect.Solid);
            Check.That("checkered became the Checkered effect", s.Find(TrackFlag.Checkered).Effect == FlagEffect.Checkered);
            Check.That("a flag that was switched off stays off", !s.Find(TrackFlag.Blue).Enabled);
            Check.That("each device got one segment over the whole strip, showing flags",
                s.Devices[1].Segments.Count == 1 && s.Devices[1].Segments[0].Start == 0
                && s.Devices[1].Segments[0].Length == 0 && s.Devices[1].Segments[0].ShowFlags);
            Check.That("the old Flash switch is not written back", !JsonConvert.SerializeObject(s).Contains("\"Flash\""));
            Check.That("survives save and load", SurvivesSaveAndLoad(s));
        }

        private static void RangeFromBeforeSegments()
        {
            Check.Group("Settings: a file from version 0.5 (range and Shows ticks were on the device)");
            WledSettings s = LoadFixture("settings-0.5.json");
            SegmentSettings segment = s.Devices[0].Segments[0];
            Check.That("the range moved to the first segment", s.Devices[0].Segments.Count == 1 && segment.Start == 10 && segment.Length == 40 && segment.Reverse);
            Check.That("the Shows ticks moved with it", !segment.ShowFlags && segment.ShowRevLights && segment.ShowSpotter && !segment.ShowTracker);
            Check.That("device brightness stayed on the device", s.Devices[0].BrightnessPercent == 80 && segment.BrightnessPercent == 100);
            string saved = JsonConvert.SerializeObject(s);
            Check.That("the old device-level fields are not written back", !saved.Contains("SegmentStart"));
            Check.That("survives save and load", SurvivesSaveAndLoad(s));
        }

        private static void DamagedValues()
        {
            Check.Group("Settings: out-of-range and missing values are repaired");
            WledSettings s = Load(@"{
                'FlashIntervalMs': -5, 'BrightnessPercent': 0, 'AssistSizePercent': 500, 'ActiveProfile': 'gone',
                'SpotterNearDistance': 50, 'SpotterFarDistance': 3,
                'Devices': [null, {'Host': null, 'LedCount': 0, 'Port': 99999, 'Segments': [null, {'Start': 900, 'Length': -4, 'BrightnessPercent': 0}]}],
                'Flags': [null, {'Flag': 0}, {'Flag': 5, 'Color': null, 'Effect': 99}],
                'RevLights': {'StartPercent': 150, 'ShiftPercent': 2},
                'Abs': {'Area': 42, 'Effect': 0},
                'Impact': {'ThresholdTenths': 0, 'HoldSeconds': 999, 'Color': '#FF0000', 'Effect': 7},
                'Profiles': [null, {'Name': 'A'}, {'Name': 'a'}, {'Name': ''}]
            }".Replace('\'', '"'));
            Check.That("numbers are forced into range", s.FlashIntervalMs == 50 && s.BrightnessPercent == 1 && s.AssistSizePercent == 100);
            Check.That("far distance is kept beyond near distance", s.SpotterFarDistance > s.SpotterNearDistance);
            Check.That("empty list entries are dropped", s.Devices.Count == 1 && s.Devices[0].Segments.Count == 1);
            Check.That("device values are repaired", s.Devices[0].Host == "" && s.Devices[0].LedCount == 1 && s.Devices[0].Port == 21324);
            Check.That("a segment is pulled back onto the strip", s.Devices[0].Segments[0].Start == 0 && s.Devices[0].Segments[0].Length >= 0 && s.Devices[0].Segments[0].BrightnessPercent == 1);
            Check.That("all seven flags exist again", s.Flags.Count == 7);
            Check.That("an unknown effect falls back to the flag's default", s.Find(TrackFlag.Yellow).Effect == FlagEffect.Flash && s.Find(TrackFlag.Yellow).Color != null);
            Check.That("rev lights: the shift point stays above the start", s.RevLights.StartPercent == 98 && s.RevLights.ShiftPercent == 99);
            Check.That("an unknown area falls back", s.Abs.Area == AssistArea.Start && s.Abs.Effect == FlagEffect.Solid);
            Check.That("impact lights: limits are forced into range, the chosen look is kept", s.Impact.ThresholdTenths == 5 && s.Impact.HoldSeconds == 60
                && s.Impact.Color == "#FF0000" && s.Impact.Effect == FlagEffect.Strobe);
            Check.That("profile names are made unique and non-empty", s.Profiles.Count == 3 && s.Profiles[0].Name != s.Profiles[1].Name && s.Profiles[2].Name != "");
            Check.That("a missing active profile is replaced by the first", s.ActiveProfile == s.Profiles[0].Name);
            Check.That("normalising twice changes nothing", SurvivesSaveAndLoad(s));
        }

        private static void Splitting()
        {
            Check.Group("Segments: Add segment works as split");
            WledDeviceSettings device = new WledDeviceSettings();
            device.LedCount = 156;
            device.EnsureSegments();
            device.AddSegment();
            device.AddSegment();
            string ranges = "";
            foreach (SegmentSettings segment in device.Segments)
            {
                int start, length;
                segment.GetRange(device.GetTotalLeds(), out start, out length);
                ranges += start + "+" + length + " ";
            }
            Check.Equal("the last segment is halved each time", "0+78 78+39 117+39 ", ranges);
            Check.That("only the first segment shows flags", device.Segments[0].ShowFlags && !device.Segments[1].ShowFlags && !device.Segments[2].ShowFlags);
            Check.That("Shows() follows the ticks", device.Segments[0].Shows(Feature.Flags) && !device.Segments[0].Shows(Feature.RevLights));
            device.Segments[0].SetShows(Feature.Impact, true);
            Check.That("SetShows() sets them", device.Segments[0].ShowImpact && device.Segments[0].Shows(Feature.Impact));

            WledDeviceSettings tiny = new WledDeviceSettings();
            tiny.LedCount = 1;
            tiny.EnsureSegments();
            tiny.AddSegment();
            Check.That("a one-LED strip can still be 'split' without going out of range", tiny.Segments.Count == 2 && tiny.Segments[1].Start == 0);
        }

        private static void Profiles()
        {
            Check.Group("Profiles");
            WledSettings s = LoadFixture("settings-0.1.json");
            s.StoreActiveProfile();
            WledDeviceSettings device = s.Devices[1];
            int original = device.Segments.Count;

            ProfileSettings game = s.AddProfile("AssettoCorsaCompetizione", "");
            device.AddSegment();
            device.Segments[original].ShowRevLights = true;
            s.StoreActiveProfile();
            Check.That("a new profile becomes active and can diverge", s.ActiveProfile == game.Name && device.Segments.Count == original + 1);

            ProfileSettings car = s.AddProfile("AssettoCorsaCompetizione", "Porsche");
            device.AddSegment();
            s.StoreActiveProfile();

            Check.That("switching back restores the first layout", s.SwitchProfile("Default") && device.Segments.Count == original);
            Check.That("switching forward restores the game layout", s.SwitchProfile(game.Name) && device.Segments.Count == original + 1 && device.Segments[original].ShowRevLights);
            Check.That("a profile keeps copies, not the live segments",
                !ReferenceEquals(device.Segments[0], s.FindProfile(game.Name).Layouts.Find(l => l.Host == device.Host).Segments[0]));

            Check.That("match: game and car", s.ProfileFor("AssettoCorsaCompetizione", "Porsche 992 GT3 R") == car);
            Check.That("match: game, another car", s.ProfileFor("assettocorsacompetizione", "BMW M4 GT3") == game);
            Check.That("match: game, no car yet", s.ProfileFor("AssettoCorsaCompetizione", "") == game);
            Check.That("match: another game falls back to the general profile", s.ProfileFor("LMU", "Porsche 963").Name == "Default");

            Check.That("profiles survive save and load", SurvivesSaveAndLoad(s) && s.Profiles.Count == 3);
            Check.That("names are kept unique", s.UniqueProfileName("Default", null) == "Default 2" && s.UniqueProfileName("Default", s.FindProfile("Default")) == "Default");
            Check.That("deleting the active profile activates the first one left", s.DeleteProfile(game.Name) && s.ActiveProfile == "Default" && device.Segments.Count == original);
            s.DeleteProfile(car.Name);
            Check.That("the last profile cannot be deleted", !s.DeleteProfile("Default") && s.Profiles.Count == 1);
        }
    }
}
