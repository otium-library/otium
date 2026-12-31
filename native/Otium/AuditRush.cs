#if DEBUG
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Otium;

public sealed partial class Look
{
    /// How often Windows took a cover or a row out of one list for another. Each list has a pool of its own, so never.
    public static int Strayed; static readonly System.Runtime.CompilerServices.ConditionalWeakTable<UIElement, WeakReference> homes = [];
    static partial void Settle(UIElement e, ItemsRepeater on) { if (homes.TryGetValue(e, out var was) && !ReferenceEquals(was.Target, on)) Strayed++; homes.AddOrUpdate(e, new(on)); }
}

public sealed partial class Shelving
{
    public static readonly Lock Door = new(); public static bool Jam; public static int Waited, Twice; static int deep;
    static partial void In() { if (++deep > 1) Twice++; if (Jam) { Waited++; lock (Door) { } } }
    static partial void Out() => deep--;
}

/// Test builds only: a minute of somebody in a great hurry. What was done last stands in rush.txt, so a crash can be followed.
public sealed partial class MainWindow
{
    async Task Rush(int seed)
    {
        var r = new Random(seed); var file = Path.Combine(folder, $"rush{seed}.txt"); var until = 0L; File.WriteAllText(file, ""); void Say_(string s) => File.AppendAllText(file, $"{DateTime.Now:mm:ss.fff} {s}\n");
        var whole = 6; AppDomain.CurrentDomain.FirstChanceException += (_, e) => { try { Say_("   threw " + e.Exception.GetType().Name + " " + e.Exception.Message.ReplaceLineEndings(" ") + " | " + string.Join(" < ", (e.Exception.StackTrace ?? "").Split('\n').Take(4).Select(l => l.Trim()))); if (whole-- > 0) Say_(Environment.StackTrace); } catch (IOException) { } };
        var tabs = Tabs.Children.Cast<RadioButton>().Select(t => (string)t.Tag).ToList();
        // How long the window stands still when a section opens, the first time and once everything is known.
        var last = 0L; var worst = 0L; void Beat(object? _, object __) { var now = Environment.TickCount64; if (last > 0) worst = Math.Max(worst, now - last); last = now; }
        Microsoft.UI.Xaml.Media.CompositionTarget.Rendering += Beat; foreach (var turn in new[] { "first", "again" }) foreach (var t in tabs) { (last, worst) = (0, 0); Go(t); await Task.Delay(turn == "first" ? 1300 : 900); Say_($"{turn} {t}: {worst} ms"); } Microsoft.UI.Xaml.Media.CompositionTarget.Rendering -= Beat;
        until = Environment.TickCount64 + 1000 * int.Parse(Environment.GetEnvironmentVariable("EH_RUSH") ?? "40");
        // Somebody else always holds the lock for a moment, as when used covers are cleared away. A window that goes on with other work while it waits begins a layout inside a layout, and closes.
        if (Environment.GetEnvironmentVariable("EH_JAM") is not null) { Shelving.Jam = true; new Thread(() => { while (Environment.TickCount64 < until) { lock (Shelving.Door) Thread.Sleep(12); Thread.Sleep(3); } }) { IsBackground = true }.Start(); }
        Say_($"this thread: {Thread.CurrentThread.GetApartmentState()}");
        while (Environment.TickCount64 < until)
        {
            var tiles = Under<Button>(view!).Where(b => b.DataContext is Tile { IsTitle: true }).ToList(); var roll = Under<ScrollViewer>(view!).FirstOrDefault(s => s.ScrollableHeight > 20 && s.HorizontalScrollMode == ScrollMode.Disabled);
            switch (r.Next(12))
            {
                case 0 or 1 or 2: var to = tabs[r.Next(tabs.Count)]; Say_("go " + to); Go(to); break;
                case 3 or 4 or 5 when roll is not null: var y = r.NextDouble() * roll.ScrollableHeight; Say_($"scroll {y:0}"); roll.ChangeView(null, y, null, r.Next(2) == 0); break;
                case 6 when tiles.Count > 0: var t = (Tile)tiles[r.Next(tiles.Count)].DataContext; Say_("page " + t.Title); Page(t); break;
                case 7 or 8 when past.Count > 0: Say_("back"); Back(); break;
                case 9: Say_("changed"); Changed(); break;
                case 10 when tiles.Count > 0: var b = tiles[r.Next(tiles.Count)]; Say_("focus " + (b.DataContext as Tile)?.Title); b.Focus(FocusState.Keyboard); break;
                case 11: Say_("step"); Step((FocusNavigationDirection)r.Next(2, 6)); break;
            }
            if (r.Next(3) == 0) { GC.Collect(); Say_("swept"); }          // whatever only looks alive is gone now, not some day
            await Task.Delay(r.Next(5) switch { 0 => 10, 1 => 60, 2 => 200, 3 => 450, _ => 1100 });
        }
        if (Look.Strayed > 0) Note("broke", "strayed", $"{Look.Strayed} covers or rows went from one list to another; Otium closes when the other list is just going");
        if (Shelving.Twice > 0) Note("broke", "twice", $"{Shelving.Twice} layouts began inside another"); Say_($"waited {Shelving.Waited}, layouts inside another {Shelving.Twice}"); Say_("strayed " + Look.Strayed); Say_("done");
    }
}
#endif
