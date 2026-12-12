using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BepInEx;

namespace YizziCamModV2
{
    public static class Settings
    {
        private static string FilePath => ModPaths.File("YizziCamMod.cfg");

        /// <summary>Written by the auto-save; its presence means the file holds every setting.</summary>
        public const string FormatKey = "settingsFormat";

        public static string Num(float v, string format) => v.ToString(format, CultureInfo.InvariantCulture);

        /// <summary>Parses numbers written in either "0.5" or older locale "0,5" form.</summary>
        public static float ParseFloat(string v, float fallback) =>
            float.TryParse(v.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out float f) ? f : fallback;

        public static Dictionary<string, string> ReadAll()
        {
            var values = new Dictionary<string, string>();
            try
            {
                if (!File.Exists(FilePath)) return values;
                foreach (string line in File.ReadAllLines(FilePath))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    values[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                }
            }
            catch { }
            return values;
        }

        /// <summary>Replaces the settings file in one step so a crash mid-write can't leave it half written.</summary>
        public static bool WriteAllText(string text)
        {
            try
            {
                string tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, text);
                if (File.Exists(FilePath)) File.Delete(FilePath);
                File.Move(tmp, FilePath);
                return true;
            }
            catch { return false; }
        }

        public static bool Load(out int viewMode, out float fov, out bool watermark,
            out float smoothing, out int timePreset, out bool rain, out float nearClip, out int summonInputMode,
            out bool fpvRawRotation, out bool fpvClipping,
            out bool ntEnabled, out bool ntShowName, out bool ntShowPlatform, out bool ntPlatformAsImg,
            out bool ntShowFps, out bool ntShowPing, out bool ntShowJoin, out float ntMaxDist, out float ntFloatHeight)
        {
            viewMode = 0;
            fov = 60f;
            watermark = true;
            smoothing = 0.05f;
            timePreset = 1;
            rain = false;
            nearClip = 0.1f;
            summonInputMode = 1;
            bool? legacyUseF6 = null;
            bool parsedSummonMode = false;
            fpvRawRotation = false;
            fpvClipping = false;
            ntEnabled = false;
            ntShowName = true;
            ntShowPlatform = true;
            ntPlatformAsImg = true;
            ntShowFps = true;
            ntShowPing = true;
            ntShowJoin = false;
            ntMaxDist = 20f;
            ntFloatHeight = 0.42f;

            if (!File.Exists(FilePath))
                return false;

            foreach (var kv in ReadAll())
            {
                string val = kv.Value;
                switch (kv.Key)
                {
                    case "viewMode": int.TryParse(val, out viewMode); break;
                    case "fpv": if (val == "1") viewMode = 0; break;
                    case "fov": fov = ParseFloat(val, fov); break;
                    case "watermark": watermark = val == "1"; break;
                    case "smoothing": smoothing = ParseFloat(val, smoothing); break;
                    case "timePreset": int.TryParse(val, out timePreset); break;
                    case "rain": rain = val == "1"; break;
                    case "nearClip": nearClip = ParseFloat(val, nearClip); break;
                    case "useF6": legacyUseF6 = val == "1"; break;
                    case "summonMode":
                        if (int.TryParse(val, out int sm))
                        {
                            summonInputMode = sm;
                            parsedSummonMode = true;
                        }
                        break;
                    case "fpvRawRotation": fpvRawRotation = val == "1"; break;
                    case "fpvClipping": fpvClipping = val == "1"; break;
                    case "ntEnabled": ntEnabled = val == "1"; break;
                    case "ntShowName": ntShowName = val == "1"; break;
                    case "ntShowPlatform": ntShowPlatform = val == "1"; break;
                    case "ntPlatformAsImg": ntPlatformAsImg = val == "1"; break;
                    case "ntShowFps": ntShowFps = val == "1"; break;
                    case "ntShowPing": ntShowPing = val == "1"; break;
                    case "ntShowJoin": ntShowJoin = val == "1"; break;
                    case "ntMaxDist": ntMaxDist = ParseFloat(val, ntMaxDist); break;
                    case "ntFloatHeight": ntFloatHeight = ParseFloat(val, ntFloatHeight); break;
                }
            }
            if (!parsedSummonMode && legacyUseF6.HasValue)
                summonInputMode = legacyUseF6.Value ? 0 : 1;
            if (summonInputMode < 0 || summonInputMode > 2)
                summonInputMode = 1;
            return true;
        }
    }
}
