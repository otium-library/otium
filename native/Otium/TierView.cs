using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.System;
using Windows.UI;

namespace Otium;

/// What all screens of the tier lists share: the six rows and their colours, the row of letters, and the small sheet with every list.
public static class Tiers
{
    /// Pale enough to carry dark letters on a light and on a dark page. The letter always stands on the colour, so nobody has to tell them apart by it.
    public static readonly (string Name, Color Ground)[] All = [("S", Prefs.Read("#FF8A8A")), ("A", Prefs.Read("#FFBE7F")), ("B", Prefs.Read("#FFDD80")), ("C", Prefs.Read("#F4F28A")), ("D", Prefs.Read("#B9EE8F")), ("F", Prefs.Read("#8FC4FF"))];
    /// The row under F: in the list, without a tier yet. Grey, because it says nothing about a title.
    public const string Loose = "U"; public static Color Grey => Prefs.Read("#C9C7D1");
    public static string Word(string row) => row == Loose ? "Unranked" : "Tier " + row;
    public static string Told(int n, int left) => Count(n) + (left > 0 && n > 0 ? left == n ? "  \u00B7  none ranked yet" : $"  \u00B7  {left:N0} unranked" : "");
    public static string Count(int n) => n == 0 ? "Empty" : n == 1 ? "1 title" : $"{n:N0} titles";

    static Flyout? open;
    /// The controller's way back closes the sheet, not the page behind it.
    public static bool Shut() { if (open is not { } fly) return false; open = null; fly.Hide(); return true; }
    internal static Flyout Sheet(FrameworkElement at, UIElement inside, double wide, Func<Control?> first, FlyoutPlacementMode place = FlyoutPlacementMode.Bottom)
    {
        var fly = new Flyout { Content = inside, Placement = place, FlyoutPresenterStyle = new Style(typeof(FlyoutPresenter)) { BasedOn = Look.Of("Sheet"), Setters = { new Setter(FrameworkElement.RequestedThemeProperty, Prefs.Theme), new Setter(FrameworkElement.MaxWidthProperty, wide), new Setter(Control.PaddingProperty, new Thickness(18)) } } };
        if (inside is Fit) foreach (var off in new[] { new Setter(ScrollViewer.VerticalScrollModeProperty, ScrollMode.Disabled), new Setter(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled) }) fly.FlyoutPresenterStyle.Setters.Add(off);      // its list scrolls, not the sheet around it
        fly.Opened += (_, _) => first()?.Focus(at is Control { FocusState: FocusState.Pointer } ? MainWindow.How : FocusState.Keyboard); fly.Closed += (_, _) => { if (open == fly) open = null; };
        open = fly; fly.ShowAt(at); return fly;
    }

    /// S to F as small buttons, and one that puts it into the list without a tier. The one a title is in is filled; pressing it again takes the title out. `Mark` shows another one.
    public static (StackPanel Line, Action<string> Mark) Letters(string title, string now, Action<string> choose, double size = 34)
    {
        var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, XYFocusKeyboardNavigation = XYFocusKeyboardNavigationMode.Enabled }; var marks = new List<Action>();
        foreach (var (name, ground) in All.Append((Loose, Grey)))
        {
            var loose = name == Loose; var word = new TextBlock { Text = loose ? "+" : name, FontFamily = Look.Poster, FontSize = size * (loose ? 0.66 : 0.56), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 0, 3) };
            var bar = new Border { Height = 3, Background = new SolidColorBrush(ground), VerticalAlignment = VerticalAlignment.Bottom, CornerRadius = new(1.5), Margin = new(7, 0, 7, 4) };
            var b = new Button { Style = Look.Of("Act"), Width = size, Height = size, Padding = new(0), CornerRadius = new(9), FocusVisualMargin = new(-3), HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch, Content = new Grid { Children = { word, bar } } };
            var full = new SolidColorBrush(ground); var bare = Look.Ink(0x1F); var ink = new SolidColorBrush(Prefs.Light ? Prefs.Read("#17161B") : Prefs.Read("#FFFFFF")); var dark = new SolidColorBrush(Prefs.Dark);
            marks.Add(() => { var on = now == name; b.Background = on ? full : bare; b.Foreground = on ? dark : ink; Look.Show(bar, !on); var says = loose ? "unranked" : "tier " + name; AutomationProperties.SetName(b, on ? $"{title}: {says}, where it is now. Press to take it out" : $"{title}: {says}"); if (loose) ToolTipService.SetToolTip(b, on ? "Unranked. Press to take it out" : now == "" ? "Put it in the list, rank it later" : "Back to unranked"); });
            b.Click += (_, _) => { now = now == name ? "" : name; foreach (var m in marks) m(); choose(now); }; Look.Press(b); line.Children.Add(b);
        }
        void Mark(string row) { now = row; foreach (var m in marks) m(); }
        Mark(now); return (line, Mark);
    }

    /// The way to move a cover without a mouse or a keyboard: the same letters, and a step to either side.
    public static void Move(FrameworkElement at, Tile t)
    {
        if (t.Seat is not { } seat) return; void Go(string to) { Shut(); seat(to); }
        var (letters, _) = Letters(t.Title, t.Tier ?? "", Go, 40); var steps = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { Look.Button("Move left", "Small", () => Go("<")), Look.Button("Move right", "Small", () => Go(">")), Look.Button("Take it out", "Small", () => Go("")) } };
        Sheet(at, new StackPanel { Spacing = 14, Children = { new TextBlock { Text = t.Title, Style = Look.Of("Head"), TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 330, HorizontalAlignment = HorizontalAlignment.Left }, letters, steps } }, 400, () => letters.Children.OfType<Control>().ElementAtOrDefault(Array.FindIndex(All, a => a.Name == t.Tier)) ?? (Control)letters.Children[t.Tier == Loose ? All.Length : 0]);
    }

    static TextBox Field(string holder) => new() { Style = Look.Of("Field"), PlaceholderText = holder, MaxLength = 80 };
    /// Asks for the name of a list. `go` answers with what is wrong, or null when it is done.
    public static void Name(FrameworkElement at, string head, string old, string yes, Func<string, Task<string?>> go)
    {
        var box = Field("For example: Christopher Nolan movies"); box.Text = old; box.Width = 320; AutomationProperties.SetName(box, "Name of the tier list"); var wrong = new TextBlock { FontSize = 13.5, Opacity = 0.86, Visibility = Visibility.Collapsed, TextWrapping = TextWrapping.Wrap };
        Flyout? fly = null; var busy = false; async void Done() { if (busy) return; busy = true; var bad = box.Text.Trim() == "" ? "Give it a name first." : await go(box.Text.Trim()); busy = false; Look.Put(wrong, bad); if (bad is null) fly?.Hide(); }
        var b = Look.Button(yes, "Lead", Done); b.HorizontalAlignment = HorizontalAlignment.Left; box.KeyDown += (_, e) => { if (e.Key == VirtualKey.Enter) { e.Handled = true; Done(); } }; box.TextChanged += (_, _) => Look.Put(wrong, null); box.SelectAll();
        fly = Sheet(at, new StackPanel { Spacing = 14, Children = { new TextBlock { Text = head, Style = Look.Of("Head") }, box, wrong, b } }, 400, () => box);
    }
    /// Makes a list, and says what is wrong if it could not.
    public static async Task<(string? Id, string? Wrong)> New(string name) => await Engine.Post("tiers", new Ask { Op = "new", Name = name }) is { } a ? a is { Ok: true, Id: { } id } ? (id, null) : (null, "That did not work: " + (a.Error ?? "try again") + ".") : (null, "That did not work. Try again.");

    static string Esc(string? s) => Uri.EscapeDataString(s ?? "");
    /// Every list, each with its own letters, for one title. It stays open: a title can stand in several lists.
    public static async void Choose(FrameworkElement at, string? id, string? key, string title, string kind)
    {
        var ask = id is not null ? "tiers?id=" + Esc(id) : $"tiers?key={Esc(key)}&kind={Esc(kind)}&title={Esc(title)}"; if (await Engine.Get(ask, Wire.Default.TierLists) is not { Error: null } d) { MainWindow.Now.Say("Your tier lists could not be read. Try again."); return; }
        if (!at.IsLoaded) return; Control? first = null; var rows = new StackPanel { Spacing = 14 }; var none = new TextBlock { Text = "You have no tier list yet. Give your first one a name.", FontSize = 14, Opacity = 0.8, TextWrapping = TextWrapping.Wrap };
        void Row(TierList l, bool top)
        {
            var note = new TextBlock { FontSize = 12.5, Opacity = Prefs.Soft }; void Tell() => note.Text = l.Row != "" ? $"{(l.Row == Loose ? "Unranked here" : "In tier " + l.Row)}  \u00B7  {Count(l.Count)}" : Count(l.Count); Tell(); Action<string>? mark = null;
            async void Put(string row)
            {
                var was = l.Row; if (row == was) return; l.Count += (row != "" ? 1 : 0) - (was != "" ? 1 : 0); l.Row = row; Tell();
                var a = await Engine.Post("tiers", new Ask { Op = "put", List = l.Id, Id = id, Key = id is null ? key : null, Tier = row });
                if (a is { Ok: true }) MainWindow.Now.Ranked(); else { l.Count -= (row != "" ? 1 : 0) - (was != "" ? 1 : 0); l.Row = was; mark!(was); Tell(); note.Text = a?.Error is { } e ? "That did not work: " + e : "That did not work. Try again."; }
            }
            var (letters, m) = Letters($"{l.Name}", l.Row, Put); mark = m; letters.VerticalAlignment = VerticalAlignment.Center;
            var line = new Grid { ColumnSpacing = 18, ColumnDefinitions = { new(), new() { Width = GridLength.Auto } }, Children = { new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { new TextBlock { Text = l.Name, FontSize = 15, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis }, note } }, letters } }; Grid.SetColumn(letters, 1); ToolTipService.SetToolTip(line.Children[0], l.Name);
            if (top) { rows.Children.Insert(0, line); Motion.Enter(line, 0, 12); } else rows.Children.Add(line); if (first is null || top) first = letters.Children[0] as Control;
        }
        foreach (var l in d.Lists) Row(l, false);
        var box = Field("Name of a new tier list"); AutomationProperties.SetName(box, "Name of a new tier list"); var busy = false; var wrong = new TextBlock { FontSize = 13, Opacity = 0.86, Visibility = Visibility.Collapsed };
        async void Make()
        {
            if (busy || box.Text.Trim() == "") { box.Focus(MainWindow.How); return; } busy = true; var name = box.Text.Trim(); var (made, bad) = await New(name); busy = false; Look.Put(wrong, bad); if (made is null) return;
            box.Text = ""; Look.Show(none, false); Row(new TierList { Id = made, Name = name }, true); MainWindow.Now.Ranked(); first?.Focus(MainWindow.How);
        }
        var make = Look.Button("Create", "Act", Make); box.KeyDown += (_, e) => { if (e.Key == VirtualKey.Enter) { e.Handled = true; Make(); } }; Look.Show(none, d.Lists.Count == 0);
        var foot = new Grid { ColumnSpacing = 10, ColumnDefinitions = { new(), new() { Width = GridLength.Auto } }, Children = { box, make } }; Grid.SetColumn(make, 1);
        Sheet(at, new Fit { Width = 490, Spacing = 16, Children = { new TextBlock { Text = title, Style = Look.Of("Head"), TextTrimming = TextTrimming.CharacterEllipsis }, none, new ScrollViewer { Content = rows, MaxHeight = 330, Padding = new(4, 4, 14, 4), Margin = new(-4, 0, -14, 0), Visibility = Visibility.Visible }, new Border { Height = 1, Background = Look.Ink(0x1C) }, foot, wrong } }, 550, () => first ?? box);
    }
}

