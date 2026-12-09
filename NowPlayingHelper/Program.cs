using System;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Windows.Media.Control;

bool debug = args.Contains("--debug");
void Log(string s) { if (debug) Console.Error.WriteLine("[np] " + s); }

string? command = args.FirstOrDefault(a => a is "play-pause" or "next" or "prev");
if (command != null)
    return await MediaControl.Run(command, Log);

int volArg = Array.IndexOf(args, "volume");
if (volArg >= 0)
{
    int.TryParse(volArg + 1 < args.Length ? args[volArg + 1] : "1", out int steps);
    return await AppVolume.Run(steps, mute: false, Log);
}
if (args.Contains("mute"))
    return await AppVolume.Run(0, mute: true, Log);

// Some media apps never answer the Windows media-session calls; the mod waits for this
// process, so it must always finish quickly with whatever it has.
var watchdog = new Timer(_ =>
{
    Log("watchdog fired");
    Console.Write("{\"Title\":null}");
    Console.Out.Flush();
    Environment.Exit(0);
}, null, 4000, Timeout.Infinite);

try
{
    Log("RequestAsync");
    var manager = await Util.WithTimeout(GlobalSystemMediaTransportControlsSessionManager.RequestAsync().AsTask(), 2500);
    if (manager == null) { Log("RequestAsync timed out"); Console.Write("{\"Title\":null}"); return 0; }

    Log("GetCurrentSession");
    var session = manager.GetCurrentSession();
    if (session == null)
    {
        // No "current" session (e.g. focus moved to the game): use a playing one, else any.
        Log("GetSessions");
        var sessions = manager.GetSessions();
        session = sessions.FirstOrDefault(s =>
                      s.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                  ?? sessions.FirstOrDefault();
    }
    if (session == null)
    {
        Log("no session");
        Console.Write("{\"Title\":null}");
        return 0;
    }
    Log("session: " + session.SourceAppUserModelId);

    Log("TryGetMediaPropertiesAsync");
    var props    = await Util.WithTimeout(session.TryGetMediaPropertiesAsync().AsTask(), 1500);
    Log("timeline/playback");
    var timeline = session.GetTimelineProperties();
    var playback = session.GetPlaybackInfo();
    string title  = Escape(props?.Title);
    string artist = Escape(props?.Artist);
    double elapsed = timeline.Position.TotalSeconds;
    double endTime = timeline.EndTime.TotalSeconds;
    string status  = playback.PlaybackStatus.ToString();
    Console.Write(
        "{\"Title\":\"" + title + "\"," +
        "\"Artist\":\"" + artist + "\"," +
        "\"ElapsedTime\":" + elapsed.ToString("F3", CultureInfo.InvariantCulture) + "," +
        "\"EndTime\":"    + endTime.ToString("F3", CultureInfo.InvariantCulture) + "," +
        "\"Status\":\"" + status + "\"}");
    Log("done");
    return 0;
}
catch (Exception e)
{
    Log("error: " + e.Message);
    Console.Write("{\"Title\":null}");
    return 0;
}
finally
{
    watchdog.Dispose();
}

static string Escape(string? s) =>
    (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", " ").Replace("\n", " ");

static class Util
{
    public static async Task<T?> WithTimeout<T>(Task<T> task, int ms) where T : class =>
        await Task.WhenAny(task, Task.Delay(ms)) == task ? await task : null;
}

// Play/pause, next and previous only reach the music app through the Windows media
// session service, which some apps leave hung. Each route below is tried until one lands.
static class MediaControl
{
    const int WM_APPCOMMAND = 0x0319;
    const int APPCOMMAND_MEDIA_NEXTTRACK     = 11;
    const int APPCOMMAND_MEDIA_PREVIOUSTRACK = 12;
    const int APPCOMMAND_MEDIA_PLAY_PAUSE    = 14;

    // Apps that act on WM_APPCOMMAND media commands themselves, most likely first.
    static readonly string[] MediaApps =
    {
        "Spotify", "zen", "firefox", "librewolf", "waterfox", "floorp",
        "chrome", "msedge", "brave", "opera", "vivaldi", "Music.UI", "AppleMusic",
        "iTunes", "vlc", "foobar2000", "MusicBee", "Deezer", "TIDAL", "YouTube Music Desktop App",
    };

    [DllImport("user32.dll")]
    static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

    public static async Task<int> Run(string command, Action<string> log)
    {
        // Exit code 0 tells the mod the command was delivered.
        var watchdog = new Timer(_ => Environment.Exit(SendKey(command, log) ? 0 : 1), null, 4000, Timeout.Infinite);
        try
        {
            if (await TrySession(command, log)) return 0;
            if (TryAppCommand(command, log))    return 0;
            return SendKey(command, log) ? 0 : 1;
        }
        finally { watchdog.Dispose(); }
    }

    static async Task<bool> TrySession(string command, Action<string> log)
    {
        try
        {
            var manager = await Util.WithTimeout(GlobalSystemMediaTransportControlsSessionManager.RequestAsync().AsTask(), 1500);
            if (manager == null) { log("session manager timed out"); return false; }

            var sessions = manager.GetSessions();
            var session = sessions.FirstOrDefault(s =>
                              s.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                          ?? manager.GetCurrentSession()
                          ?? sessions.FirstOrDefault();
            if (session == null) { log("no session"); return false; }
            log("session: " + session.SourceAppUserModelId);

            var op = command switch
            {
                "next" => session.TrySkipNextAsync(),
                "prev" => session.TrySkipPreviousAsync(),
                _      => session.TryTogglePlayPauseAsync(),
            };
            var call = op.AsTask();
            if (await Task.WhenAny(call, Task.Delay(1500)) != call) { log("session call timed out"); return false; }
            log("session call -> " + call.Result);
            return call.Result;
        }
        catch (Exception e)
        {
            log("session error: " + e.Message);
            return false;
        }
    }

    static bool TryAppCommand(string command, Action<string> log)
    {
        int cmd = command switch
        {
            "next" => APPCOMMAND_MEDIA_NEXTTRACK,
            "prev" => APPCOMMAND_MEDIA_PREVIOUSTRACK,
            _      => APPCOMMAND_MEDIA_PLAY_PAUSE,
        };
        foreach (string name in MediaApps)
        {
            Process[] procs;
            try { procs = Process.GetProcessesByName(name); } catch { continue; }
            foreach (var p in procs)
            {
                IntPtr hwnd;
                try { hwnd = p.MainWindowHandle; } catch { continue; }
                if (hwnd == IntPtr.Zero) continue;
                if (PostMessage(hwnd, WM_APPCOMMAND, hwnd, (IntPtr)(cmd << 16)))
                {
                    log("app command -> " + name);
                    return true;
                }
            }
        }
        log("no media app window");
        return false;
    }

    static bool SendKey(string command, Action<string> log)
    {
        // Media keys are extended keys; without the flag and scan code some listeners ignore them.
        (byte vk, byte scan) = command switch
        {
            "next" => ((byte)0xB0, (byte)0x19),
            "prev" => ((byte)0xB1, (byte)0x10),
            _      => ((byte)0xB3, (byte)0x22),
        };
        const uint EXTENDED = 0x1, KEYUP = 0x2;
        keybd_event(vk, scan, EXTENDED, UIntPtr.Zero);
        keybd_event(vk, scan, EXTENDED | KEYUP, UIntPtr.Zero);
        log("media key sent");
        return true;
    }
}
