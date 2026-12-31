using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace Otium;

/// What Otium told you, newest first, with more room than the sheet under the bell has (`NoticeList` draws both).
public sealed partial class NoticesView : UserControl, IScreen
{
    readonly ScrollViewer scroll = new() { HorizontalScrollMode = ScrollMode.Disabled, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, IsTabStop = false };
    public readonly NoticeList List; readonly StackPanel acts = new() { Orientation = Orientation.Horizontal, Spacing = 10 };
    readonly TextBlock about = new() { Style = Look.Of("Soft"), FontSize = 15 }, gone = new() { Style = Look.Of("Soft"), VerticalAlignment = VerticalAlignment.Center }; readonly Button read, clear, back, choose; bool asleep, on; int asked; double wasAt; string drawn = "";
    public Color Ground => Prefs.Room;
    public double Down => scroll.VerticalOffset;
    public event Action? Moved;
    public bool Has(NoticeList l) => l == List;

    public NoticesView()
    {
        List = new(false, () => !asleep) { Changed = Say, Empty = () => (back!.Visibility == Visibility.Visible ? back : choose!).Focus(MainWindow.How) }; List.Body.Margin = new(56, 30, 56, 60); List.Body.MaxWidth = 940;
        choose = Look.Button("Choose what you hear about", "Small", () => MainWindow.Now.Settings("tell")); read = Look.Button("Read all", "Small", () => _ = List.ReadAll()); clear = Look.Button("Clear all", "Small", () => _ = List.Clear()); back = Look.Button("Undo", "Small", () => _ = List.Undo());
        foreach (var x in new UIElement[] { choose, read, clear, gone, back }) { Look.Show(x, x == choose); acts.Children.Add(x); }
        var top = new StackPanel { Margin = new(56, 62, 56, 0), Spacing = 8, Children = { new TextBlock { Text = "Notifications", FontFamily = Look.Poster, FontSize = 54 }, about, new Border { Height = 6 }, Look.Across(acts) } };
        // The list keeps to the left edge of the page: a short line of text in the middle of a wide window belongs to nothing.
        var hold = new Grid(); hold.ColumnDefinitions.Add(new() { Width = new(1052, GridUnitType.Star), MaxWidth = 1052 }); hold.ColumnDefinitions.Add(new() { Width = new(0.001, GridUnitType.Star) }); hold.Children.Add(List.Body);
        scroll.Content = new StackPanel { Children = { top, hold } }; Content = new Grid { Background = new SolidColorBrush(Ground), Children = { scroll } }; scroll.ViewChanged += (_, _) => Moved?.Invoke(); _ = Load();
    }
    async Task Load()
    {
        var me = ++asked; var d = await Engine.Get("notices", Wire.Default.NoticeData); if (me != asked || asleep) return;
        if (d is not { Error: null }) { about.Text = "The app's engine did not answer. Close the app and open it again."; return; }
        var stamp = $"{d.Tell.On}|{string.Join(",", d.Items.Select(n => n.Id + n.Read + n.Over))}"; if (stamp == drawn) return; on = d.Tell.On; choose.Style = Look.Of(on ? "Small" : "Lead"); List.Fill(d.Items); drawn = stamp;
    }
    void Say()
    {
        about.Text = !on ? "Otium can tell you when a game is given away, when a game you want gets cheaper, when the next episode is out, and a few things more. You choose which. It is quiet until you switch it on."
            : List.Count == 0 ? "Nothing here. When there is something to tell, Windows shows it and it is kept here." : "The last sixty days. A click leads to what it is about, and the X takes it out.";
        Look.Show(read, List.Unread > 0); Look.Show(clear, List.Count > 0); Look.Show(back, List.Gone is not null); Look.Put(gone, List.Gone); drawn = "";
    }

    public Task Fresh() => Load();
    public void Land() => choose.Focus(MainWindow.How);
    public void Sleep() { if (asleep) return; asleep = true; asked++; wasAt = scroll.VerticalOffset; List.Sleep(); drawn = ""; }
    public async void Wake() { if (!asleep) return; asleep = false; await Load(); UpdateLayout(); scroll.ChangeView(null, wasAt, null, true); }
}