/// One under the other, like a StackPanel, but never higher than there is room for: the list in it gets what the rest leaves, and is the only thing that scrolls.
public sealed partial class Fit : Panel
{
    public double Spacing;
    protected override Size MeasureOverride(Size room)
    {
        double wide = 0, tall = 0; var n = 0;
        foreach (var c in Children.OrderBy(c => c is ScrollViewer)) { if (c.Visibility == Visibility.Collapsed) continue; if (n++ > 0) tall += Spacing; c.Measure(new(room.Width, c is ScrollViewer ? Math.Max(0, room.Height - tall) : double.PositiveInfinity)); wide = Math.Max(wide, c.DesiredSize.Width); tall += c.DesiredSize.Height; }
        return new(wide, tall);
    }
    protected override Size ArrangeOverride(Size room) { var y = 0.0; foreach (var c in Children) if (c.Visibility == Visibility.Visible) { c.Arrange(new(0, y, room.Width, c.DesiredSize.Height)); y += c.DesiredSize.Height + Spacing; } return room; }
}

/// Parts of one size, as many beside each other as there is room for, together as wide as the page.
public sealed partial class Tiled : Panel
{
    public double Least = 344, Tall = 120, Gap = 12; int beside = 1; double wide;
    protected override Size MeasureOverride(Size room)
    {
        var w = double.IsInfinity(room.Width) ? 1200 : room.Width; beside = Math.Max(1, (int)((w + Gap) / (Least + Gap))); wide = Math.Max(0, (w - Gap * (beside - 1)) / beside);
        foreach (var c in Children) c.Measure(new(wide, Tall)); var lines = (Children.Count + beside - 1) / beside; return new(w, Math.Max(0, lines * (Tall + Gap) - Gap));
    }
    protected override Size ArrangeOverride(Size room) { for (var i = 0; i < Children.Count; i++) Children[i].Arrange(new(i % beside * (wide + Gap), i / beside * (Tall + Gap), wide, Tall)); return room; }
}

/// All your tier lists. Opened from your profile.
public sealed partial class TiersView : UserControl, IScreen
{
    readonly ScrollViewer scroll = new() { HorizontalScrollMode = ScrollMode.Disabled, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, IsTabStop = false };
    readonly Tiled board = new() { Least = 330, Tall = 186, Gap = 16, Margin = new(56, 26, 56, 44) }; readonly StackPanel empty = new() { Spacing = 20, Margin = new(56, 26, 56, 44), Visibility = Visibility.Collapsed }; readonly TextBlock message = new() { FontSize = 16, Opacity = 0.86, TextWrapping = TextWrapping.Wrap, MaxWidth = 640, HorizontalAlignment = HorizontalAlignment.Left };
    readonly Button make, start; int turn; bool asleep, landed; double wasAt; List<TierList> all = [];
    public Color Ground => Prefs.Room;
    public double Down => scroll.VerticalOffset;
    public event Action? Moved;

