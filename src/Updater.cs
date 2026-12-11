// Checking for a newer version of the plugin and installing it.
//
// The check reads the public release list once when SimHub starts (unless switched
// off) and when the user asks. Nothing is downloaded or changed until the user presses
// the update button. Installing swaps the plugin's file in the SimHub folder: the
// running file cannot be overwritten, but it can be renamed, so the old one is moved
// aside and the new one takes its name. SimHub loads it at its next start.
//
// All of this runs on a thread-pool thread, never on SimHub's data thread. Releases.cs
// holds the rules; this file holds the network, the files and the state.

using System;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Threading;

namespace WledForSimHub
{
    public enum UpdateState
    {
        /// <summary>No check has finished yet, or the last one failed.</summary>
        Unknown,
        Checking,
        UpToDate,
        Available,
        Installing,
        /// <summary>The new file is in place and loads when SimHub restarts.</summary>
        Installed
    }

    public sealed class Updater
    {
        /// <summary>The swapped-out file keeps this ending until the next start, when it is deleted.</summary>
        public const string OldEnding = ".old";
        /// <summary>The downloaded file carries this ending until it has been checked.</summary>
        public const string NewEnding = ".new";

        private const int TimeoutMs = 15000;
        /// <summary>Far above any real package (about 100 kB): a download beyond this is refused.</summary>
        private const int MaxDownloadBytes = 20 * 1024 * 1024;
        private const int Tls12 = 3072;

        private readonly Version _current;
        private readonly string _pluginPath;
        private readonly Func<string, byte[]> _fetch;
        private int _busy;

        private volatile UpdateState _state = UpdateState.Unknown;
        private volatile Release _found;
        private volatile string _problem;

        /// <param name="current">The version that is running.</param>
        /// <param name="pluginPath">Full path of the plugin's file in the SimHub folder.</param>
        /// <param name="fetch">Downloads an address, or throws. Null for the real network.</param>
        public Updater(Version current, string pluginPath, Func<string, byte[]> fetch = null)
        {
            // Three parts only, so that it compares cleanly with a release tag.
            _current = new Version(current.Major, current.Minor, current.Build);
            _pluginPath = pluginPath;
            _fetch = fetch ?? Download;
        }

        public UpdateState State
        {
            get { return _state; }
        }

        /// <summary>The newer release, while State is Available, Installing or Installed.</summary>
        public Release Found
        {
            get { return _found; }
        }

        /// <summary>Why the last check or install failed, in words for the user; null when it did not.</summary>
        public string Problem
        {
            get { return _problem; }
        }

        /// <summary>Raised (on any thread) whenever State or Problem changed.</summary>
        public event Action Changed;

        // ------------------------------------------------------------------ check and install

        /// <summary>Asks whether a newer version has been published.</summary>
        public void Check()
        {
            Move(UpdateState.Checking, null);
            try
            {
                Release newest = Releases.Newest(Encoding.UTF8.GetString(_fetch(Releases.ListUrl)));
                bool newer = newest != null && newest.Number > _current;
                _found = newer ? newest : null;
                Move(newer ? UpdateState.Available : UpdateState.UpToDate, null);
            }
            catch (Exception ex)
            {
                Move(UpdateState.Unknown, "Could not check for updates: " + ex.Message);
            }
        }

        /// <summary>Downloads the release that was found and puts it in place of the running plugin.</summary>
        public void Install()
        {
            Release release = _found;
            if (_state != UpdateState.Available || release == null || !release.CanInstall) return;

            Move(UpdateState.Installing, null);
            try
            {
                byte[] plugin = Releases.PluginFrom(_fetch(release.PackageUrl), release);
                Swap(plugin, _pluginPath, release.Number);
                Move(UpdateState.Installed, null);
            }
            catch (Exception ex)
            {
                Move(UpdateState.Available, "The update could not be installed: " + ex.Message);
            }
        }

