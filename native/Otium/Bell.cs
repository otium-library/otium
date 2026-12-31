using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Shapes;
using Windows.System;

namespace Otium;

/// The messages by day, as the sheet under the bell and the page of notifications show them. A click leads to what a message is about; its X, Delete or X on a controller takes it out.
/// Opening the list reads nothing: the number on the bell is what is left, until you read it, open it or take it out.
public sealed partial class NoticeList(bool small, Func<bool> awake)
{
    sealed class Line { public required Notice N; public required Grid Row; public required Button Open, Off; public required Ellipse Dot; public required StackPanel Day; }
    readonly List<Line> lines = []; static TransitionCollection? Glide => Look.Motion ? [new RepositionThemeTransition()] : null;
    public readonly StackPanel Body = new() { Spacing = small ? 16 : 34, ChildrenTransitions = Glide };
    /// What was taken out last, in words, as long as it can come back.
    public string? Gone { get; private set; }
    public int Count => lines.Count; public int Unread => lines.Count(l => New(l.N)); static bool New(Notice n) => !n.Read && !n.Over;
    /// Something changed: the heading and the buttons around the list are the business of whoever shows it.
    public Action? Changed;

    public void Fill(List<Notice> all)
    {
        lines.Clear(); Body.Children.Clear();
        foreach (var day in all.GroupBy(n => n.When))
        {
            var p = new StackPanel { Spacing = 2, ChildrenTransitions = Glide, Children = { small ? new TextBlock { Text = day.Key, Style = Look.Of("Soft"), FontSize = 13, Margin = new(10, 0, 0, 4) } : new TextBlock { Text = day.Key, Style = Look.Of("Head"), Margin = new(0, 0, 0, 8) } } };
            foreach (var n in day) { var l = Make(n, p); lines.Add(l); p.Children.Add(l.Row); } Body.Children.Add(p);
        }
        Changed?.Invoke();
    }
    public void Sleep() { lines.Clear(); Body.Children.Clear(); }
    public Control? First => lines.FirstOrDefault()?.Open;