    public TiersView()
    {
        var title = new TextBlock { Text = "Tier lists", FontFamily = Look.Poster, FontSize = 54 }; AutomationProperties.SetHeadingLevel(title, AutomationHeadingLevel.Level1);
        make = Look.Button("Create a new tier list", "Lead", () => { }); start = Look.Button("Create a new tier list", "Lead", () => { }); foreach (var b in new[] { make, start }) b.Click += (_, _) => Ask(b);
        make.HorizontalAlignment = HorizontalAlignment.Right; make.VerticalAlignment = VerticalAlignment.Bottom; make.Margin = new(0, 0, 0, 8); start.HorizontalAlignment = HorizontalAlignment.Left; empty.Children.Add(message); empty.Children.Add(start); Look.Show(make, false);
        scroll.Content = new StackPanel { Children = { new Grid { Margin = new(56, 62, 56, 0), Children = { title, make } }, empty, board } };
        Content = new Grid { Background = new SolidColorBrush(Ground), Children = { scroll } }; scroll.ViewChanged += (_, _) => Moved?.Invoke(); _ = Load();
    }
    static void Ask(FrameworkElement at) => Tiers.Name(at, "New tier list", "", "Create", async name => { var (id, wrong) = await Tiers.New(name); if (id is not null) { MainWindow.Now.Ranked(); MainWindow.Now.TierFill(id, false); } return wrong; });
    async Task Load()
    {
        var me = ++turn; var d = await Engine.Get("tiers", Wire.Default.TierLists); if (me != turn) return;
        if (d is not { Error: null }) { message.Text = "Your tier lists could not be read. Go back and open them again."; Look.Show(empty, true); Look.Show(start, false); return; }
        all = d.Lists; message.Text = "Rank anything, any way you like: the films of one director, the games of one year, every season finale. Give a list a name, find its titles, and put each one into S, A, B, C, D or F."; Look.Show(empty, all.Count == 0); Look.Show(start, true); Look.Show(make, all.Count > 0); Draw();
        if (!landed) { landed = true; DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () => { if (!asleep) Land(); }); }
    }
    void Draw()
    {
        var held = XamlRoot is not null && FocusManager.GetFocusedElement(XamlRoot) is Button { Tag: string at } ? at : null; var first = board.Children.Count == 0; board.Children.Clear(); foreach (var l in all) board.Children.Add(Card(l)); if (first) Motion.Cascade(board.Children, 0, 18, 40);
        if (held is not null) (board.Children.OfType<Button>().FirstOrDefault(b => (string)b.Tag == held))?.Focus(MainWindow.How);
    }
    Button Card(TierList l)
    {
        var fan = new Grid { Height = 96, HorizontalAlignment = HorizontalAlignment.Left };
        for (var i = 0; i < Math.Min(4, l.Tiles.Count); i++)
        {
            var t = l.Tiles[i]; var img = new Image { Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; var name = Tag(t.Title, 10);
            var one = new Grid { Width = 64, Height = 96, CornerRadius = new(7), Background = new SolidColorBrush(Prefs.Light ? Prefs.Read("#DAD9E0") : Prefs.Read("#2B2B33")), HorizontalAlignment = HorizontalAlignment.Left, Margin = new(i * 72, 0, 0, 0), Children = { name, img } }; fan.Children.Add(one); _ = Paint(img, name, t, 64, 96);
        }
        if (l.Tiles.Count == 0) foreach (var (name, ground) in Tiers.All) fan.Children.Add(new Border { Width = 34, Height = 34, CornerRadius = new(8), Background = new SolidColorBrush(ground), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new(fan.Children.Count * 40, 0, 0, 0), Child = new TextBlock { Text = name, FontFamily = Look.Poster, FontSize = 19, Foreground = new SolidColorBrush(Prefs.Dark), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 0, 2) } });
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Children = { new TextBlock { Text = l.Name, FontSize = 17, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis }, new TextBlock { Text = Tiers.Told(l.Count, l.Left), FontSize = 13, Opacity = Prefs.Soft } } }; fan.VerticalAlignment = VerticalAlignment.Top;
        var b = new Button { Style = Look.Of("Pane"), Tag = l.Id, Height = 186, CornerRadius = new(16), Padding = new(18, 18, 18, 14), Background = Look.Ink(0x12), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch, Content = new Grid { Children = { fan, words } } };
        AutomationProperties.SetName(b, $"{l.Name}, {Tiers.Told(l.Count, l.Left)}"); b.Click += (_, _) => MainWindow.Now.TierList(l.Id); return b;
    }
    internal static TextBlock Tag(string title, double size) => new() { Text = title, FontSize = size, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Opacity = 0.8, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new(6), VerticalAlignment = VerticalAlignment.Bottom };
    /// The cover, with the name in its place as long as there is none.
    internal static async Task Paint(Image img, TextBlock name, Tile t, double wide, double tall) { if (await Art.Load(t.Cover, (int)wide, null, tall) is not { } pic) return; Look.Wear(img, name, pic, false); Motion.FadeIn(img); }
    public Task Fresh() => Load();
    public void Land() { if (board.Children.FirstOrDefault() is Control c) c.Focus(MainWindow.How); else if (start.Visibility == Visibility.Visible) start.Focus(MainWindow.How); }
    public void Sleep() { asleep = true; wasAt = scroll.VerticalOffset; board.Children.Clear(); }
    public void Wake() { if (!asleep) return; asleep = false; Draw(); foreach (var c in board.Children) Motion.Rest(c); UpdateLayout(); scroll.ChangeView(null, wasAt, null, true); }
}

