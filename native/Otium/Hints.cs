using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;

namespace Otium;

/// The signs on the buttons of the controller in your hands, drawn, and the line at the bottom that says what they do here.
public static class Hints
{
    static readonly SolidColorBrush White = new(Microsoft.UI.Colors.White), Rim = new(Color.FromArgb(0x8C, 255, 255, 255));
    static string Word(int bit) => (Pads.Signs, bit) switch
    {
        (Pads.Make.Play, Hand.LB) => "L1", (Pads.Make.Play, Hand.RB) => "R1", (Pads.Make.Play, Hand.LT) => "L2", (Pads.Make.Play, Hand.RT) => "R2", (Pads.Make.Play, Hand.Menu) => "Options", (Pads.Make.Play, Hand.View) => "Create",
        (Pads.Make.Switch, Hand.LB) => "L", (Pads.Make.Switch, Hand.RB) => "R", (Pads.Make.Switch, Hand.LT) => "ZL", (Pads.Make.Switch, Hand.RT) => "ZR", (Pads.Make.Switch, Hand.Menu) => "+", (Pads.Make.Switch, Hand.View) => "\u2212", (Pads.Make.Switch, Hand.X) => "Y", (Pads.Make.Switch, Hand.Y) => "X",
        (_, Hand.LB) => "LB", (_, Hand.RB) => "RB", (_, Hand.LT) => "LT", (_, Hand.RT) => "RT", (_, Hand.Menu) => "Menu", (_, Hand.View) => "View", (_, Hand.A) => "A", (_, Hand.B) => "B", (_, Hand.X) => "X", _ => "Y"
    };
    public static FrameworkElement Sign(int bit, Brush? ink = null, Brush? rim = null)
    {
        ink ??= White; rim ??= Rim; const double size = 24;
        var face = bit is Hand.A or Hand.B or Hand.X or Hand.Y; UIElement inside;
        if (face && Pads.Signs == Pads.Make.Play)
        {
            Shape s = bit switch
            {
                Hand.B => new Ellipse { Width = 11, Height = 11 }, Hand.X => new Rectangle { Width = 10, Height = 10 },
                Hand.Y => new Polygon { Points = { new(6, 0.5), new(12, 10.5), new(0, 10.5) }, Margin = new(0, 0, 0, 2) },
                _ => new Polyline { Points = { new(0, 0), new(10, 10), new(5, 5), new(10, 0), new(0, 10) } }
            };
            (s.Stroke, s.StrokeThickness, s.HorizontalAlignment, s.VerticalAlignment) = (ink, 1.7, HorizontalAlignment.Center, VerticalAlignment.Center); inside = s;
        }
        else inside = new TextBlock { Text = Word(bit), Foreground = ink, FontSize = face ? 12.5 : 11.5, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, -1, 0, 0), IsTextScaleFactorEnabled = false };
        return new Border { Height = size, MinWidth = size, Width = face ? size : double.NaN, Padding = face ? new(0) : new(7, 0, 7, 0), CornerRadius = new(face ? size / 2 : 7), BorderBrush = rim, BorderThickness = new(1.5), Child = inside, VerticalAlignment = VerticalAlignment.Center };
    }
    /// One line of signs and words. Nothing is built when it says the same as before.
    public static void Fill(Border into, params (int[] Bits, string Text)[] all)
    {
        var said = Pads.Signs + string.Join("|", all.Select(a => string.Join(",", a.Bits) + a.Text)); if (into.Tag as string == said) return; into.Tag = said;
        var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 20 };
        foreach (var (bits, text) in all)
        {
            var one = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5 }; foreach (var b in bits) one.Children.Add(Sign(b));
            one.Children.Add(new TextBlock { Text = text, Foreground = White, FontSize = 13.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new(4, -1, 0, 0) }); line.Children.Add(one);
        }
        into.Child = line;
    }

    /// Every key and every button in one place: F1, or Settings.
    public static async Task Sheet(XamlRoot root)
    {
        var mod = new ContentDialog { XamlRoot = root, RequestedTheme = Prefs.Theme, CornerRadius = new(18), Padding = new(0), XYFocusKeyboardNavigation = Microsoft.UI.Xaml.Input.XYFocusKeyboardNavigationMode.Enabled }; AutomationProperties.SetName(mod, "Keys and controller");
        var ink = Look.Ink(255); var rim = Look.Ink(0x5C);
        var (a, b) = (new StackPanel { Spacing = 11 }, new StackPanel { Spacing = 11 });
        void Head(StackPanel to, string text) => to.Children.Add(new TextBlock { Text = text, FontSize = 16, FontWeight = FontWeights.SemiBold, Margin = new(0, 0, 0, 4) });
        void Line(StackPanel to, string what, params FrameworkElement[] by)
        {
            var g = new Grid { ColumnSpacing = 14, MinHeight = 26, ColumnDefinitions = { new() { Width = new(128) }, new() { Width = new(1, GridUnitType.Star) } } }; var signs = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5 }; foreach (var x in by) signs.Children.Add(x);
            var t = new TextBlock { Text = what, FontSize = 14, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(t, 1); g.Children.Add(signs); g.Children.Add(t); to.Children.Add(g);
        }
        FrameworkElement Cap(string text) => new Border { Height = 26, MinWidth = 26, Padding = new(8, 0, 8, 0), CornerRadius = new(6), BorderBrush = rim, BorderThickness = new(1.5), VerticalAlignment = VerticalAlignment.Center, Child = new TextBlock { Text = text, FontSize = 12, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, -1, 0, 0) } };
        FrameworkElement S(int bit) => Sign(bit, ink, rim);
        Head(a, "Keyboard");
        Line(a, "Move around", Cap("Arrows")); Line(a, "Open or press", Cap("Enter")); Line(a, "Back", Cap("Esc")); Line(a, "What you can do with a cover", Cap("Shift"), Cap("F10")); Line(a, "Search", Cap("Ctrl"), Cap("F")); Line(a, "The sections", Cap("1"), Cap("to"), Cap("9"));
        Line(a, "Scroll by a page", Cap("Page Down")); Line(a, "Full screen", Cap("F11")); Line(a, "Video: pause, back, forward", Cap("K"), Cap("J"), Cap("L")); Line(a, "This list", Cap("F1"));
        Head(b, "Controller");
        Line(b, "Move around", Cap("Left stick")); Line(b, "Scroll the page", Cap("Right stick")); Line(b, "Open or press", S(Hand.A)); Line(b, "Back", S(Hand.B)); Line(b, "What you can do with a cover; pause a video; dismiss a message", S(Hand.X)); Line(b, "Search", S(Hand.Y));
        Line(b, "The section before or after", S(Hand.LB), S(Hand.RB)); Line(b, "Scroll by a page; 10 seconds in a video", S(Hand.LT), S(Hand.RT)); Line(b, "Profile, settings and accounts", S(Hand.Menu)); Line(b, "Full screen", S(Hand.View));
        var two = new Grid { ColumnSpacing = 36, RowSpacing = 26 }; var wide = root.Size.Width >= 900; if (wide) { two.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) }); two.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) }); Grid.SetColumn(b, 1); } else { two.RowDefinitions.Add(new() { Height = GridLength.Auto }); two.RowDefinitions.Add(new() { Height = GridLength.Auto }); Grid.SetRow(b, 1); }
        two.Children.Add(a); two.Children.Add(b); two.Margin = new(6, 0, 20, 4);
        var got = Look.Button("Close", "Lead", mod.Hide); (got.MinWidth, got.HorizontalAlignment, got.Margin) = (120, HorizontalAlignment.Right, new(0, 22, 6, 4));
        var all = new StackPanel { Width = Math.Min(wide ? 800 : 440, root.Size.Width - 96), Children = { new TextBlock { Text = "Keys and controller", FontFamily = Look.Poster, FontSize = 40, Margin = new(6, 4, 6, 22) }, new ScrollViewer { Content = two, MaxHeight = Math.Clamp(root.Size.Height - 270, 160, 560) }, got } };
        mod.Resources["ContentDialogMaxWidth"] = 900.0; mod.Content = all; mod.Opened += (_, _) => got.Focus(MainWindow.How); await mod.ShowAsync();
    }
}