    Line Make(Notice n, StackPanel day)
    {
        double wide = small ? 40 : 52, tall = n.Medium == "music" ? wide : small ? 56 : 74;
        var g = new Grid { ColumnSpacing = small ? 13 : 18 }; foreach (var w in new[] { new GridLength(wide), new(1, GridUnitType.Star) }) g.ColumnDefinitions.Add(new() { Width = w });
        var frame = new Grid { Width = wide, Height = tall, CornerRadius = new(6), Background = Look.Ink(0x16), VerticalAlignment = VerticalAlignment.Center, Children = { new FontIcon { Glyph = Sign(n.Kind), FontSize = small ? 16 : 18, Opacity = 0.8 } }, Opacity = n.Over ? 0.5 : 1 };
        var pic = new Image { Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; frame.Children.Add(pic); _ = Paint(); async Task Paint() { if (await Art.Load(n.Poster ?? n.Wide, (int)wide * 2, awake, tall * 2) is { } b) { pic.Source = b; Motion.FadeIn(pic); } }
        var name = new TextBlock { Text = n.Title, FontSize = small ? 14.5 : 15.5, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap }; var more = new TextBlock { Text = n.Over ? "This is over." : n.Text, Style = Look.Of("Soft"), FontSize = small ? 13 : 13.5, FontWeight = Microsoft.UI.Text.FontWeights.Normal };
        if (small) { name.MaxLines = 2; more.MaxLines = 2; name.TextTrimming = more.TextTrimming = TextTrimming.CharacterEllipsis; }
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = small ? 2 : 3, Children = { name, more } }; Grid.SetColumn(words, 1); g.Children.Add(frame); g.Children.Add(words);
        var open = new Button { Style = Look.Of("Item"), Height = double.NaN, MinHeight = small ? 72 : 94, Padding = new(small ? 10 : 12, small ? 8 : 10, 30, small ? 8 : 10), CornerRadius = new(12), Content = g }; open.Click += (_, _) => { MainWindow.Now.Bell(false); _ = Tell.Open(n.Id); };
        var off = new Button { Style = Look.Of("Icon"), Content = "\uE711", Width = small ? 28 : 32, Height = small ? 28 : 32, FontSize = 10, CornerRadius = new(16), Background = Look.Ink(0), VerticalAlignment = VerticalAlignment.Center }; ToolTipService.SetToolTip(off, "Dismiss"); AutomationProperties.SetName(off, "Dismiss: " + n.Title);
        var dot = new Ellipse { Width = 8, Height = 8, Fill = new SolidColorBrush(MainWindow.Red), IsHitTestVisible = false, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 12, 0) };
        var row = new Grid { ColumnSpacing = 4, Margin = small ? new() : new(-12, 0, -12, 0), ColumnDefinitions = { new() { Width = new(1, GridUnitType.Star) }, new() { Width = GridLength.Auto } }, Children = { open, dot, off } }; Grid.SetColumn(off, 1);       // beside it, not on it: the arrows reach only what stands apart
        var l = new Line { N = n, Row = row, Open = open, Off = off, Dot = dot, Day = day }; Mark(l);
        off.Click += (_, _) => _ = Drop(l); row.KeyDown += (_, e) => { if (e.Key != VirtualKey.Delete) return; e.Handled = true; _ = Drop(l); }; return l;
    }
    static void Mark(Line l) { Look.Show(l.Dot, New(l.N)); AutomationProperties.SetName(l.Open, $"{(New(l.N) ? "New: " : "")}{l.N.Title}. {(l.N.Over ? "This is over." : l.N.Text)}"); }

    /// The message with the keyboard or the controller on it.
    public bool On(object? at) => lines.Any(l => l.Open == at || l.Off == at);
    public void DropAt(object? at) { if (lines.FirstOrDefault(l => l.Open == at || l.Off == at) is { } l) _ = Drop(l); }
    async Task Drop(Line l)
    {
        var i = lines.IndexOf(l); if (i < 0) return; if (await Do("drop", l.N.Id) is null) return; i = lines.IndexOf(l); if (i < 0) return;
        var (x, held) = (l.Off.FocusState != FocusState.Unfocused, l.Off.FocusState != FocusState.Unfocused || l.Open.FocusState != FocusState.Unfocused); lines.RemoveAt(i);
        var next = lines.Count > 0 ? lines[Math.Min(i, lines.Count - 1)] : null; if (held && next is not null) (x ? next.Off : next.Open).Focus(MainWindow.How);       // before the row goes, or Windows puts the keyboard somewhere else
        l.Day.Children.Remove(l.Row); if (l.Day.Children.Count == 1) Body.Children.Remove(l.Day); Gone = "Dismissed"; Changed?.Invoke(); if (held && next is null) Empty?.Invoke();
    }
    /// The last one went, and with it the place of the keyboard.
    public Action? Empty;
    public async Task ReadAll() { if (await Do("read") is null) return; foreach (var l in lines) { l.N.Read = true; Mark(l); } Changed?.Invoke(); }
    public async Task Clear() { var n = lines.Count; if (await Do("clear") is null) return; Sleep(); Gone = n == 1 ? "1 message cleared" : $"{n:N0} messages cleared"; Changed?.Invoke(); Empty?.Invoke(); }
    /// What went last comes back.
    public async Task Undo() { if (await Do("back") is null) return; Gone = null; if (await Engine.Get("notices", Wire.Default.NoticeData) is { Error: null } d) Fill(d.Items); First?.Focus(MainWindow.How); }
    async Task<NoticeAnswer?> Do(string op, string? id = null)
    {
        if (await Engine.Post("notices", new Ask { Op = op, Id = id }, Wire.Default.NoticeAnswer) is not { Ok: true } a) { MainWindow.Now.Say("That did not work. Try again."); return null; }
        MainWindow.Now.Left(a.Unread, this); return a;
    }
    static string Sign(string kind) => kind switch { "free" => "\uE719", "deals" => "\uE8EC", "updates" => "\uE789", "episodes" => "\uE7F4", "music" => "\uE8D6", "marks" => "\uE734", "home" => "\uE80F", _ => "\uE787" };
}

/// The bell in the bar: how many messages are left, and the sheet with them.
public sealed partial class MainWindow
{
    /// The one red of Otium, in both themes: something waits for you. White on it can be read.
    public static readonly Windows.UI.Color Red = Windows.UI.Color.FromArgb(255, 0xD6, 0x21, 0x2E);
    Flyout? ringing; NoticeList? told; bool asking;

