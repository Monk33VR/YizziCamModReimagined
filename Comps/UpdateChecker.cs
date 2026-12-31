using System;
using System.Collections;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

namespace YizziCamModV2.Comps
{
    /// <summary>Asks GitHub once per launch whether a newer release of the mod exists.</summary>
    public class UpdateChecker : MonoBehaviour
    {
        const string LatestReleaseApi = "https://api.github.com/repos/Monk33VR/YizziCamModReimagined/releases/latest";
        public const string ReleasesPage = "https://github.com/Monk33VR/YizziCamModReimagined/releases";

        public static bool UpdateAvailable { get; private set; }
        public static string LatestVersion { get; private set; }
        public static string LatestUrl { get; private set; } = ReleasesPage;

        IEnumerator Start()
        {
            yield return new WaitForSecondsRealtime(10f);
            using (var req = UnityWebRequest.Get(LatestReleaseApi))
            {
                req.SetRequestHeader("User-Agent", "YizziCamModReimagend/" + PluginInfo.Version);
                req.SetRequestHeader("Accept", "application/vnd.github+json");
                req.timeout = 20;
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success) yield break;
                try { Parse(req.downloadHandler.text); }
                catch { }
            }
        }

        static void Parse(string json)
        {
            var tag = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"([^\"]+)\"");
            if (!tag.Success) return;
            if (!TryVersion(tag.Groups[1].Value, out var latest) || !TryVersion(PluginInfo.Version, out var current)) return;
            if (latest <= current) return;

            // The release's own html_url comes before the nested author's.
            var url = Regex.Match(json, "\"html_url\"\\s*:\\s*\"([^\"]+)\"");
            if (url.Success && url.Groups[1].Value.StartsWith(ReleasesPage + "/", StringComparison.OrdinalIgnoreCase))
                LatestUrl = url.Groups[1].Value;
            LatestVersion = latest.ToString();
            UpdateAvailable = true;
        }

        static bool TryVersion(string s, out Version v)
        {
            v = null;
            var m = Regex.Match(s ?? "", @"\d+(\.\d+){0,3}");
            if (!m.Success) return false;
            string text = m.Value.Contains(".") ? m.Value : m.Value + ".0";
            return Version.TryParse(text, out v);
        }
    }
}
