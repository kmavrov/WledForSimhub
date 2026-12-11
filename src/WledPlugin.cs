// The plugin as SimHub sees it. This file is glue: it connects SimHub's plugin
// interfaces to the classes that do the work.
//
//   SimHub data thread          render thread (ours)            UI thread
//   ------------------          --------------------            ---------
//   DataUpdate()                RenderLoop()                    SettingsControl
//     TelemetryReader.Read  ->    Renderer.Tick()           <-    Test / Identify
//     (copies a few values)       draws and sends to WLED         edits Settings
//
// The three threads share two things: the latest Telemetry (an immutable object that
// is simply replaced) and the Settings (plain fields, plus SettingsLock around its
// lists). Nothing on the data thread waits for the network.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using GameReaderCommon;
using SimHub.Plugins;

namespace WledForSimHub
{
    [PluginDescription("Shows track flags, rev lights, the pit limiter, ABS / traction control, a spotter and a car tracker on WLED LED strips")]
    [PluginAuthor("WLED for SimHub contributors")]
    [PluginName("WLED for SimHub")]
    public class WledPlugin : IPlugin, IDataPlugin, IWPFSettingsV2
    {
        /// <summary>Name of the settings file, as SimHub knows it. Changing it would orphan everyone's settings.</summary>
        private const string SettingsName = "GeneralSettings";
        /// <summary>Pause between render ticks. Short enough for smooth chases, long enough to cost nothing.</summary>
        private const int TickPauseMs = 15;

        public WledSettings Settings;

        /// <summary>
        /// Hold this while changing or walking the lists inside Settings (devices,
        /// segments, flags, profiles). Single values such as a colour or a brightness are
        /// written and read without it.
        /// </summary>
        public readonly object SettingsLock = new object();

        private WledSender _sender;
        private Renderer _renderer;
        private Thread _renderThread;
        private volatile bool _running;

        /// <summary>Finds and installs newer versions of the plugin. Set in Init.</summary>
        public Updater Updater;

        /// <summary>The optional debug log. Off at every start. Set in Init.</summary>
        public DebugLog Log;
        /// <summary>The last error on SimHub's data thread, waiting for the render thread to write it down.</summary>
        private volatile Exception _dataError;

        public PluginManager PluginManager { get; set; }

        // ------------------------------------------------------------------ SimHub plugin interface

        public void Init(PluginManager pluginManager)
        {
            // Up to 0.9.4 the plugin had another name, and with it another settings file.
            if (Legacy.CarryOverSettings(Path.Combine(SimHubFolder, "PluginsData", "Common")))
            {
                SimHub.Logging.Current.Info("WLED for SimHub: settings carried over from WLED Flags");
            }
            if (OldPluginStillInstalled)
            {
                SimHub.Logging.Current.Warn("WLED for SimHub: the old " + Legacy.OldDllName + " is still in the SimHub folder. Delete it, or both plugins will drive the strips.");
            }

            Settings = this.ReadCommonSettings<WledSettings>(SettingsName, () => new WledSettings());
            if (Settings == null) Settings = new WledSettings();
            Settings.Normalize();
            Settings.StoreActiveProfile();

            Updater.CleanUp(PluginPath);
            Updater = new Updater(typeof(WledPlugin).Assembly.GetName().Version, PluginPath);
            if (Settings.CheckForUpdates) Updater.CheckInBackground();

            Log = new DebugLog(Path.Combine(SimHubFolder, "Logs"));
            _sender = new WledSender();
            _renderer = new Renderer(Settings, SettingsLock, _sender);
            _renderer.Log = Log;
            Updater.Changed += delegate { Log.Write("update: " + Updater.State + (Updater.Problem != null ? ", " + Updater.Problem : "")); };

            this.AttachDelegate("ActiveFlag", () => _renderer.ShownFlag.ToString());
            this.AttachDelegate("ActiveProfile", () => Settings.ActiveProfile);
            this.AttachDelegate("Version", () => Version);

            _running = true;
            _renderThread = new Thread(RenderLoop);
            _renderThread.IsBackground = true;
            _renderThread.Name = "WLED for SimHub";
            _renderThread.Start();

            SimHub.Logging.Current.Info("WLED for SimHub " + Version + ": started, " + Settings.Devices.Count + " device(s) configured");
        }