/// Letters on the screen, for a controller. The box keeps the keyboard, so nothing closes behind it; the light on the keys is this one's own.
public static class Letters
{
    const string Shift = "Shift", Signs = "?!#", Abc = "abc", Space = "Space", Rub = "Delete", Done = "Done";
    static readonly string[][] Plain = [["1", "2", "3", "4", "5", "6", "7", "8", "9", "0"], ["q", "w", "e", "r", "t", "y", "u", "i", "o", "p"], ["a", "s", "d", "f", "g", "h", "j", "k", "l", "'"], ["z", "x", "c", "v", "b", "n", "m", ",", ".", "-"], [Shift, Signs, Space, Rub, Done]],
        Other = [["1", "2", "3", "4", "5", "6", "7", "8", "9", "0"], ["!", "?", "@", "#", "$", "%", "&", "*", "(", ")"], ["/", "\\", ":", ";", "\"", "_", "+", "=", "[", "]"], ["<", ">", "{", "}", "|", "~", "^", "\u20AC", "\u00A3", "`"], [Shift, Abc, Space, Rub, Done]];
    static readonly SolidColorBrush Card = new(Color.FromArgb(0xF7, 24, 24, 30)), Key = new(Color.FromArgb(0x1C, 255, 255, 255)), Lit = new(Microsoft.UI.Colors.White), Dark = new(Color.FromArgb(255, 14, 14, 18));
    static Popup? pop; static Control? into; static int row, col; static bool caps, signs; static readonly List<List<Border>> keys = []; static StackPanel? board; static Border? legend; static Pads.Make drawn;
    public static bool Open => pop is { IsOpen: true };
    internal static UIElement? Child => pop?.Child;
    static string[][] Rows => signs ? Other : Plain;

