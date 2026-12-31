using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;

namespace Otium;

/// Your rating, in the way you like to give it: five stars with halves, or a number up to ten. It is kept once, out of ten: half a star is one point.
/// Clicking what you gave takes it back.
public sealed partial class RatingView : UserControl
{
    static readonly string[] Words = ["", "Unbearable", "Awful", "Bad", "Weak", "So so", "Fine", "Good", "Very good", "Great", "A favourite"];
    public static bool Stars => Prefs.Now.Scale != "10";
    /// A rating in words, as you count: "4.5 stars", or "9".
    public static string Say(double v) => Stars ? v == 2 ? "1 star" : $"{v / 2:0.##} stars" : $"{v:0.#}";

    const double Size = 34, Gap = 6;
    readonly StackPanel line = new() { Orientation = Orientation.Horizontal, Spacing = 5, Background = Look.Ink(0) }; readonly Grid stars = new() { Background = Look.Ink(0), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
    readonly Border ring = new() { BorderThickness = new(2), CornerRadius = new(12), Padding = new(6, 3, 6, 3), Margin = new(-8, -5, 0, -5) }; readonly TextBlock said = new() { Style = Look.Of("Soft"), VerticalAlignment = VerticalAlignment.Center, MinWidth = 150, Margin = new(8, 0, 0, 0) };
    readonly Button other; readonly List<Button> dots = []; readonly List<RectangleGeometry> cuts = []; readonly List<Polygon> full = []; readonly StackPanel all = new() { Orientation = Orientation.Horizontal, Spacing = 6 };
    readonly Action<int> gave; readonly Func<Color> accent; double mine; int over;
    /// The rating under the mouse, or yours: whoever shows what a site gets follows it.
    public event Action<double>? Shown;

    public RatingView(Action<int> gave, Func<Color> accent)
    {
        (this.gave, this.accent) = (gave, accent); other = Look.Button("", "Link", Turn); other.VerticalAlignment = VerticalAlignment.Center; ring.Child = stars; Content = Look.Across(all); Make();
    }
    void Turn() { Prefs.Set(new Ask { Scale = Stars ? "10" : "5" }); Make(); Show(mine); other.Focus(MainWindow.How); }
    void Make()
    {
        all.Children.Clear(); line.Children.Clear(); stars.Children.Clear(); stars.ColumnDefinitions.Clear(); dots.Clear(); cuts.Clear(); full.Clear(); over = 0;
        other.Content = Stars ? "Use 1 to 10" : "Use stars"; UIElement mark = Stars ? ring : line; if (Stars) Five(); else Ten(); all.Children.Add(mark); all.Children.Add(said); all.Children.Add(other);
    }
    Button One(int v)
    {
        var b = new Button { Padding = new(0), BorderThickness = new(0) }; AutomationProperties.SetName(b, $"Rate it {v} of 10"); if (Stars) AutomationProperties.SetHelpText(b, Say(v));
        b.PointerEntered += (_, _) => Over(v); b.LostFocus += (_, _) => { ring.BorderBrush = null; Over(0); };
        b.GotFocus += (_, _) => { if (b.FocusState != FocusState.Keyboard) return; ring.BorderBrush = Look.Ink(255); Over(v); };
        b.Click += (_, _) => { over = 0; gave(Math.Abs(mine - v) < 0.01 ? 0 : v); if (Stars) Motion.Pop(stars); else Motion.Pop(b); }; dots.Add(b); return b;
    }
    void Over(int v) { over = v; Draw(); }
    void Ten()
    {
        for (var n = 1; n <= 10; n++)
        {
            var b = One(n); (b.Content, b.Width, b.Height, b.CornerRadius, b.FontSize, b.FontWeight) = (n.ToString(), 36, 36, new(18), 14, Microsoft.UI.Text.FontWeights.SemiBold);
            b.PointerEntered += (_, _) => Motion.Spring(b, 1.14f); b.PointerExited += (_, _) => Motion.Spring(b, 1, 0.8f); line.Children.Add(b);
        }
        line.PointerExited += (_, _) => Over(0);
    }
    /// Each star lies there twice: empty, and full but cut off where your rating ends. Over it are two clear buttons, one for each half.
    void Five()
    {
        static Polygon Star() { var p = new Polygon { StrokeThickness = 3.4, StrokeLineJoin = PenLineJoin.Round, Width = Size, Height = Size, IsHitTestVisible = false }; for (var i = 0; i < 10; i++) { var (r, w) = (i % 2 == 0 ? Size * 0.44 : Size * 0.205, Math.PI * i / 5 - Math.PI / 2); p.Points.Add(new(Size / 2 + r * Math.Cos(w), Size * 0.53 + r * Math.Sin(w))); } return p; }
        for (var i = 0; i < 5; i++)
        {
            for (var h = 0; h < 2; h++) stars.ColumnDefinitions.Add(new() { Width = new((Size + Gap) / 2) });
            var (none, on, cut) = (Star(), Star(), new RectangleGeometry()); none.Fill = none.Stroke = Look.Ink(0x30); on.Clip = cut; foreach (var s in new[] { none, on }) { s.HorizontalAlignment = HorizontalAlignment.Center; Grid.SetColumn(s, i * 2); Grid.SetColumnSpan(s, 2); stars.Children.Add(s); } full.Add(on); cuts.Add(cut);
            for (var h = 1; h <= 2; h++) { var b = One(i * 2 + h); b.Opacity = 0; b.HorizontalAlignment = HorizontalAlignment.Stretch; b.Height = Size + 6; b.UseSystemFocusVisuals = false; Grid.SetColumn(b, i * 2 + h - 1); stars.Children.Add(b); }
        }
        stars.PointerExited += (_, _) => Over(0);
    }
    public void Show(double rating) { mine = rating; Draw(); }
    readonly SolidColorBrush none = Look.Ink(0x1F), light = Look.Ink(255), dark = new(Prefs.Dark);
    void Draw()
    {
        var to = over > 0 ? over : mine; var lit = new SolidColorBrush(accent());
        if (Stars) for (var i = 0; i < 5; i++) { full[i].Fill = full[i].Stroke = lit; cuts[i].Rect = new(0, 0, Size * Math.Clamp(to / 2 - i, 0, 1), Size); }
        else for (var i = 0; i < dots.Count; i++) { var on = to >= i + 1 - 0.01; dots[i].Background = on ? lit : none; dots[i].Foreground = on ? dark : light; }
        said.Text = over > 0 ? $"{Say(over)}: {Words[over].ToLower()}" : mine > 0 ? $"You gave it {Say(mine)}" : "Not rated yet"; Shown?.Invoke(to);
    }
}

/// The sites this title goes to, each with what it gets, in its own way of counting. Lit: it goes there. One click changes that, for this title alone.
public sealed partial class SentTo : UserControl
{
    sealed class Chip { public Spot Of = new(); public Button B = null!; public Border Logo = null!; public TextBlock Name = null!, Gets = null!; public FontIcon Sign = null!; }
    readonly Dictionary<string, Chip> chips = []; readonly StackPanel line = new() { Orientation = Orientation.Horizontal, Spacing = 8 }; readonly Action<Spot> act; double rating; string order = "";
    readonly Button connect = Look.Button("Connect a site", "Small", () => MainWindow.Now.Accounts());
    public SentTo(Action<Spot> act) { this.act = act; Content = Look.Across(line); }

