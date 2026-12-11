// The update check and the installer: which release counts as newer, what is
// accepted as a package, and what happens to the plugin's file.
//
// Nothing here touches the network: the release list and the packages are made up
// in memory, and the files live in a temporary folder.

using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using WledForSimHub;

namespace WledForSimHub.Tests
{
    public static class UpdaterTests
    {
        private const string PackageUrl = "https://github.com/example/releases/download/v9.9.9/WledForSimHub-9.9.9.zip";
        private const string OldContent = "the plugin that is running";

        public static void Run()
        {
            Versions();
            NewestRelease();
            Packages();
            Checking();
            Installing();
        }

        // ------------------------------------------------------------------ made-up releases

        /// <summary>One entry of a release list. A null digest or package address leaves that part out.</summary>
        private static string Entry(string tag, string packageUrl = null, string digest = null, bool draft = false, bool prerelease = false)
        {
            string assets = packageUrl == null ? "" : "{\"name\":\"WledForSimHub-x.zip\",\"browser_download_url\":\"" + packageUrl + "\""
                + (digest == null ? "" : ",\"digest\":\"" + digest + "\"") + "}";
            return "{\"tag_name\":\"" + tag + "\",\"html_url\":\"https://github.com/example/releases/tag/" + tag + "\","
                + "\"draft\":" + (draft ? "true" : "false") + ",\"prerelease\":" + (prerelease ? "true" : "false") + ","
                + "\"assets\":[{\"name\":\"WledForSimHub-x.zip.sha256\",\"browser_download_url\":\"https://github.com/example/other\"}"
                + (assets == "" ? "" : "," + assets) + "]}";
        }

        private static string List(params string[] entries)
        {
            return "[" + string.Join(",", entries) + "]";
        }