/// One list: a coloured row for each tier, filled with covers. A cover is dragged to where it belongs, or moved with the keys or its menu.
public sealed partial class TierView : UserControl, IScreen
{
    const double Gap = 8, Low = 76; const string Shape = "tier";
    readonly ScrollViewer scroll = new() { HorizontalScrollMode = ScrollMode.Disabled, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, IsTabStop = false };
    readonly TextBlock title = new() { FontFamily = Look.Poster, FontSize = 54, TextTrimming = TextTrimming.CharacterEllipsis }, hint = new() { FontSize = 14, Opacity = Prefs.Soft }, message = new() { FontSize = 16, Opacity = 0.86, TextWrapping = TextWrapping.Wrap, Margin = new(56, 0, 56, 22), Visibility = Visibility.Collapsed };
    readonly StackPanel board = new() { Spacing = 6, Margin = new(56, 0, 56, 44), Background = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)) }, doors = new() { Orientation = Orientation.Horizontal, Spacing = 10, Margin = new(56, 16, 56, 24) }; readonly Grid root = new(); readonly Canvas air = new() { IsHitTestVisible = false };
    readonly Border bin; readonly Button add, share; readonly TextBlock none = new() { Text = "What you add with + waits here. Drag it up when you know where it belongs.", FontSize = 14, Opacity = Prefs.Soft, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Margin = new(22, 0, 22, 0), IsHitTestVisible = false }; readonly List<Shelf> shelves = []; readonly string id; int turn; bool asleep, landed; double wasAt; string name = "";
    sealed record Shelf(string Name, ObservableCollection<Tile> Tiles, ItemsRepeater Grid, Border Label, Grid Line);
    public Color Ground => Prefs.Room;
    public double Down => scroll.VerticalOffset;
    public event Action? Moved;

    public TierView(string id)
    {
        this.id = id; AutomationProperties.SetHeadingLevel(title, AutomationHeadingLevel.Level1); add = Look.Button("Add titles", "Lead", () => MainWindow.Now.TierFill(id, true)); Button? again = null;
        again = Look.Button("Rename", "Act", () => Tiers.Name(again!, "Rename the list", name, "Save", async n => { var a = await Engine.Post("tiers", new Ask { Op = "name", List = id, Name = n }); if (a is not { Ok: true }) return "That did not work. Try again."; title.Text = name = n; MainWindow.Now.Ranked(); return null; }));
        share = Look.Button("Save as a picture", "Act", () => MainWindow.Now.Over(new TierPicture(name, [.. Peek]))); doors.Children.Add(add); doors.Children.Add(share); doors.Children.Add(again); doors.Children.Add(Look.Button("Delete", "Act", Drop));
        bin = new() { CornerRadius = new(22), Padding = new(26, 13, 26, 14), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new(0, 0, 0, 26), Visibility = Visibility.Collapsed, IsHitTestVisible = false, Child = new TextBlock { Text = "Drop here to take it out", FontSize = 14.5, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold } };
        scroll.Content = new StackPanel { Children = { new StackPanel { Margin = new(56, 62, 56, 0), Children = { title, hint } }, doors, message, board } }; root.Background = new SolidColorBrush(Ground); root.Children.Add(scroll); root.Children.Add(bin); root.Children.Add(air); Content = root;
        foreach (var (n, ground) in Tiers.All.Append((Tiers.Loose, Tiers.Grey))) board.Children.Add(Line(n, ground)); shelves[^1].Line.Margin = new(0, 18, 0, 0); Grid.SetColumn(none, 1); shelves[^1].Line.Children.Add(none); board.Opacity = 0;
        scroll.ViewChanged += (_, _) => Moved?.Invoke(); board.AddHandler(PointerPressedEvent, new PointerEventHandler(Pressed), true); board.AddHandler(PointerMovedEvent, new PointerEventHandler(Dragged), true); board.AddHandler(PointerReleasedEvent, new PointerEventHandler(Released), true);
        board.PointerCaptureLost += (_, e) => { if (drag is not null && e.Pointer.PointerId == finger && ReferenceEquals(e.OriginalSource, board)) End(false); }; edge.Tick += (_, _) => Roll(); _ = Load();
    }
    Grid Line(string row, Color ground)
    {
        var letter = row == Tiers.Loose ? new TextBlock { Text = "Unranked", FontSize = 14, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center } : Look.Caps(row, 46); letter.HorizontalAlignment = HorizontalAlignment.Center; letter.Foreground = new SolidColorBrush(Prefs.Dark);
        var label = new Border { Width = 92, Background = new SolidColorBrush(ground), Child = letter }; AutomationProperties.SetHeadingLevel(letter, AutomationHeadingLevel.Level2);
        var tiles = new ObservableCollection<Tile>(); var grid = new ItemsRepeater { ItemTemplate = Look.TileT, ItemsSource = tiles, VerticalCacheLength = 0.5, Margin = new(10), Layout = new UniformGridLayout { MinItemWidth = Tile.Broad(Shape), MinItemHeight = Tile.Tall(Shape), MinColumnSpacing = Gap, MinRowSpacing = Gap } }; AutomationProperties.SetName(grid, Tiers.Word(row));
        grid.ElementPrepared += (s, e) => { Look.Ready(s, e); if (e.Index >= tiles.Count) return; ToolTipService.SetToolTip(e.Element, tiles[e.Index].Title); Dim(e.Element, tiles[e.Index] == drag); if (drag is not null) Glide(e.Element, true); };       // the name, for the mouse and for the keyboard
        grid.ElementClearing += (s, e) => { ToolTipService.SetToolTip(e.Element, null); Dim(e.Element, false); Glide(e.Element, false); Look.Gone(s, e); };
        var g = new Grid { CornerRadius = new(10), Background = Look.Ink(0x12), MinHeight = Low }; g.ColumnDefinitions.Add(new() { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
        g.Children.Add(label); Grid.SetColumn(grid, 1); g.Children.Add(grid); shelves.Add(new(row, tiles, grid, label, g)); return g;
    }

    async Task Load()
    {
        var me = ++turn; var d = await Engine.Get("tier?list=" + Uri.EscapeDataString(id), Wire.Default.TierPage); if (me != turn || drag is not null) return;
        if (d is not { Error: null }) { Look.Put(message, d?.Error is null ? "This list could not be read. Go back and open it again." : "This tier list is not there any more."); Look.Show(doors, false); Look.Show(board, false); return; }
        title.Text = name = d.Name; Look.Show(doors, true); Look.Show(board, true);
        foreach (var s in shelves)
        {
            var want = d.Rows.FirstOrDefault(r => r.Title == s.Name)?.Tiles ?? []; foreach (var t in want) { t.Shape = Shape; Own(t); }
            for (var i = s.Tiles.Count - 1; i >= 0; i--) if (!want.Any(w => w.Ref == s.Tiles[i].Ref)) s.Tiles.RemoveAt(i);
            for (var n = 0; n < want.Count; n++) { var i = n; while (i < s.Tiles.Count && s.Tiles[i].Ref != want[n].Ref) i++; if (i == s.Tiles.Count) s.Tiles.Insert(n, want[n]); else { s.Tiles[i].Take(want[n]); if (i != n) s.Tiles.Move(i, n); } }
        }
        Tell(); if (board.Opacity == 0) { board.Opacity = 1; Motion.Cascade(board.Children, 0, 18, 40); }
        if (!landed) { landed = true; DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () => { if (!asleep && scroll.VerticalOffset < 1) Land(); }); }
    }
    /// The menu of a cover knows the rows of this list.
    void Own(Tile t) => t.Seat = to => { if (to is not ("<" or ">")) _ = Put(t, to, null, true); else if (On(t) is { } s && s.Tiles.IndexOf(t) + (to == "<" ? -1 : 1) is var n && n >= 0 && n < s.Tiles.Count) _ = Put(t, s.Name, n, true); };
    void Tell()
    {
        var n = shelves.Sum(s => s.Tiles.Count); var left = shelves[^1].Tiles.Count; hint.Text = n == 0 ? "Nothing in it yet" : $"{Tiers.Told(n, left)}  \u00B7  Drag a cover to move it"; Look.Show(share, n > left); Look.Show(none, left == 0 && n > 0); Look.Put(message, n == 0 ? "Press \u201CAdd titles\u201D to find what belongs in here. Each one goes into a tier with one click, or into Unranked with +, and you can move everything around afterwards." : null);
        foreach (var s in shelves) AutomationProperties.SetName(s.Label.Child, $"{Tiers.Word(s.Name)}, {Tiers.Count(s.Tiles.Count)}");
    }
    async void Drop()
    {
        if (await Engine.Post("tiers", new Ask { Op = "drop", List = id }) is not { Ok: true }) { MainWindow.Now.Say("That did not work. Try again."); return; }
        MainWindow.Now.Ranked(this); MainWindow.Now.Back(); MainWindow.Now.Say($"{name} is deleted", async () => { await Engine.Post("tiers", new Ask { Op = "undrop", List = id }); MainWindow.Now.Ranked(); });
    }

    /* ------------------------------------------------ moving a title */
    Shelf? On(Tile t) => shelves.FirstOrDefault(s => s.Tiles.Contains(t));
    static void Shift(Tile t, Shelf from, Shelf to, int n)
    {
        var i = from.Tiles.IndexOf(t); n = Math.Clamp(n, 0, to.Tiles.Count - (from == to ? 1 : 0)); if (from == to) { if (i != n) from.Tiles.Move(i, n); return; }
        from.Tiles.RemoveAt(i); to.Tiles.Insert(n, t);
    }
    /// To another row, another place, or with "" out of the list. It shows at once and is kept behind it.
    async Task Put(Tile t, string row, int? n, bool keys)
    {
        if (On(t) is not { } from) return; var was = from.Tiles.IndexOf(t); var held = keys || Held() == t; var to = shelves.FirstOrDefault(s => s.Name == row); if (to == from && n is null) return;
        if (to is null) { var next = from.Tiles.ElementAtOrDefault(was + 1) ?? from.Tiles.ElementAtOrDefault(was - 1); from.Tiles.RemoveAt(was); if (held) if (next is not null) Focus(next, keys); else Land(); }
        else { Shift(t, from, to, n ?? to.Tiles.Count); if (held) Focus(t, keys); }
        Tell(); t.Tier = row; if (to is not null) Speak($"{t.Title}: {Tiers.Word(row)}, {to.Tiles.IndexOf(t) + 1} of {to.Tiles.Count}"); var kept = await Keep(t, row, to?.Tiles.IndexOf(t));
        if (to is null && kept) MainWindow.Now.Say($"{t.Title} is out of this list", async () => { await Keep(t, from.Name, was); await Load(); });
    }
    async Task<bool> Keep(Tile t, string row, int? n)
    {
        if (await Engine.Post("tiers", new Ask { Op = "put", List = id, Ref = t.Ref, Tier = row, N = n }) is { Ok: true }) { MainWindow.Now.Ranked(this); return true; }
        MainWindow.Now.Say("That did not work. The list is as it was."); await Load(); return false;
    }
    void Speak(string text) => (FrameworkElementAutomationPeer.FromElement(title) ?? FrameworkElementAutomationPeer.CreatePeerForElement(title))?.RaiseNotificationEvent(AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.MostRecent, text, "tier");
    void Focus(Tile t, bool keys)
    {
        if (On(t) is not { } s) return; UpdateLayout(); if (s.Grid.GetOrCreateElement(s.Tiles.IndexOf(t)) is Control c) { UpdateLayout(); c.Focus(keys ? FocusState.Keyboard : FocusState.Programmatic); }        // it may not have been drawn yet
    }
    Tile? Held() => XamlRoot is not null && FocusManager.GetFocusedElement(XamlRoot) is FrameworkElement { DataContext: Tile t } && On(t) is not null ? t : null;
    /// On a cover: its letter (U for unranked) moves it to that row, Shift and an arrow move it by one, Delete takes it out.
    public bool Key(VirtualKey k)
    {
        if (drag is not null) { if (k == VirtualKey.Escape) End(false); return true; }
        if (Held() is not { } t || On(t) is not { } s) return false; var i = s.Tiles.IndexOf(t); var at = shelves.IndexOf(s);
        if (k == VirtualKey.Delete) { _ = Put(t, "", null, true); return true; }
        if (shelves.FirstOrDefault(x => x.Name == k.ToString()) is { } to) { if (to != s) _ = Put(t, to.Name, null, true); return true; }
        if (!Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down)) return false;
        return Nudge(t, s, i, at, k);
    }
    bool Nudge(Tile t, Shelf s, int i, int at, VirtualKey k)
    {
        switch (k)
        {
            case VirtualKey.Left: if (i > 0) _ = Put(t, s.Name, i - 1, true); return true;
            case VirtualKey.Right: if (i < s.Tiles.Count - 1) _ = Put(t, s.Name, i + 1, true); return true;
            case VirtualKey.Up: if (at > 0) _ = Put(t, shelves[at - 1].Name, i, true); return true;
            case VirtualKey.Down: if (at < shelves.Count - 1) _ = Put(t, shelves[at + 1].Name, i, true); return true;
        }
        return false;
    }

    /* ------------------------------------------------ dragging: the cover hangs on the mouse, and the others make room where it would land */
    readonly DispatcherTimer edge = new() { Interval = TimeSpan.FromMilliseconds(16) }; Tile? drag, press; Shelf? home; int homeAt; uint finger; Point began, now, grip; FrameworkElement? ghost; bool over; Button? holder;
    void Pressed(object sender, PointerRoutedEventArgs e)
    {
        var p = e.GetCurrentPoint(root); if (drag is not null || e.Pointer.PointerDeviceType == Microsoft.UI.Input.PointerDeviceType.Touch || !p.Properties.IsLeftButtonPressed) return;        // a finger scrolls the page: it has the menu
        for (var up = e.OriginalSource as DependencyObject; up is not null && up != board; up = VisualTreeHelper.GetParent(up)) if (up is Button { DataContext: Tile t } b && On(t) is not null) { (press, began, finger, holder) = (t, p.Position, e.Pointer.PointerId, b); var c = b.TransformToVisual(root).TransformPoint(default); grip = new(began.X - c.X, began.Y - c.Y); return; }
    }
    void Dragged(object sender, PointerRoutedEventArgs e)
    {
        if (e.Pointer.PointerId != finger || press is null && drag is null) return; var p = e.GetCurrentPoint(root);
        if (!p.Properties.IsLeftButtonPressed) { press = null; return; }
        if (drag is null) { if (Math.Abs(p.Position.X - began.X) + Math.Abs(p.Position.Y - began.Y) < 7) return; holder?.ReleasePointerCapture(e.Pointer); holder = null; if (!board.CapturePointer(e.Pointer)) { press = null; return; } Begin(press!); }        // a button keeps the mouse for itself while it is pressed, and nobody else gets it before the button lets go
        Over(p.Position); e.Handled = true;
    }
    void Released(object sender, PointerRoutedEventArgs e) { press = null; holder = null; if (drag is null || e.Pointer.PointerId != finger) return; e.Handled = true; End(true); board.ReleasePointerCapture(e.Pointer); }
    void Begin(Tile t)
    {
        press = null; home = On(t); if (home is null) return; homeAt = home.Tiles.IndexOf(t); drag = t; over = false; (double w, double h) = (Tile.Broad(Shape), Tile.Tall(Shape));
        var name = TiersView.Tag(t.Title, 13); var pic = new Image { Source = t.Picture, Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; Look.Show(name, t.Picture is null || t.Drawn);
        ghost = new Grid { Width = w, Height = h, CornerRadius = new(9), Background = new SolidColorBrush(Prefs.Light ? Prefs.Read("#DAD9E0") : Prefs.Read("#2B2B33")), Children = { pic, name }, RenderTransform = new RotateTransform { Angle = 3, CenterX = w / 2, CenterY = h / 2 }, Shadow = new ThemeShadow(), Translation = new(0, 0, 48) }; air.Children.Add(ghost);
        foreach (var s in shelves) s.Line.MinHeight = s.Line.ActualHeight;        // no row gets lower under the mouse
        foreach (var s in shelves) for (var i = 0; i < s.Tiles.Count; i++) if (s.Grid.TryGetElement(i) is { } el) { Glide(el, true); if (s.Tiles[i] == t) Dim(el, true); }
        bin.Background = new SolidColorBrush(Prefs.Light ? Prefs.Read("#17161B") : Prefs.Read("#F2F1F5")); ((TextBlock)bin.Child).Foreground = new SolidColorBrush(Prefs.Light ? Prefs.Read("#FFFFFF") : Prefs.Read("#17161B")); Look.Show(bin, true); Motion.Enter(bin, 0, 30, 0, 240); MainWindow.Now.Hush(); edge.Start();
    }
    /// The mouse is here, in the window: the cover goes along, and its place in the rows with it.
    void Over(Point p)
    {
        if (drag is not { } t || ghost is null || On(t) is not { } from) return; now = p; Canvas.SetLeft(ghost, p.X - grip.X); Canvas.SetTop(ghost, p.Y - grip.Y);
        var b = bin.TransformToVisual(root).TransformPoint(default); var was = over; over = p.X > b.X - 20 && p.X < b.X + bin.ActualWidth + 20 && p.Y > b.Y - 14; if (over != was) { bin.Opacity = 1; Motion.Spring(bin, over ? 1.08f : 1f); ghost.Opacity = over ? 0.5 : 1; } if (over) return;
        var y = root.TransformToVisual(board).TransformPoint(p).Y; var to = shelves[^1]; foreach (var s in shelves) if (y < s.Line.TransformToVisual(board).TransformPoint(default).Y + s.Line.ActualHeight + 3) { to = s; break; }
        var q = root.TransformToVisual(to.Grid).TransformPoint(p); double w = Tile.Broad(Shape) + Gap, h = Tile.Tall(Shape) + Gap; var beside = Math.Max(1, (int)((to.Grid.ActualWidth + Gap + 0.5) / w));
        Shift(t, from, to, Math.Max(0, (int)Math.Floor(q.Y / h)) * beside + Math.Clamp((int)Math.Floor(q.X / w), 0, beside - 1));
    }
    /// Near the upper or the lower edge the page moves along.
    void Roll()
    {
        if (drag is null || over) return; const double near = 74; var by = now.Y < 60 + near ? now.Y - (60 + near) : now.Y > root.ActualHeight - near ? now.Y - (root.ActualHeight - near) : 0; if (by == 0) return;
        var to = Math.Clamp(scroll.VerticalOffset + Math.Clamp(by, -near, near) * 0.22, 0, scroll.ScrollableHeight); if (Math.Abs(to - scroll.VerticalOffset) < 0.3) return; scroll.ChangeView(null, to, null, true); Over(now);
    }
    void End(bool keep)
    {
        if (drag is not { } t || home is null) return; edge.Stop(); var (gone, back, at) = (over && keep, home, homeAt); drag = null; home = null; over = false; air.Children.Clear(); ghost = null; Look.Show(bin, false);
        if (On(t) is not { } on) return; if (!keep || gone) { Shift(t, on, back, at); on = back; }
        foreach (var s in shelves) s.Line.MinHeight = Low; UpdateLayout(); foreach (var s in shelves) for (var i = 0; i < s.Tiles.Count; i++) if (s.Grid.TryGetElement(i) is { } el) { Dim(el, false); Glide(el, false); if (s.Tiles[i] == t && keep && !gone) { Motion.Pop(el); (el as Control)?.Focus(MainWindow.How); } }
        Tell(); if (!keep) return; if (gone) { _ = Put(t, "", null, false); return; }
        var n = on.Tiles.IndexOf(t); if (on == back && n == at) return; t.Tier = on.Name; Speak($"{t.Title}: {Tiers.Word(on.Name)}, {n + 1} of {on.Tiles.Count}"); _ = Keep(t, on.Name, n);
    }
    /// Where it would land it stands pale: what is inside the button, because the app's animations have the button's own clearness for themselves.
    static void Dim(UIElement el, bool on) { if (el is Button { Content: UIElement inside }) inside.Opacity = on ? 0.25 : 1; }
    /// While something is dragged, the covers slide to their new places instead of jumping there.
    static void Glide(UIElement el, bool on)
    {
        if (!Look.Motion) return; var v = Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(el); if (!on) { v.ImplicitAnimations = null; return; }
        var move = v.Compositor.CreateVector3KeyFrameAnimation(); move.InsertExpressionKeyFrame(1, "this.FinalValue"); move.Duration = TimeSpan.FromMilliseconds(180); move.Target = "Offset"; var all = v.Compositor.CreateImplicitAnimationCollection(); all["Offset"] = move; v.ImplicitAnimations = all;
    }

    internal string Id => id;
    /// For the test build's tour: what stands where, and a drag without a mouse.
    internal List<(string Name, IReadOnlyList<Tile> Tiles)> Peek => [.. shelves.Select(s => (s.Name, (IReadOnlyList<Tile>)s.Tiles))];
    internal async Task Carry(Tile t, string? row, int n, bool keep, Func<Task>? look = null)
    {
        (double w, double h) = (Tile.Broad(Shape), Tile.Tall(Shape)); if (row is not null) { scroll.ChangeView(null, Math.Max(0, shelves.First(s => s.Name == row).Line.TransformToVisual((UIElement)scroll.Content).TransformPoint(default).Y - 300), null, true); await Task.Delay(200); } grip = new(w / 2, h / 2); Begin(t); await Task.Delay(300);
        var p = row is null ? bin.TransformToVisual(root).TransformPoint(new(bin.ActualWidth / 2, bin.ActualHeight / 2)) : shelves.First(s => s.Name == row).Grid.TransformToVisual(root).TransformPoint(new(n * (w + Gap) + w / 2, 30));
        for (var i = 0; i < 2; i++) { Over(p); await Task.Delay(260); } if (look is not null) await look(); End(keep);
    }
    internal bool Nudge(Tile t, VirtualKey k) => On(t) is { } s && Nudge(t, s, s.Tiles.IndexOf(t), shelves.IndexOf(s), k);

    public async Task Fresh() { if (asleep || drag is not null) return; var at = Held(); await Load(); if (at is not null && !asleep && Held() is null) if (shelves.SelectMany(s => s.Tiles).FirstOrDefault(t => t.Ref == at.Ref) is { } t) Focus(t, false); else Land(); }
    public void Land() { if (shelves.SelectMany(s => s.Tiles).FirstOrDefault()?.Holder is Control c) c.Focus(MainWindow.How); else add.Focus(MainWindow.How); }
    public void Sleep() { End(false); asleep = true; wasAt = scroll.VerticalOffset; foreach (var s in shelves) s.Grid.ItemsSource = null; }
    public void Wake() { if (!asleep) return; asleep = false; foreach (var s in shelves) s.Grid.ItemsSource = s.Tiles; UpdateLayout(); scroll.ChangeView(null, wasAt, null, true); }
}

