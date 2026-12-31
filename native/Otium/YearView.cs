using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace Otium;

/// One year of yours: what was finished, played, heard and learned in it. It grows with every day; the story of it (`Story`) starts from here.
public sealed partial class YearView : UserControl, IScreen
{
    readonly ScrollViewer scroll = new() { HorizontalScrollMode = ScrollMode.Disabled, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, IsTabStop = false };
    readonly StackPanel body = new() { Spacing = 44, Margin = new(56, 0, 56, 38) }, years = new() { Orientation = Orientation.Horizontal, Spacing = 6 };
    readonly TextBlock title = new() { FontFamily = Look.Poster, FontSize = 54 }, note = new() { Style = Look.Of("Soft"), FontSize = 15, MaxWidth = 720, HorizontalAlignment = HorizontalAlignment.Left }; readonly Button play;
    readonly ItemsRepeater rows = new() { ItemTemplate = Look.RowT, VerticalCacheLength = 0.5, Layout = new Shelving() }; readonly System.Collections.ObjectModel.ObservableCollection<Row> lines = [];
    YearData? data; int? wanted; int asked, drawn; bool asleep; double wasAt;
    public Color Ground => Prefs.Room;
    public double Down => scroll.VerticalOffset;
    public event Action? Moved;

    public YearView(int? y)
    {
        wanted = y; play = Look.Button("Play your year", "Lead", () => { if (data is { Slides.Count: > 0 } d) Story.Open(d); }); Look.Show(play, false); AutomationProperties.SetHeadingLevel(title, Microsoft.UI.Xaml.Automation.Peers.AutomationHeadingLevel.Level1);
        var top = new StackPanel { Margin = new(56, 62, 56, 34), Spacing = 12, Children = { title, note, new StackPanel { Orientation = Orientation.Horizontal, Spacing = 18, Margin = new(0, 8, 0, 0), Children = { play, Look.Across(years) } } } };
        scroll.Content = new StackPanel { Children = { top, body, rows, new Border { Height = 40 } } }; Content = new Grid { Background = new SolidColorBrush(Ground), Children = { scroll } };
        scroll.ViewChanged += (_, _) => Moved?.Invoke(); rows.ElementPrepared += Look.RowReady; title.Text = "Your year"; _ = Load();
    }
    public void Show(int? y) { if (y is null || y == wanted) return; wanted = y; _ = Load(); }
    async Task Load()
    {
        var me = ++asked; var d = await Engine.Get("year" + (wanted is { } w ? "?y=" + w : ""), Wire.Default.YearData); if (me != asked || asleep) return;
        if (d is not { Error: null }) { note.Text = "The app's engine did not answer. Close the app and open it again."; return; }
        data = d; wanted = d.Year; title.Text = $"Your {d.Year}"; Look.Put(note, d.Hint); Look.Show(play, d.Slides.Count > 0); play.Content = d.Now ? "Play it so far" : "Play your year";
        if (years.Children.Count != d.Years.Count) { years.Children.Clear(); foreach (var y in d.Years) { var b = new RadioButton { Content = y.ToString(), Tag = y, GroupName = "year", Style = Look.Of("Pill") }; b.Click += (_, _) => { if (wanted == y) return; wanted = y; _ = Load(); }; years.Children.Add(b); } }
        foreach (RadioButton b in years.Children) b.IsChecked = (int)b.Tag == d.Year;
        foreach (var r in d.Rows) r.Ready(); Merge.Rows(lines, d.Rows); if (rows.ItemsSource is null) rows.ItemsSource = lines;
        body.Children.Clear(); if (d.Figures.Count > 0) body.Children.Add(ProfileView.Figures(d.Figures));
        else body.Children.Add(new TextBlock { Text = d.Now ? "Your year has just begun. What you finish, play, hear and learn shows up here by itself, and at the end it becomes a story you can play." : "No site has a date for anything in this year.", FontSize = 17, TextWrapping = TextWrapping.Wrap, MaxWidth = 620, HorizontalAlignment = HorizontalAlignment.Left });
        foreach (var l in d.Lists) body.Children.Add(Ask_(l));
        if (d.Months.Any(m => m.N > 0)) body.Children.Add(Months(d.Months));
        if (d.Genres.Count > 2) { var p = ProfileView.Part("What you went back to", "The kinds of everything you finished"); p.Width = 620; p.HorizontalAlignment = HorizontalAlignment.Left; foreach (var g in d.Genres) p.Children.Add(ProfileView.Bar(g.Label, g.Share, g.N.ToString("N0"))); body.Children.Add(p); }
        if (drawn != d.Year) { drawn = d.Year; Motion.Cascade(body.Children); }
    }
    /// Many titles on one day: only their owner knows whether they belong to the year.
    Border Ask_(YearList l)
    {
        var say = l.Asked ? l.In ? "They count for this year. The day itself does not." : "They do not count for this year." : "More than fits into a day, so this looks like a list you brought in. Did you really finish them in this year?";
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 3, Children = { new TextBlock { Text = $"{l.Hint} on {l.Title}", FontSize = 16, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap }, new TextBlock { Text = say, Style = Look.Of("Soft") } } };
        var acts = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(acts, 1);
        if (!l.Asked || !l.In) acts.Children.Add(Look.Button(l.Asked ? "Count them after all" : "Yes, count them", "Small", () => _ = Say(l, true))); if (!l.Asked || l.In) acts.Children.Add(Look.Button(l.Asked ? "Leave them out" : "No, leave them out", "Small", () => _ = Say(l, false)));
        return new() { Background = Look.Ink(0x10), CornerRadius = new(14), Padding = new(22, 18, 18, 18), Margin = new(0, 0, 0, -20), MaxWidth = 940, HorizontalAlignment = HorizontalAlignment.Left, Child = new Grid { ColumnSpacing = 28, ColumnDefinitions = { new() { Width = new(1, GridUnitType.Star) }, new() { Width = GridLength.Auto } }, Children = { words, acts } } };
    }
    async Task Say(YearList l, bool on) { if (await Engine.Post("year", new Ask { Op = "say", Id = l.Id, On = on }) is not { Ok: true }) { MainWindow.Now.Say("That did not work. Try again."); return; } await Load(); (play.Visibility == Visibility.Visible ? play : years.Children.OfType<Control>().FirstOrDefault())?.Focus(MainWindow.How); }

    static StackPanel Months(List<Figure> all)
    {
        var p = ProfileView.Part("Month by month", "On how many days something happened"); var said = new TextBlock { Style = Look.Of("Soft"), FontSize = 14.5, MinHeight = 22 }; var top = all.MaxBy(m => m.N)!; void Tell(Figure m) => said.Text = $"{m.Label}: {(m.Hint == "" ? "nothing yet" : m.Hint)}"; Tell(top);
        var g = new Grid { ColumnSpacing = 8, Height = 190 };
        for (var i = 0; i < all.Count; i++)
        {
            var m = all[i]; g.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) }); var bar = new Border { Height = m.N == 0 ? 3 : 8 + 136 * m.Share, CornerRadius = new(5), Background = m.N == 0 ? Look.Ink(0x1C) : Prefs.Brush, VerticalAlignment = VerticalAlignment.Bottom, Margin = new(0, 0, 0, 30) }; if (m.N > 0) Motion.Grow(bar, true, 80 + i * 35);
            var b = new Button { Style = Look.Of("TileButton"), HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch, UseSystemFocusVisuals = true, CornerRadius = new(6),
                Content = new Grid { Background = Look.Ink(0), Children = { bar, new TextBlock { Text = m.Label, FontSize = 13, Opacity = 0.75, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom } } } };
            AutomationProperties.SetName(b, $"{m.Label}: {(m.Hint == "" ? "nothing" : m.Hint)}"); b.PointerEntered += (_, _) => Tell(m); b.GotFocus += (_, _) => Tell(m); b.Click += (_, _) => Tell(m); Grid.SetColumn(b, i); g.Children.Add(b);
        }
        p.Children.Add(new Grid { ColumnDefinitions = { new() { Width = new(860, GridUnitType.Star), MaxWidth = 860 }, new() { Width = new(0.001, GridUnitType.Star) } }, Children = { g } }); p.Children.Add(said); return p;       // it keeps to the left edge of the page
    }
    public Task Fresh() => Load();
    public void Land() => (play.Visibility == Visibility.Visible ? play : years.Children.OfType<Control>().FirstOrDefault())?.Focus(MainWindow.How);
    public void Sleep() { if (asleep) return; asleep = true; asked++; wasAt = scroll.VerticalOffset; rows.ItemsSource = null; }
    public async void Wake() { if (!asleep) return; asleep = false; await Load(); UpdateLayout(); scroll.ChangeView(null, wasAt, null, true); }
}
