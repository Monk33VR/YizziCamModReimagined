using System;
using System.IO;

namespace YizziCamModV2
{
    /// <summary>Everything the mod writes lives in one folder: BepInEx\plugins\YizziCamModReimagend.</summary>
    public static class ModPaths
    {
        public const string FolderName = "YizziCamModReimagend";

        static string _folder;

        public static string Folder
        {
            get
            {
                if (_folder != null) return _folder;
                string plugins = null;
                try { plugins = BepInEx.Paths.PluginPath; } catch { }
                if (string.IsNullOrEmpty(plugins))
                    plugins = Path.Combine(Path.GetDirectoryName(UnityEngine.Application.dataPath) ?? ".", "BepInEx", "plugins");
                _folder = Path.Combine(plugins, FolderName);
                try { Directory.CreateDirectory(_folder); } catch { }
                return _folder;
            }
        }

        public static string File(params string[] parts) =>
            Path.Combine(Folder, Path.Combine(parts));

        /// <summary>Moves files older versions left loose in plugins/config into the mod folder.
        /// Existing files in the mod folder win; nothing is overwritten.</summary>
        public static void MigrateLegacyFiles()
        {
            string plugins = null, config = null, root = null;
            try { plugins = BepInEx.Paths.PluginPath; } catch { }
            try { config  = BepInEx.Paths.ConfigPath; } catch { }
            try { root    = BepInEx.Paths.BepInExRootPath; } catch { }

            if (plugins != null)
            {
                MoveDir(Path.Combine(plugins, "YizziCamProfiles"), File("YizziCamProfiles"));
                MoveDir(Path.Combine(plugins, "YizziNowPlaying"),  File("YizziNowPlaying"));
                MoveFile(Path.Combine(plugins, "YizziAudioDump.txt"), File("YizziAudioDump.txt"));
                MoveFile(Path.Combine(plugins, "YizziRigDump.txt"),   File("YizziRigDump.txt"));
            }
            if (config != null)
                MoveFile(Path.Combine(config, "YizziCamMod.cfg"), File("YizziCamMod.cfg"));
            if (root != null)
                MoveFile(Path.Combine(root, "YizziButtonDiag.log"), File("YizziButtonDiag.log"));
        }

        static void MoveDir(string from, string to)
        {
            try
            {
                if (!Directory.Exists(from) || PathsEqual(from, to)) return;
                if (!Directory.Exists(to)) { Directory.Move(from, to); return; }
                // Both exist: bring over only what the new folder doesn't have yet.
                foreach (var f in Directory.GetFiles(from))
                    MoveFile(f, Path.Combine(to, Path.GetFileName(f)));
            }
            catch (Exception e) { UnityEngine.Debug.LogWarning("[YizziCam] Couldn't move " + from + ": " + e.Message); }
        }

        static void MoveFile(string from, string to)
        {
            try
            {
                if (System.IO.File.Exists(from) && !System.IO.File.Exists(to))
                    System.IO.File.Move(from, to);
            }
            catch (Exception e) { UnityEngine.Debug.LogWarning("[YizziCam] Couldn't move " + from + ": " + e.Message); }
        }

        static bool PathsEqual(string a, string b) =>
            string.Equals(Path.GetFullPath(a).TrimEnd('\\', '/'), Path.GetFullPath(b).TrimEnd('\\', '/'),
                          StringComparison.OrdinalIgnoreCase);
    }
}
