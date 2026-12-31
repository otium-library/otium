using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Otium;

/// "What's new" after an update. In CHANGELOG.md a line "- **Name.** What it does" becomes a row with a sign, "- Fixed: ..." goes into a list of its own at the end, and any other line stands as it is.
public static class NewsBox
{
    /// The first word found in the name decides the sign. A name is matched from its start of a word, so "rate" is not found in "separate".
    static readonly (string Words, string Glyph)[] Signs =
    [
        ("tier", "\uE8FD"), ("step", "\uE71B"), ("site sync account connect", "\uE895"), ("rate rating star", "\uE734"), ("fast speed quick", "\uEC4A"), ("search find", "\uE721"), ("profile people", "\uE77B"), ("shuffle lounge draw", "\uE8B1"),
        ("light dark theme colour", "\uE706"), ("notif", "\uEA8F"), ("game achiev steam", "\uE7FC"), ("film movie series anime", "\uE8B2"), ("book manga", "\uE82D"), ("music song", "\uE8D6"), ("cover picture", "\uE8B9"), ("filter", "\uE71C"), ("update version", "\uE896"), ("setting", "\uE713")
    ];
    static string Sign(string name)
    {
        var words = name.ToLowerInvariant().Split([' ', ',', '.', '"', ':', '-'], StringSplitOptions.RemoveEmptyEntries);
        foreach (var (of, glyph) in Signs) if (of.Split(' ').Any(k => words.Any(w => w.StartsWith(k)))) return glyph; return "\uE735";
    }
    static string Upper(string s) => s.Length > 0 ? char.ToUpper(s[0]) + s[1..] : s;
    static TextBlock Words(string text, double size = 14, double opacity = 1) => new() { Text = text, FontSize = size, LineHeight = Math.Round(size * 1.5), Opacity = opacity, TextWrapping = TextWrapping.Wrap };
    static Grid Row(string glyph, double size, double wide, UIElement words)
    {
        var g = new Grid { ColumnSpacing = 14 }; g.ColumnDefinitions.Add(new() { Width = new(wide) }); g.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
        var sign = new FontIcon { Glyph = glyph, FontSize = size, Foreground = Prefs.Brush, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new(0, size > 14 ? 2 : 5, 0, 0), IsTextScaleFactorEnabled = false }; AutomationProperties.SetAccessibilityView(sign, AccessibilityView.Raw);
        Grid.SetColumn((FrameworkElement)words, 1); g.Children.Add(sign); g.Children.Add(words); return g;
    }
    static StackPanel Rows(List<string> news)
    {
        var all = new StackPanel { Spacing = 20 }; var plain = new StackPanel { Spacing = 10 }; var mended = new StackPanel { Spacing = 8 };
        foreach (var line in news)
        {
            if (line.StartsWith('#')) { all.Children.Add(new TextBlock { Text = line.TrimStart('#', ' '), Style = Look.Of("Head") }); continue; }
            var n = line.StartsWith("- ") ? line[2..] : line; var end = n.StartsWith("**") ? n.IndexOf("**", 2, StringComparison.Ordinal) : -1;
            if (end > 0)
            {
                var name = n[2..end].TrimEnd('.', ':'); var both = new StackPanel { Spacing = 3, Children = { new TextBlock { Text = name, FontSize = 16, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap } } };
                if (n[(end + 2)..].Trim() is { Length: > 0 } rest) both.Children.Add(Words(rest.Replace("**", ""), 14, Prefs.Soft)); all.Children.Add(Row(Sign(name), 20, 24, both));
            }
            else if (n.StartsWith("Fixed:")) mended.Children.Add(Row("\uE73E", 12, 24, Words(Upper(n[6..].Trim().Replace("**", "")), 13.5, Prefs.Soft)));
            else plain.Children.Add(Row("\uE735", 11, 24, Words(n.Replace("**", ""), 14.5)));
        }
        if (plain.Children.Count > 0) all.Children.Add(plain);
        if (mended.Children.Count > 0)
        {
            if (all.Children.Count > 0) all.Children.Add(new Border { Height = 1, Background = Look.Ink(0x24) });
            mended.Children.Insert(0, new TextBlock { Text = "Fixed", FontSize = 14, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold }); all.Children.Add(mended);
        }
        return all;
    }

    public static async Task Show(XamlRoot root, UpdateData u)
    {
        var version = u.Now.Replace("-beta.", " beta "); var box = new ContentDialog { XYFocusKeyboardNavigation = Microsoft.UI.Xaml.Input.XYFocusKeyboardNavigationMode.Enabled, XamlRoot = root, RequestedTheme = Prefs.Theme, CornerRadius = new(18), Padding = new(0) }; AutomationProperties.SetName(box, $"What's new in {version}");
        var got = Look.Button("Got it", "Lead", box.Hide); (got.MinWidth, got.HorizontalAlignment) = (120, HorizontalAlignment.Right);
        var head = new StackPanel { Spacing = 2, Margin = new(6, 4, 6, 28), Children = { new TextBlock { Text = "What's new", FontFamily = Look.Poster, FontSize = 40 }, new TextBlock { Text = "Otium " + version, Style = Look.Of("Soft"), FontSize = 14 } } };
        var list = Rows(u.News.Count > 0 ? u.News : ["- Small repairs."]); list.Margin = new(6, 0, 20, 4);
        var all = new Grid { Width = Math.Min(496, root.Size.Width - 96), RowSpacing = 0 }; foreach (var h in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto }) all.RowDefinitions.Add(new() { Height = h });
        var scroll = new ScrollViewer { Content = list, MaxHeight = Math.Clamp(root.Size.Height - 290, 160, 520) }; var foot = new Grid { Margin = new(0, 22, 6, 4), Children = { got } }; Grid.SetRow(scroll, 1); Grid.SetRow(foot, 2);
        all.Children.Add(head); all.Children.Add(scroll); all.Children.Add(foot); box.Content = all; box.Opened += (_, _) => got.Focus(MainWindow.How);
        await box.ShowAsync();
    }
}