/// Filling a list: search, narrow down, and put each title into a tier on its card.
public sealed partial class TierAddView : UserControl, IScreen
{
    readonly ScrollViewer scroll = new() { HorizontalScrollMode = ScrollMode.Disabled, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, IsTabStop = false };
    readonly TextBlock title = new() { FontFamily = Look.Poster, FontSize = 44, TextTrimming = TextTrimming.CharacterEllipsis }, hint = new() { FontSize = 14, Opacity = Prefs.Soft }, message = new() { FontSize = 16, Opacity = 0.8, Margin = new(56, 6, 56, 44), TextWrapping = TextWrapping.Wrap };
    readonly TextBox box = new() { Style = Look.Of("Field"), Height = 46, CornerRadius = new(23), Padding = new(46, 12, 14, 10), PlaceholderText = "Search a title, or somebody who made it" };
    readonly StackPanel kinds = new() { Orientation = Orientation.Horizontal, Spacing = 8 }, parts = new() { Spacing = 14, Margin = new(56, 6, 56, 20) }; readonly Button idea; readonly ComboBox where; readonly Sift sift;
    readonly DispatcherTimer typing = new() { Interval = TimeSpan.FromMilliseconds(280) }; readonly string id; readonly bool board; readonly Dictionary<string, Card> cards = []; List<Row> rows = []; Row? by;
    string kind = "", src = "all"; int turn, page = 1, count, left; bool asleep, more, loading; double wasAt;
    sealed record Card(Tile Tile, Grid All, Action<string> Mark);
    public Color Ground => Prefs.Room;
    public double Down => scroll.VerticalOffset;
    public event Action? Moved;

