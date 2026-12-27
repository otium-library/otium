using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.System;

namespace Otium;

/// The filters above a page: one button each. One that is set is lit, says what it is set to, and has its own way to take it off, so a glance tells what is asked for.
public sealed class Sift
{
    sealed record Pill(Border All, Button Open, TextBlock Word, FontIcon Down, Button Off) { public Group Now = new(); }
    readonly Dictionary<string, Pill> pills = []; readonly Button clear; readonly Action go; List<Group> last = []; string kind = "";
    public readonly Flow Line = new(); public readonly Dictionary<string, string> Ask = [];
    /// The name of the list lets one guess whose titles are wanted.
    public string Guess = "";
    public Sift(Action go) { this.go = go; clear = Look.Button("Clear all", "Link", () => { Clear(); go(); }); clear.VerticalAlignment = VerticalAlignment.Center; Look.Show(Line, false); }

    static bool Plain(Group g) => g.Key == "sort";          // an order is always set, and takes nothing away
    public bool Any => last.Any(g => !Plain(g) && g.Value != "");
    public void Clear() { foreach (var k in Ask.Keys.Where(k => k != "sort").ToList()) Ask.Remove(k); }
    /// Another kind: what means something there stays.
    public void Turn(string to)
    {
        var screen = new[] { "", "movie", "tv" }; var keep = new HashSet<string> { "genre", "years", "score", "rated" }; if (screen.Contains(kind) && screen.Contains(to)) keep.UnionWith(["who", "who_name", "cast", "cast_name", "lang"]);
        kind = to; foreach (var k in Ask.Keys.Where(k => !keep.Contains(k)).ToList()) Ask.Remove(k);
    }
    public string Words => string.Concat(Ask.Where(a => a.Value != "").Select(a => $"&{a.Key}={Uri.EscapeDataString(a.Value)}"));