        public void CheckInBackground()
        {
            RunInBackground(Check);
        }

        public void InstallInBackground()
        {
            RunInBackground(Install);
        }

        /// <summary>One job at a time: a second request while one runs is dropped.</summary>
        private void RunInBackground(Action job)
        {
            if (Interlocked.Exchange(ref _busy, 1) == 1) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    job();
                }
                finally
                {
                    Interlocked.Exchange(ref _busy, 0);
                }
            });
        }

        private void Move(UpdateState state, string problem)
        {
            _problem = problem;
            _state = state;
            Action handler = Changed;
            if (handler != null) handler();
        }

        // ------------------------------------------------------------------ files

        /// <summary>
        /// Puts a new plugin file in place of the current one, which is kept next to it
        /// with the "old" ending. Throws, leaving the current file where it was, when the
        /// new one is not this plugin in the expected version or the folder cannot be
        /// written to.
        /// </summary>
        public static void Swap(byte[] plugin, string pluginPath, Version expected)
        {
            string newPath = pluginPath + NewEnding;
            string oldPath = pluginPath + OldEnding;
            File.WriteAllBytes(newPath, plugin);
            try
            {
                RequirePlugin(newPath, expected);
                // Still there only when an update was installed and SimHub not restarted since.
                File.Delete(oldPath);
                File.Move(pluginPath, oldPath);
                try
                {
                    File.Move(newPath, pluginPath);
                }
                catch (Exception)
                {
                    File.Move(oldPath, pluginPath);
                    throw;
                }
            }
            catch (Exception)
            {
                DeleteQuietly(newPath);
                throw;
            }
        }

        /// <summary>Removes what an earlier update left behind. Call once at start, before anything else.</summary>
        public static void CleanUp(string pluginPath)
        {
            DeleteQuietly(pluginPath + OldEnding);
            DeleteQuietly(pluginPath + NewEnding);
        }

        /// <summary>Throws unless the file is this plugin, in the version the release promised.</summary>
        private static void RequirePlugin(string path, Version expected)
        {
            AssemblyName found;
            try
            {
                found = AssemblyName.GetAssemblyName(path);
            }
            catch (Exception)
            {
                throw new InvalidDataException("the downloaded file is not a plugin");
            }
            AssemblyName running = typeof(Updater).Assembly.GetName();
            Version version = found.Version;
            if (found.Name != running.Name || version.Major != expected.Major
                || version.Minor != expected.Minor || version.Build != expected.Build)
            {
                throw new InvalidDataException("the downloaded file is not version "
                    + expected.Major + "." + expected.Minor + "." + expected.Build + " of this plugin");
            }
        }

        private static void DeleteQuietly(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception)
            {
                // A leftover file does no harm: it is not loaded, and the next start tries again.
            }
        }

        // ------------------------------------------------------------------ network

        /// <summary>Downloads an address on a trusted host. Throws on any failure.</summary>
        private static byte[] Download(string url)
        {
            if (!Releases.IsTrusted(url)) throw new InvalidOperationException("refusing to download from " + url);
            // Older Windows versions default to protocols the host no longer accepts.
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)Tls12;

            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
            request.Timeout = TimeoutMs;
            request.ReadWriteTimeout = TimeoutMs;
            // The host refuses requests without one. It names the plugin and nothing else.
            request.UserAgent = "WledForSimHub/" + WledPlugin.Version;
            using (WebResponse response = request.GetResponse())
            using (Stream body = response.GetResponseStream())
            using (MemoryStream data = new MemoryStream())
            {
                byte[] buffer = new byte[16 * 1024];
                int read;
                while ((read = body.Read(buffer, 0, buffer.Length)) > 0)
                {
                    data.Write(buffer, 0, read);
                    if (data.Length > MaxDownloadBytes) throw new InvalidDataException("the download is too large");
                }
                return data.ToArray();
            }
        }
    }
}
