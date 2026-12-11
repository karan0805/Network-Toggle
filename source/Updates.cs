using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;

namespace NetworkToggle
{
    public class UpdateCheck
    {
        public Version Latest;
        public string Error;
    }

    static class Updates
    {
        const string Repository = "karan0805/network-toggle";
        const string LatestReleaseApi = "https://api.github.com/repos/" + Repository + "/releases/latest";
        const string ReleasesPage = "https://github.com/" + Repository + "/releases/latest";
        const int TimeoutMilliseconds = 10000;

        public static Version Current
        {
            get { return Assembly.GetExecutingAssembly().GetName().Version; }
        }

        public static UpdateCheck Check()
        {
            try
            {
                // Without this, older .NET defaults can't connect to GitHub.
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                HttpWebRequest request = (HttpWebRequest)WebRequest.Create(LatestReleaseApi);
                request.UserAgent = "NetworkToggle";
                request.Accept = "application/vnd.github+json";
                request.Timeout = TimeoutMilliseconds;

                using (WebResponse response = request.GetResponse())
                using (StreamReader reader = new StreamReader(response.GetResponseStream()))
                {
                    Version latest = ParseTag(reader.ReadToEnd());
                    return latest == null
                        ? new UpdateCheck { Error = "Couldn't read the latest version from GitHub." }
                        : new UpdateCheck { Latest = latest };
                }
            }
            catch (WebException error)
            {
                HttpWebResponse response = error.Response as HttpWebResponse;
                bool notFound = response != null && response.StatusCode == HttpStatusCode.NotFound;
                return new UpdateCheck
                {
                    Error = notFound ? "No public release was found." : "Couldn't check for updates. Check your internet connection."
                };
            }
        }

        internal static Version ParseTag(string json)
        {
            Match match = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"v?([0-9]+(\\.[0-9]+){1,3})\"");
            return match.Success ? new Version(match.Groups[1].Value) : null;
        }

        internal static bool IsNewer(Version latest, Version current)
        {
            return Normalize(latest) > Normalize(current);
        }

        public static string Display(Version version)
        {
            return version.Major + "." + version.Minor + "." + Math.Max(version.Build, 0);
        }

        // The app runs as administrator, so it asks Explorer to open the page in the user's normal browser.
        public static void OpenReleasesPage()
        {
            Process.Start("explorer.exe", "\"" + ReleasesPage + "\"");
        }

        static Version Normalize(Version version)
        {
            return new Version(version.Major, version.Minor, Math.Max(version.Build, 0), Math.Max(version.Revision, 0));
        }
    }
}
