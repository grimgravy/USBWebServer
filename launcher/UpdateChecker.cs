using System;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace USBWebServer
{
    // Checks the latest GitHub Release of grimgravy/USBWebServer
    // and, when it is newer than the running launcher, offers to
    // open the download page. Every failure (offline, no release
    // yet, GitHub down) is silent: an update check must never get
    // in the way of starting Apache/MySQL. No JSON library is
    // needed; the few fields used are read with regular
    // expressions, keeping the launcher dependency-free.
    internal static class UpdateChecker
    {
        private const string LatestReleaseApiUrl =
            "https://api.github.com/repos/grimgravy/USBWebServer/releases/latest";
        private const string ReleasesPageUrl =
            "https://github.com/grimgravy/USBWebServer/releases";

        internal sealed class UpdateInfo
        {
            public Version LatestVersion;
            public string DownloadUrl;
        }

        public static Version CurrentVersion
        {
            get
            {
                Assembly assembly = Assembly.GetExecutingAssembly();
                AssemblyInformationalVersionAttribute info =
                    (AssemblyInformationalVersionAttribute)
                    Attribute.GetCustomAttribute(assembly,
                        typeof(AssemblyInformationalVersionAttribute));
                Version version;
                if (info != null &&
                    TryParseVersion(info.InformationalVersion, out version))
                    return version;
                Version nameVersion = assembly.GetName().Version;
                if (nameVersion != null && nameVersion.Major > 0)
                {
                    return new Version(nameVersion.Major,
                        nameVersion.Minor, Math.Max(nameVersion.Build, 0));
                }
                return new Version(1, 0, 0);
            }
        }

        // "v1.2.0", "1.2.0" and "1.2.0.0" all parse; anything else
        // (a tag with a name in it, for example) does not.
        public static bool TryParseVersion(string text, out Version version)
        {
            version = null;
            if (string.IsNullOrWhiteSpace(text))
                return false;
            text = text.Trim();
            if (text.StartsWith("v", StringComparison.OrdinalIgnoreCase))
                text = text.Substring(1);
            // Drop any prerelease/build suffix: 1.2.0-beta -> 1.2.0
            int suffix = text.IndexOfAny(new char[] { '-', '+' });
            if (suffix >= 0)
                text = text.Substring(0, suffix);
            if (!Version.TryParse(text, out version))
                return false;
            // Normalize to three parts so 1.2 == 1.2.0 in
            // comparisons (Version treats a missing part as -1).
            version = new Version(version.Major, version.Minor,
                Math.Max(version.Build, 0));
            return true;
        }

        public static async Task<UpdateInfo> CheckForUpdateAsync()
        {
            try
            {
                ServicePointManager.SecurityProtocol =
                    SecurityProtocolType.Tls12 |
                    SecurityProtocolType.Tls11 |
                    SecurityProtocolType.Tls;
                using (HttpClient client = new HttpClient())
                {
                    client.Timeout = TimeSpan.FromSeconds(10);
                    client.DefaultRequestHeaders.UserAgent.ParseAdd(
                        "USBWebServer/" + CurrentVersion);
                    client.DefaultRequestHeaders.Accept.ParseAdd(
                        "application/vnd.github+json");

                    using (HttpResponseMessage response =
                        await client.GetAsync(LatestReleaseApiUrl)
                            .ConfigureAwait(false))
                    {
                        // 404 simply means no release was
                        // published yet.
                        if (!response.IsSuccessStatusCode)
                            return null;
                        string json = await response.Content
                            .ReadAsStringAsync().ConfigureAwait(false);

                        Version latest;
                        if (!TryParseVersion(
                                JsonString(json, "tag_name"), out latest))
                            return null;
                        if (latest <= CurrentVersion)
                            return null;

                        string downloadUrl = ZipAssetUrl(json);
                        if (string.IsNullOrEmpty(downloadUrl))
                            downloadUrl = JsonString(json, "html_url");
                        if (string.IsNullOrEmpty(downloadUrl))
                            downloadUrl = ReleasesPageUrl;

                        return new UpdateInfo
                        {
                            LatestVersion = latest,
                            DownloadUrl = downloadUrl
                        };
                    }
                }
            }
            catch
            {
                return null;
            }
        }

        public static void ShowUpdatePrompt(UpdateInfo update)
        {
            if (update == null)
                return;
            DialogResult answer = MessageBox.Show(
                string.Format(Language.T("update_available"),
                    update.LatestVersion, CurrentVersion),
                Language.T("update_title"),
                MessageBoxButtons.YesNo, MessageBoxIcon.Information);
            if (answer != DialogResult.Yes)
                return;
            try
            {
                Process.Start(new ProcessStartInfo(update.DownloadUrl)
                {
                    UseShellExecute = true
                });
            }
            catch
            {
                // No browser could be opened; nothing else to do.
            }
        }

        // First "key": "value" string in the JSON, unescaped.
        private static string JsonString(string json, string key)
        {
            if (string.IsNullOrEmpty(json))
                return null;
            Match match = Regex.Match(json,
                "\"" + Regex.Escape(key) + "\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"");
            return match.Success ? Unescape(match.Groups[1].Value) : null;
        }

        // First release asset whose download URL ends in .zip.
        private static string ZipAssetUrl(string json)
        {
            if (string.IsNullOrEmpty(json))
                return null;
            foreach (Match match in Regex.Matches(json,
                "\"browser_download_url\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\""))
            {
                string url = Unescape(match.Groups[1].Value);
                if (!string.IsNullOrEmpty(url) &&
                    url.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                    return url;
            }
            return null;
        }

        private static string Unescape(string value)
        {
            if (string.IsNullOrEmpty(value))
                return value;
            return value.Replace("\\/", "/")
                        .Replace("\\\"", "\"")
                        .Replace("\\\\", "\\");
        }
    }
}