    public TierAddView(string id, bool board)
    {
        (this.id, this.board) = (id, board); AutomationProperties.SetHeadingLevel(title, AutomationHeadingLevel.Level1); AutomationProperties.SetName(box, "Search titles for this list");
        var done = Look.Button("See the list", "Lead", () => { if (board) MainWindow.Now.Back(); else MainWindow.Now.TierList(id); }); done.VerticalAlignment = VerticalAlignment.Center; var head = new Grid { ColumnSpacing = 20, ColumnDefinitions = { new(), new() { Width = GridLength.Auto } }, Children = { new StackPanel { Children = { title, hint } }, done } }; Grid.SetColumn(done, 1);
        sift = new(() => _ = Again()); idea = Look.Button("", "Small", () => { }); idea.HorizontalAlignment = HorizontalAlignment.Left; Look.Show(idea, false); where = Choice("Where to look", [("all", "Everywhere"), ("mine", "Only your library")], "all", v => { src = v; _ = Again(); });
        var line = new Grid { ColumnSpacing = 10, ColumnDefinitions = { new(), new() { Width = GridLength.Auto } }, Children = { new Grid { Children = { box, new FontIcon { Glyph = "\uE721", FontSize = 15, Opacity = 0.8, Margin = new(18, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, IsHitTestVisible = false } } }, where } }; Grid.SetColumn(where, 1); where.Height = 46; where.CornerRadius = new(23);
        var top = new StackPanel { Spacing = 14, Padding = new(56, 62, 56, 14), Children = { head, line, idea, Look.Across(kinds), sift.Line } };
        scroll.Content = new StackPanel { Children = { parts, message } }; var all = new Grid { Background = new SolidColorBrush(Ground), RowDefinitions = { new() { Height = GridLength.Auto }, new() }, Children = { top, scroll } }; Grid.SetRow(scroll, 1); Content = all;       // what you search with stays while the answers move
        typing.Tick += (_, _) => { typing.Stop(); _ = Again(); }; box.TextChanged += (_, _) => { typing.Stop(); typing.Start(); };
        box.PreviewKeyDown += (_, e) => { if (e.Key == VirtualKey.Enter) { if (typing.IsEnabled) { typing.Stop(); _ = Again(); } e.Handled = true; } else if (e.Key == VirtualKey.Down && FocusManager.FindFirstFocusableElement(parts) is Control first) { first.Focus(FocusState.Keyboard); e.Handled = true; } };
        scroll.ViewChanged += (_, _) => { Moved?.Invoke(); if (more && !loading && scroll.VerticalOffset + scroll.ViewportHeight * 2 > scroll.ExtentHeight) _ = Next(); }; _ = Again();
    }
    static ComboBox Choice(string name, IEnumerable<(string Value, string Label)> options, string now, Action<string> go)
    {
        var c = new ComboBox { Height = 42, CornerRadius = new(21), Padding = new(18, 0, 0, 0), FontSize = 14, MinWidth = 130, Background = Look.Ink(0x1F), BorderThickness = new(0) }; AutomationProperties.SetName(c, name);
        foreach (var (v, l) in options) c.Items.Add(new ComboBoxItem { Content = l, Tag = v }); c.SelectedIndex = Math.Max(0, c.Items.OfType<ComboBoxItem>().ToList().FindIndex(i => (string)i.Tag == now)); c.SelectionChanged += (_, _) => go((c.SelectedItem as ComboBoxItem)?.Tag as string ?? ""); return c;
    }
    string Words => $"tieradd?list={Uri.EscapeDataString(id)}&kind={kind}&src={src}{sift.Words}";
    string Text => box.Text.Trim();
    async Task Again()
    {
        var me = ++turn; page = 1; more = false; by = null; var text = Text; loading = true; scroll.ChangeView(null, 0, null, true); message.Text = parts.Children.Count == 0 ? "Looking" : ""; parts.Opacity = 0.45;
        if (text.Length < 2) { var d = await Engine.Get(Words, Wire.Default.TierFill); if (me != turn) return; loading = false; if (!Known(d)) return; rows = d!.Rows; more = d.Next; Draw(); message.Text = rows.Count > 0 ? "" : d.Narrow ? "Nothing matches these filters. Take one off, or look at another kind." : "Nothing here yet. Type a name above to find it anywhere."; return; }
        message.Text = src == "mine" ? "" : "Looking everywhere"; _ = Theirs(me, text);
        for (var n = 0; n < 15; n++)
        {
            var d = await Engine.Get($"{Words}&q={Uri.EscapeDataString(text)}&wait={(n == 0 ? "0" : n == 1 ? "1" : "3")}", Wire.Default.TierFill); if (me != turn) return; if (!Known(d)) { loading = false; return; }
            rows = d!.Rows; if (rows.Count > 0 || by is not null || !d.More) Draw();
            if (!d.More) { loading = false; sought = true; Empty(); return; } message.Text = "Still looking in the other catalogues"; await Task.Delay(120);
        }
        loading = false; sought = true; Empty();
    }
    bool sought, asked;
    /// Somebody's name brings what they made. It is asked apart, because it takes longer.
    async Task Theirs(int me, string text)
    {
        sought = asked = false; var d = await Engine.Get($"{Words}&q={Uri.EscapeDataString(text)}&by=1", Wire.Default.TierFill); if (me != turn) return; asked = true; by = d?.Rows.FirstOrDefault(); if (by is not null) Draw(); Empty();
    }
    void Empty() { if (sought) parts.Opacity = 1; if (sought) message.Text = rows.Count > 0 || by is not null ? "" : asked ? $"Nothing found for \u201C{Text}\u201D{(sift.Any ? " with these filters. Take one off and try again." : ". Check the spelling, or look at another kind.")}" : "Still looking"; }
    async Task Next()
    {
        loading = true; var me = turn; page++; var d = await Engine.Get($"{Words}&page={page}", Wire.Default.TierFill); if (me != turn) return; loading = false; if (d is not { Error: null } || d.Rows.Count == 0) { more = false; return; }
        more = d.Next; page = d.Page; if (rows.Count == 0) rows = d.Rows; else rows[0].Tiles.AddRange(d.Rows[0].Tiles); Draw();
    }
    /// The parts of the answer that are the same for all: the name, the count, the kinds and the filters.
    bool Known(TierFill? d)
    {
        if (d is not { Error: null }) { rows = []; by = null; more = false; Draw(); message.Text = d?.Error is { Length: > 0 } e ? char.ToUpperInvariant(e[0]) + e[1..] + "." : "This did not work just now. Check your connection and try again."; return false; }
        title.Text = d.Name; (count, left, page) = (d.Count, d.Left, Math.Max(1, d.Page)); Tell(); sift.Guess = d.Hint?.Q ?? ""; sift.Show(d.Groups);
        if (kinds.Children.Count == 0) foreach (var k in d.Kinds.Prepend(new() { Label = "Everything" })) { var b = new RadioButton { Content = k.Label, Tag = k.Value, Style = Look.Of("Pill"), GroupName = "fill" + GetHashCode(), IsChecked = k.Value == kind }; b.Checked += (_, _) => { if (kind == k.Value) return; kind = k.Value; sift.Turn(kind); Look.Toward(kinds); _ = Again(); }; kinds.Children.Add(b); }
        if (d.Hint is { Q: not "" } h && d.Count == 0 && Text == "") { idea.Content = $"Search for \u201C{h.Q}\u201D"; if (idea.Tag is null) { idea.Tag = h; idea.Click += (_, _) => { if (h.Kind != "" && kinds.Children.OfType<RadioButton>().FirstOrDefault(b => (string)b.Tag == h.Kind) is { } b) { kind = h.Kind; sift.Turn(kind); b.IsChecked = true; } box.Text = h.Q; box.SelectionStart = h.Q.Length; typing.Stop(); _ = Again(); }; } Look.Show(idea, true); } else Look.Show(idea, false);
        return true;
    }
    void Tell() => hint.Text = count == 0 ? "Pick a tier on a card, or + to put it in now and rank it later" : $"{Tiers.Told(count, left)}";
    /// A title is shown once, in the first part it belongs to. Cards that are there already are kept, so nothing blinks while more comes in.
    void Draw()
    {
        if (asleep) return; parts.Opacity = 1; var seen = new HashSet<string>(); var want = new List<(string Title, List<Card> Cards)>();
        foreach (var r in by is null ? rows : rows.Prepend(by)) { var line = new List<Card>(); foreach (var t in r.Tiles) if (seen.Add(t.Id ?? t.Key ?? t.Title)) line.Add(For(t)); if (line.Count > 0) want.Add((r.Title, line)); }
        for (var n = 0; n < want.Count; n++)
        {
            if (n >= parts.Children.Count) { var name = new TextBlock { Style = Look.Of("Head"), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }; AutomationProperties.SetHeadingLevel(name, AutomationHeadingLevel.Level2); var grid_ = new Tiled { Least = 374 }; var all = Look.Button("", "Small", () => Collect(grid_)); Grid.SetColumn(all, 1);
                parts.Children.Add(new StackPanel { Spacing = 12, Margin = new(0, 6, 0, 8), Children = { new Grid { Height = 34, ColumnSpacing = 14, ColumnDefinitions = { new(), new() { Width = GridLength.Auto } }, Children = { name, all } }, grid_ } }); }
            var part = (StackPanel)parts.Children[n]; ((TextBlock)((Grid)part.Children[0]).Children[0]).Text = want[n].Title; var grid = (Tiled)part.Children[1]; var cards = want[n].Cards; if (grid.Children.Count == cards.Count && cards.Select((c, i) => grid.Children[i] == c.All).All(x => x)) continue;
            foreach (var c in cards) if (VisualTreeHelper.GetParent(c.All) is Tiled other && other != grid) other.Children.Remove(c.All); Merge.Parts(grid, [.. cards.Select(c => c.All)]);
        }
        foreach (var c in this.cards.Values) c.All.Tag = c; Offers();
        while (parts.Children.Count > want.Count) { ((Tiled)((StackPanel)parts.Children[^1]).Children[1]).Children.Clear(); parts.Children.RemoveAt(parts.Children.Count - 1); }
    }
    /// Everything of one part that is not in the list yet, put into "Unranked" with one press: first collect, then rank.
    static List<Card> Out(Tiled grid) => [.. grid.Children.OfType<Grid>().Select(g => g.Tag as Card).OfType<Card>().Where(c => string.IsNullOrEmpty(c.Tile.Tier))];
    void Offers()
    {
        foreach (var p in parts.Children.OfType<StackPanel>()) { var b = (Button)((Grid)p.Children[0]).Children[1]; var n = Out((Tiled)p.Children[1]).Count; b.Visibility = n > 1 ? Visibility.Visible : Visibility.Collapsed; b.Content = $"Add all {n} to Unranked"; }
    }
    async void Collect(Tiled grid)
    {
        var them = Out(grid); if (them.Count == 0) return; List<string> keys = [.. them.Select(c => c.Tile.Id ?? c.Tile.Key).OfType<string>()]; void Now(string row) { foreach (var c in them) if ((c.Tile.Tier ?? "") != row && (row != "" || c.Tile.Tier == Tiers.Loose)) { c.Tile.Tier = row; c.Mark(row); } }
        Now(Tiers.Loose); count += them.Count; left += them.Count; Tell(); Offers();
        if (await Engine.Post("tiers", new Ask { Op = "collect", List = id, Keys = keys }) is not { Ok: true }) { Now(""); count -= them.Count; left -= them.Count; Tell(); Offers(); MainWindow.Now.Say("That did not work. Try again."); return; }
        MainWindow.Now.Ranked(this); MainWindow.Now.Say($"{Tiers.Count(them.Count)} added to Unranked", async () => { await Engine.Post("tiers", new Ask { Op = "uncollect", List = id, Keys = keys }); MainWindow.Now.Ranked(); });
    }
    Card For(Tile t)
    {
        var key = t.Id ?? t.Key ?? t.Title; if (cards.TryGetValue(key, out var old)) { old.Tile.Tier = t.Tier; old.Mark(t.Tier ?? ""); return old; }
        if (cards.Count > 700) cards.Clear(); return cards[key] = Make(t);
    }
    Card Make(Tile t)
    {
        var img = new Image { Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; var name = TiersView.Tag(t.Title, 10); var frame = new Grid { Width = 64, Height = 96, CornerRadius = new(8), Background = Look.Ink(0x1F), Children = { name, img } }; _ = TiersView.Paint(img, name, t, 64, 96);
        TextBlock Line(string? s, double soft) { var b = new TextBlock { FontSize = 12.5, Opacity = soft, TextTrimming = TextTrimming.CharacterEllipsis }; Look.Put(b, s); return b; }
        var words = new StackPanel { Margin = new(14, 0, 0, 0), Children = { new TextBlock { Text = t.Title, FontSize = 15, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis }, Line(string.Join("  \u00B7  ", new[] { t.Sub, t.Why }.Where(x => !string.IsNullOrEmpty(x))), 0.8), Line(t.Meta, Prefs.Soft) } }; Grid.SetColumn(words, 1);
        var open = new Button { Style = Look.Of("Pane"), Height = double.NaN, CornerRadius = new(14), Padding = new(12), Background = Look.Ink(0x12), HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch, Content = new Grid { ColumnDefinitions = { new() { Width = GridLength.Auto }, new() }, Children = { frame, words } } };
        AutomationProperties.SetName(open, $"{t.Title}, {t.Sub}"); ToolTipService.SetToolTip(open, t.Title); open.Click += (_, _) => MainWindow.Now.Page(t, img); Action<string>? mark = null;
        async void Put(string row)
        {
            var was = t.Tier ?? ""; if (row == was) return; t.Tier = row; void Sum(string to, string from) { count += (to != "" ? 1 : 0) - (from != "" ? 1 : 0); left += (to == Tiers.Loose ? 1 : 0) - (from == Tiers.Loose ? 1 : 0); Tell(); Offers(); } Sum(row, was);
            if (await Engine.Post("tiers", new Ask { Op = "put", List = id, Id = t.Id, Key = t.Id is null ? t.Key : null, Tier = row }) is { Ok: true }) { MainWindow.Now.Ranked(this); return; }
            t.Tier = was; mark!(was); Sum(was, row); MainWindow.Now.Say($"{t.Title} could not be placed. Try again.");
        }
        var (letters, m) = Tiers.Letters(t.Title, t.Tier ?? "", Put, 32); mark = m; letters.VerticalAlignment = VerticalAlignment.Bottom; letters.HorizontalAlignment = HorizontalAlignment.Left; letters.Margin = new(90, 0, 0, 12); return new(t, new Grid { Children = { open, letters } }, m);
    }
    /// For the test build's tour.
    internal List<(string Part, List<(Tile Tile, StackPanel Letters)> Cards)> Peek => [.. parts.Children.OfType<StackPanel>().Select(p => (((TextBlock)((Grid)p.Children[0]).Children[0]).Text, ((Tiled)p.Children[1]).Children.OfType<Grid>().Select(g => (cards.Values.First(c => c.All == g).Tile, (StackPanel)g.Children[1])).ToList()))];
    internal void Type(string text) => box.Text = text;
    internal Button Idea => idea;
    internal Sift Sift => sift;
    internal Button All(int part) => (Button)((Grid)((StackPanel)parts.Children[part]).Children[0]).Children[1];

    /// Something was placed or taken out elsewhere: the letters follow, and what you were looking at stays.
    public async Task Fresh()
    {
        if (loading) return; var me = turn; if (await Engine.Get("tier?list=" + Uri.EscapeDataString(id), Wire.Default.TierPage) is not { Error: null } d || me != turn) return; title.Text = d.Name; (count, left) = (d.Count, d.Left); Tell();
        var at = d.Rows.SelectMany(r => r.Tiles.SelectMany(t => new[] { t.Id, t.Key }.OfType<string>().Select(k => (Key: k, Row: r.Title)))).GroupBy(x => x.Key).ToDictionary(g => g.Key, g => g.First().Row);
        foreach (var c in cards.Values) { var row = at.GetValueOrDefault(c.Tile.Id ?? "") ?? at.GetValueOrDefault(c.Tile.Key ?? "") ?? ""; if (row != (c.Tile.Tier ?? "")) { c.Tile.Tier = row; c.Mark(row); } }
        foreach (var t in rows.Concat(by is null ? [] : [by]).SelectMany(r => r.Tiles)) t.Tier = at.GetValueOrDefault(t.Id ?? "") ?? at.GetValueOrDefault(t.Key ?? "") ?? ""; Offers();
    }
    public void Land() => box.Focus(MainWindow.How);
    public void Sleep() { asleep = true; wasAt = scroll.VerticalOffset; foreach (var p in parts.Children.OfType<StackPanel>()) ((Tiled)p.Children[1]).Children.Clear(); parts.Children.Clear(); cards.Clear(); }
    public void Wake() { if (!asleep) return; asleep = false; Draw(); UpdateLayout(); scroll.ChangeView(null, wasAt, null, true); }
}
