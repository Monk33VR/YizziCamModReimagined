using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Windows.Media.Control;

// Changes the volume of the music app only (its entry in the Windows volume mixer),
// never the system volume.
static class AppVolume
{
    const float Step = 0.05f;

    // Apps whose audio counts as "the music" when Windows can't name the playing app.
    static readonly string[] MediaApps =
    {
        "spotify", "zen", "firefox", "librewolf", "waterfox", "floorp",
        "chrome", "msedge", "brave", "opera", "vivaldi", "music.ui", "applemusic",
        "itunes", "vlc", "foobar2000", "musicbee", "deezer", "tidal", "youtube music desktop app",
    };

    static readonly string[] NeverMusic = { "gorilla tag", "discord", "steam", "steamwebhelper", "vrserver", "vrmonitor", "vrcompositor" };

    /// <param name="steps">Volume steps up (positive) or down (negative); 0 toggles mute.</param>
    public static async Task<int> Run(int steps, bool mute, Action<string> log)
    {
        var sessions = AudioSessions.List(log);
        if (sessions.Count == 0) { log("no audio sessions"); return 1; }

        string? appId = await PlayingAppId(log);
        string? target = PickTarget(sessions, appId, log);
        if (target == null) { log("no music app found"); return 1; }

        var mine = sessions.Where(s => s.Process == target).ToList();
        try
        {
            if (mute)
            {
                mine[0].Volume.GetMute(out int m);
                bool muted = m != 0;
                Guid ctx = Guid.Empty;
                foreach (var s in mine) s.Volume.SetMute(muted ? 0 : 1, ref ctx);
                log($"{target}: mute {(muted ? "off" : "on")}");
            }
            else
            {
                mine[0].Volume.GetMasterVolume(out float v);
                float nv = Math.Clamp(MathF.Round((v + steps * Step) / Step) * Step, 0f, 1f);
                Guid ctx = Guid.Empty;
                foreach (var s in mine)
                {
                    s.Volume.SetMasterVolume(nv, ref ctx);
                    if (nv > 0f) s.Volume.SetMute(0, ref ctx);
                }
                log($"{target}: volume {v:F2} -> {nv:F2}");
            }
            return 0;
        }
        finally { foreach (var s in sessions) s.Release(); }
    }

    static async Task<string?> PlayingAppId(Action<string> log)
    {
        try
        {
            var manager = await Util.WithTimeout(GlobalSystemMediaTransportControlsSessionManager.RequestAsync().AsTask(), 1000);
            if (manager == null) return null;
            var all = manager.GetSessions();
            var session = all.FirstOrDefault(s =>
                              s.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                          ?? manager.GetCurrentSession();
            log("media app id: " + session?.SourceAppUserModelId);
            return session?.SourceAppUserModelId;
        }
        catch { return null; }
    }

    static string? PickTarget(List<AudioSessions.Entry> sessions, string? appId, Action<string> log)
    {
        var candidates = sessions.Where(s => !NeverMusic.Contains(s.Process)).ToList();
        foreach (var s in candidates) log($"session {s.Process} pid={s.Pid} peak={s.Peak:F3}");

        // Win32 apps report their exe as the media id (e.g. "Spotify.exe").
        if (!string.IsNullOrEmpty(appId))
        {
            var byId = candidates.FirstOrDefault(s => appId.IndexOf(s.Process, StringComparison.OrdinalIgnoreCase) >= 0);
            if (byId != null) return byId.Process;
        }
        // Otherwise the media app that is making sound right now, then any media app.
        var playing = candidates.Where(s => s.Peak > 0.0001f).ToList();
        foreach (string app in MediaApps)
            if (playing.Any(s => s.Process == app)) return app;
        foreach (string app in MediaApps)
            if (candidates.Any(s => s.Process == app)) return app;
        return playing.FirstOrDefault()?.Process;
    }
}

static class AudioSessions
{
    public sealed class Entry
    {
        public uint Pid;
        public string Process = "";
        public float Peak;
        public ISimpleAudioVolume Volume = null!;
        public object Control = null!;
        public void Release()
        {
            try { Marshal.ReleaseComObject(Control); } catch { }
        }
    }

