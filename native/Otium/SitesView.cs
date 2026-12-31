using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace Otium;

/// Your sites, on a page of their own.
public sealed partial class SitesView : UserControl, IScreen
{
    readonly ScrollViewer scroll = new() { HorizontalScrollMode = ScrollMode.Disabled, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, IsTabStop = false }; readonly AccountsView cards = new() { Margin = new(56, 6, 56, 50) }; double wasAt;
    public Color Ground => Prefs.Room;
    public double Down => scroll.VerticalOffset;
    public event Action? Moved;
    public SitesView()
    {
        scroll.Content = new StackPanel { Children = { new TextBlock { Text = "Your sites", FontFamily = Look.Poster, FontSize = 54, Margin = new(56, 62, 56, 0) }, cards } }; Content = new Grid { Background = new SolidColorBrush(Ground), Children = { scroll } }; scroll.ViewChanged += (_, _) => Moved?.Invoke();
    }
    public Task Fresh() => cards.Load();
    public void Land() { }
    public void Sleep() => wasAt = scroll.VerticalOffset;
    public void Wake() { UpdateLayout(); scroll.ChangeView(null, wasAt, null, true); _ = cards.Load(); }
}

/// IMDb takes nothing from other apps, so its titles are lined up here: one click opens the page of each.
public sealed partial class WalkView : UserControl, IScreen
{
    readonly ScrollViewer scroll = new() { HorizontalScrollMode = ScrollMode.Disabled, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, IsTabStop = false };
    readonly StackPanel all = new() { Spacing = 0 }, imdb = new() { Margin = new(56, 22, 56, 0), Spacing = 16 };
    readonly TextBlock message = new() { FontSize = 16, Margin = new(56, 30, 56, 0), TextWrapping = TextWrapping.Wrap, Opacity = 0.8, HorizontalAlignment = HorizontalAlignment.Left };
    readonly ItemsRepeater rows = new() { ItemTemplate = Look.RowT, Layout = new Shelving(), Margin = new(0, 30, 0, 0) }; readonly ObservableCollection<Row> lines = [];
    readonly DispatcherTimer poll = new() { Interval = TimeSpan.FromSeconds(1.5) };
    OutboxData? data; bool asleep; double wasAt; int asked;
    public Color Ground => Prefs.Room;
    public double Down => scroll.VerticalOffset;
    public event Action? Moved;

    // the title that IMDb is asked for next
    readonly Grid card = new() { ColumnSpacing = 28, CornerRadius = new(14), Padding = new(24), Background = Look.Ink(0x12), HorizontalAlignment = HorizontalAlignment.Stretch }, cover = new() { Width = 148, Height = 222, CornerRadius = new(8), Background = Look.Ink(0x16), VerticalAlignment = VerticalAlignment.Top };
    readonly Image face = new() { Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock place = Soft(""), name = new() { FontFamily = Look.Poster, FontSize = 40, LineHeight = 42, LineStackingStrategy = LineStackingStrategy.BlockLineHeight, TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis }, meta = Soft(""), task = new() { FontSize = 20, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = Prefs.Brush, TextWrapping = TextWrapping.Wrap }, seen = Soft("");
    readonly Button go, done, skip; readonly StackPanel choice = new() { Orientation = Orientation.Horizontal, Spacing = 6 }; readonly RadioButton stars, plan;
    readonly HashSet<string> later = []; Tile? now; bool opened; string show = "films";

    static TextBlock Soft(string t) => new() { Text = t, Style = Look.Of("Soft") };
    static StackPanel Line(params UIElement[] of) { var p = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 }; foreach (var e in of) p.Children.Add(e); return p; }

