#if DEBUG
using Microsoft.UI.Xaml.Input;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Foundation;
using Windows.Graphics.Imaging;

namespace Otium;

/// Test builds only. Set EH_AUDIT to a folder: the app walks through its own screens, puts every control into each of its states, takes a real picture
/// and writes down what cannot be read, what does not react to the mouse, what is cut off and what lies on top of something else.
public sealed partial class MainWindow
{
    sealed record Pic(byte[] Px, int W, int H, double Scale);
    readonly Dictionary<string, (int N, string Line)> faults = []; string folder = ""; int looked; readonly HashSet<string> kindsSeen = [];

    async Task Tour(string where)
    {
        folder = where; Directory.CreateDirectory(folder); var only = Environment.GetEnvironmentVariable("EH_AUDIT_ONLY")?.Split(','); var kinds = Environment.GetEnvironmentVariable("EH_AUDIT_KINDS")?.Split(',') ?? ["movie", "tv", "anime", "game", "manga", "book", "music"];
        if (Environment.GetEnvironmentVariable("EH_AUDIT_SIZE")?.Split('x') is [var w, var h]) { var k = GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96.0; AppWindow.Resize(new((int)(int.Parse(w) * k), (int)(int.Parse(h) * k))); }
        async Task Part(string name, Func<Task> go) { if (only is not null && !only.Contains(name)) return; try { await go(); } catch (Exception e) { Note("broke", name, name + ": " + e.GetType().Name + " " + e.Message + " " + e.StackTrace?.Split('\n').FirstOrDefault(l => l.Contains("MainWindow"))?.Trim()); } }
        async Task Clean() { foreach (var p in VisualTreeHelper.GetOpenPopupsForXamlRoot(Root.XamlRoot)) p.IsOpen = false; Shut(); while (past.Count > 0) Back(); await Task.Delay(500); }
        async Task Find(string q) { Push(() => new SearchView("")); await Task.Delay(700); ((SearchView)view!).Box.Text = q; await Task.Delay(12000); }
        await Task.Delay(4000);
        // A tour that finds nothing must prove that it can: one button is spoiled on purpose, and that has to be noticed.
        Say("Spoiled on purpose", () => Task.CompletedTask, "Cannot be read"); var ink = ToastButton.Foreground; ToastButton.Foreground = Toast.Background; await Task.Delay(900); await Look_("self"); ToastButton.Foreground = ink; Quiet(); await Task.Delay(400);
        var saw = faults.Any(f => f.Value.Line.Contains("Cannot be read")); faults.Clear(); if (!saw) Note("broke", "self", "the tour does not see a button whose text has the colour of its ground");
        await Part("caps", async () =>
        {
            var said = new StringBuilder(); foreach (var line in new[] { 0, 1.0, 1.1, 1.2, 1.3, 1.4, 1.5 }) foreach (var size in new[] { 20.0, 25, 100 })
            {
                var t = Look.Caps("H", size); if (line > 0) t.LineHeight = size * line; t.HorizontalAlignment = HorizontalAlignment.Center; var g = new Grid { Width = 200, Height = 200, VerticalAlignment = VerticalAlignment.Top, Children = { t } }; Root.Children.Add(g); await Task.Delay(250); var p = await Alone(g); Root.Children.Remove(g);
                int first = -1, last = 0; for (var y = 0; y < p.H; y++) for (var x = 0; x < p.W; x++) if (p.Px[(y * p.W + x) * 4 + 1] > 150) { if (first < 0) first = y; last = y + 1; }
                var off = ((first + last) / 2.0 - p.H / 2.0) / p.Scale; said.AppendLine($"line {line} size {size}: {off:+0.00;-0.00} ({off / size:+0.000;-0.000})"); if (line == 0 && Math.Abs(off) > 0.6) Note("off centre", "caps" + size, $"big letters of size {size} stand {off:0.0} from the middle");
            }
            await File.WriteAllTextAsync(Path.Combine(folder, "caps.txt"), said.ToString());
        });
        var parts = Environment.GetEnvironmentVariable("EH_AUDIT_PARTS")?.Split(',', StringSplitOptions.RemoveEmptyEntries) ?? [];
        if (only?.Contains("acts") == true) await Part("acts", () => Acts(parts)); if (only?.Contains("scroll") == true) await Part("scroll", () => Wheels(parts));       // these change the library or need a mouse, so only when asked for
        // The bell: the number, the sheet, and each way a message goes and comes back. Needs a library with messages and notifications switched on.
        if (only?.Contains("bell") == true) await Part("bell", async () =>
        {
            var said = new StringBuilder(); void Is(bool good, string what) { said.AppendLine((good ? "good  " : "WRONG ") + what); if (!good) Note("broke", "bell " + what, what); } object? At() => FocusManager.GetFocusedElement(Root.XamlRoot);
            async Task Hit(string word) { if (Up().FirstOrDefault(b => b.Content as string == word && b.Visibility == Visibility.Visible) is { } b) Press(b); else Is(false, "no button " + word); await Task.Delay(700); } List<Button> Up() => Front() is { } p ? Under<Button>(p.Child).ToList() : Under<Button>(view!).ToList();
            async Task<int> Kept() => (await Engine.Get("notices", Wire.Default.NoticeData))!.Items.Count; bool Shown() => BellCount.Visibility == Visibility.Visible; int N() => Shown() ? int.Parse(BellNumber.Text) : 0;
            Go("home"); await Task.Delay(1500); await Attention(); var (n, all) = (N(), await Kept()); Is(n > 2 && all > n, $"the bell shows {n} of {all}"); await Look_("the bell"); keyed = true;
            Bell(true); await Task.Delay(1200); Is(told?.Count == all && told.Unread == n, "the sheet has them all"); Is(N() == n, "opening it reads nothing"); Is(told!.On(At()), "the first message has the keyboard"); await Look_("the sheet");
            told.DropAt(At()); await Task.Delay(900); Is(N() == n - 1 && await Kept() == all - 1 && told.On(At()), $"one dismissed: {N()} left, and the next one has the keyboard"); await Look_("one dismissed"); await Hit("Undo"); Is(N() == n && told.Count == all && await Kept() == all, "it came back");
            await Hit("Read all"); Is(!Shown() && told.Unread == 0 && told.Count == all, "all read, none gone"); await Look_("all read"); await Hit("Clear all"); Is(told.Count == 0 && await Kept() == 0, "all cleared"); await Look_("all cleared"); await Hit("Undo"); Is(told.Count == all && await Kept() == all, "all came back");
            await Hit("See all"); await Task.Delay(1500); Is(view is NoticesView && ringing is null, "the page opens and the sheet closes"); await Look_("the page"); var page = ((NoticesView)view!).List; page.DropAt(Under<Button>(page.Body).First()); await Task.Delay(900); Is(page.Count == all - 1 && await Kept() == all - 1, "dismissed on the page"); await Look_("the page, one less"); await Hit("Undo"); Is(page.Count == all, "and back");
            Bell(true); await Task.Delay(1200); await Hit("Clear all"); Bell(false); await Task.Delay(900); Is(page.Count == 0, "cleared in the sheet, gone on the page under it"); await Look_("an empty page"); Bell(true); await Task.Delay(900); await Hit("Undo"); Bell(false); await Task.Delay(700); Is(page.Count == all, "and back on both");
            Prefs.Set(new Ask { Theme = "light" }); await Task.Delay(1500); Go("home"); await Task.Delay(1500); Left(120); Is(BellNumber.Text == "99+", "a large number"); await Task.Delay(400); await Look_("light, the bell"); Bell(true); await Task.Delay(1200); await Look_("light, the sheet"); Bell(false); Prefs.Set(new Ask { Theme = "dark" }); await Clean();
            await File.WriteAllTextAsync(Path.Combine(folder, "bell.txt"), said.ToString());
        });
        // Whatever opens over a page, in windows of three heights: one bar at most, and nothing past the edge.
        if (only?.Contains("fits") == true) await Part("fits", async () =>
        {
            var k = GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96.0; void Hide() { foreach (var p in VisualTreeHelper.GetOpenPopupsForXamlRoot(Root.XamlRoot)) foreach (var d in Under<ContentDialog>(p.Child).Prepend(p.Child as ContentDialog)) d?.Hide(); }
            foreach (var (w, h) in new[] { (900, 620), (1280, 720), (1500, 900) })
            {
                AppWindow.Resize(new((int)(w * k), (int)(h * k))); Go("home"); await Task.Delay(2000); var at = $" {w}x{h}";
                Bell(true); await Task.Delay(1200); await Bars("bell" + at); told!.DropAt(told.First); await Task.Delay(900); await Bars("bell, one less" + at); await told.Undo(); Bell(false); await Task.Delay(500);
                var tiers = (await Engine.Get("tiers", Wire.Default.TierLists))?.Lists ?? []; if (tiers.Count < 9) { for (var i = 0; i < 9; i++) await Tiers.New($"Made for the test {i} {h}"); tiers = (await Engine.Get("tiers", Wire.Default.TierLists))?.Lists ?? []; } foreach (var q in new[] { "kind=movie&src=find", "kind=tiers" }) { if (q == "kind=tiers") { if (tiers.Count == 0) { Note("broke", "fits", "no tier list to fill"); continue; } TierFill(tiers[0].Id, false); } else List(q); await Task.Delay(5000); foreach (var b in Under<Button>(view!).Where(b => AutomationProperties.GetName(b) is { } n && (n.StartsWith("Filter by") || n.Contains(", set to "))).ToList()) { var n = AutomationProperties.GetName(b) + at; Press(b); await Task.Delay(900); await Bars(q[5..9] + " " + n); Tiers.Shut(); await Task.Delay(350); } if (q.Contains("movie") && Under<Button>(view!).FirstOrDefault(b => b.DataContext is Tile { IsTitle: true }) is { DataContext: Tile t } b2) { Tiers.Choose(b2, t.Id, t.Key, t.Title, t.Kind); await Task.Delay(1200); await Bars("tier lists" + at); Tiers.Shut(); await Task.Delay(350); } await Clean(); }
                _ = Hints.Sheet(Root.XamlRoot); await Task.Delay(1200); await Bars("keys" + at); Hide(); await Task.Delay(600);
                News(new UpdateData { Now = "9.9.9", News = [.. Enumerable.Range(1, 12).Select(i => $"- **Number {i}.** This line is long enough to need a second one in a box of this width, and a little more.")] }); await Task.Delay(1200); await Bars("news" + at); Hide(); await Task.Delay(600);
                OnProfile(ProfileButton, new()); await Task.Delay(900); await Bars("you" + at); await Clean();
            }
            async Task Bars(string name)
            {
                var pops = VisualTreeHelper.GetOpenPopupsForXamlRoot(Root.XamlRoot).Where(p => p.Child is FrameworkElement { ActualWidth: > 20 }).ToList(); var log = Path.Combine(folder, "fits.txt");
                if (pops.Count == 0) { File.AppendAllText(log, $"NONE  {name}\n"); return; } var s = pops.SelectMany(p => Under<ScrollViewer>(p.Child).Append(p.Child as ScrollViewer)).Where(v => v is { ScrollableHeight: > 0.5, VerticalScrollBarVisibility: not ScrollBarVisibility.Hidden, ActualHeight: > 1 }).Distinct().ToList();
                var box = pops.SelectMany(p => Under<FlyoutPresenter>(p.Child).Append(p.Child as FlyoutPresenter)).FirstOrDefault(p => p is not null); var low = box is null ? 0 : box.TransformToVisual(null).TransformBounds(new(0, 0, box.ActualWidth, box.ActualHeight)).Bottom; var cut = box is null ? 0 : Under<Button>(box).Where(b => Up<ScrollViewer>(b) is { } u && !s.Contains(u)).Select(b => b.TransformToVisual(box).TransformBounds(new(0, 0, b.ActualWidth, b.ActualHeight)).Bottom - box.ActualHeight).DefaultIfEmpty(0).Max();
                var bad = s.Count > 1 || cut > 0 || low > Root.ActualHeight + 1; File.AppendAllText(log, $"{(bad ? "WRONG" : "good ")} {name}: {s.Count} scroll ({string.Join(", ", s.Select(v => $"{v!.Name} {v.ViewportHeight:0} of {v.ExtentHeight:0}"))}), sheet {box?.ActualHeight:0} to {low:0} of {Root.ActualHeight:0}\n"); if (bad) Note("broke", "fits " + name, name);
                await Save(await Alone((FrameworkElement)pops[0].Child), name);
            }
        });
        // Everything at once and too fast: sections, pages, lists and covers that are still arriving. EH_AUDIT_PARTS is the seed.
        if (only?.Contains("rush") == true) await Part("rush", () => Rush(parts is [var seed, ..] ? int.Parse(seed) : 1));
        // The short run after every push: every main screen opens and has words on it, in both themes, and the window closes by itself.
        if (only?.Contains("smoke") == true)
        {
            Pic? before = null;
            foreach (var theme in parts.Length > 0 ? parts : ["dark", "light"])
            {
                Prefs.Set(new Ask { Theme = theme }); await Task.Delay(1200); if (Prefs.Light != (theme == "light")) Note("broke", "theme", "the theme did not change to " + theme);
                foreach (var s in State.Kinds.Prepend("home").Append("fun").ToList()) await See(s, () => Go(s));
                await See("accounts", Accounts); await See("profile", Profile); await See("tier list", Ranks); await See("settings", () => Settings("look"));
                foreach (var p in new[] { "profile", "look", "order", "general", "tell", "accounts", "cloud", "public", "updates", "about", "look", "profile", "order", "general", "tell", "accounts", "cloud", "public", "updates", "about", "look" })       // every part a second time: one that is put together from what it used before closes the app
                    try { Settings(p); await Task.Delay(180); } catch (Exception e) { Note("broke", "settings " + p + theme, $"settings, {p}, {theme}: {e.Message}"); }
                await See("notifications", Notices); await See("search", () => Push(() => new SearchView("")));
                if ((await Engine.Get("list?kind=movie&src=mine", Wire.Default.ListData))?.Tiles.FirstOrDefault() is { } film) await See("a title", () => Page(film)); else Note("broke", "list", "the list of films is empty");
                async Task See(string name, Action go)
                {
                    try
                    {
                        go(); for (var i = 0; i < 20 && Told() < 3; i++) await Task.Delay(250); await Task.Delay(700); looked++; var p = await Shoot(); await Save(p, $"{name} {theme}");
                        if (Told() < 3) Note("broke", name + theme, $"{name}, {theme}: nothing to read on it"); if (Empty(p)) Note("broke", name + theme + "x", $"{name}, {theme}: nothing is drawn"); if (before is { } b && b.Px.AsSpan().SequenceEqual(p.Px)) Note("broke", name + theme + "=", $"{name}, {theme}: the same picture as the screen before it"); before = p; TopOf($"{name}, {theme}", p);
                    }
                    catch (Exception e) { Note("broke", name + theme, $"{name}, {theme}: {e.GetType().Name} {e.Message}"); }
                    await Clean();
                }
                int Told() => Under<TextBlock>(view).Count(t => t.ActualHeight > 0 && t.Text.Trim() != "");
            }
        }
        // Art.Measure reads the size of a picture out of its first bytes: compared here with what Windows says, for every picture in the cache.
        if (only?.Contains("sizes") == true)
        {
            int same = 0, unknown = 0; var kinds_ = new Dictionary<string, int>();
            foreach (var f in Directory.EnumerateFiles(Art.Folder, "*.img"))
            {
                BitmapDecoder d; try { using var s = File.OpenRead(f).AsRandomAccessStream(); d = await BitmapDecoder.CreateAsync(s); } catch (Exception) { continue; }
                var (pw, ph) = Art.Measure(f); var kind = d.DecoderInformation.FriendlyName; kinds_[kind] = kinds_.GetValueOrDefault(kind) + 1;
                if (pw == 0) unknown++; else if (pw == d.PixelWidth && ph == d.PixelHeight) same++; else Note("broke", f, $"{Path.GetFileName(f)} ({kind}): {pw} x {ph}, Windows says {d.PixelWidth} x {d.PixelHeight}");
            }
            await File.WriteAllTextAsync(Path.Combine(folder, "sizes.txt"), $"{same} the same, {unknown} unknown; {string.Join(", ", kinds_.Select(k => k.Key + " " + k.Value))}");
        }
        // Pictures for the Microsoft Store: waits until every cover is there, and shows each screen at its best. EH_AUDIT_PARTS picks some of them.
        if (only?.Contains("shop") == true)
        {
            bool Want(string p) => parts.Length == 0 || parts.Contains(p); void Theme(string t) => Prefs.Set(new Ask { Theme = t });
            async Task Take(string name, int wait) { await Task.Delay(wait * 1000); looked++; await Save(await Shoot(), "shop " + name); }
            void Push_(string label) { if (Under<ButtonBase>(view!).FirstOrDefault(b => b.Content as string == label && b.ActualHeight > 0) is { } b) Hit(b); else Note("broke", label, $"no button \"{label}\""); }
            async Task Page_(string q, string kind, int wait)
            {
                Tile? There() => Under<ItemsRepeater>(view!).SelectMany(r => r.ItemsSource as IEnumerable<Row> ?? []).SelectMany(r => r.Tiles).FirstOrDefault(t => t.Kind == kind && t.Title.StartsWith(q));
                await Find(q); for (var i = 0; i < 30 && There() is null; i++) await Task.Delay(1000); if (There() is { } t) { Page(t); await Task.Delay(wait * 1000); } else Note("broke", q, q + " is not found");
            }
            Theme("dark"); await Task.Delay(800);
            if (Want("home")) { Go("home"); await Take("home", 9); }
            if (Want("series")) { if ((await Engine.Get("list?kind=tv&src=mine", Wire.Default.ListData))?.Tiles.FirstOrDefault(t => t.Title == "Loki") is { } own) { Page(own); await Take("series", 14); await Clean(); }
                await Page_("Avatar: The Last Airbender", "tv", 20); if (Under<ButtonBase>(view!).FirstOrDefault(b => b.Content as string == "Ratings map") is { } map) { Hit(map); await Task.Delay(1500); map.StartBringIntoView(new() { AnimationDesired = false, VerticalAlignmentRatio = 0.35 }); await Take("ratings map", 4); } else Note("broke", "map", "no ratings map"); await Clean(); }
            if (Want("lounge")) { Go("fun"); await Task.Delay(9000); Push_("Shuffle"); await Take("lounge", 9); }
            if (Want("game")) { Go("game"); await Take("games", 14); await Page_("Grand Theft Auto VI", "game", 16); await Take("a game", 0); await Clean(); }
            if (Want("world")) { List("kind=movie&src=all&lang=ko&sort=known"); await Take("films from everywhere", 24); await Clean(); }
            if (Want("light")) { Theme("light"); await Task.Delay(1000); Go("anime"); await Take("light", 12); Settings("look"); await Take("appearance", 5); await Clean(); }
        }
        await Part("sections", async () => { foreach (var s in kinds.Prepend("home")) { Go(s); await Task.Delay(3500); await Walk(s, 2); } });
        await Part("bar", async () =>
        {
            // The sections must have as much room on their left as on their right, whatever the window's width, and nothing may touch.
            var was = AppWindow.Size; var k = Root.XamlRoot.RasterizationScale; var said = new StringBuilder();
            foreach (var width in new[] { 820, 900, 1000, 1100, 1200, 1300, 1400, 1530 })
            {
                AppWindow.Resize(new((int)(width * k), was.Height)); await Task.Delay(900); Rect At(FrameworkElement e) => e.TransformToVisual(Root).TransformBounds(new(0, 0, e.ActualWidth, e.ActualHeight));
                var sun = Brand.Visibility == Visibility.Visible; double end = sun ? At(Brand).Right - 8 : 44, left = At(Tabs).X - end, right = At(SearchButton).X - At(Tabs).Right; said.AppendLine($"{width}: left {left:0.0} right {right:0.0} name {word.Visibility} search {SearchButton.Width}");
                if (right < 10 || left < 10 || sun && Math.Abs(left - right) > 3) Note("uneven", "bar" + width, $"at {width} the sections have {left:0} on the left and {right:0} on the right");
                await Look_("bar " + width);
            }
            await File.WriteAllTextAsync(Path.Combine(folder, "bar.txt"), said.ToString()); AppWindow.Resize(was); await Task.Delay(600);
            Go("home"); await Task.Delay(2500);
            Say("Version 9.9.9 is ready. It goes in when you close the app", () => Task.CompletedTask, "Restart now"); await Task.Delay(900); await Look_("toast with a button");
            Say("Brooklyn Nine-Nine is on your plan", () => Task.CompletedTask); await Task.Delay(900); await Look_("toast with undo"); Quiet(); await Task.Delay(500);
        });
        foreach (var src in new[] { "mine", "find" }) await Part("pages " + src, async () =>
        {
            foreach (var k in kinds)
                {
                    if ((await Engine.Get($"list?kind={k}&src={src}", Wire.Default.ListData))?.Tiles.FirstOrDefault(t => (t.Id ?? t.Key) is not null) is not { } t) continue;
                    Page(t); await Task.Delay(9000); await Walk($"page {k} {src}", 7); await Clean();
                }
        });
        await Part("lounge", async () =>
        {
            var was = AppWindow.Size; var k = Root.XamlRoot.RasterizationScale; List<Choice> some = [new() { Value = "movie", Label = "Movies" }, new() { Value = "tv", Label = "TV" }, new() { Value = "anime", Label = "Anime" }, new() { Value = "game", Label = "Games" }];
            foreach (var (w, h) in new[] { (880, 620), (1100, 720) })
            {
                AppWindow.Resize(new((int)(w * k), (int)(h * k))); await Task.Delay(700); Go("fun"); await Task.Delay(4000); await Walk($"lounge {w}", 2);
                foreach (var song in new[] { false, true }) { Push(() => new QuizView(song, some)); for (var i = 0; i < 30 && !((QuizView)view!).Peek.Open; i++) await Task.Delay(1000); await Look_($"{(song ? "song" : "guess")} {w}"); ((IScreen)view!).Key(Windows.System.VirtualKey.Number1); await Task.Delay(1500); await Look_($"{(song ? "song" : "guess")} {w}, answered"); await Clean(); }
                Push(() => new DuelView(some)); await Task.Delay(4000); await Look_($"this or that {w}"); await Clean();
            }
            AppWindow.Resize(was); await Task.Delay(600);
        });
        await Part("elsewhere", async () =>             // games Steam does not sell
        {
            foreach (var q in new[] { "Grand Theft Auto VI", "Bloodborne" })
            {
                await Find(q); if (Under<ItemsRepeater>(view!).SelectMany(r => r.ItemsSource as IEnumerable<Row> ?? []).SelectMany(r => r.Tiles).FirstOrDefault(t => t.Kind == "game" && t.Title.StartsWith(q)) is not { } t) { Note("broke", q, q + " is not found"); continue; }
                Page(t); await Task.Delay(16000); await Walk("page " + q, 9); await Clean();
            }
        });
        await Part("people", async () =>
        {
            await Find("christopher nolan"); await Walk("search person", 1);
            if (Under<ItemsRepeater>(view!).SelectMany(r => r.ItemsSource as IEnumerable<Row> ?? []).SelectMany(r => r.Tiles).FirstOrDefault(t => t.Key?.StartsWith("person") == true) is { } who) { Page(who); await Task.Delay(8000); await Walk("page person", 3); }
            await Clean();
        });
        // Your year, every page of its story, and the picture of the last one.
        await Part("year", async () =>
        {
            Year(int.TryParse(Environment.GetEnvironmentVariable("EH_AUDIT_YEAR"), out var y) ? y : null); await Task.Delay(3500); await Walk("your year", 4); if (Under<Button>(view!).FirstOrDefault(b => b.Content is string s && s.StartsWith("Play") && b.Visibility == Visibility.Visible) is not { } go) { Note("broke", "year", "there is no story to play"); return; }
            Press(go); await Task.Delay(1500); if (over is not Story told) { Note("broke", "year", "the story did not open"); return; }
            told.Rest(true);
            for (var i = 0; i < told.Pages; i++) { await Task.Delay(2600); await Look_($"story {i + 1}"); if (i == told.Pages - 1 && await told.Shot() is { } all) await File.WriteAllBytesAsync(Path.Combine(folder, "year card.png"), all); told.Key(Windows.System.VirtualKey.Right); }
            await Clean();
        });
        // The story as it moves: a row of pictures of every change of page, once forwards and once back, and how long each page stands when it goes on by itself.
        if (only?.Contains("film") == true) await Part("film", async () =>
        {
            Year(int.TryParse(Environment.GetEnvironmentVariable("EH_AUDIT_YEAR"), out var y) ? y : null); await Task.Delay(3500); if (Under<Button>(view!).FirstOrDefault(b => b.Content is string s && s.StartsWith("Play") && b.Visibility == Visibility.Visible) is not { } go) { Note("broke", "film", "there is no story to play"); return; }
            var said = new System.Text.StringBuilder(); Press(go); await Task.Delay(100); if (over is not Story told) { Note("broke", "film", "the story did not open"); return; } told.Rest(); await Row("0");
            for (var i = 1; i < told.Pages; i++) { await Task.Delay(1600); told.Key(Windows.System.VirtualKey.Right); await Row(i.ToString()); }
            await Task.Delay(1500); told.Key(Windows.System.VirtualKey.Left); await Row("back"); for (var i = 0; i < 6; i++) { told.Key(Windows.System.VirtualKey.Left); await Task.Delay(90); } await Row("in a hurry");
            told.Key(Windows.System.VirtualKey.Home); await Task.Delay(1500); told.Rest(); var from = Environment.TickCount64; var at = told.At; while (told.At < Math.Min(4, told.Pages - 1) && Environment.TickCount64 - from < 45000) { await Task.Delay(30); if (told.At != at) { said.AppendLine($"page {at + 1} stood {Environment.TickCount64 - from} ms"); from = Environment.TickCount64; at = told.At; } }
            told.Rest(); from = Environment.TickCount64; at = told.At; await Task.Delay(9800); said.AppendLine(told.At == at ? "paused: stays" : "paused: WENT ON"); told.Key(Windows.System.VirtualKey.End); told.Rest(); await Task.Delay(1500); said.AppendLine(told.At == told.Pages - 1 ? "last page: stays" : "last page: WENT ON"); said.AppendLine("keys stand on: " + ((FocusManager.GetFocusedElement(Root.XamlRoot) as Button)?.Content ?? "nothing")); await File.WriteAllTextAsync(Path.Combine(folder, "film.txt"), said.ToString()); Shut();
            async Task Row(string name) { var began = Environment.TickCount64; var all = new List<(long, Pic)>(); while (Environment.TickCount64 - began < 2300) { all.Add((Environment.TickCount64 - began, await Shoot())); await Task.Delay(60); } foreach (var (when, p) in all) await Save(p, $"film {name} {when:0000}"); }
        });
        await Part("search", async () => { Push(() => new SearchView("")); await Task.Delay(1500); await Walk("search empty", 1); await Clean(); await Find("dark"); await Walk("search", 2); await Clean(); await Find("qqzzxxyy"); await Walk("search nothing", 1); await Clean(); });
        await Part("lists", async () =>
        {
            foreach (var q in new[] { "kind=game&src=mine", "kind=movie&src=all" })
            {
                List(q); await Task.Delay(5000); await Walk("list " + q, 1);
                if (Under<ComboBox>(view!).FirstOrDefault() is { } c) { c.IsDropDownOpen = true; await Task.Delay(700); await Look_("drop-down"); c.IsDropDownOpen = false; await Task.Delay(300); }
                await Clean();
            }
        });
        await Part("you", async () =>
        {
            Push(() => new ProfileView()); await Task.Delay(4000); await Walk("profile", 6); await Clean(); Ranks(); await Task.Delay(2500); await Walk("tier list", 4);
            if (Under<Button>(view!).FirstOrDefault(b => b.Flyout is not null) is { } g) { g.StartBringIntoView(); await Task.Delay(700); g.Flyout.ShowAt(g); await Task.Delay(700); await Look_("goal box"); g.Flyout.Hide(); }
            await Clean(); foreach (var p in new[] { "profile", "look", "order", "general", "tell", "cloud", "public", "updates", "about" }) { Settings(p); await Task.Delay(3000); await Walk("settings " + p, 4); await Clean(); } Notices(); await Task.Delay(3000); await Walk("notifications", 6); await Clean();
            foreach (var again in new[] { "", " again" }) { OnProfile(ProfileButton, new()); await Task.Delay(900); await Look_("your menu" + again); if (VisualTreeHelper.GetOpenPopupsForXamlRoot(Root.XamlRoot).SelectMany(p => Under<FlyoutPresenter>(p.Child).Append(p.Child as FlyoutPresenter)).FirstOrDefault(p => p is not null) is { Background: null or SolidColorBrush { Color.A: < 255 } }) Note("see-through", "menu" + again, "the menu under your picture has no ground" + again); await Clean(); }
            foreach (var round in new[] { true, false }) { Push(() => new PickView(round)); await Task.Delay(3500); await Walk("pick " + (round ? "a face" : "a banner"), 1); if (Under<ItemsRepeater>(view!).SelectMany(r => r.ItemsSource as IEnumerable<Tile> ?? []).FirstOrDefault() is { } t && Under<Button>(view!).FirstOrDefault(b => b.DataContext == t) is { } on) { Press(on); for (var i = 0; i < 40 && Under<TextBlock>(view!).Any(x => x.Text == "Getting its pictures"); i++) await Task.Delay(1000); await Task.Delay(2500); await Walk("pick from a title", 1); } await Clean(); }
            Go("movie"); await Task.Delay(4000); await Save(await Shoot(), "to cut"); var file = Directory.GetFiles(folder, "*to cut*").First(); foreach (var round in new[] { true, false }) { await Crop.Open(file, round); await Task.Delay(1800); await Look_("cut " + (round ? "a face" : "a banner")); Shut(); await Task.Delay(400); }
            await Clean();
        });
        await Part("rating", async () =>
        {
            foreach (var k in new[] { "movie", "anime", "game" })
            {
                if ((await Engine.Get($"list?kind={k}&src=mine&sort=rating", Wire.Default.ListData))?.Tiles.FirstOrDefault() is not { } t) continue; Page(t); if (await Until(() => Under<RatingView>(view!).Any(), 6000) < 0) { Note("broke", "rating" + k, "no rating on the page of " + t.Title); await Clean(); continue; } await Task.Delay(2500);
                foreach (var way in new[] { "5", "10" }) { if (RatingView.Stars != (way == "5") && Under<Button>(view!).FirstOrDefault(b => b.Content is "Use stars" or "Use 1 to 10") is { } turn) Hit(turn); Under<RatingView>(view!).First().StartBringIntoView(new() { VerticalAlignmentRatio = 0.5, AnimationDesired = false }); await Task.Delay(900); await Look_($"rating {k} out of {way}"); }
                await Clean();
            }
        });
        // A controller, played by hand: what each button does, and whether every single thing on every screen can be reached with it.
        if (only?.Contains("pad") == true) await Part("pad", async () =>
        {
            Pads.Pretend(Pads.Make.Xbox); var said = new StringBuilder(); bool Want(string p) => parts.Length == 0 || parts.Contains(p); FrameworkElement? At() => FocusManager.GetFocusedElement(Root.XamlRoot) as FrameworkElement;
            async Task Snap(string n) { looked++; await Save(await Shoot(), n); }
            async Task Push_(int bit, int wait = 260) { Feel(new(0, 0)); Feel(new(bit, 0)); Feel(new(0, 0)); await Task.Delay(wait); }
            string Me() => At() is Control f ? Who(f) + (f.FocusState == FocusState.Keyboard ? "" : " (no ring)") : "nothing"; void Is(bool good, string what) { try { File.AppendAllText(Path.Combine(folder, "steps.txt"), what + "   " + Me() + "\n"); } catch (IOException) { } said.AppendLine((good ? "good  " : "WRONG ") + what + "   at: " + Me()); if (!good) Note("broke", what, "controller: " + what); }
            async Task Reach_(string name)
            {
                // from everything that was reached, one step in each of the four directions, until nothing new turns up
                await Task.Delay(300); var stage = Front()?.Child ?? over ?? (UIElement)view!; First(stage); await Task.Delay(100); var been = new HashSet<Control>(); var lost = 0; var next = new Queue<Control>(); if (At() is Control c0) next.Enqueue(c0);
                var began = Environment.TickCount64;
                while (next.Count > 0 && been.Count < 160 && Environment.TickCount64 - began < 17000)
                {
                    var c = next.Dequeue(); if (!been.Add(c)) continue;
                    if (!c.IsLoaded) lost++; if (c.IsLoaded && c.TransformToVisual(Root).TransformPoint(default).Y is var y0 && (y0 < 60 || y0 > Root.ActualHeight - 90) && c.Focus(FocusState.Keyboard) && Roller(stage) is { } sv) { sv.ChangeView(null, Math.Clamp(sv.VerticalOffset + y0 - Root.ActualHeight / 2, 0, sv.ScrollableHeight), null, true); await Task.Delay(45); } foreach (var go in new[] { FocusNavigationDirection.Right, FocusNavigationDirection.Down, FocusNavigationDirection.Left, FocusNavigationDirection.Up }) { if (!c.IsLoaded || !c.Focus(FocusState.Keyboard)) break; UpdateNow(); Step(go); if (At() is Control n && n != c && !been.Contains(n)) next.Enqueue(n); }
                    if (been.Count % 8 == 0) await Task.Delay(1);
                }
                var miss = Under_(stage).Where(c => c.IsLoaded && c.TransformToVisual(Root).TransformPoint(default).X > -5000 && c.ActualWidth > 3 && c.ActualHeight > 3 && !been.Contains(c) && c.DataContext is not Tile && c.Opacity > 0).ToList(); said.AppendLine($"{name}: {been.Count} reached{(next.Count > 0 ? ", not finished" : "")}, {lost} were taken away, {miss.Count} not: {string.Join("; ", miss.Take(8).Select(m => { var r = m.TransformToVisual(Root).TransformBounds(new(0, 0, m.ActualWidth, m.ActualHeight)); return $"{Who(m)} [{r.X:0},{r.Y:0} {r.Width:0}x{r.Height:0}]"; }))}");
                if (miss.Count > 0) await Snap("missing " + name); if (next.Count == 0) foreach (var m in miss) Note("broke", name + Who(m), $"controller: {name}: {Who(m)} cannot be reached");
            }
            void UpdateNow() => Root.UpdateLayout();
            if (Want("play"))
            {
                // the ways other controllers count, with numbers as they really come: PlayStation at rest, a cross, the stick to the left, the hat down, and the triggers in both orders
                double[] rest = [0.502, 0.498, 0.5, 0.503, 0, 0], other = [0.502, 0.498, 0.5, 0, 0, 0.503]; int[] sony = [.. Enumerable.Range(0, 14).Select(i => Pads.Bit(0x054C, i))]; bool[] One(int n) => [.. Enumerable.Range(0, 14).Select(i => i == n)];
                Is(Pads.Second(rest) == 3 && Pads.Second(other) == 5 && Pads.Second([0, 0, 0, 0, 0, 0]) == -1 && Pads.Second([0.5, 0.5]) == 2, "the right stick is found in either order");
                Is(Pads.Raw(One(1), sony, 0, rest, 3) == (Hand.A, 0) && Pads.Raw(One(2), sony, 0, rest, 3).Down == Hand.B && Pads.Raw(One(0), sony, 0, rest, 3).Down == Hand.X && Pads.Raw(One(3), sony, 0, rest, 3).Down == Hand.Y && Pads.Raw(One(9), sony, 0, rest, 3).Down == Hand.Menu, "cross says yes, circle goes back, square, triangle and Options");
                Is(Pads.Raw(One(20), sony, 5, rest, 3).Down == Hand.Low && Pads.Raw(One(20), sony, 0, [0.02, 0.5, 0.5, 0.5, 0, 0], 3).Down == Hand.Left && Pads.Raw(One(20), sony, 0, [0.5, 0.01, 0.5, 0.5, 0, 0], 3).Down == Hand.Up, "the hat and the left stick are the arrows"); Is(Pads.Raw(One(20), sony, 0, [0.5, 0.5, 0.5, 1, 0, 0], 3).Roll < -0.99 && Pads.Raw(One(20), sony, 0, rest, 3).Roll == 0, "the right stick goes down, and rests");
                Is(Pads.Bit(0x057E, 1) == Hand.A && Pads.Bit(0x057E, 0) == Hand.B && Pads.Bit(1, 0) == Hand.A && Pads.Bit(0x054C, 40) == 0, "Switch and the others");
                Go("home"); await Task.Delay(3500); await Push_(Hand.Low); Is(At() is not null && Inside(At()!, Host) && At() is Control { FocusState: FocusState.Keyboard }, "down from the sections reaches the page"); await Snap("home hints");
                for (var i = 0; i < 12 && At() is not { DataContext: Tile { IsTitle: true } }; i++) await Push_(Hand.Low); Is(At() is { DataContext: Tile }, "down again reaches a cover"); await Push_(Hand.Right); await Task.Delay(500); await Snap("a cover");
                await Push_(Hand.X, 700); Is(Front() is not null && At() is MenuFlyoutItem, "X opens what can be done with it"); await Snap("its menu"); for (var i = 0; i < 9 && At() is not MenuFlyoutSubItem; i++) await Push_(Hand.Low); Is(At() is MenuFlyoutSubItem, "the menu is walked"); await Push_(Hand.A, 700); Is(Front() is not null && At() is MenuFlyoutItem { Text: var ten } && ten.Contains("10") || At() is MenuFlyoutItem, "a list in the menu opens"); await Snap("rate it"); await Push_(Hand.B, 700); Is(Front() is null, "B closes it");
                await Push_(Hand.A, 3500); Is(view is TitleView && At() is Button { FocusState: FocusState.Keyboard }, "A opens the title, and its first button has the ring"); await Snap("a title"); Feel(new(0, -1)); for (var i = 0; i < 40; i++) { await Task.Delay(16); Feel(new(0, -1)); } Is(((IScreen)view!).Down > 200, $"the right stick scrolls ({((IScreen)view!).Down:0})"); var far = ((IScreen)view!).Down; await Push_(Hand.Low, 600); Is(Math.Abs(((IScreen)view!).Down - far) < 500 && Inside(At(), Host), $"then you go on where you look ({((IScreen)view!).Down:0})"); await Snap("a title lower");
                await Push_(Hand.B, 900); Is(view is SectionView && At() is { DataContext: Tile }, "B goes back to the same cover"); await Push_(Hand.Y, 900); Is(view is SearchView && Letters.Open, "Y opens the search with letters"); await Snap("letters");
                foreach (var b in new[] { Hand.Right, Hand.A, Hand.Low, Hand.A, Hand.X, Hand.A }) await Push_(b, 60); Is(view is SearchView { Field: var fi } && Within<TextBox>(fi)!.Text == "ws", $"letters are written ({Within<TextBox>((view as SearchView)!.Field)!.Text})"); await Push_(Hand.LT, 80); await Push_(Hand.A, 80); await Snap("letters 2"); await Push_(Hand.RT, 1200); Is(!Letters.Open, "done closes them"); await Snap("after the search"); await Push_(Hand.B, 700);
                await Push_(Hand.RB, 1500); Is(mode == "movie", "the shoulder goes to the next section"); await Push_(Hand.LB, 1500); await Push_(Hand.Menu, 700); Is(Front() is not null && At() is Button, "the menu button opens yours"); await Task.Delay(900); await Snap("yours"); await Push_(Hand.Low); await Push_(Hand.Low); await Push_(Hand.B, 500); Is(Front() is null, "B closes yours");
                News(new UpdateData { Now = "9.9.9", News = [.. Enumerable.Range(1, 14).Select(n => $"- **Thing {n}.** Something is better now, and this line is long enough to need a second one in a box of this width.")] }); await Task.Delay(1200); await Push_(Hand.Low); await Snap("a box"); await Push_(Hand.B, 600); Is(Front() is null, "B closes a box");
                foreach (var m in new[] { Pads.Make.Play, Pads.Make.Switch, Pads.Make.Xbox }) { Pads.Pretend(m); await Push_(Hand.Low); await Snap("signs " + m); _ = Hints.Sheet(Root.XamlRoot); await Task.Delay(900); await Snap("keys " + m); Fold(Front()!, At()); await Task.Delay(400); }
                List("kind=movie&src=mine"); await Task.Delay(3000); for (var i = 0; i < 6 && At() is not ComboBox; i++) await Push_(i < 3 ? Hand.Up : Hand.Right); Is(At() is ComboBox, "a list of choices is reached"); if (At() is ComboBox) { var was = ((ComboBox)At()!).SelectedIndex; await Push_(Hand.A, 700); await Snap("choices"); await Push_(Hand.Low); await Push_(Hand.A, 700); Is(At() is ComboBox { IsDropDownOpen: false } c && c.SelectedIndex != was, "another choice is taken"); } await Clean();
                Moused_(); Is(!handed && Signs.Visibility == Visibility.Collapsed, "the mouse takes the signs away"); void Moused_() => Unhand();
            }
            if (Want("reach"))
            {
                foreach (var s in new[] { "home", "game", "fun" }) { Go(s); await Task.Delay(3000); await Reach_(s); }
                foreach (var (n, go) in new (string, Action)[] { ("sites", Sites), ("profile", Profile), ("tier lists", Ranks), ("notifications", Notices), ("walk", Walk), ("list", () => List("kind=game&src=mine")), ("search", () => Push(() => new SearchView(""))) }) { go(); await Task.Delay(2600); await Reach_(n); await Clean(); }
            }
            // A long page the way a person goes through it: down, and at every stop to both ends of the line.
            async Task Sweep(string name)
            {
                var been = new HashSet<object>(); object Mark_() => At() is { DataContext: Tile t } ? t : At() ?? (object)"nothing"; First(view); object last = ""; var stops = 0;
                for (; stops < 40; stops++)
                {
                    been.Add(Mark_()); foreach (var bit in new[] { Hand.Right, Hand.Left }) { var n = 0; for (object was = ""; n < 24 && !ReferenceEquals(was, Mark_()); n++) { was = Mark_(); await Push_(bit, 24); been.Add(Mark_()); } if (bit == Hand.Left) break; for (var i = 1; i < n; i++) await Push_(Hand.Left, 24); }
                    var at = Mark_(); if (ReferenceEquals(at, last)) break; last = at; await Push_(Hand.Low, 330);
                }
                var miss = Under_(view!).Where(c => c.IsLoaded && c.ActualWidth > 3 && c.DataContext is not Tile && c.Opacity > 0 && !been.Contains(c) && c.TransformToVisual(Root).TransformPoint(default).X > -5000).ToList(); said.AppendLine($"{name}: {been.Count} reached in {stops} steps down, {miss.Count} not: {string.Join("; ", miss.Take(12).Select(Who))}"); foreach (var m in miss) Note("broke", name + Who(m), $"controller: {name}: {Who(m)} cannot be reached");
            }
            // Pages nobody has opened yet: when each part is there, and whether anything on them moves under your eyes.
            if (Want("fresh"))
            {
                foreach (var k in new[] { "tv", "anime", "manga", "game" })
                {
                    var some = (await Engine.Get($"list?kind={k}&src=all&page=3", Wire.Default.ListData))?.Tiles.Where(t => t.Id is null && t.Key is not null && !File.Exists(Path.Combine(Environment.GetEnvironmentVariable("EH_HOME")!, "data", "cache", "title", t.Key + ".json"))).ToList() ?? []; if (some.Count == 0) { said.AppendLine(k + ": all were opened before"); continue; }
                    var t0 = some[Random.Shared.Next(some.Count)]; var began = Environment.TickCount64; Page(t0); var line = ""; var was = ""; var top = -1.0; var jumps = 0;
                    while (Environment.TickCount64 - began < 7000)
                    {
                        await Task.Delay(50); if (view is not TitleView tv) continue; var texts = Under<TextBlock>(tv).Where(b => b.ActualHeight > 0 && b.Text.Length > 0).ToList(); var rows = Under<ItemsRepeater>(tv).Count(r => r.ActualHeight > 60); var now = $"{texts.Sum(b => b.Text.Length)}/{rows}";
                        if (texts.FirstOrDefault(b => b.Text.Length > 90) is { } about) { var y = about.TransformToVisual(Root).TransformPoint(default).Y; if (top >= 0 && Math.Abs(y - top) > 2 && tv.Down < 1) jumps++; top = y; }
                        if (now != was) { was = now; line += $" {(Environment.TickCount64 - began) / 1000.0:0.0}s {now}"; if (line.Length < 200) await Snap($"{k} {(Environment.TickCount64 - began) / 100}"); }
                    }
                    said.AppendLine($"{k} {t0.Key}: text/rows{line}; the text moved {jumps} times, page {((IScreen)view!).Down:0}"); await Clean();
                }
            }
            if (Want("pages"))
            {
                foreach (var k in new[] { "tv", "game" }) if ((await Engine.Get($"list?kind={k}&src=mine", Wire.Default.ListData))?.Tiles.FirstOrDefault() is { } t) { Page(t); await Task.Delay(9000); await Sweep("page " + k); await Clean(); }
            }
            if (Want("walkdown") && (await Engine.Get("list?kind=game&src=mine", Wire.Default.ListData))?.Tiles.FirstOrDefault() is { } wt)
            {
                Page(wt); await Task.Delay(7000); foreach (var bit in new[] { Hand.Low, Hand.Up }) for (var i = 0; i < 16; i++) { await Push_(bit, 380); var f = At(); var y = f?.TransformToVisual(Root).TransformPoint(default) ?? default; said.AppendLine($"{(bit == Hand.Low ? "down" : "up")} {Me()} at {y.X:0},{y.Y:0}, page {((IScreen)view!).Down:0}"); if (i == 7) await Snap("walk " + bit); } await Clean();
            }
            if (Want("reach2"))
            {
                foreach (var p in new[] { "profile", "look", "order", "general", "tell", "cloud", "public", "updates", "about" }) { Settings(p); await Task.Delay(1500); await Reach_("settings " + p); await Clean(); }
                Sites(); await Task.Delay(2500); foreach (var r in Under<AccountsView>(view!).SelectMany(v => v.Cards).Take(9).ToList()) { r.Expand(); await Task.Delay(500); if (Front() is not null) await Reach_("sheet " + r.Key); r.Shut(); await Task.Delay(250); } await Clean();
                var all = Enumerable.Range(1, 3).Select(n => new Tile { Title = "Picture " + n, Poster = "https://image.tmdb.org/t/p/w500/x.jpg", Url = "https://image.tmdb.org/t/p/w500/x.jpg" }).ToList(); Viewer.Open(all, all[1], "Pictures", new Tile { Title = "x", Key = "tmdb-movie-1", Kind = "movie" }); await Task.Delay(900); await Snap("viewer"); await Reach_("viewer"); Shut();
            }
            await File.WriteAllTextAsync(Path.Combine(folder, "pad.txt"), said.ToString());
        });
        await Part("sites", async () => { Sites(); await Task.Delay(4000); await Walk("sites", 4); foreach (var r in Under<AccountsView>(view!).SelectMany(v => v.Cards).ToList()) { r.StartBringIntoView(new() { VerticalAlignmentRatio = 0.2, AnimationDesired = false }); r.Expand(); await Task.Delay(700); await Look_("account " + r.Key); r.Shut(); await Task.Delay(300); } foreach (var kind in new[] { "films", "watch" }) await Engine.Post("outbox", new Ask { Op = "file", Kind = kind }); await ((IScreen)view!).Fresh(); await Task.Delay(1000); await Walk("sites with files", 3); await Clean(); Walk(); await Task.Delay(2500); await Walk("titles for IMDb", 3); await Clean(); });
        await Part("boxes", async () =>
        {
            Go("home"); await Task.Delay(2500);
            void Hide() { foreach (var p in VisualTreeHelper.GetOpenPopupsForXamlRoot(Root.XamlRoot)) foreach (var d in Under<ContentDialog>(p.Child).Prepend(p.Child as ContentDialog)) d?.Hide(); }
            News(new UpdateData { Now = "9.9.9", News = ["- Something is better now, and this line is long enough to need a second one in a box of this width.", "- Another thing.", "- Fixed: this."] }); await Task.Delay(1200); await Look_("dialog news old"); Hide(); await Task.Delay(700); if (await Updates.Read() is { } fresh) { News(fresh); await Task.Delay(1200); await Look_("dialog news"); } Hide(); await Task.Delay(700);
            _ = Sure("Take it out of your library?", "It stays on your other sites. You can add it again at any time.", "Take it out"); await Task.Delay(1200); await Look_("dialog question"); Hide(); await Task.Delay(700);
            if (State.Online) await Public.Follow(); foreach (var own in new[] { false, true }) { var m = Look.Menu(new Tile { Title = "Something", Kind = "movie", Key = "tmdb-movie-1", Mine = own, Id = own ? "tmdb-1" : null }); m.ShowAt(Root, new Point(300, 200)); await Task.Delay(700); await Look_(own ? "menu of yours" : "menu"); m.Hide(); await Task.Delay(400); }
            var tip = new ToolTip { Content = "You and your settings" }; ToolTipService.SetToolTip(Drag, tip); tip.IsOpen = true; await Task.Delay(600); await Look_("tooltip"); tip.IsOpen = false; ToolTipService.SetToolTip(Drag, null);
        });
        await Part("viewer", async () =>
        {
            var all = Enumerable.Range(1, 3).Select(n => new Tile { Title = "Picture " + n, Poster = "https://image.tmdb.org/t/p/w500/x.jpg", Url = "https://image.tmdb.org/t/p/w500/x.jpg" }).ToList();
            Viewer.Open(all, all[1], "Pictures"); await Task.Delay(1500); await Look_("viewer"); Shut(); await Task.Delay(400);
        });
        await Part("welcome", async () =>
        {
            await Clean(); Bar.Visibility = Visibility.Collapsed; Host.Children.Clear(); Put(new WelcomeView(), () => new WelcomeView()); await Task.Delay(6000); await Look_("welcome 1");
            foreach (var n in new[] { "welcome 2", "welcome 3" }) { if (Under<Button>(view!).FirstOrDefault(b => b.Content is string s && s is "Begin" or "Continue" or "Next" or "Start" || Equals(b.Style, Look.Of("Act"))) is { } go) Press(go); await Task.Delay(6000); await Walk(n, 2); }
            Bar.Visibility = Visibility.Visible;
        });
        var text = new StringBuilder().AppendLine($"{looked} pictures, {kindsSeen.Count} kinds of control: {string.Join(", ", kindsSeen.Order())}");
        foreach (var g in faults.OrderBy(f => f.Key)) text.AppendLine($"{g.Value.N,4}x {g.Value.Line}");
        await File.WriteAllTextAsync(Path.Combine(folder, "report.txt"), text.ToString());
        if (only?.Contains("smoke") == true) await Leave(); TerminateProcess(GetCurrentProcess(), 0);
    }