        /// <summary>
        /// Called by SimHub for every telemetry frame, on the critical path. It only
        /// copies values; drawing and network work happen on the render thread.
        /// </summary>
        public void DataUpdate(PluginManager pluginManager, ref GameData data)
        {
            try
            {
                _renderer.Telemetry = TelemetryReader.Read(ref data, Settings, _renderer.WantsTrack, _renderer.WantsGaps);
            }
            catch (Exception ex)
            {
                // Never let a telemetry oddity reach SimHub. The previous frame stays in
                // use and goes stale by itself if this keeps happening. The render thread
                // writes it to the debug log: this thread must not touch a file.
                _dataError = ex;
            }
        }

        public void End(PluginManager pluginManager)
        {
            _running = false;
            if (_renderThread != null) _renderThread.Join(1000);
            if (_sender != null) _sender.Dispose();
            SaveSettings();
        }

        public System.Windows.Controls.Control GetWPFSettingsControl(PluginManager pluginManager)
        {
            return new SettingsControl(this);
        }

        public ImageSource PictureIcon
        {
            get { return BuildMenuIcon(); }
        }

        public string LeftMenuTitle
        {
            // Not just "WLED": this is a third-party add-on, not part of the WLED project.
            get { return "WLED Connector"; }
        }

        // ------------------------------------------------------------------ render thread

        private void RenderLoop()
        {
            string lastGameAndCar = null, lastDataError = null;
            while (_running)
            {
                try
                {
                    FollowGameAndCar(ref lastGameAndCar);
                    _renderer.Tick(Environment.TickCount);
                    LogDataError(ref lastDataError);
                }
                catch (Exception ex)
                {
                    SimHub.Logging.Current.Error("WLED for SimHub: render error", ex);
                    Log.Error("drawing", ex);
                    Thread.Sleep(1000);
                }
                Thread.Sleep(TickPauseMs);
            }
            _renderer.ReleaseAll();
        }

        /// <summary>Writes an error from the data thread to the debug log, once for as long as it stays the same.</summary>
        private void LogDataError(ref string lastDataError)
        {
            Exception error = _dataError;
            if (error == null || !Log.Enabled) return;
            _dataError = null;
            if (error.Message == lastDataError) return;
            lastDataError = error.Message;
            Log.Error("reading the game's data", error);
        }

        /// <summary>
        /// Switches the debug log on or off. Switching it on starts it with what a
        /// reader needs first: the versions and the setup.
        /// </summary>
        public void SetDebugLog(bool on)
        {
            Log.Enabled = on;
            if (!on) return;
            foreach (string line in ReportHeader())
            {
                Log.Write(line);
            }
        }

        /// <summary>The text to paste when reporting a problem: versions, setup, and the last lines of the debug log.</summary>
        public string DebugReport()
        {
            return string.Join(Environment.NewLine, ReportHeader()) + Environment.NewLine + Environment.NewLine + Log.Tail(DebugLog.ReportLines);
        }

        private List<string> ReportHeader()
        {
            List<string> lines = new List<string>();
            lines.Add("WLED for SimHub " + Version + ", SimHub " + typeof(PluginManager).Assembly.GetName().Version + ", " + Environment.OSVersion);
            lock (SettingsLock)
            {
                Log.Hide(Settings.Devices.ConvertAll(device => device.Host));
                lines.AddRange(DebugLog.Setup(Settings));
            }
            return lines;
        }

        /// <summary>
        /// When the game or car changed, move to the profile that fits. A profile picked
        /// by hand stays until the game or car changes again.
        /// </summary>
        private void FollowGameAndCar(ref string lastGameAndCar)
        {
            string gameAndCar = CurrentGame + "\n" + CurrentCar;
            if (gameAndCar == lastGameAndCar) return;
            lastGameAndCar = gameAndCar;

            if (!Settings.AutoSwitchProfiles) return;
            ProfileSettings target;
            lock (SettingsLock)
            {
                target = Settings.ProfileFor(CurrentGame, CurrentCar);
            }
            if (target != null) SwitchProfile(target.Name);
        }

        // ------------------------------------------------------------------ used by the settings screen

        /// <summary>The plugin's version as major.minor.patch, from src/AssemblyInfo.cs.</summary>
        public static string Version
        {
            get
            {
                System.Version v = typeof(WledPlugin).Assembly.GetName().Version;
                return v.Major + "." + v.Minor + "." + v.Build;
            }
        }

