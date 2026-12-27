using Microsoft.UI.Xaml;
using Windows.ApplicationModel.DataTransfer;

namespace Otium;

/// Your profile online as the window sees it. The engine and the service do the work.
public static class Public
{
    public static PublicData? Now { get; private set; }
    public static event Action? Told;
    static DispatcherTimer? timer; static bool asking;
    public static bool Shown => Now is { On: true, Down: false, Mode: not "off" };

    /// Asked again every two seconds only while something is going on.
    public static async Task Follow()
    {
        if (asking) return; asking = true;
        try
        {
            if (await Engine.Get("online", Wire.Default.PublicData) is not { Error: null } d) return;
            Now = d; if (timer is null) { timer = new() { Interval = TimeSpan.FromSeconds(2) }; timer.Tick += (_, _) => _ = Follow(); }
            if (d.Busy || d.Waiting != "") timer.Start(); else timer.Stop();
            Told?.Invoke();
        }
        finally { asking = false; }
    }
    public static async Task<bool> Do(Ask what)
    {
        var a = await Engine.Post("online", what, Wire.Default.Answer, true); var ok = a is { Error: null or "" };
        if (a is null) MainWindow.Now.Say("The app's engine did not answer. Try again."); else if (a.Error is { Length: > 0 } e) MainWindow.Now.Say(char.ToUpper(e[0]) + e[1..]);
        await Follow(); if (ok && a!.Url is { } u) Look.Browse(u); return ok;
    }
    public static void Copy()
    {
        if (Now is not { Link: { Length: > 0 } link }) return; var p = new DataPackage(); p.SetText(link); Clipboard.SetContent(p); MainWindow.Now.Say("The link is copied. Send it to whom you like.");
    }
    public static bool IsApart(string? id) => id is not null && Now?.Apart.Any(a => a.Key == id) == true;
    public static bool IsFirst(string? id) => id is not null && Now?.Front.Any(a => a.Key == id) == true;
    public static async Task First(string id, string title, bool on) { if (await Do(new Ask { Op = "front", Id = id, On = on })) MainWindow.Now.Say(on ? $"{title} is now first among your favourites" : $"{title} is back in its usual place"); }
    public static async Task Apart(string id, string title, bool off) { if (await Do(new Ask { Op = "apart", Id = id, On = off })) MainWindow.Now.Say(off ? $"{title} is not on your profile" : $"{title} can be on your profile again"); }
}
