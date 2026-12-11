// Profiles: a named set of segment layouts for every device, tied to a game and car.
//
// The devices' own Segments are always the live copy of the active profile. The
// profile's stored copy is refreshed from them whenever settings are saved, and
// switching profile replaces the devices' segments with copies from the new one.

using System;
using System.Collections.Generic;

namespace WledForSimHub
{
    /// <summary>The segments of one device, as remembered by a profile.</summary>
    public class DeviceLayout
    {
        /// <summary>Which device this belongs to: its host name or IP address.</summary>
        public string Host = "";
        public List<SegmentSettings> Segments;
    }

    /// <summary>
    /// A named set of segment layouts (ranges and Shows ticks) for every device, with
    /// the game and car it belongs to. Colours, effects and limits are not part of it.
    /// </summary>
    public class ProfileSettings
    {
        public string Name = "Default";
        /// <summary>Game this profile is for, as SimHub names it. Empty = no particular game.</summary>
        public string Game = "";
        /// <summary>Text the car name must contain. Empty = any car of the game.</summary>
        public string Car = "";
        public List<DeviceLayout> Layouts;
    }

    public partial class WledSettings
    {
        public ProfileSettings FindProfile(string name)
        {
            foreach (ProfileSettings p in Profiles)
            {
                if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) return p;
            }
            return null;
        }

        /// <summary>Copies the devices' current segments into the active profile.</summary>
        public void StoreActiveProfile()
        {
            ProfileSettings active = FindProfile(ActiveProfile);
            if (active == null) return;
            // Keep layouts of devices that are not in the list right now, replace the rest.
            List<DeviceLayout> layouts = new List<DeviceLayout>();
            if (active.Layouts != null)
            {
                foreach (DeviceLayout old in active.Layouts)
                {
                    if (old != null && !Devices.Exists(d => SameHost(d.Host, old.Host))) layouts.Add(old);
                }
            }
            foreach (WledDeviceSettings device in Devices)
            {
                if (device.Segments == null || string.IsNullOrEmpty(device.Host)) continue;
                DeviceLayout layout = new DeviceLayout();
                layout.Host = device.Host.Trim();
                layout.Segments = device.Segments.ConvertAll(s => s.Clone());
                layouts.Add(layout);
            }
            active.Layouts = layouts;
        }

        /// <summary>
        /// Makes another profile the active one: remembers the current layouts in the
        /// old profile, then gives every device the new profile's segments. A device
        /// the new profile has never seen keeps the segments it has.
        /// </summary>
        public bool SwitchProfile(string name)
        {
            ProfileSettings target = FindProfile(name);
            if (target == null) return false;
            StoreActiveProfile();
            Apply(target);
            return true;
        }

        private void Apply(ProfileSettings target)
        {
            ActiveProfile = target.Name;
            if (target.Layouts != null)
            {
                foreach (WledDeviceSettings device in Devices)
                {
                    DeviceLayout layout = target.Layouts.Find(l => l != null && SameHost(l.Host, device.Host));
                    if (layout != null && layout.Segments != null && layout.Segments.Count > 0)
                    {
                        device.Segments = layout.Segments.ConvertAll(s => s.Clone());
                    }
                }
            }
            Normalize();
        }

        /// <summary>Removes a profile. The last one cannot be removed. Deleting the active one activates the first that is left.</summary>
        public bool DeleteProfile(string name)
        {
            ProfileSettings target = FindProfile(name);
            if (target == null || Profiles.Count <= 1) return false;
            bool wasActive = string.Equals(ActiveProfile, target.Name, StringComparison.OrdinalIgnoreCase);
            Profiles.Remove(target);
            if (wasActive) Apply(Profiles[0]);
            return true;
        }

        /// <summary>Adds a profile that starts as a copy of the active one and makes it active.</summary>
        public ProfileSettings AddProfile(string game, string car)
        {
            StoreActiveProfile();
            ProfileSettings added = new ProfileSettings();
            string baseName = !string.IsNullOrEmpty(car) ? car : (!string.IsNullOrEmpty(game) ? game : "Profile");
            added.Name = UniqueProfileName(baseName, null);
            added.Game = game ?? "";
            added.Car = car ?? "";
            Profiles.Add(added);
            ActiveProfile = added.Name;
            StoreActiveProfile();
            return added;
        }

        public string UniqueProfileName(string wanted, ProfileSettings self)
        {
            string name = string.IsNullOrEmpty(wanted) ? "Profile" : wanted.Trim();
            string candidate = name;
            for (int n = 2; ; n++)
            {
                ProfileSettings existing = FindProfile(candidate);
                if (existing == null || existing == self) return candidate;
                candidate = name + " " + n;
            }
        }

        /// <summary>
        /// The profile for what is being driven: one that names this game and car, else
        /// one that names this game with any car, else the first with no game at all.
        /// Null when nothing fits.
        /// </summary>
        public ProfileSettings ProfileFor(string game, string car)
        {
            ProfileSettings forGame = null, general = null;
            foreach (ProfileSettings p in Profiles)
            {
                bool anyGame = string.IsNullOrEmpty(p.Game);
                bool anyCar = string.IsNullOrEmpty(p.Car);
                if (anyGame && anyCar)
                {
                    if (general == null) general = p;
                    continue;
                }
                if (!anyGame && !string.Equals(p.Game.Trim(), (game ?? "").Trim(), StringComparison.OrdinalIgnoreCase)) continue;
                if (anyCar)
                {
                    if (forGame == null) forGame = p;
                    continue;
                }
                if (!string.IsNullOrEmpty(car) && car.IndexOf(p.Car.Trim(), StringComparison.OrdinalIgnoreCase) >= 0) return p;
            }
            return forGame ?? general;
        }

        private static bool SameHost(string a, string b)
        {
            return string.Equals((a ?? "").Trim(), (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
        }
    }
}