    /// The number on the bell. A page of notifications that did not cause the change draws itself anew.
    public void Left(int n, NoticeList? by = null)
    {
        State.News = n; Look.Show(BellCount, n > 0); BellNumber.Text = n > 99 ? "99+" : $"{n}"; AutomationProperties.SetName(BellButton, n > 0 ? $"Notifications, {n:N0} new" : "Notifications");
        if (by is not null && view is NoticesView v && !v.Has(by)) _ = v.Fresh();
    }
    void OnBell(object sender, RoutedEventArgs e) => Bell(true);
    public async void Bell(bool open)
    {
        if (!open) { ringing?.Hide(); return; } if (asking || ringing is not null) return; asking = true;
        var d = await Engine.Get("notices", Wire.Default.NoticeData); asking = false; if (d is not { Error: null }) { Say("The app's engine did not answer. Close the app and open it again."); return; }
        var up = true; var list = told = new NoticeList(true, () => up); var all = new Fit { Width = 392, Spacing = 12, XYFocusKeyboardNavigation = XYFocusKeyboardNavigationMode.Enabled };
        var read = Look.Button("Read all", "Link", () => _ = list.ReadAll()); var clear = Look.Button("Clear all", "Link", () => _ = list.Clear());
        var title = new TextBlock { Text = "Notifications", Style = Look.Of("Head"), VerticalAlignment = VerticalAlignment.Center }; var acts = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Children = { read, clear } };
        var about = new TextBlock { Style = Look.Of("Soft"), Margin = new(10, 6, 10, 10) }; var start = Look.Button("Choose what you hear about", "Lead", () => { Bell(false); Settings("tell"); }); start.Margin = new(10, 0, 0, 10); start.HorizontalAlignment = HorizontalAlignment.Left;
        var roll = new ScrollViewer { Content = list.Body, HorizontalScrollMode = ScrollMode.Disabled, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, IsTabStop = false, Padding = new(0, 0, 14, 0), Margin = new(0, 0, -14, 0), MaxHeight = Math.Max(180, Math.Min(500, Root.ActualHeight - 220)) };
        var gone = new TextBlock { Style = Look.Of("Soft"), FontSize = 13.5, VerticalAlignment = VerticalAlignment.Center }; var back = Look.Button("Undo", "Link", () => _ = list.Undo()); var undo = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Margin = new(10, 0, 0, 0), Children = { gone, back } };
        var see = Look.Button("See all", "Link", () => { Bell(false); Notices(); }); var set = new Button { Style = Look.Of("Icon"), Content = "\uE713", FontSize = 14, Background = Look.Ink(0) }; ToolTipService.SetToolTip(set, "Choose what you hear about"); AutomationProperties.SetName(set, "Choose what you hear about"); set.Click += (_, _) => { Bell(false); Settings("tell"); };
        var foot = new Grid { Children = { undo, new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, HorizontalAlignment = HorizontalAlignment.Right, Children = { see, set } } } };
        foreach (var x in new UIElement[] { new Grid { Margin = new(10, 0, 0, 0), Children = { title, acts } }, about, start, roll, new Border { Height = 1, Background = Look.Ink(0x1C) }, foot }) all.Children.Add(x);
        list.Changed = () =>
        {
            Look.Show(read, list.Unread > 0); Look.Show(clear, list.Count > 0); Look.Show(roll, list.Count > 0); Look.Show(see, list.Count > 0); Look.Show(start, !d.Tell.On); Look.Show(undo, list.Gone is not null); gone.Text = list.Gone ?? "";
            Look.Put(about, !d.Tell.On ? "Otium can tell you about free games, sales, new episodes and more. It is quiet until you switch it on." : list.Count == 0 ? "Nothing here. When there is something to tell, it shows up here." : null);
        };
        list.Empty = () => (list.Gone is not null ? back : set).Focus(How); list.Fill(d.Items); Left(d.Tell.On ? list.Unread : 0);
        var fly = ringing = Tiers.Sheet(BellButton, all, 440, () => list.First ?? (d.Tell.On ? set : start), FlyoutPlacementMode.BottomEdgeAlignedRight); all.RequestedTheme = Prefs.Theme;
        fly.Closed += (_, _) => { up = false; if (ringing == fly) (ringing, told) = (null, null); };
    }
    /// The list the keyboard or the controller stands in, in the sheet or on the page.
    NoticeList? Told(object? at) => told is { } t && t.On(at) ? t : view is NoticesView v && v.List.On(at) ? v.List : null;
}