    public static List<Entry> List(Action<string> log)
    {
        var list = new List<Entry>();
        try
        {
            var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            Check(enumerator.EnumAudioEndpoints(0 /* eRender */, 1 /* DEVICE_STATE_ACTIVE */, out var devices));
            Check(devices.GetCount(out uint count));
            for (uint d = 0; d < count; d++)
            {
                if (devices.Item(d, out var device) != 0) continue;
                Guid iid = typeof(IAudioSessionManager2).GUID;
                if (device.Activate(ref iid, 23 /* CLSCTX_ALL */, IntPtr.Zero, out object o) != 0) continue;
                var manager = (IAudioSessionManager2)o;
                if (manager.GetSessionEnumerator(out var sessions) != 0) continue;
                sessions.GetCount(out int n);
                for (int i = 0; i < n; i++)
                {
                    if (sessions.GetSession(i, out object c) != 0) continue;
                    if (c is not IAudioSessionControl2 ctl || ctl.IsSystemSoundsSession() == 0) continue;
                    ctl.GetProcessId(out uint pid);
                    if (pid == 0) continue;
                    string name;
                    try { name = Process.GetProcessById((int)pid).ProcessName.ToLowerInvariant(); }
                    catch { continue; }
                    float peak = 0f;
                    if (c is IAudioMeterInformation meter) meter.GetPeakValue(out peak);
                    if (c is ISimpleAudioVolume vol)
                        list.Add(new Entry { Pid = pid, Process = name, Peak = peak, Volume = vol, Control = c });
                }
            }
        }
        catch (Exception e) { log("audio sessions error: " + e.Message); }
        return list;
    }

    static void Check(int hr) { if (hr != 0) Marshal.ThrowExceptionForHR(hr); }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    class MMDeviceEnumeratorComObject { }
}

[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDeviceEnumerator
{
    [PreserveSig] int EnumAudioEndpoints(int dataFlow, uint stateMask, out IMMDeviceCollection devices);
}

[ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDeviceCollection
{
    [PreserveSig] int GetCount(out uint count);
    [PreserveSig] int Item(uint index, out IMMDevice device);
}

[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDevice
{
    [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
}

[ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioSessionManager2
{
    [PreserveSig] int GetAudioSessionControl(IntPtr sessionGuid, uint flags, out IntPtr control);
    [PreserveSig] int GetSimpleAudioVolume(IntPtr sessionGuid, uint flags, out IntPtr volume);
    [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator sessions);
}

[ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioSessionEnumerator
{
    [PreserveSig] int GetCount(out int count);
    [PreserveSig] int GetSession(int index, [MarshalAs(UnmanagedType.IUnknown)] out object session);
}

[ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioSessionControl2
{
    // IAudioSessionControl
    [PreserveSig] int GetState(out int state);
    [PreserveSig] int GetDisplayName(out IntPtr name);
    [PreserveSig] int SetDisplayName(IntPtr name, IntPtr ctx);
    [PreserveSig] int GetIconPath(out IntPtr path);
    [PreserveSig] int SetIconPath(IntPtr path, IntPtr ctx);
    [PreserveSig] int GetGroupingParam(out Guid group);
    [PreserveSig] int SetGroupingParam(IntPtr group, IntPtr ctx);
    [PreserveSig] int RegisterAudioSessionNotification(IntPtr client);
    [PreserveSig] int UnregisterAudioSessionNotification(IntPtr client);
    // IAudioSessionControl2
    [PreserveSig] int GetSessionIdentifier(out IntPtr id);
    [PreserveSig] int GetSessionInstanceIdentifier(out IntPtr id);
    [PreserveSig] int GetProcessId(out uint pid);
    [PreserveSig] int IsSystemSoundsSession();
}

[ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ISimpleAudioVolume
{
    [PreserveSig] int SetMasterVolume(float level, ref Guid ctx);
    [PreserveSig] int GetMasterVolume(out float level);
    [PreserveSig] int SetMute(int mute, ref Guid ctx);
    [PreserveSig] int GetMute(out int mute);
}

[ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioMeterInformation
{
    [PreserveSig] int GetPeakValue(out float peak);
}
