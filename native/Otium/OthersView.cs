using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;
using Windows.UI;

namespace Otium;

/// Somebody else's profile, as they chose to show it. What stands on it opens here like any other title.
public sealed partial class OthersView : UserControl, IScreen
{
    readonly ScrollViewer scroll = new() { HorizontalScrollMode = ScrollMode.Disabled, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, IsTabStop = false };
    readonly StackPanel body = new() { Spacing = 34, Margin = new(0, 36, 0, 0) }; readonly ProfileHead head = new(false); readonly Grid root = new();
    readonly TextBlock message = new() { FontSize = 17, TextWrapping = TextWrapping.Wrap, MaxWidth = 520, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Center };
    readonly Waiting wait = Waiting.Rows("tall", "tall"); readonly List<(ItemsRepeater On, Row Row)> rows = []; readonly List<Grid> halves = []; string made = ""; readonly Tile from; readonly Button copy;
    OtherData? data; bool asleep; double wasAt;
    public Color Ground => head.Ground;
    public double Down => scroll.VerticalOffset;
    public event Action? Moved;

    public OthersView(Tile t)
    {
        from = t; var all = new StackPanel(); foreach (var x in new UIElement[] { head, body, wait, new Border { Height = 40 } }) all.Children.Add(x);
        head.Doors.Children.Add(copy = Look.Button("Copy the link", "Act", () => { if (data is not { Link: { Length: > 0 } link }) return; var p = new DataPackage(); p.SetText(link); Clipboard.SetContent(p); MainWindow.Now.Say("The link is copied"); }));
        head.Doors.Children.Add(Look.Button("Open in the browser", "Act", () => Look.Browse(data?.Link))); head.Doors.Children.Add(Look.Button("Report", "Act", () => Look.Browse(data?.Report)));
        head.Painted += () => { root.Background = new SolidColorBrush(head.Ground); Moved?.Invoke(); }; head.SizeChanged += (_, _) => Moved?.Invoke(); Look.Show(head, false);
        scroll.Content = all; root.Background = new SolidColorBrush(Ground); root.Children.Add(scroll); root.Children.Add(message); Content = root;
        scroll.ViewChanged += (_, _) => Moved?.Invoke(); SizeChanged += (_, _) => { foreach (var g in halves) Fold(g); }; _ = Load();
    }
    async Task Load()
    {
        if (data is null) { wait.Margin = new(0, 96, 0, 0); wait.Show(); }
        var d = await Engine.Get("person?key=" + Uri.EscapeDataString(from.Key ?? ""), Wire.Default.OtherData); wait.Done();
        if (d is not { Error: null }) { if (data is null) message.Text = d?.Error ?? "The app's engine did not answer. Try again."; return; }
        var first = data is null; data = d; message.Text = ""; Look.Show(head, true); Look.Show(head.Doors.Children[2], !d.Own); if (!asleep) await Top(d);
        Lay(d);
        if (first) DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, Land);
    }
    /// The same parts as before keep their place, and only what is on the shelves changes. Otherwise the page is made anew.
    void Lay(OtherData d)
    {
        var shape = string.Join('|', d.Parts.Select(p => p.Kind == "row" ? "row " + p.Row!.Title : p.Kind + string.Concat(p.Figures.Select(f => f.Label + f.N)) + p.Count)); var fresh = d.Parts.Where(p => p.Row is not null).Select(p => p.Row!.Ready()).ToList();
        if (shape == made && fresh.Count == rows.Count) { for (var i = 0; i < fresh.Count; i++) rows[i].Row.Take(fresh[i]); return; }
        made = shape; Empty(); rows.Clear(); halves.Clear(); body.Children.Clear(); Grid? two = null;
        foreach (var p in d.Parts)
        {
            if (p.Kind is "bars" or "rates")
            {
                if (two is null || two.Children.Count == 2) { two = new Grid { ColumnSpacing = 72, RowSpacing = 34, Margin = new(56, 0, 56, 0) }; for (var i = 0; i < 2; i++) { two.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) }); two.RowDefinitions.Add(new() { Height = GridLength.Auto }); } halves.Add(two); body.Children.Add(two); }
                two.Children.Add(p.Kind == "rates" ? ProfileView.Ratings(new ProfileData { Hist = p.Hist, Average = p.Average, Rated = p.Count }, p.Title) : Bars(p)); Fold(two); continue;
            }
            two = null;
            if (p.Row is { } r) { var on = new ItemsRepeater { ItemTemplate = Look.RowT, Layout = new Shelving(), Margin = new(0, 0, 0, -24) }; on.ElementPrepared += Look.RowReady; rows.Add((on, r)); if (!asleep) on.ItemsSource = new List<Row> { r }; body.Children.Add(on); }
            else if (p.Kind == "rarest") body.Children.Add(Rarest(p));
            else { var n = (FrameworkElement)ProfileView.Figures(p.Figures); n.Margin = new(56, 0, 56, 0); body.Children.Add(n); }
        }
        if (d.Parts.Count == 0) body.Children.Add(new TextBlock { Text = $"{d.Name} has not put anything here yet.", FontSize = 16, Opacity = 0.8, TextWrapping = TextWrapping.Wrap, Margin = new(56, 0, 56, 0) });
    }
    void Empty() { foreach (var (on, _) in rows) on.ItemsSource = null; }
    void Fold(Grid g) { var narrow = ActualWidth is > 0 and < 940; for (var i = 0; i < g.Children.Count; i++) { var e = (FrameworkElement)g.Children[i]; Grid.SetColumn(e, narrow ? 0 : i); Grid.SetRow(e, narrow ? i : 0); Grid.SetColumnSpan(e, narrow ? 2 : 1); } }
    static StackPanel Bars(OtherPart p) { var all = ProfileView.Part(p.Title, null); foreach (var g in p.Figures) all.Children.Add(ProfileView.Bar(g.Label, g.Share, g.N.ToString("N0"))); return all; }
    static StackPanel Rarest(OtherPart p)
    {
        var all = ProfileView.Part(p.Title, null); all.Margin = new(56, 0, 56, 0); var grid = new VariableSizedWrapGrid { Orientation = Orientation.Horizontal, ItemWidth = 360, ItemHeight = 76 }; grid.SizeChanged += (_, e) => { var wide = Math.Floor(e.NewSize.Width / Math.Max(1, Math.Floor(e.NewSize.Width / 330))); if (Math.Abs(grid.ItemWidth - wide) > 1) grid.ItemWidth = wide; };
        foreach (var t in p.Tiles)
        {
            var line = new Grid { ColumnSpacing = 14, Margin = new(0, 0, 36, 0) }; foreach (var w in new[] { GridLength.Auto, new(1, GridUnitType.Star), GridLength.Auto }) line.ColumnDefinitions.Add(new() { Width = w });
            var frame = new Border { Width = 52, Height = 52, CornerRadius = new(6), Background = Look.Ink(0x14), VerticalAlignment = VerticalAlignment.Center }; _ = Sign(frame, t.Poster);
            var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { new TextBlock { Text = t.Title, FontSize = 14.5, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis }, new TextBlock { Text = t.Sub ?? "", Style = Look.Of("Soft"), FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap } } };
            var share = new TextBlock { Text = t.Meta ?? "", FontFamily = Look.Poster, FontSize = 25, VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(words, 1); Grid.SetColumn(share, 2);
            line.Children.Add(frame); line.Children.Add(words); line.Children.Add(share); ToolTipService.SetToolTip(line, $"{t.Title}: {t.Meta} of players have it"); if (t.Theirs is null) { grid.Children.Add(line); continue; }
            line.Margin = new(0); t.Shape = "badge"; var way = new Button { Style = Look.Of("Act"), Background = Look.Ink(0), Height = 68, CornerRadius = new(10), Content = line, Padding = new(8, 6, 12, 6), Margin = new(-8, 0, 20, 0), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Center }; Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(way, $"{t.Title}, {t.Sub}, {t.Meta} of players have it"); way.Click += (_, _) => MainWindow.Now.Page(t); grid.Children.Add(way);
        }
        all.Children.Add(grid); return all;
    }
    static async Task Sign(Border on, string? url) { if (url is not null && await Art.File_(url, first: true) is { } file) on.Background = new ImageBrush { Stretch = Stretch.UniformToFill, ImageSource = Art.Fill(file, 52, 52) }; }
    async Task Top(OtherData d) => await head.Show(new ProfileData { Name = d.Name, Bio = d.Bio, Art = d.Art, Line = d.Line }, d.Pic);
    public Task Fresh() => Load();
    public void Land() { if (data is not null && scroll.VerticalOffset < 1) copy.Focus(FocusState.Programmatic); }
    public void Sleep() { asleep = true; wasAt = scroll.VerticalOffset; Empty(); head.Sleep(); }
    public void Wake() { if (!asleep) return; asleep = false; if (data is { } d) _ = Top(d); foreach (var (on, r) in rows) on.ItemsSource = new List<Row> { r }; UpdateLayout(); scroll.ChangeView(null, wasAt, null, true); }
}