    /// Out of ten, as the site counts: 9/10, 90/100, 4.5 of five stars, or a face.
    static string Worth(string scale, double v) => scale switch
    {
        _ when v <= 0 => "", "100" => $"{v * 10:0}", "5" => $"{Math.Max(1, Math.Round(v, MidpointRounding.ToEven)) / 2:0.#}/5", "5w" => $"{Math.Max(1, Math.Round(v / 2, MidpointRounding.AwayFromZero)):0}/5", "3" => v > 6 ? "Liked" : v > 3.5 ? "So so" : "Disliked", "10" => $"{Math.Max(1, Math.Round(v, MidpointRounding.ToEven)):0}/10", _ => ""
    };
    public void Show(List<Spot> all, bool offer)
    {
        var now = string.Join(',', all.Select(p => p.Key)) + offer;
        if (now != order) { order = now; line.Children.Clear(); chips.Clear(); foreach (var p in all) { var c = Make(p.Key); chips[p.Key] = c; line.Children.Add(c.B); } if (offer) line.Children.Add(connect); }
        foreach (var p in all) { chips[p.Key].Of = p; Draw(chips[p.Key]); } Look.Show(this, all.Count > 0 || offer);
    }
    public void Rate(double v) { rating = v; foreach (var c in chips.Values) Draw(c); }
    Chip Make(string key)
    {
        var c = new Chip { Logo = Look.Brand(key, 26), Name = new() { FontSize = 14, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center }, Gets = new() { FontSize = 14, VerticalAlignment = VerticalAlignment.Center, FontWeight = Microsoft.UI.Text.FontWeights.Normal, Opacity = 0.8 }, Sign = new() { FontSize = 12, VerticalAlignment = VerticalAlignment.Center, IsTextScaleFactorEnabled = false } };
        c.B = new Button { Style = Look.Of("Act"), Height = 40, CornerRadius = new(20), Padding = new(7, 0, 14, 0), Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { c.Logo, c.Name, c.Gets, c.Sign } } };
        c.B.Click += (_, _) => act(c.Of); Look.Press(c.B); return c;
    }
    void Draw(Chip c)
    {
        var p = c.Of; var send = p.How == "send"; var on = send ? p.On : p.State == "there"; c.Name.Text = p.Site; var worth = p.How == "signin" ? "Sign in" : !send || p.On ? Worth(p.Scale, rating) : ""; Look.Put(c.Gets, worth);
        c.Sign.Glyph = p.State switch { "sending" => "\uE895", "waiting" => "\uE823", "failed" => "\uE783", "signin" => "", _ when !send => p.State == "there" ? "\uE73E" : "\uE8A7", "there" when p.On => "\uE73E", _ => "" }; Look.Show(c.Sign, c.Sign.Glyph != "");
        c.Logo.Opacity = on ? 1 : 0.42; c.Name.Opacity = on ? 1 : 0.7; c.B.Background = Look.Ink(on ? (byte)0x26 : (byte)0x10);
        var tip = p.How == "signin" ? $"{p.Text}." : p.State is "waiting" or "failed" && p.On ? p.Text + " Click to try again." : !send ? p.State == "there" ? $"{p.Text}. Opens its page on {p.Site}." : $"{p.Site} takes nothing from other apps, so this opens the right page there." : p.On ? $"Goes to {p.Site}. Click to leave {p.Site} out for this title." : $"Click to send it to {p.Site} as well.";
        ToolTipService.SetToolTip(c.B, tip); AutomationProperties.SetName(c.B, $"{p.Site}{(worth == "" ? "" : " " + worth)}, {(p.How == "signin" ? "to send it there" : send ? p.On ? "goes there" : "does not go there" : p.State == "there" ? "is there" : "open its page")}");
    }
}