    public WalkView()
    {
        go = Look.Button("Open on IMDb", "Lead", Go); done = Look.Button("Done", "Act", () => Done(false)); skip = Look.Button("Skip", "Act", Skip); go.MinWidth = 178;
        stars = new() { Style = Look.Of("Pill"), GroupName = "imdb" + GetHashCode(), IsChecked = true }; plan = new() { Style = Look.Of("Pill"), GroupName = "imdb" + GetHashCode() };
        stars.Click += (_, _) => Turn("films"); plan.Click += (_, _) => Turn("watch"); choice.Children.Add(stars); choice.Children.Add(plan);

        card.ColumnDefinitions.Add(new() { Width = GridLength.Auto }); card.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) }); cover.Children.Add(face);
        var words = new StackPanel { Spacing = 6, VerticalAlignment = VerticalAlignment.Center, Children = { place, name, meta, new Border { Height = 4 }, task, seen, new Border { Height = 8 }, Look.Across(Line(go, done, skip)) } }; Grid.SetColumn(words, 1); card.Children.Add(cover); card.Children.Add(words);
        imdb.Children.Add(choice); imdb.Children.Add(card);
        all.Children.Add(new StackPanel { Margin = new(56, 62, 56, 0), Spacing = 8, Children = { new TextBlock { Text = "Add them to IMDb", FontFamily = Look.Poster, FontSize = 54 }, new TextBlock { Text = "IMDb takes nothing from other apps, so Otium opens the right page for each. One click there, one click here.", Style = Look.Of("Soft"), FontSize = 15 } } });
        foreach (var e in new UIElement[] { message, imdb, rows, new Border { Height = 40 } }) all.Children.Add(e); Look.Show(imdb, false);
        rows.ItemsSource = lines; scroll.Content = all; Content = new Grid { Background = new SolidColorBrush(Ground), Children = { scroll } }; scroll.ViewChanged += (_, _) => Moved?.Invoke();
        SizeChanged += (_, e) => { var small = e.NewSize.Width < 900; (cover.Width, cover.Height) = small ? (112, 168) : (148, 222); };
        poll.Tick += (_, _) => _ = Load(true); Unloaded += (_, _) => poll.Stop(); _ = Load();
    }
    async Task Load(bool again = false)
    {
        var me = ++asked; var d = await Engine.Get("outbox?show=" + show, Wire.Default.OutboxData); if (me != asked) return;
        if (d is not { Error: null }) { if (data is null) message.Text = "The app's engine did not answer. Close the app and open it again."; return; }
        data = d; if (asleep) return; if (d.Show != "") show = d.Show; if (d.Trying && IsLoaded) poll.Start(); else poll.Stop();
        // Asked again every moment while something is being sent: what says the same stays, and so does the keyboard on it.
        var stamp = System.Text.Json.JsonSerializer.Serialize(d, Wire.Default.OutboxData); if (again && stamp == drawn) return; drawn = stamp;
        Look.Put(message, d.HasImdb ? null : "Connect IMDb first. Then this page lines up what is missing there."); Cards(d);
    }
    string drawn = "";

    static void Sorry(Answer? a) => MainWindow.Now.Say(a?.Error is { Length: > 0 } e ? char.ToUpper(e[0]) + e[1..] : "That did not work. Try again.");

    /* ------------------------------------------------ IMDb: one title after the other */
    static string Ref(Tile t) => t.Id ?? t.Title;
    List<Tile> Order() => data is null ? [] : [.. data.Cards.OrderBy(c => later.Contains(Ref(c)))];        // a stable order: what you skipped comes last
    void Cards(OutboxData d)
    {
        Look.Show(imdb, d.HasImdb); stars.Content = $"Ratings  {d.Rate:N0}"; plan.Content = $"Watchlist  {d.Watch:N0}"; stars.IsChecked = show == "films"; plan.IsChecked = show == "watch"; Look.Show(choice, d.Rate > 0 && d.Watch > 0); Deal();
    }
    void Deal()
    {
        var o = Order(); var next = o.FirstOrDefault(); var other = next is null || now is null || Ref(next) != Ref(now); if (other) opened = false; now = next;
        if (now is not { } t)
        {
            (place.Text, name.Text) = ("", "Nothing left to do"); Look.Put(meta, "IMDb has everything you rated here. New ratings appear by themselves."); foreach (var e in new UIElement[] { place, task, seen, go, done, skip, cover }) Look.Show(e, false); Merge.Rows(lines, []); return;
        }
        foreach (var e in new UIElement[] { place, task, go, done, cover }) Look.Show(e, true); Look.Show(skip, o.Count > 1);
        place.Text = o.Count == 1 ? "The last one" : $"{o.Count:N0} to go"; name.Text = t.Title; Look.Put(meta, t.Meta); task.Text = t.Sub ?? ""; Look.Put(seen, t.Why); go.Content = !opened ? "Open on IMDb" : o.Count > 1 ? "Done, open the next" : "Done"; Look.Show(done, !opened || o.Count > 1);
        if (other) { face.Source = null; _ = Paint(t); Motion.Enter(name, 0, 10, 0, 240); }
        Merge.Rows(lines, o.Count > 1 ? [new Row { Title = "After that", Shape = "tall", Tiles = [.. o.Skip(1).Take(24)] }.Ready()] : []);
    }
    async Task Paint(Tile t) { var pic = await Art.Load(t.Poster, 296, () => now == t && !asleep); if (now != t || asleep) return; face.Source = pic; Motion.FadeIn(face); }
    void Open() { if (now is not { } t) return; Look.Browse(t.Url); opened = true; _ = Engine.Post("opened", new Ask { Id = t.Id, Service = "imdb" }); Deal(); }
    void Go() { if (opened) Done(true); else Open(); }
    async void Done(bool on)
    {
        if (now is not { } t || data is not { } d) return; d.Cards.Remove(t); if (show == "watch") d.Watch--; else d.Rate--; var last = d.Cards.Count == 0; Cards(d); if (on && !last) Open(); else go.Focus(MainWindow.How);
        var a = await Engine.Post("outbox", new Ask { Op = "done", Service = "imdb", Id = t.Id }); if (a is not { Ok: true }) { Sorry(a); await Load(); return; }
        MainWindow.Now.Say($"{t.Title} is ticked off", async () => { await Engine.Post("outbox", new Ask { Op = "undone", Service = "imdb", Id = t.Id }); later.Remove(Ref(t)); await Load(); }); if (last) await Load();
    }
    void Skip() { if (now is not { } t || data is not { } d) return; later.Remove(Ref(t)); later.Add(Ref(t)); d.Cards.Remove(t); d.Cards.Add(t); Deal(); }
    void Turn(string to) { if (show == to) return; show = to; _ = Load(); }

    public Task Fresh() => Load();
    public void Land() { if (go.Visibility == Visibility.Visible ) go.Focus(MainWindow.How); }
    public void Sleep() { if (asleep) return; asleep = true; asked++; poll.Stop(); wasAt = scroll.VerticalOffset; face.Source = null; rows.ItemsSource = null; }
    public void Wake() { if (!asleep) return; asleep = false; rows.ItemsSource = lines; if (now is { } t) _ = Paint(t); UpdateLayout(); scroll.ChangeView(null, wasAt, null, true); _ = Load(); }
}