    static IEnumerable<T> Under<T>(DependencyObject? at) where T : DependencyObject
    {
        if (at is null) yield break;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(at); i++) { var c = VisualTreeHelper.GetChild(at, i); if (c is T t) yield return t; foreach (var d in Under<T>(c)) yield return d; }
    }
    void Note(string what, string key, string line) { var k = what + "|" + key; faults[k] = faults.TryGetValue(k, out var was) ? (was.N + 1, was.Line) : (1, $"{what}: {line}"); }

    /// A screen from top to bottom.
    async Task Walk(string name, int steps)
    {
        await Look_(name);
        var s = Under<ScrollViewer>(view).FirstOrDefault(v => v.ScrollableHeight > 20 && v.ActualHeight > 300);
        for (var i = 1; i < steps && s is not null && s.VerticalOffset < s.ScrollableHeight - 5; i++) { s.ChangeView(null, s.VerticalOffset + s.ViewportHeight * 0.82, null, true); await Task.Delay(1500); await Look_($"{name} {i + 1}"); }
    }

    /// Every row and every cover on the screen must be the one the data has at that place, or something old was left standing.
    void Stale(string name, List<DependencyObject> parts)
    {
        foreach (var r in parts.OfType<ItemsRepeater>())
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(r); i++)
            {
                if (VisualTreeHelper.GetChild(r, i) is not FrameworkElement { ActualHeight: > 1 } c || r.GetElementIndex(c) is var at && at < 0) continue;
                if (r.ItemsSource is IEnumerable<Row> rows) { var want = rows.ElementAtOrDefault(at)?.Title; var is_ = Under<TextBlock>(c).FirstOrDefault()?.Text; if (!string.IsNullOrEmpty(want) && is_ != want) Note("wrong", "row" + name + at, $"{name}: row {at} should be \u201C{want}\u201D and shows \u201C{is_}\u201D"); }
                else if (r.ItemsSource is IEnumerable<Tile> tiles && c is Button b && tiles.ElementAtOrDefault(at)?.Title is { Length: > 0 } title && Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(b) is { Length: > 0 } says && says != title) Note("wrong", "tile" + name + at, $"{name}: place {at} should be {title} and shows {says}");
            }
    }
    /// In the light theme no part of the bar at the top may be dark, whatever picture lies behind it.
    void TopOf(string name, Pic p) { if (Prefs.Light && over is null && Bar.Visibility == Visibility.Visible) for (var x = 4.0; x < Root.ActualWidth - 30; x += 24) if (Read(p, new(x, 2, 20, 5)) is { } top && Lum(top.Ground) < 0.45) { Note("broke", "bar" + name, $"{name}: the bar is dark, {Hex(top.Ground)} at {x:0}"); break; } }

    async Task Look_(string name)
    {
        looked++; var pops = VisualTreeHelper.GetOpenPopupsForXamlRoot(Root.XamlRoot).Where(p => p.Child is FrameworkElement { ActualWidth: > 20 }).ToList();
        if (pops.Count > 0) { await Pop(name, pops); return; }
        UIElement stage = over is not null ? Above : Root; var parts = All(stage).ToList();
        var ctl = parts.OfType<Control>().Where(c => Moves(c) && In(c, stage)).ToList();
        foreach (var c in ctl) kindsSeen.Add(c.GetType().Name);
        foreach (var t in parts.OfType<TextBlock>().Where(t => t.ActualHeight > 0 && (t.Text.Contains("could not be read") || t.Text.Contains("did not answer")))) Note("broke", name + t.Text, $"{name}: \"{t.Text}\"");
        var rest = await Shoot(); await Save(rest, name); Words_(name, parts, stage, rest);
        TopOf(name, rest); Stale(name, parts);
        foreach (var state in new[] { "PointerOver", "Pressed", "Focused" })
        {
            var mine = ctl.Where(c => Has(c, state)).ToList(); if (mine.Count == 0) continue;
            foreach (var c in mine) To(c, state);
            await Task.Delay(420); var now = await Shoot(); await Save(now, $"{name} - {state}");
            foreach (var c in mine) Compare(name, c, state, rest, now, Box(c, stage));
            foreach (var c in mine) To(c, null);
        }
        await Task.Delay(420); var end = await Shoot();
        foreach (var c in ctl.Where(c => c is not (TextBox or PasswordBox))) if (Far(rest, end, Box(c, stage)) is > 1.5 and < 90) Note("stays lit", Who(c), $"{Who(c)} after the mouse has left ({name})");
    }
    static bool Moves(Control c) => c is ButtonBase or ToggleSwitch or ComboBox or TextBox or PasswordBox or MenuFlyoutItemBase or ComboBoxItem && c is not (RepeatButton or MenuFlyoutSeparator) && c.IsEnabled && !ReferenceEquals(c.Style, Look.Of("TileButton"));
    static bool Has(Control c, string state) => c is TextBox or PasswordBox ? state != "Pressed" : state != "Focused" || c is ComboBox;
    static void To(Control c, string? state)
    {
        if (state is null && c is TextBox or PasswordBox or ComboBox) VisualStateManager.GoToState(c, c.FocusState == FocusState.Unfocused ? "Unfocused" : "Focused", false);
        VisualStateManager.GoToState(c, state ?? "Normal", false);
        if (c is ToggleButton { IsChecked: true } and not RadioButton) VisualStateManager.GoToState(c, "Checked" + state, false);
        if (c is ComboBoxItem { IsSelected: true }) VisualStateManager.GoToState(c, "Selected" + state, false);
    }
    void Compare(string name, Control c, string state, Pic rest, Pic now, Rect r)
    {
                var (a, b) = (Read(rest, r), Read(now, r)); if (a is null || b is null) return; var who = Who(c);
                if (b.Value.Ink < 3 && a.Value.Ink >= 2) Note("cannot be read", who + state, $"{who}, {state}: text contrast {a.Value.Ink:0.0} becomes {b.Value.Ink:0.0} on {Hex(b.Value.Ground)} ({name})");
                else if (state != "Focused" && Far(rest, now, r) < 1.2) Note("does not react", who + state, $"{who}, {state} ({name})");
                if (Math.Abs(Lum(a.Value.Ground) - Lum(b.Value.Ground)) > 0.45) Note("jumps", who + state, $"{who}, {state}: {Hex(a.Value.Ground)} turns into {Hex(b.Value.Ground)} ({name})");
                if (Blue(now, r) > 0.01 && Blue(rest, r) <= 0.01) Note("Windows blue", who + state, $"{who}, {state} ({name})");
    }
    /// Menus, lists that drop down, dialogs and hints are windows of their own: every piece is drawn by itself, on the ground these have.
    async Task Pop(string name, List<Popup> pops)
    {
        foreach (var p in pops) await Save(await Alone((FrameworkElement)p.Child), name + (p == pops[0] ? "" : " b"));
        var parts = pops.SelectMany(p => All(p.Child)).ToList(); var ctl = parts.OfType<Control>().Where(c => Moves(c) && c.ActualWidth > 4 && Seen_(c) > 0.12).ToList(); var rest = new Dictionary<Control, Pic>();
        foreach (var c in ctl) { kindsSeen.Add(c.GetType().Name); rest[c] = await Alone(c); }
        foreach (var t in parts.OfType<TextBlock>().Where(t => !string.IsNullOrWhiteSpace(t.Text) && t.ActualWidth > 2 && Seen_(t) > 0.12 && Up<Control>(t)?.IsEnabled != false))
        {
            var says = t.Text.Length > 34 ? t.Text[..34] : t.Text; if (t.IsTextTrimmed) Note("cut short", name + says, $"\"{says}\" ({name})");
            if (Up<ButtonBase>(t) is null && await Alone(t) is { } x && Read(x, new(0, 0, t.ActualWidth, t.ActualHeight)) is { } y && y.Ink < 4.5) Note("faint words", name + says, $"\"{says}\" {t.FontSize:0.#}px, contrast {y.Ink:0.0} on {Hex(y.Ground)} ({name})");
        }
        foreach (var state in new[] { "PointerOver", "Pressed", "Focused" })
        {
            var mine = ctl.Where(c => Has(c, state)).ToList(); if (mine.Count == 0) continue; foreach (var c in mine) To(c, state); await Task.Delay(420);
            await Save(await Alone((FrameworkElement)pops[0].Child), $"{name} - {state}"); foreach (var c in mine) Compare(name, c, state, rest[c], await Alone(c), new(0, 0, c.ActualWidth, c.ActualHeight)); foreach (var c in mine) To(c, null);
        }
    }
    static async Task<Pic> Alone(FrameworkElement e, bool bare = false)
    {
        var t = new RenderTargetBitmap(); await t.RenderAsync(e); if (t.PixelWidth == 0 && e is ContentControl { Content: FrameworkElement inner }) await t.RenderAsync(inner); var px = (await t.GetPixelsAsync()).ToArray(); byte[] ground = Prefs.Light ? [255, 255, 255] : [0x22, 0x1C, 0x1C];
        if (!bare) for (var i = 0; i + 3 < px.Length; i += 4) { var a = 255 - px[i + 3]; for (var c = 0; c < 3; c++) px[i + c] = (byte)Math.Min(255, px[i + c] + ground[c] * a / 255); px[i + 3] = 255; }
        return new(px, t.PixelWidth, t.PixelHeight, e.XamlRoot.RasterizationScale);
    }

    /// Words in their normal state: readable, whole, inside what holds them, not on top of other words.
    void Words_(string name, List<DependencyObject> parts, UIElement stage, Pic pic)
    {
        var words = parts.OfType<TextBlock>().Where(t => !string.IsNullOrWhiteSpace(t.Text) && t.ActualWidth > 2 && In(t, stage) && Seen_(t) > 0.12 && Up<Control>(t)?.IsEnabled != false && t.FontSize != 54 && !(Up<Hero>(t) is not null && Up<ScrollViewer>(t) is { VerticalOffset: > 0 })).ToList();      // initials under a missing face are only decoration, and the banner fades as it leaves
        foreach (var t in words)
        {
            var r = Box(t, stage); var tile = Up<Button>(t) is { } b && ReferenceEquals(b.Style, Look.Of("TileButton")); var says = t.Text.Length > 34 ? t.Text[..34] : t.Text; var big = t.FontSize >= 22 || t.Text is [> '\uE000' and < '\uF8FF'];
            if (!tile || t.Opacity > 0.2) if (Read(pic, r) is { } x && x.Ink < (big ? 3 : 4.5)) Note("faint words", name + says, $"\"{says}\" {t.FontSize:0.#}px, contrast {x.Ink:0.0} on {Hex(x.Ground)} ({name})");
            if (t.IsTextTrimmed && !tile) Note("cut short", name + says, $"\"{says}\" ({name})");
            if (Up<ButtonBase>(t) is { } h && !tile) { var o = Box(h, stage); if (r.Left < o.Left - 1 || r.Right > o.Right + 1 || r.Top < o.Top - 1 || r.Bottom > o.Bottom + 1) Note("sticks out", name + says, $"\"{says}\" of its button ({name})"); }
            if (r.Right > ((FrameworkElement)stage).ActualWidth + 1 && Across(t) is null) Note("leaves the window", name + says, $"\"{says}\" ({name})");
        }
        var free = words.Where(t => !(Up<Button>(t) is { } b && ReferenceEquals(b.Style, Look.Of("TileButton")))).Select(t => (t, r: Box(t, stage))).ToList();
        for (var i = 0; i < free.Count; i++) for (var j = i + 1; j < free.Count; j++)
        {
            var (a, b) = (free[i].r, free[j].r); var w = Math.Min(a.Right, b.Right) - Math.Max(a.Left, b.Left); var h = Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Top, b.Top);
            if (w > 4 && h > 6 && !Inside(free[i].t, Bar) && !Inside(free[j].t, Bar)) Note("words on words", name + free[i].t.Text + free[j].t.Text, $"\"{free[i].t.Text}\" and \"{free[j].t.Text}\" by {w:0}x{h:0} ({name})");
        }
        foreach (var c in parts.OfType<Control>().Where(c => c is ToggleSwitch or ProgressBar or RadioButton or CheckBox or Slider && In(c, stage) && !ReferenceEquals(c.Style, Look.Of("Swatch")))) if (Blue(pic, Box(c, stage)) > 0.01) Note("Windows blue", Who(c), $"{Who(c)}, at rest ({name})");
    }

    static IEnumerable<DependencyObject> All(DependencyObject at) { if (at is UIElement { Visibility: Visibility.Collapsed }) yield break; yield return at; for (var i = 0; i < VisualTreeHelper.GetChildrenCount(at); i++) foreach (var d in All(VisualTreeHelper.GetChild(at, i))) yield return d; }
    static T? Up<T>(DependencyObject at) where T : DependencyObject { for (var p = VisualTreeHelper.GetParent(at); p is not null; p = VisualTreeHelper.GetParent(p)) if (p is T t) return t; return null; }
    static ScrollViewer? Across(DependencyObject at) { for (var p = Up<ScrollViewer>(at); p is not null; p = Up<ScrollViewer>(p)) if (p.HorizontalScrollMode != ScrollMode.Disabled) return p; return null; }
    static double Seen_(UIElement e) { var o = e.Opacity; for (var p = VisualTreeHelper.GetParent(e); p is not null; p = VisualTreeHelper.GetParent(p)) if (p is UIElement u) { if (u.Visibility == Visibility.Collapsed) return 0; o *= u.Opacity; } return o; }
    /// A text that is centred or set to the right says only how wide its letters are, not where they stand in the room it has.
    static Rect Box(FrameworkElement e, UIElement stage) => e.TransformToVisual(stage).TransformBounds(new(0, 0, e is TextBlock { TextAlignment: not TextAlignment.Left } ? Math.Max(e.ActualWidth, LayoutInformation.GetLayoutSlot(e).Width - e.Margin.Left - e.Margin.Right) : e.ActualWidth, e.ActualHeight));
    /// Wholly on screen, and not under the bar at the top or scrolled out of its row.
    bool In(FrameworkElement e, UIElement stage)
    {
        if (e.ActualWidth < 4 || Seen_(e) < 0.12) return false; var r = Box(e, stage); var s = (FrameworkElement)stage;
        if (r.Left < 0 || r.Top < 0 || r.Right > s.ActualWidth + 40 || r.Bottom > s.ActualHeight) return false;
        if (ReferenceEquals(stage, Root) && !Inside(e, Bar) && !Inside(e, Toast) && (r.Top < 52 || Toast.Visibility == Visibility.Visible && r.Bottom > Root.ActualHeight - 90)) return false;
        for (var p = Up<ScrollViewer>(e); p is not null; p = Up<ScrollViewer>(p)) { var v = Box(p, stage); if (r.Left < v.Left - 1 || r.Right > v.Right + 1 || r.Top < v.Top - 1 || r.Bottom > v.Bottom + 1) return false; }
        return true;
    }
    static string Who(Control c)
    {
        var style = new[] { "Act", "Small", "Link", "Icon", "Tab", "Pill", "Field", "Side", "Swatch", "Item" }.FirstOrDefault(s => ReferenceEquals(c.Style, Look.Of(s)));
        var says = c switch { ContentControl { Content: string s } => s, ToggleSwitch t => t.OnContent as string ?? "", TextBox b => b.PlaceholderText, MenuFlyoutItem m => m.Text, _ => "" }; if (says is [> '\uE000' and < '\uF8FF']) says = Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(c);
        return $"{c.GetType().Name} {style} \"{(says.Length > 30 ? says[..30] : says)}\"";
    }

    /* ------------------------------------------------ pixels */
    static double Lum((byte R, byte G, byte B) c) { static double L(byte v) { var x = v / 255.0; return x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); } return 0.2126 * L(c.R) + 0.7152 * L(c.G) + 0.0722 * L(c.B); }
    static string Hex((byte R, byte G, byte B) c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";
    static (int X0, int Y0, int X1, int Y1) Cut(Pic p, Rect r) => (Math.Max(0, (int)(r.Left * p.Scale) + 1), Math.Max(0, (int)(r.Top * p.Scale) + 1), Math.Min(p.W, (int)(r.Right * p.Scale) - 1), Math.Min(p.H, (int)(r.Bottom * p.Scale) - 1));
    /// The colour most of it has, and how well the strongest part of the writing stands out from that.
    static (double Ink, (byte R, byte G, byte B) Ground)? Read(Pic p, Rect r)
    {
        var (x0, y0, x1, y1) = Cut(p, r); if (x1 - x0 < 4 || y1 - y0 < 4) return null; var bins = new Dictionary<int, (int N, int R, int G, int B)>();
        for (var y = y0; y < y1; y++) for (var x = x0; x < x1; x++) { var i = (y * p.W + x) * 4; int b = p.Px[i], g = p.Px[i + 1], d = p.Px[i + 2]; var k = d >> 4 << 8 | g >> 4 << 4 | b >> 4; var v = bins.GetValueOrDefault(k); bins[k] = (v.N + 1, v.R + d, v.G + g, v.B + b); }
        var most = bins.Values.MaxBy(v => v.N); (byte, byte, byte) ground = ((byte)(most.R / most.N), (byte)(most.G / most.N), (byte)(most.B / most.N)); var l = Lum(ground);
        var need = Math.Clamp((x1 - x0) * (y1 - y0) / 250, 4, 10); var got = 0; foreach (var (c, n) in bins.Values.Select(v => (c: Ratio(l, Lum(((byte)(v.R / v.N), (byte)(v.G / v.N), (byte)(v.B / v.N)))), v.N)).OrderByDescending(v => v.c)) { got += n; if (got >= need) return (c, ground); }
        return (1, ground);
    }
    static double Ratio(double a, double b) => (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    static double Far(Pic a, Pic b, Rect r) { var (x0, y0, x1, y1) = Cut(a, r); double sum = 0; var n = 0; for (var y = y0; y < y1; y++) for (var x = x0; x < x1; x++) { var i = (y * a.W + x) * 4; if (i + 2 >= b.Px.Length) continue; sum += Math.Abs(a.Px[i] - b.Px[i]) + Math.Abs(a.Px[i + 1] - b.Px[i + 1]) + Math.Abs(a.Px[i + 2] - b.Px[i + 2]); n++; } return n == 0 ? 99 : sum / n / 3; }
    static double Blue(Pic p, Rect r) { var (x0, y0, x1, y1) = Cut(p, r); int n = 0, all = 0; for (var y = y0; y < y1; y++) for (var x = x0; x < x1; x++) { var i = (y * p.W + x) * 4; int b = p.Px[i], g = p.Px[i + 1], d = p.Px[i + 2]; all++; if (b > 150 && b - d > 90 && g > 90) n++; } return all == 0 ? 0 : (double)n / all; }

    /// With the PC locked and its screen off, Windows goes on handing out the last picture it made. The desktop that takes the keys is not ours then.
    static bool Locked() { var d = OpenInputDesktop(0, false, 1); if (d == 0) return true; CloseDesktop(d); return false; }
    async Task<Pic> Shoot()
    {
        if (Environment.GetEnvironmentVariable("EH_AUDIT_DRAW") is not null || Locked()) return await Drawn();
        var scale = Root.XamlRoot.RasterizationScale;
        var h = WinRT.Interop.WindowNative.GetWindowHandle(this); GetWindowRect(h, out var o); var at = new P(); ClientToScreen(h, ref at); int w = o.Right - o.Left, e = o.Bottom - o.Top, dx = at.X - o.Left, dy = at.Y - o.Top;
        var all = await Task.Run(() =>
        {
            var info = new Info { Size = 40, W = w, H = -e, Planes = 1, Bits = 32 }; var dc = CreateCompatibleDC(0); var bmp = CreateDIBSection(dc, ref info, 0, out var bits, 0, 0); var was = SelectObject(dc, bmp); PrintWindow(h, dc, 2);
            var b = new byte[w * e * 4]; Marshal.Copy(bits, b, 0, b.Length); SelectObject(dc, was); DeleteObject(bmp); DeleteDC(dc); return b;
        });
        int cw = (int)Math.Round(Root.ActualWidth * scale), ch = (int)Math.Round(Root.ActualHeight * scale); var cut = new byte[cw * ch * 4];
        for (var y = 0; y < ch && y + dy < e; y++) Array.Copy(all, ((y + dy) * w + dx) * 4, cut, y * cw * 4, Math.Min(cw, w - dx) * 4); for (var i = 3; i < cut.Length; i += 4) cut[i] = 255;
        var seen = new Pic(cut, cw, ch, scale); return Empty(seen) ? await Drawn() : seen;
    }
    /// Nothing but one colour below the bar: with the PC locked and its screen off, or on a machine without one, Windows hands out a picture with only the three window buttons in it.
    static bool Empty(Pic p) { var o = (int)(48 * p.Scale) * p.W * 4; for (var i = o + 4; i + 2 < p.Px.Length; i += 4) if (Math.Abs(p.Px[i] - p.Px[o]) + Math.Abs(p.Px[i + 1] - p.Px[o + 1]) + Math.Abs(p.Px[i + 2] - p.Px[o + 2]) > 12) return false; return true; }
    /// Then the window draws itself, with whatever is open on top. Blurs and shadows are missing, words, pictures and places are right.
    async Task<Pic> Drawn()
    {
        var all = await Alone(Root); var scale = all.Scale;
        foreach (var p in VisualTreeHelper.GetOpenPopupsForXamlRoot(Root.XamlRoot).Reverse()) if (p.Child is FrameworkElement { ActualWidth: > 1 } c)
        {
            var at = c.TransformToVisual(Root).TransformPoint(new()); var one = await Alone(c, true); int x0 = (int)Math.Round(at.X * scale), y0 = (int)Math.Round(at.Y * scale);
            for (var y = Math.Max(0, -y0); y < one.H && y + y0 < all.H; y++) for (var x = Math.Max(0, -x0); x < one.W && x + x0 < all.W; x++)
            {
                int i = (y * one.W + x) * 4, o = ((y + y0) * all.W + x + x0) * 4, a = 255 - one.Px[i + 3]; for (var k = 0; k < 3; k++) all.Px[o + k] = (byte)Math.Min(255, one.Px[i + k] + all.Px[o + k] * a / 255);
            }
        }
        return all;
    }
    async Task Save(Pic p, string name)
    {
        if (p.W == 0 || p.H == 0) return;
        using var s = new Windows.Storage.Streams.InMemoryRandomAccessStream(); var enc = await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, s);
        enc.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, (uint)p.W, (uint)p.H, 96, 96, p.Px); await enc.FlushAsync(); s.Seek(0); var b = new byte[s.Size]; await s.ReadAsync(b.AsBuffer(), (uint)s.Size, Windows.Storage.Streams.InputStreamOptions.None);
        await File.WriteAllBytesAsync(Path.Combine(folder, $"{looked:000} {string.Concat(name.Select(c => char.IsLetterOrDigit(c) || c is ' ' or '-' ? c : '_'))}.jpg"), b);
    }
    struct P { public int X, Y; } struct Edge { public int Left, Top, Right, Bottom; } struct Info { public int Size, W, H; public short Planes, Bits; public int Kind, Bytes, Px, Py, Used, Main; }
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint h, out Edge r); [DllImport("user32.dll")] static extern bool ClientToScreen(nint h, ref P p); [DllImport("user32.dll")] static extern nint OpenInputDesktop(uint flags, bool inherit, uint access); [DllImport("user32.dll")] static extern bool CloseDesktop(nint d); [DllImport("user32.dll")] static extern bool PrintWindow(nint h, nint dc, uint how);
    [DllImport("gdi32.dll")] static extern nint CreateCompatibleDC(nint dc); [DllImport("gdi32.dll")] static extern nint CreateDIBSection(nint dc, ref Info i, uint use, out nint bits, nint s, uint o); [DllImport("gdi32.dll")] static extern nint SelectObject(nint dc, nint o); [DllImport("gdi32.dll")] static extern bool DeleteObject(nint o); [DllImport("gdi32.dll")] static extern bool DeleteDC(nint dc);
}
#endif