    public static void For(Control box, XamlRoot root)
    {
        if (box is TextBox { IsReadOnly: true }) return; Close(); into = box; (row, col, caps, signs) = (1, 0, false, false);
        board = new StackPanel { Spacing = 6 }; legend = new Border { Margin = new(2, 12, 2, 0), HorizontalAlignment = HorizontalAlignment.Center }; Draw();
        var card = new Border { Background = Card, CornerRadius = new(20), Padding = new(18, 18, 18, 14), BorderBrush = Key, BorderThickness = new(1), RequestedTheme = ElementTheme.Dark, Child = new StackPanel { Children = { board, legend } } };
        AutomationProperties.SetName(card, "Letters"); pop = new Popup { XamlRoot = root, Child = card, IsLightDismissEnabled = false, ShouldConstrainToRootBounds = true }; box.Unloaded += Gone;
        card.Measure(new Size(root.Size.Width, root.Size.Height)); var (w, h) = (card.DesiredSize.Width, card.DesiredSize.Height); var at = box.TransformToVisual(null).TransformBounds(new(0, 0, box.ActualWidth, box.ActualHeight));
        pop.HorizontalOffset = Math.Max(0, (root.Size.Width - w) / 2); var low = root.Size.Height - h - 24; pop.VerticalOffset = at.Bottom + 12 <= low ? low : at.Top - h - 12 >= 12 ? at.Top - h - 12 : low;       // it never covers what you write
        pop.IsOpen = true; Motion.Enter(card, 0, 40, 0, 260);
    }
    static void Gone(object sender, RoutedEventArgs e) { if (!((FrameworkElement)sender).IsLoaded) Close(); }
    public static void Close() { if (into is not null) into.Unloaded -= Gone; if (pop is not null) pop.IsOpen = false; (pop, into, board, legend) = (null, null, null, null); keys.Clear(); }

