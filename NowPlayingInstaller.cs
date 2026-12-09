using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;

namespace YizziCamModV2
{
    /// <summary>
    /// The YizziNowPlaying helper (exe + its dlls) ships zipped inside this DLL, so a plain
    /// DLL install still gets the Music page. On startup it is unpacked into
    /// plugins\YizziCamModReimagend\YizziNowPlaying when missing or from another build.
    /// </summary>
    public static class NowPlayingInstaller
    {
        const string ResourceName = "YizziCamModV2.NowPlaying.zip";
        const string FolderName   = "YizziNowPlaying";
        const string StampName    = ".yizzi-build";

        public static void EnsureInstalledAsync()
        {
            var t = new Thread(EnsureInstalled) { IsBackground = true, Name = "YizziNowPlayingInstall" };
            t.Start();
        }

        static void EnsureInstalled()
        {
            try
            {
                byte[] zip;
                using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName))
                {
                    if (s == null) return; // built without the helper
                    zip = new byte[s.Length];
                    int read = 0;
                    while (read < zip.Length)
                    {
                        int n = s.Read(zip, read, zip.Length - read);
                        if (n <= 0) break;
                        read += n;
                    }
                }

                string stamp;
                using (var sha = SHA1.Create()) stamp = BitConverter.ToString(sha.ComputeHash(zip)).Replace("-", "");

                string dir       = ModPaths.File(FolderName);
                string stampPath = Path.Combine(dir, StampName);
                if (File.Exists(Path.Combine(dir, "YizziNowPlaying.exe"))
                    && File.Exists(stampPath) && File.ReadAllText(stampPath).Trim() == stamp)
                    return;

                // Unpack next to it, then swap in whole so the exe never appears half-written.
                string tmp = dir + ".tmp";
                if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
                Directory.CreateDirectory(tmp);
                using (var archive = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read))
                {
                    foreach (var entry in archive.Entries)
                    {
                        if (string.IsNullOrEmpty(entry.Name)) continue;
                        string target = Path.GetFullPath(Path.Combine(tmp, entry.FullName));
                        if (!target.StartsWith(Path.GetFullPath(tmp), StringComparison.OrdinalIgnoreCase)) continue;
                        Directory.CreateDirectory(Path.GetDirectoryName(target));
                        using (var src = entry.Open())
                        using (var dst = File.Create(target))
                            src.CopyTo(dst);
                    }
                }
                File.WriteAllText(Path.Combine(tmp, StampName), stamp);

                // Rename (all-or-nothing) rather than delete the old copy in place: if a file in it
                // is locked this throws before anything is touched.
                string old = dir + ".old";
                if (Directory.Exists(old)) Directory.Delete(old, true);
                if (Directory.Exists(dir)) Directory.Move(dir, old);
                Directory.Move(tmp, dir);
                try { if (Directory.Exists(old)) Directory.Delete(old, true); } catch { }
                UnityEngine.Debug.Log("[YizziCam] Installed the Now Playing helper to " + dir);
            }
            catch (Exception e)
            {
                // e.g. an old helper still running and locking its files — the existing copy keeps working.
                UnityEngine.Debug.LogWarning("[YizziCam] Couldn't install the Now Playing helper: " + e.Message);
            }
        }
    }
}