    /// The engine says which filters work here. A button that is there already stays the same one, so an open sheet keeps its place.
    public void Show(List<Group> groups)
    {
        last = groups; foreach (var g in groups) { if (g.Value != "" && !Plain(g)) Ask[g.Key] = g.Value; if (!pills.TryGetValue(g.Key, out var p)) pills[g.Key] = p = Make(g.Key); p.Now = g; Tell(p); }
        clear.Visibility = Any ? Visibility.Visible : Visibility.Collapsed; Merge.Parts(Line, [.. groups.Where(g => !Plain(g)).Select(g => pills[g.Key].All), clear, .. groups.Where(Plain).Select(g => pills[g.Key].All)]); Look.Show(Line, groups.Count > 0);
    }
    static string Say(Group g) => g.How switch
    {
        "many" => g.Value.Replace("|", ", "),
        "years" => g.Options.FirstOrDefault(o => o.Value == g.Value)?.Label ?? (g.Value.StartsWith('-') ? "until " + g.Value[1..] : g.Value.EndsWith('-') ? "since " + g.Value[..^1] : g.Value.Replace('-', '\u2013')),
        _ => g.Options.FirstOrDefault(o => o.Value == g.Value)?.Label ?? g.Value
    };
    static void Tell(Pill p)
    {
        var g = p.Now; var on = g.Value != "" && !Plain(g); var says = Say(g); p.Word.Text = on || Plain(g) ? $"{g.Title}: {says}" : g.Title; var ink = new SolidColorBrush(Prefs.Light == on ? Prefs.Read("#FFFFFF") : Prefs.Read("#17161B"));
        p.All.Background = on ? new SolidColorBrush(Prefs.Light ? Prefs.Read("#17161B") : Prefs.Read("#F2F1F5")) : Look.Ink(0x1F); p.Open.Foreground = p.Off.Foreground = ink; Look.Show(p.Off, on); Look.Show(p.Down, !on); p.Open.Padding = new(15, 0, on ? 4 : 13, 0);
        AutomationProperties.SetName(p.Open, on || Plain(g) ? $"{g.Title}, set to {says}" : $"Filter by {g.Title.ToLowerInvariant()}"); AutomationProperties.SetName(p.Off, $"Take off {g.Title.ToLowerInvariant()}: {says}"); ToolTipService.SetToolTip(p.Open, on ? says : null);
    }
    Pill Make(string key)
    {
        var word = new TextBlock { FontSize = 13.5, MaxWidth = 260, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 0, 1) }; var down = new FontIcon { Glyph = "\uE70D", FontSize = 9, Opacity = 0.8, Margin = new(8, 2, 0, 0) };
        var open = new Button { Style = Look.Of("Small"), Background = Look.Ink(0), Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { word, down } } }; var off = new Button { Style = Look.Of("Small"), Background = Look.Ink(0), Width = 32, Padding = new(0, 0, 4, 0), Content = new FontIcon { Glyph = "\uE711", FontSize = 10 } };
        var all = new Border { CornerRadius = new(17), Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { open, off } } }; var p = new Pill(all, open, word, down, off);
        open.Click += (_, _) => Open(p); off.Click += (_, _) => { open.Focus(FocusState.Programmatic); Set(p, ""); }; Look.Press(open); return p;
    }
    /// Shown at once; the titles follow.
    void Set(Pill p, string value, string name = "")
    {
        var g = p.Now; if (g.Value == value) return; g.Value = value; Ask[g.Key] = value; if (g.How == "who") { Ask[g.Key + "_name"] = name; g.Options = value == "" ? [] : [new() { Value = value, Label = name }]; } Tell(p); clear.Visibility = Any ? Visibility.Visible : Visibility.Collapsed; go();
    }

    /* ------------------------------------------------ what opens under a button */
    void Open(Pill p) { switch (p.Now.How) { case "many": Many(p); break; case "who": Who(p); break; case "years": Years(p); break; default: One(p); break; } }
    static TextBlock Head(Group g) => new() { Text = g.Title, Style = Look.Of("Head") };
    static ScrollViewer Tall(UIElement inside, double most) => new() { Content = inside, MaxHeight = most, HorizontalScrollMode = ScrollMode.Disabled, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new(4, 4, 14, 4), Margin = new(-4, 0, -14, 0) };
    static Button Option(string text, string? under, bool on, FrameworkElement? face, Action pick)
    {
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { new TextBlock { Text = text, FontSize = 14.5, FontWeight = on || under is not null ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis } } }; if (!string.IsNullOrEmpty(under)) words.Children.Add(new TextBlock { Text = under, FontSize = 12.5, Opacity = Prefs.Soft, TextTrimming = TextTrimming.CharacterEllipsis });
        var line = new Grid { ColumnSpacing = 12, ColumnDefinitions = { new() { Width = GridLength.Auto }, new(), new() { Width = GridLength.Auto } }, Children = { words } }; Grid.SetColumn(words, 1); if (face is not null) line.Children.Add(face); if (on) { var tick = new FontIcon { Glyph = "\uE73E", FontSize = 13 }; Grid.SetColumn(tick, 2); line.Children.Add(tick); }
        var b = new Button { Style = Look.Of("Pane"), Height = under is null ? 38 : 54, CornerRadius = new(10), Padding = new(12, 0, 12, 0), FocusVisualMargin = new(-2), Background = Look.Ink(on ? (byte)0x1F : (byte)0), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, Content = line };
        AutomationProperties.SetName(b, string.Join(", ", new[] { text, under, on ? "chosen" : null }.Where(x => !string.IsNullOrEmpty(x)))); b.Click += (_, _) => pick(); return b;
    }
    void One(Pill p)
    {
        var g = p.Now; var list = new StackPanel { Spacing = 2 }; Control? now = null; foreach (var o in g.Options) { var b = Option(o.Label, null, o.Value == g.Value, null, () => { Tiers.Shut(); Set(p, o.Value); }); list.Children.Add(b); if (o.Value == g.Value) now = b; }
        Tiers.Sheet(p.Open, new StackPanel { Width = 260, Spacing = 12, Children = { Head(g), Tall(list, 400) } }, 300, () => now ?? list.Children.FirstOrDefault() as Control);
    }
    /// Several at once. Every one counts as soon as it is pressed, and the page behind follows.
    void Many(Pill p)
    {
        var g = p.Now; var on = g.Value.Split('|', StringSplitOptions.RemoveEmptyEntries).ToList(); var chips = new Flow(); var note = new TextBlock { Text = "Pick several to find titles that are all of them.", FontSize = 13, Opacity = Prefs.Soft, TextWrapping = TextWrapping.Wrap };
        foreach (var o in g.Options) { var c = new ToggleButton { Content = o.Label, IsChecked = on.Contains(o.Value), Style = Look.Of("Chip") }; void Turned(bool yes) { if (yes) on.Add(o.Value); else on.Remove(o.Value); Set(p, string.Join('|', on)); } c.Checked += (_, _) => Turned(true); c.Unchecked += (_, _) => Turned(false); chips.Children.Add(c); }
        var done = Look.Button("Done", "Lead", () => Tiers.Shut()); done.HorizontalAlignment = HorizontalAlignment.Left; Tiers.Sheet(p.Open, new StackPanel { Width = 400, Spacing = 14, Children = { Head(g), note, Tall(chips, 320), done } }, 440, () => chips.Children.FirstOrDefault() as Control);
    }
    void Years(Pill p)
    {
        var g = p.Now; var chips = new Flow(); foreach (var o in g.Options) { var c = new ToggleButton { Content = o.Label, IsChecked = o.Value == g.Value, Style = Look.Of("Chip") }; c.Checked += (_, _) => { Tiers.Shut(); Set(p, o.Value); }; c.Unchecked += (_, _) => { Tiers.Shut(); Set(p, ""); }; chips.Children.Add(c); }
        var cut = g.Value.Split('-'); TextBox Year(string name, string now) { var b = new TextBox { Style = Look.Of("Field"), Width = 110, MaxLength = 4, PlaceholderText = name, Text = now, InputScope = new() { Names = { new() { NameValue = Microsoft.UI.Xaml.Input.InputScopeNameValue.Number } } } }; AutomationProperties.SetName(b, name + " year"); b.BeforeTextChanging += (_, e) => e.Cancel = !e.NewText.All(char.IsAsciiDigit); return b; }
        var from = Year("From", cut[0]); var to = Year("To", cut.Length > 1 ? cut[1] : cut[0]); var wrong = new TextBlock { FontSize = 13, Opacity = 0.86, Visibility = Visibility.Collapsed };
        void Use() { var (a, b) = (from.Text, to.Text); if (a == "" && b == "") { Look.Put(wrong, "Type at least one year."); return; } if (a.Length is not (0 or 4) || b.Length is not (0 or 4)) { Look.Put(wrong, "A year has four digits."); return; } if (a != "" && b != "" && string.CompareOrdinal(a, b) > 0) (a, b) = (b, a); Tiers.Shut(); Set(p, $"{a}-{b}"); }
        foreach (var b in new[] { from, to }) { b.KeyDown += (_, e) => { if (e.Key == VirtualKey.Enter) { e.Handled = true; Use(); } }; b.TextChanged += (_, _) => Look.Put(wrong, null); }
        var use = Look.Button("Use", "Act", Use); Tiers.Sheet(p.Open, new StackPanel { Width = 330, Spacing = 14, Children = { Head(g), chips, new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { from, to, use } }, wrong } }, 370, () => chips.Children.FirstOrDefault() as Control);
    }
    /// Somebody's name: a few letters bring who may be meant.
    void Who(Pill p)
    {
        var g = p.Now; var box = new TextBox { Style = Look.Of("Field"), PlaceholderText = kind switch { "game" => "Name of a studio", "anime" => "Name of a studio or a person", "music" => "Name of an artist", _ => "Type a name" } }; AutomationProperties.SetName(box, $"Search for {g.Title.ToLowerInvariant()}"); var list = new StackPanel { Spacing = 2 }; var note = new TextBlock { FontSize = 13.5, Opacity = 0.8, TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
        var turn = 0; var wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(260) };
        async void Find()
        {
            wait.Stop(); var me = ++turn; var text = box.Text.Trim(); if (text.Length < 2) { list.Children.Clear(); Look.Put(note, null); return; } if (list.Children.Count == 0) Look.Put(note, "Looking");
            var d = await Engine.Get($"tierwho?kind={kind}&role={g.Key}&q={Uri.EscapeDataString(text)}", Wire.Default.TierWho); if (me != turn) return; list.Children.Clear(); if (d is not { Error: null }) { Look.Put(note, "This did not work just now. Check your connection and try again."); return; }
            foreach (var o in d.People) list.Children.Add(Option(o.Label, o.Text, o.Value == g.Value, Face(o), () => { Tiers.Shut(); Set(p, o.Value, o.Label); })); Look.Put(note, d.People.Count == 0 ? $"Nobody found for \u201C{text}\u201D. Try the full name." : null);
        }
        wait.Tick += (_, _) => Find(); box.TextChanged += (_, _) => { wait.Stop(); wait.Start(); }; box.KeyDown += (_, e) => { if (e.Key == VirtualKey.Enter) { e.Handled = true; if (wait.IsEnabled) Find(); else if (list.Children.FirstOrDefault() is Button b && g.Value == "") ((Microsoft.UI.Xaml.Automation.Provider.IInvokeProvider)new Microsoft.UI.Xaml.Automation.Peers.ButtonAutomationPeer(b)).Invoke(); } else if (e.Key == VirtualKey.Down && list.Children.FirstOrDefault() is Control c) { e.Handled = true; c.Focus(FocusState.Keyboard); } };
        box.Text = g.Options.FirstOrDefault()?.Label is { Length: > 0 } was ? was : g.Key == "who" ? Guess : ""; box.SelectAll(); var fly = Tiers.Sheet(p.Open, new StackPanel { Width = 340, Spacing = 12, Children = { Head(g), box, note, Tall(list, 340) } }, 380, () => box); fly.Closed += (_, _) => { wait.Stop(); turn++; }; Find();
    }
    static FrameworkElement Face(Choice o)
    {
        var img = new Image { Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; var letters = new TextBlock { Text = o.Label[..1].ToUpperInvariant(), FontFamily = Look.Poster, FontSize = 18, Opacity = 0.8, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        if (o.Url != "") _ = TiersView.Paint(img, letters, new Tile { Title = o.Label, Poster = o.Url }, 40, 40); return new Grid { Width = 40, Height = 40, CornerRadius = new(20), Background = Look.Ink(0x1F), Children = { letters, img } };
    }
    /// For the test build's tour.
    internal Button? At(string key) => pills.TryGetValue(key, out var p) && Line.Children.Contains(p.All) ? p.Open : null;
}
