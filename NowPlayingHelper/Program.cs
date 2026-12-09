using System;
using System.Globalization;
using System.Linq;
using Windows.Media.Control;

try
{
    var manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
    var session = manager.GetCurrentSession();
    if (session == null)
    {
        // No "current" session (e.g. focus moved to the game): use a playing one, else any.
        var sessions = manager.GetSessions();
        session = sessions.FirstOrDefault(s =>
                      s.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                  ?? sessions.FirstOrDefault();
    }
    if (session == null)
    {
        Console.Write("{\"Title\":null}");
        return;
    }
    var props    = await session.TryGetMediaPropertiesAsync();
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
}
catch
{
    Console.Write("{\"Title\":null}");
}

static string Escape(string? s) =>
    (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", " ").Replace("\n", " ");
