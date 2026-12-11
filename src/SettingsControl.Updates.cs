// The update line of the settings screen: what the update check found, and the
// buttons to install a newer version and restart SimHub.
//
// It only shows the Updater's state and passes on what the user asked for. The
// checking, downloading and installing are in Updater.cs.

using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SimHub.Plugins.Styles;

namespace WledForSimHub
{
    public partial class SettingsControl
    {
        private readonly StackPanel _updatePanel = new StackPanel();

        /// <summary>The user asked for update and restart in one go: restart as soon as the install is done.</summary>
        private bool _restartWhenInstalled;

        private UIElement BuildUpdates()
        {
            ShowUpdateState();
            return _updatePanel;
        }

        /// <summary>Called on the UI thread whenever the update check or an install moved on.</summary>
        private void OnUpdateChanged()
        {
            if (_plugin.Updater.State == UpdateState.Installed && _restartWhenInstalled)
            {
                _restartWhenInstalled = false;
                _plugin.RestartSimHub();
            }
            ShowUpdateState();
        }

        /// <summary>Redraws the update line from the Updater's current state.</summary>
        private void ShowUpdateState()
        {
            Updater updater = _plugin.Updater;
            UpdateState state = updater.State;
            Release found = updater.Found;
            _updatePanel.Children.Clear();

            StackPanel row = Row(4, 4);
            TextBlock status = Label(UpdateStatus(state, found), 0);
            if (state == UpdateState.Available) status.Foreground = Brushes.Orange;
            row.Children.Add(status);
            AddUpdateButtons(row, state, found);
            _updatePanel.Children.Add(row);

            if (updater.Problem != null)
            {
                TextBlock problem = Note(updater.Problem);
                problem.Foreground = Brushes.Orange;
                problem.Margin = new Thickness(0, 0, 0, 4);
                _updatePanel.Children.Add(problem);
            }

            CheckBox atStart = Toggle("Check for updates when SimHub starts",
                "Reads the plugin's public release list on GitHub once per start. Nothing is downloaded or installed until you press the update button",
                Settings.CheckForUpdates, delegate(bool v) { Settings.CheckForUpdates = v; });
            atStart.Margin = new Thickness(0, 0, 0, 8);
            _updatePanel.Children.Add(atStart);
        }

        private static string UpdateStatus(UpdateState state, Release found)
        {
            switch (state)
            {
                case UpdateState.Checking: return "Checking for updates...";
                case UpdateState.UpToDate: return "This is the newest version.";
                case UpdateState.Available: return "Version " + found.Name + " is available.";
                case UpdateState.Installing: return "Downloading and installing version " + found.Name + "...";
                case UpdateState.Installed: return "Version " + found.Name + " is installed. It loads when SimHub restarts.";
                default: return "";
            }
        }

        private void AddUpdateButtons(Panel row, UpdateState state, Release found)
        {
            if (state == UpdateState.Unknown || state == UpdateState.UpToDate)
            {
                SHButtonSecondary check = Button("Check for updates", "Ask GitHub whether a newer version of the plugin has been published");
                check.Click += delegate { _plugin.Updater.CheckInBackground(); };
                row.Children.Add(check);
            }
            if (state == UpdateState.Available && found.CanInstall)
            {
                SHButtonSecondary install = Button("Update and restart SimHub",
                    "Download version " + found.Name + ", put it in place of this one, and restart SimHub to load it. Your settings are kept");
                install.Click += delegate
                {
                    _restartWhenInstalled = true;
                    _plugin.Updater.InstallInBackground();
                };
                row.Children.Add(install);
            }
            if (state == UpdateState.Installed)
            {
                SHButtonSecondary restart = Button("Restart SimHub", "Close SimHub and start it again, which loads the new version");
                restart.Click += delegate { _plugin.RestartSimHub(); };
                row.Children.Add(restart);
            }
            if (state == UpdateState.Available || state == UpdateState.Installed)
            {
                SHButtonSecondary notes = Button("Release notes", "Open the page of version " + found.Name + " in the browser", true);
                notes.Click += delegate { OpenInBrowser(found.PageUrl); };
                row.Children.Add(notes);
            }
        }

        private void OpenInBrowser(string url)
        {
            if (!Releases.IsTrusted(url)) return;
            try
            {
                Process.Start(url);
            }
            catch (Exception ex)
            {
                _status.Text = "Could not open the browser: " + ex.Message + " The page is " + url;
            }
        }
    }
}
