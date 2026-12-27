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
    readonly StackPanel body = new() { Margin = new(56, 40, 56, 30) }; readonly ProfileHead head = new(false); readonly Grid root = new();
    readonly ItemsRepeater rows = new() { ItemTemplate = Look.RowT, VerticalCacheLength = 0.5, Layout = new Shelving() };
    readonly TextBlock message = new() { FontSize = 17, TextWrapping = TextWrapping.Wrap, MaxWidth = 520, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Center };
    readonly Waiting wait = Waiting.Rows("tall", "tall"); readonly System.Collections.ObjectModel.ObservableCollection<Row> lines = []; readonly Tile from; readonly Button copy;
    OtherData? data; bool asleep; double wasAt;
    public Color Ground => head.Ground;
    public double Down => scroll.VerticalOffset;
    public event Action? Moved;

    public OthersView(Tile t)
    {
        from = t; var all = new StackPanel(); foreach (var x in new UIElement[] { head, body, rows, wait, new Border { Height = 40 } }) all.Children.Add(x);
        head.Doors.Children.Add(copy = Look.Button("Copy the link", "Act", () => { if (data is not { Link: { Length: > 0 } link }) return; var p = new DataPackage(); p.SetText(link); Clipboard.SetContent(p); MainWindow.Now.Say("The link is copied"); }));
        head.Doors.Children.Add(Look.Button("Open in the browser", "Act", () => Look.Browse(data?.Link))); head.Doors.Children.Add(Look.Button("Report", "Act", () => Look.Browse(data?.Report)));
        head.Painted += () => { root.Background = new SolidColorBrush(head.Ground); Moved?.Invoke(); }; head.SizeChanged += (_, _) => Moved?.Invoke(); Look.Show(head, false);
        scroll.Content = all; root.Background = new SolidColorBrush(Ground); root.Children.Add(scroll); root.Children.Add(message); Content = root;
        scroll.ViewChanged += (_, _) => Moved?.Invoke(); rows.ElementPrepared += Look.RowReady; _ = Load();
    }
    async Task Load()
    {
        if (data is null) { wait.Margin = new(0, 96, 0, 0); wait.Show(); }
        var d = await Engine.Get("person?key=" + Uri.EscapeDataString(from.Key ?? ""), Wire.Default.OtherData); wait.Done();
        if (d is not { Error: null }) { if (data is null) message.Text = d?.Error ?? "The app's engine did not answer. Try again."; return; }
        var first = data is null; data = d; message.Text = ""; Look.Show(head, true); Look.Show(head.Doors.Children[2], !d.Own); if (!asleep) await Top(d);
        foreach (var r in d.Rows) r.Ready(); Merge.Rows(lines, d.Rows); if (!asleep && rows.ItemsSource is null) rows.ItemsSource = lines;
        body.Children.Clear(); Look.Show(body, d.Stats.Count > 0 || d.Rows.Count == 0); if (d.Stats.Count > 0) body.Children.Add(ProfileView.Figures(d.Stats)); else if (d.Rows.Count == 0) body.Children.Add(new TextBlock { Text = $"{d.Name} has not put anything here yet.", FontSize = 16, Opacity = 0.8, TextWrapping = TextWrapping.Wrap });
        if (first) DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, Land);
    }
    async Task Top(OtherData d) => await head.Show(new ProfileData { Name = d.Name, Bio = d.Bio, Art = d.Art, Line = d.Line }, d.Pic);
    public Task Fresh() => Load();
    public void Land() { if (data is not null && scroll.VerticalOffset < 1) copy.Focus(FocusState.Programmatic); }
    public void Sleep() { asleep = true; wasAt = scroll.VerticalOffset; rows.ItemsSource = null; head.Sleep(); }
    public void Wake() { if (!asleep) return; asleep = false; if (data is { } d) _ = Top(d); rows.ItemsSource = lines; UpdateLayout(); scroll.ChangeView(null, wasAt, null, true); }
}
