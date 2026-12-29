using System;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace USBWebServer
{
    // Checks the latest GitHub Release of grimgravy/USBWebServer
    // and reports whether it is newer than the running launcher.
    // HttpWebRequest (System.Net, in System.dll) is used instead
    // of HttpClient so neither the Visual Studio project nor
    // compilar.bat needs a System.Net.Http reference. No JSON
    // library is needed either; the few fields used are read
    // with regular expressions, keeping the launcher
    // dependency-free.
    internal static class UpdateChecker
    {
        private const string LatestReleaseApiUrl =
            "https://api.github.com/repos/grimgravy/USBWebServer/releases/latest";
        private const string ReleasesPageUrl =
            "https://github.com/grimgravy/USBWebServer/releases";

        internal enum CheckStatus
        {
            UpdateAvailable,
            UpToDate,
            Failed
        }

        internal sealed class UpdateInfo
        {
            public Version LatestVersion;
            public string DownloadUrl;
        }

        internal sealed class CheckResult
        {
            public CheckStatus Status;
            public UpdateInfo Update;

            public CheckResult(CheckStatus status)
                : this(status, null)
            {
            }

            public CheckResult(CheckStatus status, UpdateInfo update)
            {
                Status = status;
                Update = update;
            }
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

        public static Task<CheckResult> CheckAsync()
        {
            // HttpWebRequest.GetResponse blocks, so run it off the
            // UI thread; the caller awaits the result.
            return Task.Run((Func<CheckResult>)Check);
        }

        private static CheckResult Check()
        {
            try
            {
                ServicePointManager.SecurityProtocol =
                    SecurityProtocolType.Tls12 |
                    SecurityProtocolType.Tls11 |
                    SecurityProtocolType.Tls;

                HttpWebRequest request =
                    (HttpWebRequest)WebRequest.Create(LatestReleaseApiUrl);
                request.Method = "GET";
                request.Timeout = 10000;
                request.ReadWriteTimeout = 10000;
                request.UserAgent = "USBWebServer/" + CurrentVersion;
                request.Accept = "application/vnd.github+json";
                request.AutomaticDecompression =
                    DecompressionMethods.GZip | DecompressionMethods.Deflate;

                string json;
                using (HttpWebResponse response =
                    (HttpWebResponse)request.GetResponse())
                {
                    if (response.StatusCode != HttpStatusCode.OK)
                        return new CheckResult(CheckStatus.Failed);
                    using (Stream stream = response.GetResponseStream())
                    using (StreamReader reader =
                        new StreamReader(stream, Encoding.UTF8))
                    {
                        json = reader.ReadToEnd();
                    }
                }

                Version latest;
                if (!TryParseVersion(JsonString(json, "tag_name"), out latest))
                    return new CheckResult(CheckStatus.Failed);
                if (latest <= CurrentVersion)
                    return new CheckResult(CheckStatus.UpToDate);

                string downloadUrl = ZipAssetUrl(json);
                if (string.IsNullOrEmpty(downloadUrl))
                    downloadUrl = JsonString(json, "html_url");
                if (string.IsNullOrEmpty(downloadUrl))
                    downloadUrl = ReleasesPageUrl;

                return new CheckResult(CheckStatus.UpdateAvailable,
                    new UpdateInfo
                    {
                        LatestVersion = latest,
                        DownloadUrl = downloadUrl
                    });
            }
            catch
            {
                // Offline, no release published yet (the API
                // answers 404), GitHub down: the startup check
                // stays silent and the manual check reports the
                // failure. An update check must never get in the
                // way of starting Apache/MySQL.
                return new CheckResult(CheckStatus.Failed);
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
