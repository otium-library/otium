using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace Otium;

/// What you did with a title: where it stands, your rating, how far you are. Made once; afterwards only what changed is drawn again, so a button stays where it is under the mouse.
public sealed partial class OwnView : UserControl
{
    readonly List<(string Value, RadioButton B)> states = []; readonly RatingView rate; readonly SentTo sent;
    readonly TextBlock count = new() { FontSize = 15, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, MinWidth = 130, TextAlignment = TextAlignment.Center };
    readonly StackPanel counter = new() { Orientation = Orientation.Horizontal, Spacing = 10 };
    TitleData d;

    public OwnView(TitleData of, Action<Ask, string?> act, Action<Spot> place, Func<Color> accent)
    {
        d = of;
        var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        foreach (var s in of.Statuses)
        {
            var b = new RadioButton { Content = s.Label, Style = Look.Of("Pill"), GroupName = "status" + GetHashCode() };
            b.Click += (_, _) => { if (d.Status != s.Value || !d.Mine) act(new Ask { Op = "set", Status = s.Value }, $"{d.Title}: {s.Label.ToLower()}"); }; states.Add((s.Value, b)); line.Children.Add(b);
        }
        rate = new(v => act(new Ask { Op = "set", Rating = v }, v == 0 ? "Rating removed" : $"You gave it {RatingView.Say(v)}"), accent); sent = new(place); rate.Shown += sent.Rate;
        Button Step(string glyph, int by, string name) { var b = new Button { Style = Look.Of("Icon"), Content = glyph, FontSize = 14 }; AutomationProperties.SetName(b, name); ToolTipService.SetToolTip(b, name); b.Click += (_, _) => act(new Ask { Op = "step", By = by }, null); return b; }
        counter.Children.Add(Step("\uE738", -1, "One less")); counter.Children.Add(count); counter.Children.Add(Step("\uE710", 1, "One more"));
        Content = new StackPanel { Spacing = 12, Children = { new TextBlock { Text = "Yours", Style = Look.Of("Head") }, Look.Across(line), rate, sent, counter } };
        Show(of);
    }
    public void Show(TitleData now)
    {
        d = now; foreach (var (v, b) in states) b.IsChecked = d.Mine && v == d.Status;
        Look.Show(counter, d.Mine && d.Unit is not null); var one = d.Unit == "chapters" ? "Chapter" : "Episode"; count.Text = d.Total > 0 ? $"{one} {d.Done} of {d.Total}" : $"{one} {d.Done}";
        sent.Show(d.Places, d.Kind is "movie" or "tv" or "anime" or "manga" && d.Places.All(p => p.How is not ("send" or "signin"))); rate.Show(d.MyRating);
    }
}