        /// <summary>A zip with one file in it.</summary>
        private static byte[] Zip(string fileName, byte[] content)
        {
            using (MemoryStream stream = new MemoryStream())
            {
                using (ZipArchive zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
                using (Stream entry = zip.CreateEntry("WledForSimHub-9.9.9/" + fileName).Open())
                {
                    entry.Write(content, 0, content.Length);
                }
                return stream.ToArray();
            }
        }

        private static Version RunningVersion
        {
            get
            {
                Version v = typeof(Updater).Assembly.GetName().Version;
                return new Version(v.Major, v.Minor, v.Build);
            }
        }

        private static byte[] RunningPlugin
        {
            get { return File.ReadAllBytes(typeof(Updater).Assembly.Location); }
        }

        // ------------------------------------------------------------------ rules

        private static void Versions()
        {
            Check.Group("Release tags");
            Check.That("v1.2.3 is version 1.2.3", Releases.VersionOf("v1.2.3") == new Version(1, 2, 3));
            Check.That("a tag without the v is not a version", Releases.VersionOf("1.2.3") == null);
            Check.That("a tag with two parts is not a version", Releases.VersionOf("v1.2") == null);
            Check.That("a tag with something after the number is not a version", Releases.VersionOf("v1.2.3-beta") == null);
            Check.That("no tag is not a version", Releases.VersionOf(null) == null);
            Check.That("0.10.0 is newer than 0.9.4", Releases.VersionOf("v0.10.0") > Releases.VersionOf("v0.9.4"));
        }

        private static void NewestRelease()
        {
            Check.Group("The newest release in a list");
            Check.That("an empty list has none", Releases.Newest("[]") == null);
            Check.Equal("the highest number wins, wherever it stands in the list", "0.10.0",
                Releases.Newest(List(Entry("v0.9.4"), Entry("v0.10.0"), Entry("v0.2.0"))).Name);
            Check.Equal("drafts and pre-releases are passed over", "1.0.0",
                Releases.Newest(List(Entry("v3.0.0", draft: true), Entry("v2.0.0", prerelease: true), Entry("v1.0.0"))).Name);
            Check.Equal("tags that are not versions are passed over", "1.0.0",
                Releases.Newest(List(Entry("nightly"), Entry("v1.0.0"))).Name);
            Check.Equal("the release page comes along", "https://github.com/example/releases/tag/v1.0.0",
                Releases.Newest(List(Entry("v1.0.0"))).PageUrl);

            bool threw = false;
            try { Releases.Newest("<html>rate limit</html>"); }
            catch (Exception) { threw = true; }
            Check.That("text that is not a release list is an error", threw);
        }

        private static void Packages()
        {
            Check.Group("What counts as a package");
            string hex = new string('a', 64);
            Release whole = Releases.Newest(List(Entry("v1.0.0", PackageUrl, "sha256:" + hex.ToUpperInvariant())));
            Check.That("the zip is found among the files of a release", whole.PackageUrl == PackageUrl);
            Check.That("its checksum is read, in lower case", whole.PackageSha256 == hex);
            Check.That("a release with a package and a checksum can be installed", whole.CanInstall);
            Check.That("a release without a package cannot", !Releases.Newest(List(Entry("v1.0.0"))).CanInstall);
            Check.That("a release without a checksum cannot", !Releases.Newest(List(Entry("v1.0.0", PackageUrl))).CanInstall);
            Check.That("a checksum of another kind is not accepted", Releases.Sha256FromDigest("md5:" + hex) == null);
            Check.That("a checksum of the wrong length is not accepted", Releases.Sha256FromDigest("sha256:abc") == null);
            Check.That("a package on another host cannot be installed",
                !Releases.Newest(List(Entry("v1.0.0", "https://github.com.example.net/WledForSimHub-1.0.0.zip", "sha256:" + hex))).CanInstall);
            Check.That("a package over plain http cannot be installed",
                !Releases.Newest(List(Entry("v1.0.0", "http://github.com/WledForSimHub-1.0.0.zip", "sha256:" + hex))).CanInstall);

            byte[] plugin = Encoding.ASCII.GetBytes("plugin bytes");
            byte[] package = Zip(Releases.PluginFileName, plugin);
            Release release = new Release();
            release.PackageSha256 = Releases.Sha256Of(package);
            Check.That("the plugin comes out of a package that matches its checksum",
                Encoding.ASCII.GetString(Releases.PluginFrom(package, release)) == "plugin bytes");
            Check.That("a zip without the plugin is refused", Refused(Zip("README.md", plugin), null));
            Check.That("a download that is not a zip is refused", Refused(plugin, null));
            Check.That("a download that does not match the checksum is refused", Refused(package, hex));
        }

        /// <param name="sha256">Checksum the release claims, or null for the package's real one.</param>
        private static bool Refused(byte[] package, string sha256)
        {
            Release release = new Release();
            release.PackageSha256 = sha256 ?? Releases.Sha256Of(package);
            try
            {
                Releases.PluginFrom(package, release);
                return false;
            }
            catch (Exception)
            {
                return true;
            }
        }

        // ------------------------------------------------------------------ the updater

        private static Updater CheckedAgainst(string list, Version current)
        {
            Updater updater = new Updater(current, "unused", delegate(string url) { return Encoding.UTF8.GetBytes(list); });
            updater.Check();
            return updater;
        }

        private static void Checking()
        {
            Check.Group("Checking for updates");
            string list = List(Entry("v1.2.0"), Entry("v1.1.0"));
            Check.That("nothing is known before the first check",
                new Updater(new Version(1, 0, 0), "unused").State == UpdateState.Unknown);
            Check.That("a higher version is offered", CheckedAgainst(list, new Version(1, 1, 0)).State == UpdateState.Available);
            Check.Equal("with its number", "1.2.0", CheckedAgainst(list, new Version(1, 1, 0)).Found.Name);
            Check.That("the same version is up to date", CheckedAgainst(list, new Version(1, 2, 0, 0)).State == UpdateState.UpToDate);
            Check.That("a build newer than any release is up to date", CheckedAgainst(list, new Version(2, 0, 0)).State == UpdateState.UpToDate);
            Check.That("no releases at all is up to date", CheckedAgainst("[]", new Version(1, 0, 0)).State == UpdateState.UpToDate);

            int changes = 0;
            Updater offline = new Updater(new Version(1, 0, 0), "unused", delegate(string url) { throw new IOException("no network"); });
            offline.Changed += delegate { changes++; };
            offline.Check();
            Check.That("a failed check says why and offers nothing",
                offline.State == UpdateState.Unknown && offline.Found == null && offline.Problem.Contains("no network"));
            Check.That("the screen is told when the check starts and when it ends", changes == 2);

            string asked = null;
            new Updater(new Version(1, 0, 0), "unused", delegate(string url) { asked = url; return Encoding.UTF8.GetBytes("[]"); }).Check();
            Check.That("the check asks a trusted address", Releases.IsTrusted(asked));
        }

        private static void Installing()
        {
            Check.Group("Installing an update");
            string folder = Path.Combine(Path.GetTempPath(), "wled-for-simhub-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string path = Path.Combine(folder, Releases.PluginFileName);
                string tag = "v" + RunningVersion.Major + "." + RunningVersion.Minor + "." + RunningVersion.Build;
                byte[] good = Zip(Releases.PluginFileName, RunningPlugin);

                File.WriteAllText(path, OldContent);
                Updater updater = Offered(path, tag, good, good);
                updater.Install();
                Check.That("a good package is installed", updater.State == UpdateState.Installed && updater.Problem == null);
                Check.That("the new plugin has the plugin's file name", File.ReadAllBytes(path).Length == RunningPlugin.Length);
                Check.That("the one that was running is kept aside until the restart",
                    File.ReadAllText(path + Updater.OldEnding) == OldContent);
                Check.That("no download is left behind", !File.Exists(path + Updater.NewEnding));

                Updater.CleanUp(path);
                Check.That("the next start removes the one kept aside", !File.Exists(path + Updater.OldEnding) && File.Exists(path));

                Check.That("a package holding another version is refused, and nothing changes",
                    RefusedUntouched(path, "v99.0.0", good, good));
                Check.That("a package holding something that is not a plugin is refused, and nothing changes",
                    RefusedUntouched(path, tag, Zip(Releases.PluginFileName, Encoding.ASCII.GetBytes("not a plugin")), null));
                Check.That("a package that was altered on the way is refused, and nothing changes",
                    RefusedUntouched(path, tag, good, Zip("README.md", new byte[1])));

                File.WriteAllText(path, OldContent);
                Updater notAsked = new Updater(new Version(0, 0, 1), path, delegate(string url) { throw new IOException("must not download"); });
                notAsked.Install();
                Check.That("nothing is installed before a check found something",
                    notAsked.State == UpdateState.Unknown && File.ReadAllText(path) == OldContent);
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        /// <summary>An updater that has just been offered a release.</summary>
        /// <param name="listed">The package the release list gives the checksum of.</param>
        /// <param name="served">The package the download returns.</param>
        private static Updater Offered(string path, string tag, byte[] listed, byte[] served)
        {
            string list = List(Entry(tag, PackageUrl, "sha256:" + Releases.Sha256Of(listed)));
            Updater updater = new Updater(new Version(0, 0, 1), path, delegate(string url)
            {
                return url == Releases.ListUrl ? Encoding.UTF8.GetBytes(list) : served;
            });
            updater.Check();
            return updater;
        }

        /// <summary>The install fails with a reason, stays on offer, and leaves the folder as it was.</summary>
        /// <param name="served">The package the download returns, or null for the listed one.</param>
        private static bool RefusedUntouched(string path, string tag, byte[] listed, byte[] served)
        {
            File.WriteAllText(path, OldContent);
            Updater updater = Offered(path, tag, listed, served ?? listed);
            updater.Install();
            return updater.State == UpdateState.Available && updater.Problem != null
                && File.ReadAllText(path) == OldContent
                && Directory.GetFiles(Path.GetDirectoryName(path)).Length == 1;
        }
    }
}
