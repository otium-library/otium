using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace Otium;

/// One title as somebody else has it: what they gave it, how far they are, and every achievement they unlocked in it. Your own page of the title is one button away.
public sealed partial class TheirsView : UserControl, IScreen
{
    const int Step = 60;
    readonly ScrollViewer scroll = new() { HorizontalScrollMode = ScrollMode.Disabled, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, IsTabStop = false };
    readonly Grid root = new(); readonly Hero hero = new() { Page = true }; readonly StackPanel body = new() { Spacing = 34, Margin = new(56, 14, 56, 40) }; readonly Waiting wait = Waiting.Rows("tall");
    readonly TextBlock message = new() { FontSize = 16, Opacity = 0.8, TextWrapping = TextWrapping.Wrap }; readonly Tile from; readonly Even cards = new() { Least = 330, Gap = 12 }; readonly StackPanel more = new() { Orientation = Orientation.Horizontal };
    TheirsData? data; bool asleep, arrived, narrow; double wasAt; int shown = Step;
    public Color Ground => hero.Ground;
    public double Down => scroll.VerticalOffset;
    public UIElement? Face => scroll.VerticalOffset < 300 ? hero.Art_ : null;
    public event Action? Moved;

    public TheirsView(Tile t)
    {
        from = t; var all = new StackPanel(); foreach (var x in new UIElement[] { hero, Look.Under(), body, wait }) all.Children.Add(x); scroll.Content = all; root.Children.Add(scroll); Content = root;
        scroll.ViewChanged += (_, _) => Moved?.Invoke(); hero.Painted += () => { root.Background = new SolidColorBrush(hero.Ground); Moved?.Invoke(); }; hero.SizeChanged += (_, _) => Moved?.Invoke();
        SizeChanged += (_, e) => { hero.Fit(e.NewSize.Height); narrow = e.NewSize.Width < 980; };
        var small = t.Shape is "wide" or "thumb" or "badge" ? null : t.Picture; var shape = t.Shape;
        Loaded += (_, _) => { if (arrived) return; arrived = true; hero.Follow(scroll); hero.Start(small); UpdateLayout(); if (!hero.Land(shape)) Motion.Give("cover", null); };
        _ = hero.Show(new Tile { Title = t.Kind == "" ? "" : t.Title, Back = t.Back ?? (t.Shape == "wide" ? t.Wide : null), Poster = t.Shape == "badge" ? null : t.Poster }); _ = Load();
    }
    async Task Load()
    {
        if (data is null) wait.Show(); var d = await Engine.Get("theirs?" + from.Theirs, Wire.Default.TheirsData); wait.Done();
        if (d is not { Error: null }) { if (data is null) { message.Text = d?.Error ?? "The app's engine did not answer. Try again."; Look.Show(hero, false); body.Margin = new(56, 120, 56, 40); body.Children.Clear(); body.Children.Add(message); } return; }
        var first = data is null; data = d; Look.Show(hero, true); body.Margin = new(56, 14, 56, 40); if (asleep) return; Draw(d); if (first) DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, Land);
    }
    void Draw(TheirsData d)
    {
        _ = hero.Show(new Tile { Title = d.Title, Eyebrow = d.Name, Meta = d.Meta, Blurb = d.You, Back = d.Back, Poster = d.Poster }, true);
        hero.Buttons.Clear(); if (d.Own is { } own) { var b = Look.Button(own.Id is null ? "Open its page" : "Open mine", "Act", () => MainWindow.Now.Page(own)); hero.Buttons.Add(b); hero.Lead = b; hero.Dress(); }
        if (d.Site is { Length: > 0 } site && d.Own is null) hero.Buttons.Add(Look.Button("Open where it comes from", "Act", () => Look.Browse(site))); hero.Buttons.Add(Look.Button("Open in the browser", "Act", () => Look.Browse(d.Link)));
        body.Children.Clear(); var top = ProfileView.Part($"{d.Name}\u2019s record", null); body.Children.Add(top);
        if (d.Facts.Count == 0) top.Children.Add(new TextBlock { Text = $"It is in the library of {d.Name}, without a rating or anything else to show.", FontSize = 15, Opacity = 0.8, TextWrapping = TextWrapping.Wrap });
        else
        {
            var line = new Flow(); var lit = false;
            foreach (var f in d.Facts)
            {
                var big = Look.Caps(f.Value, 46); if (!lit && f.Label == "Rating") { lit = true; big.Foreground = new SolidColorBrush(Prefs.On(Prefs.Accent, 4.6)); }
                var one = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { big } }; if (f.Text != "") one.Children.Add(new TextBlock { Text = f.Text, FontSize = 15, Opacity = 0.75, VerticalAlignment = VerticalAlignment.Bottom, Margin = new(0, 0, 0, 7) });
                line.Children.Add(new StackPanel { Margin = new(0, 0, 40, 0), Children = { one, new TextBlock { Text = f.Label, Style = Look.Of("Soft") } } });
            }
            top.Children.Add(line);
            if (d.Part > 0) { var bar = new Gauge { MaxWidth = 460, HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new(0, 8, 0, 0) }; bar.To(d.Part); top.Children.Add(new Grid { MaxWidth = 460, HorizontalAlignment = HorizontalAlignment.Left, Width = narrow ? 320 : 460, Children = { bar } }); }
        }
        if (d.Feats.Count == 0) return;
        cards.Children.Clear(); (cards.Parent as Panel)?.Children.Clear(); (more.Parent as Panel)?.Children.Clear();
        var part = ProfileView.Part(d.Feats.Count < d.Done ? $"{d.Feats.Count:N0} of the {d.Done:N0} unlocked achievements" : "Unlocked achievements", null); part.Children.Add(cards); part.Children.Add(more); body.Children.Add(part);
        foreach (var f in d.Feats.Take(shown)) cards.Children.Add(FeatsView.Card(f)); Next(d);
    }
    void Next(TheirsData d)
    {
        more.Children.Clear(); if (d.Feats.Count <= shown) return; var n = Math.Min(Step, d.Feats.Count - shown);
        more.Children.Add(Look.Button(shown + n >= d.Feats.Count ? $"Show all {d.Feats.Count:N0}" : $"Show {n} more", "Small", () => { foreach (var f in d.Feats.Skip(shown).Take(n)) cards.Children.Add(FeatsView.Card(f)); shown += n; Next(d); }));
    }
    public Task Fresh() => Load();
    public void Land() { if (scroll.VerticalOffset < 1) (hero.Buttons.FirstOrDefault() as Control)?.Focus(FocusState.Programmatic); }
    public void Sleep() { asleep = true; wasAt = scroll.VerticalOffset; cards.Children.Clear(); hero.Sleep(); }
    public void Wake() { if (!asleep) return; asleep = false; _ = hero.Wake(null); if (data is { } d) Draw(d); UpdateLayout(); scroll.ChangeView(null, wasAt, null, true); }
}
