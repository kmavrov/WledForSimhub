// Leftovers from when the plugin was called "WLED Flags" (up to version 0.9.4).
//
// The rename changed three names that live outside the plugin: the DLL, the settings
// file (SimHub names it after the plugin's class) and the prefix of the SimHub
// properties. This file deals with the first two so that updating loses nothing.
// The properties simply have a new prefix; see the changelog for 0.10.0.

using System;
using System.IO;

namespace WledForSimHub
{
    public static class Legacy
    {
        public const string OldDllName = "WledFlagsPlugin.dll";
        public const string OldSettingsFile = "WledFlagsPlugin.GeneralSettings.json";
        public const string NewSettingsFile = "WledPlugin.GeneralSettings.json";

        /// <summary>
        /// Gives the renamed plugin the settings of the old one, once: if there is no
        /// settings file under the new name yet but there is one under the old name, the
        /// old one is copied. The old file is left alone, so going back to an older
        /// version still works.
        /// </summary>
        /// <param name="settingsFolder">SimHub's PluginsData\Common folder.</param>
        /// <returns>True when settings were carried over.</returns>
        public static bool CarryOverSettings(string settingsFolder)
        {
            try
            {
                string oldFile = Path.Combine(settingsFolder, OldSettingsFile);
                string newFile = Path.Combine(settingsFolder, NewSettingsFile);
                if (File.Exists(newFile) || !File.Exists(oldFile)) return false;
                File.Copy(oldFile, newFile);
                return true;
            }
            catch (Exception)
            {
                // Starting with default settings is better than not starting.
                return false;
            }
        }

        /// <summary>
        /// True when the DLL of the old plugin is still next to SimHub. SimHub would then
        /// load both plugins, and both would send to the same strips.
        /// </summary>
        public static bool OldPluginStillInstalled(string simHubFolder)
        {
            try
            {
                return File.Exists(Path.Combine(simHubFolder, OldDllName));
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