        /// <summary>The folder SimHub runs from, which is where plugins are installed.</summary>
        private static string SimHubFolder
        {
            get { return Path.GetDirectoryName(typeof(WledPlugin).Assembly.Location) ?? AppDomain.CurrentDomain.BaseDirectory; }
        }

        /// <summary>Where the plugin's own file is installed.</summary>
        private static string PluginPath
        {
            get { return Path.Combine(SimHubFolder, Releases.PluginFileName); }
        }

        /// <summary>
        /// Asks SimHub to close and start again, which loads an installed update. False
        /// when SimHub would not, and the user has to restart it by hand.
        /// </summary>
        public bool RestartSimHub()
        {
            try
            {
                SaveSettings();
                PluginManager.RequestApplicationExit(true);
                return true;
            }
            catch (Exception ex)
            {
                SimHub.Logging.Current.Warn("WLED for SimHub: SimHub did not restart: " + ex.Message);
                return false;
            }
        }

        /// <summary>The DLL from before the rename is still installed next to this one.</summary>
        public bool OldPluginStillInstalled
        {
            get { return Legacy.OldPluginStillInstalled(SimHubFolder); }
        }

        public string CurrentGame
        {
            get { return _renderer.Telemetry.GameName; }
        }

        public string CurrentCar
        {
            get { return _renderer.Telemetry.Car; }
        }

        /// <summary>Raised (on any thread) after the active profile changed, so the settings screen can redraw.</summary>
        public event Action ProfileChanged;

        /// <summary>
        /// Call after any edit. The render thread draws from the live settings every
        /// tick, so there is nothing to apply: this only stores them.
        /// </summary>
        public void SettingsChanged()
        {
            lock (SettingsLock)
            {
                Settings.StoreActiveProfile();
            }
            SaveSettings();
        }

        public void SaveSettings()
        {
            try
            {
                lock (SettingsLock)
                {
                    this.SaveCommonSettings(SettingsName, Settings);
                }
            }
            catch (Exception ex)
            {
                SimHub.Logging.Current.Error("WLED for SimHub: could not save settings", ex);
                Log.Error("saving the settings", ex);
            }
        }

        public void SwitchProfile(string name)
        {
            bool changed;
            lock (SettingsLock)
            {
                bool alreadyActive = string.Equals(Settings.ActiveProfile, name, StringComparison.OrdinalIgnoreCase);
                changed = !alreadyActive && Settings.SwitchProfile(name);
            }
            if (!changed) return;

            Log.Write("profile switched");
            SaveSettings();
            Action handler = ProfileChanged;
            if (handler != null) handler();
        }

        /// <summary>Previews a feature for a few seconds, with or without a game running.</summary>
        /// <param name="flag">Which flag, when <paramref name="kind"/> is TestKind.Flag.</param>
        public void Test(TestKind kind, TrackFlag flag, int durationMs)
        {
            Log.Write("test: " + kind + (kind == TestKind.Flag ? " " + flag : ""));
            _renderer.Preview.Start(kind, flag, durationMs, Environment.TickCount);
        }

        /// <summary>Runs a white chase on a strip, or on one of its segments, so the user can see which it is.</summary>
        /// <param name="segment">Segment to animate, or null for the whole strip.</param>
        public void Identify(WledDeviceSettings device, SegmentSettings segment, int durationMs)
        {
            Log.Write("identify: " + (segment == null ? "a whole strip" : "one segment"));
            _renderer.Preview.Identify(device, segment, durationMs, Environment.TickCount);
        }

        /// <summary>A 24x24 flag on a pole. One colour, so that SimHub can tint it for its menu.</summary>
        private static ImageSource BuildMenuIcon()
        {
            Geometry flagOnPole = Geometry.Parse("M4,2 H6 V22 H4 Z M7,3 H20 L17,8 L20,13 H7 Z");
            DrawingGroup group = new DrawingGroup();
            // An invisible square first, so the drawing keeps its 24x24 size.
            group.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, 24, 24))));
            group.Children.Add(new GeometryDrawing(Brushes.White, null, flagOnPole));
            DrawingImage image = new DrawingImage(group);
            image.Freeze(); // SimHub may ask for it from another thread
            return image;
        }
    }
}
