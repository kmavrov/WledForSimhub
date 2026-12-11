// What the update check knows about published versions: reading the release list,
// deciding which release is the newest, and checking a downloaded package.
//
// Everything here is pure: text and bytes in, an answer out. No network and no files,
// so the tests can drive all of it. Updater.cs does the fetching and the installing.

using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace WledForSimHub
{
    /// <summary>One published version, as far as the updater needs to know it.</summary>
    public sealed class Release
    {
        public Version Number;
        /// <summary>The page with the release notes.</summary>
        public string PageUrl;
        /// <summary>Where the package is downloaded from, or null when the release has none.</summary>
        public string PackageUrl;
        /// <summary>SHA-256 of the package as lowercase hex, or null when the release list does not give one.</summary>
        public string PackageSha256;

        /// <summary>The version as major.minor.patch, the way it is shown to the user.</summary>
        public string Name
        {
            get { return Number.Major + "." + Number.Minor + "." + Number.Build; }
        }

        /// <summary>
        /// The release can be installed from inside SimHub. Without a package, or without
        /// a checksum to hold the download against, the user is sent to the page instead.
        /// </summary>
        public bool CanInstall
        {
            get { return Releases.IsTrusted(PackageUrl) && PackageSha256 != null; }
        }
    }

    public static class Releases
    {
        /// <summary>The list of published versions, newest first, as JSON.</summary>
        public const string ListUrl = "https://api.github.com/repos/kmavrov/WledForSimhub/releases?per_page=30";
        /// <summary>The plugin's file, inside the package and in the SimHub folder.</summary>
        public const string PluginFileName = "WledForSimHub.dll";

        /// <summary>The only hosts the updater asks for anything.</summary>
        private static readonly string[] TrustedHosts = { "github.com", "api.github.com" };
        private const string PackagePrefix = "WledForSimHub-";
        private const string PackageSuffix = ".zip";
        private const string DigestPrefix = "sha256:";
        private const int Sha256HexLength = 64;
        private static readonly Regex VersionTag = new Regex(@"^v(\d+)\.(\d+)\.(\d+)$");

        /// <summary>The version a release tag stands for, or null when it is not of the form v1.2.3.</summary>
        public static Version VersionOf(string tag)
        {
            Match match = VersionTag.Match(tag ?? "");
            if (!match.Success) return null;
            int major, minor, patch;
            if (!int.TryParse(match.Groups[1].Value, out major)
                || !int.TryParse(match.Groups[2].Value, out minor)
                || !int.TryParse(match.Groups[3].Value, out patch)) return null;
            return new Version(major, minor, patch);
        }

        /// <summary>
        /// The highest version in a release list, or null when it holds none. Drafts,
        /// pre-releases and tags that are not versions are passed over. Throws on text
        /// that is not a release list.
        /// </summary>
        public static Release Newest(string listJson)
        {
            Release newest = null;
            foreach (JToken entry in JArray.Parse(listJson))
            {
                if ((bool?)entry["draft"] == true || (bool?)entry["prerelease"] == true) continue;
                Version number = VersionOf((string)entry["tag_name"]);
                if (number == null) continue;
                // By number, not by position: the list is ordered by date of publishing.
                if (newest != null && number <= newest.Number) continue;

                newest = new Release();
                newest.Number = number;
                newest.PageUrl = (string)entry["html_url"];
                ReadPackage(entry["assets"] as JArray, newest);
            }
            return newest;
        }

        /// <summary>Fills in where the package of a release is and what its checksum must be.</summary>
        private static void ReadPackage(JArray assets, Release release)
        {
            if (assets == null) return;
            foreach (JToken asset in assets)
            {
                string name = (string)asset["name"] ?? "";
                if (!name.StartsWith(PackagePrefix, StringComparison.OrdinalIgnoreCase)
                    || !name.EndsWith(PackageSuffix, StringComparison.OrdinalIgnoreCase)) continue;
                release.PackageUrl = (string)asset["browser_download_url"];
                release.PackageSha256 = Sha256FromDigest((string)asset["digest"]);
                return;
            }
        }

        /// <summary>The hex part of a digest such as "sha256:ab12...", or null when it is anything else.</summary>
        public static string Sha256FromDigest(string digest)
        {
            if (digest == null || !digest.StartsWith(DigestPrefix, StringComparison.OrdinalIgnoreCase)) return null;
            string hex = digest.Substring(DigestPrefix.Length).Trim().ToLowerInvariant();
            if (hex.Length != Sha256HexLength) return null;
            foreach (char c in hex)
            {
                if (!Uri.IsHexDigit(c)) return null;
            }
            return hex;
        }

        /// <summary>An https address on one of the hosts the updater is allowed to ask.</summary>
        public static bool IsTrusted(string url)
        {
            Uri uri;
            if (url == null || !Uri.TryCreate(url, UriKind.Absolute, out uri)) return false;
            if (uri.Scheme != Uri.UriSchemeHttps) return false;
            return Array.IndexOf(TrustedHosts, uri.Host.ToLowerInvariant()) >= 0;
        }

        /// <summary>SHA-256 of some bytes, as lowercase hex.</summary>
        public static string Sha256Of(byte[] data)
        {
            using (SHA256 sha = SHA256.Create())
            {
                StringBuilder hex = new StringBuilder();
                foreach (byte b in sha.ComputeHash(data))
                {
                    hex.Append(b.ToString("x2"));
                }
                return hex.ToString();
            }
        }

        /// <summary>
        /// The plugin's file out of a downloaded package. Throws when the package does not
        /// match the checksum of its release, is not a zip, or holds no plugin.
        /// </summary>
        public static byte[] PluginFrom(byte[] package, Release release)
        {
            if (Sha256Of(package) != release.PackageSha256)
            {
                throw new InvalidDataException("the download does not match the checksum of the release");
            }
            using (ZipArchive zip = new ZipArchive(new MemoryStream(package), ZipArchiveMode.Read))
            {
                foreach (ZipArchiveEntry entry in zip.Entries)
                {
                    if (!string.Equals(entry.Name, PluginFileName, StringComparison.OrdinalIgnoreCase)) continue;
                    using (Stream content = entry.Open())
                    using (MemoryStream plugin = new MemoryStream())
                    {
                        content.CopyTo(plugin);
                        return plugin.ToArray();
                    }
                }
            }
            throw new InvalidDataException("the package holds no " + PluginFileName);
        }
    }
}