    static void Draw()
    {
        if (board is null || legend is null) return; board.Children.Clear(); keys.Clear(); drawn = Pads.Signs;
        foreach (var r in Rows)
        {
            var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 }; var mine = new List<Border>();
            foreach (var k in r)
            {
                var wide = k switch { Space => 208, Shift or Rub or Done => 104, Signs or Abc => 50, _ => 54.0 }; var b = new Border { Width = wide, Height = 44, CornerRadius = new(10), Child = new TextBlock { FontSize = k.Length > 1 ? 14 : 18, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Text = k.Length == 1 && caps ? k.ToUpperInvariant() : k } };
                mine.Add(b); line.Children.Add(b);
            }
            keys.Add(mine); board.Children.Add(line);
        }
        legend.Tag = null; Hints.Fill(legend, ([Hand.A], "Type"), ([Hand.X], "Delete"), ([Hand.Y], "Space"), ([Hand.LT], "Capitals"), ([Hand.LB, Hand.RB], "Move"), ([Hand.RT], "Done")); Light();
    }
    static void Light()
    {
        for (var r = 0; r < keys.Count; r++) for (var c = 0; c < keys[r].Count; c++) { var on = r == row && c == col; keys[r][c].Background = on ? Lit : Key; if (keys[r][c].Child is TextBlock t) t.Foreground = on ? Dark : Lit; }
    }
    static double Mid(int r, int c) { double x = 0; for (var i = 0; i < c; i++) x += keys[r][i].Width + 6; return x + keys[r][c].Width / 2; }

    /// What a button does while the letters are there. True: Done was pressed, and the page can go on.
    public static bool Feel(int fresh)
    {
        if (drawn != Pads.Signs) Draw();
        if ((fresh & Hand.Ways) != 0)
        {
            if ((fresh & (Hand.Left | Hand.Right)) != 0) col = (col + ((fresh & Hand.Left) != 0 ? -1 : 1) + keys[row].Count) % keys[row].Count;
            else { var x = Mid(row, col); row = (row + ((fresh & Hand.Up) != 0 ? -1 : 1) + keys.Count) % keys.Count; col = Enumerable.Range(0, keys[row].Count).MinBy(c => Math.Abs(Mid(row, c) - x)); }
            Light();
        }
        if ((fresh & Hand.B) != 0) { Close(); return false; } if ((fresh & (Hand.RT | Hand.Menu)) != 0) { Close(); return true; }
        if ((fresh & Hand.X) != 0) Erase(); if ((fresh & Hand.Y) != 0) Put(" "); if ((fresh & Hand.LT) != 0) { caps = !caps; Draw(); }
        if ((fresh & (Hand.LB | Hand.RB)) != 0 && into is TextBox t) t.Select(Math.Clamp(t.SelectionStart + ((fresh & Hand.LB) != 0 ? -1 : 1), 0, t.Text.Length), 0);
        if ((fresh & Hand.A) != 0)
            switch (Rows[row][col])
            {
                case Shift: caps = !caps; Draw(); break; case Signs: case Abc: signs = !signs; Draw(); break; case Space: Put(" "); break; case Rub: Erase(); break; case Done: Close(); return true;
                case var k: Put(caps ? k.ToUpperInvariant() : k); break;
            }
        return false;
    }
    static void Put(string s)
    {
        if (into is PasswordBox p) { if (p.MaxLength == 0 || p.Password.Length < p.MaxLength) p.Password += s; }
        else if (into is TextBox t) { var at = t.SelectionStart; var text = t.Text.Remove(at, t.SelectionLength).Insert(at, s); if (t.MaxLength > 0 && text.Length > t.MaxLength) return; t.Text = text; t.Select(Math.Min(at + s.Length, t.Text.Length), 0); }
    }
    static void Erase()
    {
        if (into is PasswordBox { Password.Length: > 0 } p) p.Password = p.Password[..^1];
        else if (into is TextBox t) { var (at, n) = (t.SelectionStart, t.SelectionLength); if (n == 0) { if (at == 0) return; at--; n = 1; } t.Text = t.Text.Remove(at, n); t.Select(at, 0); }
    }
}
