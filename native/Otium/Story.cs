using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.System;
using Windows.UI;

namespace Otium;

/// A year told page by page over the whole window: one thought a page, large. It goes on by itself once a page can be read; Space, X on a controller or a held mouse button stop it. Every page comes and goes in its own way, and its colour floods in from where its light will be. Dark in both themes, in the colours of its covers.
/// What is told comes from the engine (`yearbook.slides`); here is only how it looks. Nothing leaves the PC: a picture of the last page is saved or copied by hand.
public sealed partial class Story : UserControl, IOver
{
    readonly YearData year; readonly Grid ground = new(), stage = new() { Margin = new(0, 56, 0, 84) }; readonly Rectangle glow = new() { IsHitTestVisible = false }; readonly Border shade = new() { Height = 62, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false, Background = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(0, 1), GradientStops = { new() { Color = Color.FromArgb(0xB0, 10, 9, 12), Offset = 0 }, new() { Color = Color.FromArgb(0x70, 10, 9, 12), Offset = 0.6 }, new() { Color = Color.FromArgb(0, 10, 9, 12), Offset = 1 } } } };        // covers may lie under the bars and the window's own buttons
    readonly Canvas flood = new() { IsHitTestVisible = false }; readonly StackPanel marks = new() { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center }, head;
    readonly Button before, after, again, pause; readonly DispatcherTimer settle = new() { Interval = TimeSpan.FromMilliseconds(140) }; int at, turn; long wheeled; bool closed; Color tint = Prefs.Accent; readonly Dictionary<int, Color> tints = [];
    /// The time of a page. Whoever has animations switched off starts it by hand. It stands still while somebody holds it, looks at a cover with the keys or has a box open.
    readonly DispatcherTimer beat = new() { Interval = TimeSpan.FromMilliseconds(40) }; double spent, need; long tick, pressed; bool rests = !Look.Motion, holds, still; int came; readonly List<Action<int>> goes = [];
    /// Everything is drawn for a window of 1240 by 760 and grows or shrinks with it.
    double k = 1; bool Narrow => ActualWidth < 1000; double S(double n) => Math.Round(n * k);
    static readonly SolidColorBrush White = new(Color.FromArgb(255, 255, 255, 255)); static SolidColorBrush Pale(double n) => new(Color.FromArgb((byte)(255 * n), 255, 255, 255));        // never `Opacity` on something that moves: Windows sets it again when it draws and shows it too early

    public static void Open(YearData d) => MainWindow.Now.Over(new Story(d));
    Story(YearData d)
    {
        year = d; RequestedTheme = ElementTheme.Dark; before = Arrow("\uE76B", "The page before", HorizontalAlignment.Left, -1); after = Arrow("\uE76C", "The next page", HorizontalAlignment.Right, 1);
        again = Look.Button("From the beginning", "Small", () => Go(-at)); again.HorizontalAlignment = HorizontalAlignment.Center; again.VerticalAlignment = VerticalAlignment.Bottom; again.Margin = new(0, 0, 0, 30);
        for (var i = 0; i < d.Slides.Count; i++) marks.Children.Add(new Grid { Height = 4, Width = 30, Children = { new Border { CornerRadius = new(2), Background = White, Opacity = 0.24 }, new Border { CornerRadius = new(2), Background = White, Clip = new RectangleGeometry() } } });
        pause = new Button { Style = Look.Of("Icon"), Width = 32, Height = 32, CornerRadius = new(16), FontSize = 12 }; pause.Click += (_, _) => Rest(); Look.Press(pause); Sign(); head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new(0, 8, 0, 0), Children = { marks, pause } };
        foreach (var x in new UIElement[] { flood, glow, stage, shade, head, before, after, again, Theatre.Close() }) ground.Children.Add(x); Content = ground; ground.Background = new SolidColorBrush(Deep(tint));
        // A click on the empty right half goes on, on the left half back, as everybody knows it from other stories.
        ground.PointerPressed += (_, e) => { pressed = Environment.TickCount64; holds = e.OriginalSource is DependencyObject o && Motion.Up<Button>(o) is null; }; ground.PointerReleased += (_, _) => holds = false; ground.PointerExited += (_, _) => holds = false; ground.PointerCanceled += (_, _) => holds = false; beat.Tick += (_, _) => Beat(); tick = Environment.TickCount64; beat.Start();
        ground.Tapped += (_, e) => { if (Environment.TickCount64 - pressed < 400 && e.OriginalSource is DependencyObject o && Motion.Up<Button>(o) is null) Go(e.GetPosition(this).X > ActualWidth * 0.4 ? 1 : -1); };
        ground.PointerWheelChanged += (_, e) => { if (Environment.TickCount64 - wheeled > 420) { wheeled = Environment.TickCount64; Go(e.GetCurrentPoint(null).Properties.MouseWheelDelta < 0 ? 1 : -1); } e.Handled = true; };
        settle.Tick += (_, _) => { settle.Stop(); if (!closed) Draw(0); }; SizeChanged += (_, e) => { k = Math.Clamp(Math.Min(e.NewSize.Width / 1240, e.NewSize.Height / 760), 0.62, 1.7); if (e.PreviousSize.Width < 1) Draw(1); else { settle.Stop(); settle.Start(); } };
        Button Arrow(string glyph, string label, HorizontalAlignment side, int by) { var b = new Button { Style = Look.Of("Icon"), Width = 48, Height = 48, CornerRadius = new(24), FontSize = 18, Content = glyph, Background = new SolidColorBrush(Color.FromArgb(0x8C, 20, 18, 22)), HorizontalAlignment = side, VerticalAlignment = VerticalAlignment.Center, Margin = new(16) }; b.Click += (_, _) => Go(by); Look.Press(b); AutomationProperties.SetName(b, label); return b; }
    }
    static Color Deep(Color c) => Color.FromArgb(255, (byte)(9 + c.R * 0.115), (byte)(9 + c.G * 0.115), (byte)(12 + c.B * 0.115));
    void Go(int by) { var to = at + by; if (to < 0 || to >= year.Slides.Count || by == 0) return; at = to; Draw(Math.Sign(by)); }

    /* ------------------------------------------------ the time of a page */
    /// As long as it takes to see it arrive and read it.
    static double Long(Slide s) => s.Kind == "cover" ? 4600 : Math.Clamp(3000 + 290 * $"{s.Small} {s.Big} {s.Line}".Split(' ').Length + (s.Bars.Count > 2 ? 900 : 0), 5200, 9500);
    void Beat()
    {
        var now = Environment.TickCount64; var went = Math.Min(120, now - tick); tick = now; if (closed || rests || holds || need == 0 || at == year.Slides.Count - 1 || MainWindow.Now.Away || FocusManager.GetFocusedElement(XamlRoot) is Control { FocusState: FocusState.Keyboard } on && Within(on)) return;
        if (came == 0 && spent > 600 && spent < 700 && year.Slides[at].Tiles.Count > 0 && now - drawn < 3500) return;            // its covers are still on their way
        spent += went; Fill(at, spent / need); if (spent >= need) Go(1);
    }
    long drawn;
    bool Within(DependencyObject? o) { for (; o is not null; o = VisualTreeHelper.GetParent(o)) if (o == stage) return true; return false; }
    void Fill(int i, double share) { var g = (Grid)marks.Children[i]; g.Children[1].Clip.Rect = new(0, 0, g.Width * Math.Clamp(share, 0, 1), 4); }
    /// Stops where it is, or goes on.
    internal void Rest(bool? on = null) { if (at == year.Slides.Count - 1) return; rests = on ?? !rests; Sign(); }
    /// On the last page there is nothing to pause. Its place stays, or the bars beside it would jump.
    void Hush(bool on) { pause.IsEnabled = pause.IsHitTestVisible = !on; pause.Opacity = on ? 0 : 1; }
    void Sign() { pause.Content = rests ? "\uE768" : "\uE769"; AutomationProperties.SetName(pause, rests ? "Go on by itself" : "Pause"); }

    void Draw(int way)
    {
        var me = ++turn; var s = year.Slides[at]; var last = at == year.Slides.Count - 1; var on = FocusManager.GetFocusedElement(XamlRoot) as UIElement; keep = null; still = way == 0; came = 0; drawn = Environment.TickCount64; if (way != 0) { spent = 0; need = Long(s); }
        // Keys that stood on something that goes now get the next best button, or they would jump to the one that closes everything.
        if (on == before && at == 0 || on == again || on is not null && Within(on) || last && (on == after || on == pause)) { if (last) { before.IsEnabled = true; before.Focus(MainWindow.How); DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () => { if (me == turn && !closed) keep?.Focus(MainWindow.How); }); } else { Hush(false); pause.Focus(MainWindow.How); } }
        before.IsEnabled = at > 0; after.IsEnabled = !last; Look.Show(again, last && year.Slides.Count > 1); Hush(last);
        for (var i = 0; i < marks.Children.Count; i++) { ((Grid)marks.Children[i]).Width = Math.Clamp((ActualWidth - 320) / Math.Max(1, marks.Children.Count) - 6, 8, 34); Fill(i, i < at || last ? 1 : i == at && need > 0 ? spent / need : 0); }
        // The page in front goes in its own way while the new one comes. Whoever is in a hurry sees only the last two.
        var old = stage.Children.LastOrDefault() as FrameworkElement; var bye = goes.ToArray(); goes.Clear(); while (stage.Children.Count > (old is not null && way != 0 && Look.Motion ? 1 : 0)) stage.Children.RemoveAt(0);          // the one in front is never taken out and put back: it would begin anew
        if (old is not null && way != 0 && Look.Motion) { old.IsHitTestVisible = false; foreach (var x in bye) x(way); Motion.Move(old, false, ms: 360, then: () => stage.Children.Remove(old)); }
        FrameworkElement page = s.Kind switch { "cover" => Cover(s), "wall" => Wall(s), "months" => Months(s), "bars" => Bars(s), "pair" => Pair(s), "odd" => Odd(s), "end" => End(s), _ => Best(s) };
        page.Margin = new(Narrow ? 84 : 96, 0, Narrow ? 84 : 96, 0); stage.Children.Add(page); AutomationProperties.SetName(this, $"{s.Small} {s.Big}. {s.Line}");
        _ = Light(); async Task Light()
        {
            var c = await Of(at); if (me != turn || closed) return; var first = ground.Background is SolidColorBrush b0 && way == 0 || at == 0 && way > 0 && old is null; var where = Lights[at % Lights.Length]; tint = c;
            void Settle() { ground.Background = new SolidColorBrush(Deep(c)); flood.Children.Clear(); }
            if (first || !Look.Motion) Settle(); else Flood(c, where, () => { if (me == turn && !closed) Settle(); });
            glow.Fill = new RadialGradientBrush { Center = where, GradientOrigin = where, RadiusX = 0.75, RadiusY = 0.9, GradientStops = { new() { Color = Color.FromArgb(0x4C, c.R, c.G, c.B), Offset = 0 }, new() { Color = Color.FromArgb(0, c.R, c.G, c.B), Offset = 1 } } }; if (way != 0) Motion.FadeIn(glow, 900, first ? 0 : 420);
            foreach (var b in lit) b.Background = new SolidColorBrush(c); if (s.Kind == "end" && card is not null) card.Background = Sheet(c);
        }
        // The covers and the colour of the next page are here before it is.
        if (way != 0 && at + 1 < year.Slides.Count) { _ = Of(at + 1); foreach (var t in year.Slides[at + 1].Tiles) _ = Art.File_(t.Cover, () => !closed); }
    }
    static readonly Point[] Lights = [new(0.78, 0.3), new(0.88, 0.74), new(0.24, 0.16), new(0.7, 0.92), new(0.94, 0.2)];
    async Task<Color> Of(int i) { if (tints.TryGetValue(i, out var c)) return c; c = year.Slides[i].Tiles.FirstOrDefault(t => t.Poster is not null) is { } t ? await Art.Tint(await Art.File_(t.Poster, first: true)) : tint; return tints[i] = c; }
    /// The colour of the new page runs over the old one in a circle with a bright edge.
    void Flood(Color c, Point where, Action then)
    {
        double x = ActualWidth * where.X, y = ActualHeight * where.Y, far = Math.Sqrt(Math.Pow(Math.Max(x, ActualWidth - x), 2) + Math.Pow(Math.Max(y, ActualHeight - y), 2)) * 1.22; var deep = Deep(c);
        var ring = new Ellipse { Width = far * 2, Height = far * 2, Fill = new RadialGradientBrush { GradientStops = { new() { Color = deep, Offset = 0.84 }, new() { Color = Color.FromArgb(255, (byte)(c.R * 0.42), (byte)(c.G * 0.42), (byte)(c.B * 0.42)), Offset = 0.985 }, new() { Color = Color.FromArgb(0, c.R, c.G, c.B), Offset = 1 } } } };
        Canvas.SetLeft(ring, x - far); Canvas.SetTop(ring, y - far); while (flood.Children.Count > 1) flood.Children.RemoveAt(0); flood.Children.Add(ring); Motion.FadeOut(glow, 260); Motion.Move(ring, true, scale: 0.02, fade: false, ms: 1300, then: then);
    }
    /// How something comes. A window that only changed its size moves nothing.
    void In(FrameworkElement el, double x = 0, double y = 0, double scale = 1, double spin = 0, double turn = 0, int delay = 0, int ms = 900, bool back = false, double cy = 0.5) { if (!still) Motion.Move(el, true, x, y, scale, spin, turn, true, delay, ms, back, 0.5, cy); }
    /// Calls back with 0 to 1 while a number runs, as long as its page is in front.
    void Run(int delay, int ms, Action<double> step) { if (still || !Look.Motion) { step(1); return; } var me = turn; var from = Environment.TickCount64 + delay; var clock = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) }; step(0); clock.Tick += (_, _) => { var x = Math.Clamp((Environment.TickCount64 - from) / (double)ms, 0, 1); if (me != turn || closed) { clock.Stop(); return; } step(1 - Math.Pow(1 - x, 4)); if (x >= 1) clock.Stop(); }; clock.Start(); }
    /// "144 films" runs up from 100, so that it is as wide on the way as at the end, and breaks where it will break.
    void Roll(TextBlock t)
    {
        var whole = t.Text; var gap = whole.IndexOf(' '); if (still || !Look.Motion || gap < 2 || !double.TryParse(whole[..gap], System.Globalization.NumberStyles.AllowThousands, System.Globalization.CultureInfo.InvariantCulture, out var to)) return; var from = Math.Pow(10, Math.Floor(Math.Log10(to)));
        t.Loaded += (_, _) => { var two = t.ActualHeight > t.LineHeight * 1.6; Run(420, 1500, x => t.Text = x >= 1 ? whole : (from + (to - from) * x).ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + (two ? "\n" : " ") + whole[(gap + 1)..]); };
    }
    readonly List<Border> lit = [];                     // bars in the colour of the page

    /* ------------------------------------------------ the parts of a page */
    TextBlock Small(string text) => new() { Text = text, FontSize = S(21), FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = Pale(0.88), TextWrapping = TextWrapping.Wrap };
    TextBlock Big(string text, double size) { var wide = Narrow && year.Slides[at].Kind != "end" ? ActualWidth - 168 : (ActualWidth - 192 - S(56)) / 2; var n = Math.Min(wide / (0.5 * text.Split(' ').Max(w => w.Length)), S(text.Length <= 9 ? size : text.Length <= 16 ? size * 0.78 : text.Length <= 28 ? size * 0.58 : text.Length <= 46 ? size * 0.44 : size * 0.36)); return new() { Text = text, FontFamily = Look.Poster, FontSize = n, LineHeight = Math.Round(n * 0.94), LineStackingStrategy = LineStackingStrategy.BlockLineHeight, Foreground = White, TextWrapping = TextWrapping.WrapWholeWords, MaxLines = 4, TextTrimming = TextTrimming.CharacterEllipsis }; }
    TextBlock Line(string text) { var t = new TextBlock { FontSize = S(19), LineHeight = S(29), Foreground = Pale(0.84), TextWrapping = TextWrapping.Wrap, MaxWidth = S(520), HorizontalAlignment = HorizontalAlignment.Left }; Look.Put(t, text); return t; }
    StackPanel Words(Slide s, double size) { var p = new StackPanel { Spacing = S(12), VerticalAlignment = VerticalAlignment.Center, Children = { Small(s.Small), Up(Big(s.Big, size), 260), Line(s.Line) } }; In((FrameworkElement)p.Children[0], y: 18, delay: 240); In((FrameworkElement)p.Children[2], y: 22, delay: 620); lit.Clear(); return p; }
    /// A headline comes up out of the line it stands on, and leaves through the top.
    FrameworkElement Up(TextBlock t, int delay)
    {
        var tall = t.FontSize * 2.2; Roll(t); if (!still) Motion.Move(t, true, y: tall, fade: false, delay: delay, ms: 1000); goes.Add(way => Motion.Move(t, false, y: -way * Math.Max(tall, t.ActualHeight * 1.2), fade: false, ms: 380)); return Motion.Slot(t, t.FontSize * 0.14);
    }
    /// The words at the left, whatever shows them at the right. In a narrow window it stands under them.
    Grid Two(FrameworkElement words, FrameworkElement show, double left = 1, double right = 1, bool beside = false)
    {
        var g = new Grid { ColumnSpacing = S(56), RowSpacing = S(26) }; if (Narrow && !beside) { g.RowDefinitions.Add(new() { Height = GridLength.Auto }); g.RowDefinitions.Add(new() { Height = new(1, GridUnitType.Star) }); Grid.SetRow(show, 1); } else { g.ColumnDefinitions.Add(new() { Width = new(left, GridUnitType.Star) }); g.ColumnDefinitions.Add(new() { Width = new(right, GridUnitType.Star) }); Grid.SetColumn(show, 1); }
        g.Children.Add(words); g.Children.Add(show); return g;
    }
    /// A cover. Choosing it leaves the story for its page.
    FrameworkElement Pic(Tile t, double h, string? under = null, int delay = 0, bool still = false)
    {
        var square = t.Kind is "music" or "learning"; var w = square ? h : Math.Round(h * 2 / 3); var me = turn; var n = Math.Clamp(w / 8.5, 10, 30);
        var name = new TextBlock { Text = t.Title, FontFamily = Look.Poster, FontSize = n, LineHeight = n * 1.06, LineStackingStrategy = LineStackingStrategy.BlockLineHeight, Foreground = White, TextWrapping = TextWrapping.Wrap, MaxLines = 5, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new(w * 0.09), VerticalAlignment = VerticalAlignment.Bottom };
        var img = new Image { Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; var frame = new Grid { Width = w, Height = h, CornerRadius = new(Math.Clamp(w / 18, 4, 12)), Background = t.Paint, Children = { name, img } };
        _ = Fill(); async Task Fill() { if (await Art.Load(t.Cover, (int)Math.Ceiling(w * 1.3), () => me == turn && !closed, h * 1.3) is { } pic && me == turn && !closed) { Look.Wear(img, name, pic, !square); came++; if (!still) Motion.FadeIn(img, 320, delay); } }
        if (still) return frame; var open = new Button { Style = Look.Of("TileButton"), Content = frame, UseSystemFocusVisuals = true, CornerRadius = new(10) }; AutomationProperties.SetName(open, t.Title); if (t.IsTitle) open.Click += (_, _) => { MainWindow.Now.Shut(); MainWindow.Now.Page(t); }; else open.IsHitTestVisible = open.IsTabStop = false; if (under is null) return open;
        return new StackPanel { Width = w, Spacing = S(8), VerticalAlignment = VerticalAlignment.Bottom, Children = { open, new TextBlock { Text = under, Foreground = White, FontSize = S(16), FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis } } };
    }

    /* ------------------------------------------------ the pages */
    double Room => Math.Max(220, ActualHeight - 140);
    FrameworkElement Cover(Slide s)
    {
        lit.Clear(); var g = new Grid { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Stretch }; var n = Math.Min(Math.Min(ActualWidth * 0.44, Room * 0.86), 640);
        // The digits roll in like those of an old counter, every other one from above.
        var y = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; for (var i = 0; i < s.Big.Length; i++) { var d = new TextBlock { Text = s.Big[i].ToString(), FontFamily = Look.Poster, FontSize = n, LineHeight = n * 0.94, LineStackingStrategy = LineStackingStrategy.BlockLineHeight, Foreground = new SolidColorBrush(Color.FromArgb(0xE6, 255, 255, 255)) }; if (!still) Motion.Move(d, true, y: i % 2 == 0 ? n * 1.2 : -n * 1.2, fade: false, delay: 120 + i * 110, ms: 1200); y.Children.Add(Motion.Slot(d, 2)); } g.Children.Add(y);
        var fan = new Grid { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, n * 0.5, 0, 0) }; var h = n * 0.5; var all = s.Tiles.Take(3).ToList();
        foreach (var i in all.Count == 3 ? new[] { 1, 2, 0 } : [.. Enumerable.Range(0, all.Count).Reverse()])
        {
            var side = all.Count == 3 ? i == 0 ? 0 : i == 1 ? -1 : 1 : i; var p = Pic(all[i], i == 0 ? h : h * 0.84, null, 200 + i * 120); p.RenderTransformOrigin = new(0.5, 0.9); p.RenderTransform = new CompositeTransform { Rotation = side * 9, TranslateX = side * h * 0.44, TranslateY = side == 0 ? 0 : h * 0.05 }; p.HorizontalAlignment = HorizontalAlignment.Center; p.VerticalAlignment = VerticalAlignment.Center; fan.Children.Add(p); In(p, -side * h * 0.44, h * 0.7, 0.8, -side * 9, delay: 760 + (side == 0 ? 0 : 160), ms: 1100, back: true, cy: 0.9);
        }
        g.Children.Add(fan); var small = Small(s.Small); small.HorizontalAlignment = HorizontalAlignment.Center; In(small, y: -18, delay: 500); var line = Line(s.Line); In(line, y: 20, delay: 1200); goes.Add(way => Motion.Move(g, false, scale: way > 0 ? 2.3 : 0.6, ms: 420)); line.HorizontalAlignment = HorizontalAlignment.Center; line.TextAlignment = TextAlignment.Center;
        return new Grid { RowDefinitions = { new() { Height = GridLength.Auto }, new() { Height = new(1, GridUnitType.Star) }, new() { Height = GridLength.Auto } }, Children = { small, At(g, 1), At(line, 2) } };
        static FrameworkElement At(FrameworkElement e, int row) { Grid.SetRow(e, row); return e; }
    }
    /// All of them at once, leaning, running out of the window. They drift along their own columns, so never over the words.
    FrameworkElement Wall(Slide s)
    {
        var words = Words(s, 168); var n = s.Tiles.Count; var h = Narrow ? S(150) : Math.Clamp(Room / (n > 24 ? 3.4 : n > 8 ? 2.6 : 1.9), 120, 330); var cols = Math.Max(2, (int)Math.Ceiling(Math.Sqrt(n * 0.9))); var g = new Grid { ColumnSpacing = 12, RowSpacing = 12, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
        for (var c = 0; c < cols; c++) g.ColumnDefinitions.Add(new() { Width = GridLength.Auto }); for (var r = 0; r <= (n - 1) / cols; r++) g.RowDefinitions.Add(new() { Height = GridLength.Auto });
        for (var i = 0; i < n; i++) { var p = Pic(s.Tiles[i], h, null, 40 * i); Grid.SetColumn(p, i % cols); Grid.SetRow(p, i / cols); g.Children.Add(p); In(p, y: 60, scale: 0.5, delay: 120 + 55 * (i % cols + i / cols), ms: 850); }
        g.RenderTransformOrigin = new(0, 0.5); if (!Narrow) g.RenderTransform = new RotateTransform { Angle = -6 }; if (Narrow) { goes.Add(way => Motion.Move(g, false, x: -way * 160, ms: 400)); return Two(words, g); } var hold = new Canvas { VerticalAlignment = VerticalAlignment.Center }; hold.Children.Add(g); g.SizeChanged += (_, e) => Canvas.SetTop(g, -e.NewSize.Height / 2); if (!still) { var up = h * (n > 24 ? 0.6 : 0.16); Motion.Drift(hold, -up * 0.105, -up, 16); } goes.Add(way => Motion.Move(hold, false, x: -way * 420, y: way * 60, ms: 420)); return Two(words, hold, 1, 1.1);
    }
    FrameworkElement Pair(Slide s)
    {
        var h = Math.Min(Room * 0.62, S(430)); var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = S(34), VerticalAlignment = VerticalAlignment.Center }; if (s.Tiles.Count > 1) { // The last one comes out from behind the first.
            var one = Pic(s.Tiles[0], h, s.Tiles[0].Sub); var two = Pic(s.Tiles[1], h * 0.74, s.Tiles[1].Sub, 160); Canvas.SetZIndex(one, 1); row.Children.Add(one); row.Children.Add(two); In(one, x: -120, turn: 75, delay: 280, ms: 1100); In(two, x: -h * 0.6, scale: 0.86, spin: -6, delay: 900, ms: 1100);
            goes.Add(way => { Motion.Move(one, false, x: -way * 40, y: 220, spin: -way * 10, ms: 400); Motion.Move(two, false, x: way * 40, y: 260, spin: way * 12, delay: 40, ms: 380); });
        }
        Motion.Depth(row); return Two(Words(s, 132), row);
    }
    /// The first one large, the others beside it in the order they come.
    FrameworkElement Best(Slide s)
    {
        var music = s.Kind == "music"; var h = Math.Min(Room * (music ? 0.5 : 0.66), S(music ? 330 : 450)); var sub = s.Kind is "best" or "play"; var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = S(16), VerticalAlignment = VerticalAlignment.Center }; if (s.Tiles.Count > 0)
        {
            // The best one turns to you, a song rolls in like a record, a game comes up from below. The others are dealt out from behind it.
            var one = Pic(s.Tiles[0], h, sub ? s.Tiles[0].Sub : null); Canvas.SetZIndex(one, 1); row.Children.Add(one); if (music) In(one, x: 260, scale: 0.7, spin: 150, delay: 280, ms: 1200); else if (s.Kind == "play") In(one, y: 260, scale: 0.8, delay: 280, ms: 1000, back: true); else In(one, x: 80, turn: -85, delay: 280, ms: 1200);
            goes.Add(way => { if (music) Motion.Move(one, false, x: -way * 260, spin: -way * 120, ms: 400); else if (s.Kind == "play") Motion.Move(one, false, y: -way * 220, ms: 400); else Motion.Move(one, false, turn: way * 80, ms: 380); });
        }
        if (s.Tiles.Count > 1) { var small = (h - S(12)) / 2 - (sub ? S(15) : 0); var g = new Grid { ColumnSpacing = S(12), RowSpacing = S(12), VerticalAlignment = VerticalAlignment.Center, ColumnDefinitions = { new() { Width = GridLength.Auto }, new() { Width = GridLength.Auto } }, RowDefinitions = { new() { Height = GridLength.Auto }, new() { Height = GridLength.Auto } } }; for (var i = 1; i < Math.Min(5, s.Tiles.Count); i++) { var p = Pic(s.Tiles[i], small, sub ? s.Tiles[i].Sub : null, 120 * i); var nth = i; In(p, x: -h * 0.5 - (i - 1) % 2 * small * 0.7, y: (i - 1) / 2 == 0 ? small * 0.4 : -small * 0.4, scale: 0.8, spin: i % 2 == 0 ? 10 : -10, delay: 700 + i * 110, ms: 950); goes.Add(way => Motion.Move(p, false, x: way * 40, scale: 0.7, delay: 25 * nth, ms: 300)); Grid.SetColumn(p, (i - 1) % 2); Grid.SetRow(p, (i - 1) / 2); g.Children.Add(p); } row.Children.Add(g); }
        Motion.Depth(row); return Two(Words(s, s.Kind == "play" ? 168 : 124), new Viewbox { Child = row, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center });
    }
    FrameworkElement Odd(Slide s)
    {
        var g = new StackPanel { Orientation = Orientation.Horizontal, Spacing = S(40), VerticalAlignment = VerticalAlignment.Center }; if (s.Tiles.Count > 0) { var p = Pic(s.Tiles[0], Math.Min(Room * 0.62, S(420))); In(p, scale: 1.25, spin: 5, delay: 280, ms: 1000); goes.Add(way => Motion.Move(p, false, scale: 0.8, spin: -way * 6, ms: 400)); g.Children.Add(p); }
        var two = new StackPanel { Spacing = S(20), VerticalAlignment = VerticalAlignment.Center }; foreach (var b in s.Bars) { var n = Big(b.N.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture), 150); if (b != s.Bars[0]) n.Opacity = 0.5; var both = new StackPanel { Spacing = S(8), Children = { Small(b.Label), n } }; two.Children.Add(both);
            // Both start in the middle and part from there, up and down like the opinions.
            var up = b == s.Bars[0]; var whole = b.N == Math.Floor(b.N); Run(700, 1500, x => n.Text = (5 + (b.N - 5) * x).ToString(whole ? "0" : "0.0", System.Globalization.CultureInfo.InvariantCulture)); In(both, y: up ? 90 : -90, delay: 520, ms: 1000); goes.Add(way => Motion.Move(both, false, y: up ? -140 : 140, ms: 380));
        }
        g.Children.Add(two); return Two(Words(s, 124), g);
    }
    FrameworkElement Months(Slide s)
    {
        var words = Words(s, 170); var h = Math.Min(Room * 0.6, S(400)); var g = new Grid { ColumnSpacing = S(9), Height = h, VerticalAlignment = VerticalAlignment.Center };
        for (var i = 0; i < s.Bars.Count; i++)
        {
            var b = s.Bars[i]; g.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) }); var bar = new Border { Height = Math.Max(4, (h - S(34)) * b.Share), CornerRadius = new(S(6)), Background = new SolidColorBrush(tint), Opacity = b.Share >= 1 ? 1 : 0.42, VerticalAlignment = VerticalAlignment.Bottom, Margin = new(0, 0, 0, S(34)) }; lit.Add(bar); var nth = i; var top = b.Share >= 1; if (!still) Motion.Grow(bar, true, top ? 1150 : 300 + i * 55); goes.Add(_ => Motion.Sink(bar, true, nth * 14));
            var l = new TextBlock { Text = b.Label, Foreground = b.Share >= 1 ? White : Pale(0.72), FontSize = S(16), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom }; In(l, y: 14, delay: 300 + i * 55, ms: 500); Grid.SetColumn(bar, i); Grid.SetColumn(l, i); g.Children.Add(bar); g.Children.Add(l);
        }
        return Two(words, g, 1, 1.15);
    }
    FrameworkElement Bars(Slide s)
    {
        var words = Words(s, 160); var p = new StackPanel { Spacing = S(20), VerticalAlignment = VerticalAlignment.Center }; var i = 0;
        foreach (var b in s.Bars)
        {
            var bar = new Border { Height = S(14), CornerRadius = new(S(7)), Background = new SolidColorBrush(tint), Opacity = i == 0 ? 1 : 0.5 }; lit.Add(bar); var nth = i; if (!still) Motion.Grow(bar, false, 360 + i * 110); goes.Add(_ => Motion.Sink(bar, false, nth * 20)); var line = new Grid { ColumnDefinitions = { new() { Width = new(Math.Max(0.02, b.Share), GridUnitType.Star) }, new() { Width = new(Math.Max(0, 1 - b.Share), GridUnitType.Star) } }, Children = { bar } };
            var n = new TextBlock { Foreground = White, FontSize = S(18), Opacity = 0.82, HorizontalAlignment = HorizontalAlignment.Right }; Run(360 + i * 110, 900, x => n.Text = Math.Round(b.N * x).ToString("N0")); p.Children.Add(new StackPanel { Spacing = S(7), Children = { new Grid { Children = { new TextBlock { Text = b.Label, Foreground = White, FontSize = S(20), FontWeight = Microsoft.UI.Text.FontWeights.SemiBold }, n } }, line } }); In((FrameworkElement)p.Children[i], x: 40, delay: 300 + i * 110, ms: 700); i++;
        }
        return Two(words, p);
    }

    /* ------------------------------------------------ the last page, and the picture of it */
    Grid? card; Button? keep;
    FrameworkElement End(Slide s)
    {
        lit.Clear(); var h = Math.Min(Room, 780); card = Card(s); var said = new TextBlock { Foreground = White, FontSize = 14, Opacity = 0.82, TextWrapping = TextWrapping.Wrap, MinHeight = 20 };
        Button Do(string text, string style, Func<byte[], Task<string?>> then) => Look.Button(text, style, async () => { string? told; try { told = await TierPicture.Bytes(card) is { } all ? await then(all) : "The picture could not be made. Try again."; } catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException) { told = "That did not work. Try another folder."; } if (told is not null) said.Text = told; });
        var acts = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { (keep = Do("Save as a picture", "Lead", all => TierPicture.Save(all, $"My {s.Big}"))), Do("Copy", "Act", TierPicture.Copy) } };
        var words = new StackPanel { Spacing = S(14), VerticalAlignment = VerticalAlignment.Center, Children = { Small(s.Small), Up(Big(s.Big, 190), 260), Line("Take it with you. The picture has only what you see on it, and it goes nowhere unless you send it."), acts, said } }; In((FrameworkElement)words.Children[0], y: 18, delay: 240); foreach (var i in new[] { 2, 3 }) In((FrameworkElement)words.Children[i], y: 22, delay: 440 + i * 90);
        // The picture is laid on the table.
        var box = new Viewbox { Child = card, MaxHeight = h, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; In(box, y: 420, scale: 1.12, spin: 11, delay: 260, ms: 1300, back: true); goes.Add(way => Motion.Move(box, false, y: 300, spin: way * 8, ms: 400)); return Two(words, box, 1, 1, true);
    }
    static LinearGradientBrush Sheet(Color c) => new() { StartPoint = new(0.9, 0), EndPoint = new(0.1, 1), GradientStops = { new() { Color = Color.FromArgb(255, (byte)(c.R * 0.46), (byte)(c.G * 0.46), (byte)(c.B * 0.46)), Offset = 0 }, new() { Color = Deep(c), Offset = 0.72 } } };
    Grid Card(Slide s)
    {
        var c = tints.TryGetValue(at, out var own) ? own : tint; TextBlock T(string text, double size, bool poster = false, double opacity = 1) => new() { Text = text, FontSize = size, Foreground = White, Opacity = opacity, FontFamily = poster ? Look.Poster : FontFamily.XamlAutoFontFamily };
        var pics = new Grid { Height = 312, HorizontalAlignment = HorizontalAlignment.Center }; var all = s.Tiles.Take(3).ToList();
        foreach (var i in all.Count == 3 ? new[] { 1, 2, 0 } : [.. Enumerable.Range(0, all.Count).Reverse()]) { var side = all.Count == 3 ? i == 0 ? 0 : i == 1 ? -1 : 1 : i; var p = Pic(all[i], i == 0 ? 300 : 252, null, 0, true); p.RenderTransformOrigin = new(0.5, 0.9); p.RenderTransform = new CompositeTransform { Rotation = side * 8, TranslateX = side * 132, TranslateY = side == 0 ? 0 : 14 }; p.HorizontalAlignment = HorizontalAlignment.Center; p.VerticalAlignment = VerticalAlignment.Center; pics.Children.Add(p); }
        var facts = new Grid { ColumnSpacing = 22, RowSpacing = 16, Margin = new(0, 10, 0, 0), ColumnDefinitions = { new() { Width = new(1, GridUnitType.Star) }, new() { Width = new(1, GridUnitType.Star) } } }; for (var i = 0; i < s.Bars.Count; i++) { if (i % 2 == 0) facts.RowDefinitions.Add(new() { Height = GridLength.Auto }); var n = T(s.Bars[i].N.ToString("N0"), 50, true); n.LineHeight = 48; n.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; var f = new StackPanel { Children = { n, T(s.Bars[i].Label, 15.5, false, 0.86) } }; Grid.SetColumn(f, i % 2); Grid.SetRow(f, i / 2); facts.Children.Add(f); }
        var head = T(s.Big, 108, true); head.LineHeight = 100; head.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; var mark = Look.Mark(22); mark.VerticalAlignment = VerticalAlignment.Center; var foot = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Children = { mark, Look.Caps("Otium", 22) } }; ((TextBlock)foot.Children[1]).Foreground = White;
        return new Grid { Width = 540, Height = 810, CornerRadius = new(0), Padding = new(40, 28, 40, 28), Background = Sheet(c), Children = { new StackPanel { Spacing = 14, Children = { head, pics, facts } }, foot } };
    }

    internal int Pages => year.Slides.Count; internal int At => at; internal Task<byte[]?> Shot() => card is null ? Task.FromResult<byte[]?>(null) : TierPicture.Bytes(card);
    public bool Key(VirtualKey k) { if (k is VirtualKey.Left or VirtualKey.PageUp) Go(-1); else if (k is VirtualKey.Right or VirtualKey.PageDown) Go(1); else if (k == VirtualKey.Home) Go(-at); else if (k == VirtualKey.End) Go(year.Slides.Count - 1 - at); else if (k is VirtualKey.Space or VirtualKey.K) Rest(); else if (k == VirtualKey.Escape) MainWindow.Now.Shut(); else return false; return true; }
    public void Land() => pause.Focus(MainWindow.How);
    public void Closing() { closed = true; turn++; settle.Stop(); beat.Stop(); goes.Clear(); stage.Children.Clear(); flood.Children.Clear(); }
}
