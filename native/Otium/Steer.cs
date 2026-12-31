using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.System;

namespace Otium;

/// The window under a controller: what each button does on a page, in a small sheet, in a box with a question, over a picture and in a video.
public sealed partial class MainWindow
{
    readonly DispatcherTimer pad = new() { Interval = TimeSpan.FromSeconds(2) };      // looked for every 2 seconds, read quickly only while one is in use
    int held; long repeatAt; bool handed;
    void Pad()
    {
        var h = Pads.Read(); var front = !asleep && GetForegroundWindow() == WinRT.Interop.WindowNative.GetWindowHandle(this);
        var want = TimeSpan.FromMilliseconds(!Pads.Here || asleep ? 2000 : !front ? 300 : h.Roll != 0 ? 15 : 33); if (pad.Interval != want) pad.Interval = want;
        if (!Pads.Here && handed) Unhand(); if (front) Feel(h); else held = h.Down;                               // a button that brought you here is not pressed here
    }

    /// The buttons that are down now. What was not down before is a press; a direction that is held goes on by itself, and so does rubbing out.
    internal void Feel(Hand h)
    {
        const int again = Hand.Ways | Hand.LT | Hand.RT; var now = Environment.TickCount64; var fresh = h.Down & ~held; var lasting = Letters.Open ? Hand.Ways | Hand.X : again;
        if ((h.Down & lasting) != 0 && (h.Down & lasting) == (held & lasting)) { if (now >= repeatAt) { fresh |= h.Down & lasting; repeatAt = now + 130; } } else if ((fresh & lasting) != 0) repeatAt = now + 420;
        held = h.Down; if (fresh == 0 && h.Roll == 0) return;
        handed = keyed = true;
        if (Letters.Open) { if (Letters.Feel(fresh)) Step(FocusNavigationDirection.Down); Say_(); return; }
        if (h.Roll != 0) Roll(-h.Roll);
        if (fresh != 0) Do(fresh);
        Say_();
    }
    void Do(int fresh)
    {
        bool On(int bit) => (fresh & bit) != 0; var sheet = Front(); var at = FocusManager.GetFocusedElement(Root.XamlRoot) as FrameworkElement;
        if (On(Hand.B)) { if (sheet is not null) Fold(sheet, at); else if (over is not null) Shut(); else if (!Tiers.Shut() && !Back()) Top(); return; }
        if (On(Hand.View)) { Whole(); return; }
        if (On(Hand.Ways)) Step(On(Hand.Up) ? FocusNavigationDirection.Up : On(Hand.Low) ? FocusNavigationDirection.Down : On(Hand.Left) ? FocusNavigationDirection.Left : FocusNavigationDirection.Right);
        if (On(Hand.A)) { if (at is null || sheet is not null && !Inside(at, sheet.Child) || sheet is null && over is null && !Inside(at, Root)) Step(FocusNavigationDirection.Down); else Press(at); return; }
        if (sheet is null && over is Theatre film) { if (On(Hand.X)) film.Pause(); if (On(Hand.LT)) film.Skip(-10); if (On(Hand.RT)) film.Skip(10); return; }
        if (sheet is null && over is Story told_) { if (On(Hand.LT)) told_.Key(VirtualKey.Left); if (On(Hand.RT)) told_.Key(VirtualKey.Right); if (On(Hand.X)) told_.Rest(); return; }
        if (sheet is null && over is Crop cut) { if (On(Hand.LT)) cut.Key(VirtualKey.Subtract); if (On(Hand.RT)) cut.Key(VirtualKey.Add); return; }
        if (On(Hand.LT | Hand.RT)) Leaf(On(Hand.LT) ? -1 : 1);
        if (On(Hand.X) && over is null && Told(at) is { } news) { news.DropAt(at); return; }
        if (sheet is not null || over is not null) return;
        if (On(Hand.X)) { if (at is Button { DataContext: Tile { IsTitle: true } t } on && Inside(on, Host)) { if (t.Seat is not null) Seat(); else { var m = Look.Menu(t); m.Opened += (_, _) => First(Front()?.Child); m.ShowAt(on); } } return; }
        if (Bar.Visibility != Visibility.Visible) return;                                                          // before the first evening there is nowhere else to go
        if (On(Hand.Y)) { OnSearch(this, new()); DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () => { if (view is SearchView { Field: var f } && Within<TextBox>(f) is { } box) { box.Focus(FocusState.Keyboard); Letters.For(box, Root.XamlRoot); Say_(); } }); }
        if (On(Hand.Menu)) { OnProfile(ProfileButton, new()); DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () => First(Front()?.Child)); }
        if (On(Hand.LB | Hand.RB)) { var i = Place(mode) + (On(Hand.RB) ? 1 : -1); if (i >= 0 && i < Tabs.Children.Count) Go((string)((RadioButton)Tabs.Children[i]).Tag); }
    }

    /* ------------------------------------------------ what is in front */
    /// The small sheet, list or box that lies over the page now. Words that hang on the mouse are none.
    Popup? Front() => VisualTreeHelper.GetOpenPopupsForXamlRoot(Root.XamlRoot).FirstOrDefault(p => p.Child is not (null or ToolTip or Microsoft.UI.Xaml.Shapes.Shape) && !ReferenceEquals(p.Child, Letters.Child));
    void Fold(Popup sheet, FrameworkElement? at)
    {
        if (at is ComboBoxItem && ItemsControl.ItemsControlFromItemContainer(at) is ComboBox c) { c.IsDropDownOpen = false; c.Focus(FocusState.Keyboard); return; }
        if ((sheet.Child as ContentDialog ?? Within<ContentDialog>(sheet.Child)) is { } box) { box.Hide(); return; }
        if (!Tiers.Shut()) sheet.IsOpen = false;
    }
    static void First(DependencyObject? of) { if (of is not null && FocusManager.FindFirstFocusableElement(of) is Control c) c.Focus(FocusState.Keyboard); }
    static T? Within<T>(DependencyObject at) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(at); i++) { var c = VisualTreeHelper.GetChild(at, i); if (c is T t) return t; if (Within<T>(c) is { } d) return d; } return null;
    }
    /// Nothing is left to go back to: the page goes to its top, and you to the sections.
    void Top()
    {
        if (view is null || Bar.Visibility != Visibility.Visible) return; if (Roller(view) is { } s) s.ChangeView(null, 0, null, !Look.Motion);
        Tabs.Children.Cast<RadioButton>().FirstOrDefault(t => (string)t.Tag == mode)?.Focus(FocusState.Keyboard);
    }
    bool whole;
    /// The whole screen, for a television or simply for more of it.
    void Whole() { whole = !whole; AppWindow.SetPresenter(whole ? AppWindowPresenterKind.FullScreen : AppWindowPresenterKind.Overlapped); }

    /* ------------------------------------------------ pressing */
    void Press(FrameworkElement on)
    {
        switch (on)
        {
            case TextBox or PasswordBox: Letters.For((Control)on, Root.XamlRoot); break;
            case ComboBox c: c.IsDropDownOpen = true; break;
            case ComboBoxItem i when ItemsControl.ItemsControlFromItemContainer(i) is ComboBox c: c.SelectedIndex = c.IndexFromContainer(i); c.IsDropDownOpen = false; c.Focus(FocusState.Keyboard); break;
            case ToggleSwitch t: t.IsOn = !t.IsOn; break;
            case RadioButton r: ((ISelectionItemProvider)new RadioButtonAutomationPeer(r)).Select(); break;
            case ToggleButton t: ((IToggleProvider)new ToggleButtonAutomationPeer(t)).Toggle(); break;
            case HyperlinkButton l: ((IInvokeProvider)new HyperlinkButtonAutomationPeer(l)).Invoke(); break;
            case Button b: ((IInvokeProvider)new ButtonAutomationPeer(b)).Invoke(); break;
            case MenuFlyoutItem m: ((IInvokeProvider)new MenuFlyoutItemAutomationPeer(m)).Invoke(); break;
            case MenuFlyoutSubItem s: Unroll(s); break;
        }
    }
    /// A list inside a menu, like "Rate it": the menu gives way to it, so that a controller has one list in front of it and not two.
    void Unroll(MenuFlyoutSubItem s)
    {
        if (view is null) return; var m = new MenuFlyout(); var all = s.Items.ToList(); s.Items.Clear(); foreach (var i in all) m.Items.Add(i);
        var at = under_ is not null && under_.TryGetTarget(out var c) && c.IsLoaded ? c : view; Front()?.SetValue(Popup.IsOpenProperty, false); m.Opened += (_, _) => First(Front()?.Child); m.ShowAt(at);
    }
    WeakReference<FrameworkElement>? under_;

    /* ------------------------------------------------ scrolling */
    ScrollViewer? rolling; double aim; long rolled; UIElement Stage => Front()?.Child ?? over ?? (UIElement?)view ?? Root;
    /// What scrolls up and down around the thing you are at, or else the largest one on the page.
    ScrollViewer? Roller(UIElement stage)
    {
        static bool Can(ScrollViewer s) => s.ScrollableHeight > 4 && s.VerticalScrollMode != ScrollMode.Disabled;
        for (var up = FocusManager.GetFocusedElement(Root.XamlRoot) as DependencyObject; up is not null && up != stage; up = VisualTreeHelper.GetParent(up)) if (up is ScrollViewer s && Can(s) && Inside(s, stage)) return s;
        ScrollViewer? best = null; void Look_(DependencyObject at) { for (var i = 0; i < VisualTreeHelper.GetChildrenCount(at); i++) { var c = VisualTreeHelper.GetChild(at, i); if (c is ScrollViewer s && Can(s)) { if (best is null || s.ActualHeight * s.ActualWidth > best.ActualHeight * best.ActualWidth) best = s; } else Look_(c); } }
        if (stage is ScrollViewer own && Can(own)) return own; Look_(stage); return best;
    }
    void Roll(double by)
    {
        var now = Environment.TickCount64; var gone = now - rolled; rolled = now;
        if (gone > 150 || rolling is not { IsLoaded: true }) { rolling = Roller(Stage); if (rolling is null) return; aim = rolling.VerticalOffset; gone = 16; }
        adrift = true; aim = Math.Clamp(aim + by * Math.Abs(by) * 2.4 * gone, 0, rolling.ScrollableHeight); rolling.ChangeView(null, aim, null, true);
    }
    void Leaf(int way) { adrift = true; if (Roller(Stage) is { } s) s.ChangeView(null, Math.Clamp(s.VerticalOffset + way * s.ViewportHeight * 0.8, 0, s.ScrollableHeight), null, !Look.Motion); }
    /// The page was scrolled away from the thing you were at: go on with what is to be seen now.
    /// The page was scrolled by hand since the last step.
    bool adrift;
    /// The page follows, so that what you are at is never under the bar or at the very edge.
    bool Onto(Control c)
    {
        adrift = false; if (!c.Focus(FocusState.Keyboard)) return false; if (view is null || !Inside(c, view) || c.DataContext is Tile { Shape: not "thumb" }) return true;        // a cover does so itself
        var y = c.TransformToVisual(Root).TransformPoint(default).Y; if (y < 110 || y + c.ActualHeight > Root.ActualHeight - 110) c.StartBringIntoView(new() { VerticalAlignmentRatio = 0.5, AnimationDesired = Look.Motion }); return true;
    }
    Control? Seen(FrameworkElement at, FocusNavigationDirection go)
    {
        if (view is null || !adrift || !Inside(at, view)) return null; var stage = Under_(view); Rect Of(FrameworkElement e) => e.TransformToVisual(Root).TransformBounds(new(0, 0, e.ActualWidth, e.ActualHeight));
        double top = 50, end = Root.ActualHeight; var here = Of(at); if (here.Bottom > top + 10 && here.Top < end - 10) return null; var up = go == FocusNavigationDirection.Up;
        return stage.Select(c => (C: c, R: Of(c))).Where(x => x.R.Top >= top && x.R.Bottom <= end && x.R.Width > 4 && x.R.Right > 0 && x.R.Left < Root.ActualWidth).OrderBy(x => Math.Round((up ? end - x.R.Bottom : x.R.Top - top) / 40)).ThenBy(x => Math.Abs(x.R.Left - here.Left)).Select(x => x.C).FirstOrDefault();
    }
    /// The next thing in a direction. Windows has a search of its own for this, and it passes things over. Here sideways stays in the line you are in, up and down keep to your column,
    /// and a line that has nothing in your column comes before whatever is further away.
    Control? Next(FrameworkElement at, FocusNavigationDirection go, UIElement root)
    {
        Rect Of(FrameworkElement e) => e.TransformToVisual(null).TransformBounds(new(0, 0, e.ActualWidth, e.ActualHeight)); var a = Of(at); var wide = Root.ActualWidth;
        static double Shared(double a0, double a1, double b0, double b1) => Math.Min(a1, b1) - Math.Max(a0, b0); static bool Line(Rect p, Rect q) => Shared(p.Top, p.Bottom, q.Top, q.Bottom) > Math.Min(8, Math.Min(p.Height, q.Height) * 0.4);
        static bool Holds(Rect p, Rect q) => q.Width < p.Width * 0.6 && q.Left >= p.Left - 1 && q.Right <= p.Right + 1 && q.Top >= p.Top - 1 && q.Bottom <= p.Bottom + 1;       // the small X on a wider button lies to its right
        double Off(Rect r) => Math.Abs(r.Left + r.Width / 2 - a.Left - a.Width / 2); double Gap(Rect r) => Math.Max(0, -Shared(a.Left, a.Right, r.Left, r.Right));
        var all = Under_(root).Where(c => c != at).Select(c => (C: c, R: Of(c))).Where(x => x.R.Width > 3 && x.R.Height > 3 && x.R.Left > -5000).ToList();
        if (go is FocusNavigationDirection.Left or FocusNavigationDirection.Right)
        {
            var right = go == FocusNavigationDirection.Right; var beside = all.Where(x => Line(a, x.R) && (right ? x.R.Left >= a.Right - 3 || Holds(a, x.R) : x.R.Right <= a.Left + 3 || Holds(x.R, a))).ToList();
            if (beside.Count > 0) return beside.MinBy(x => (right ? x.R.Left - a.Right : a.Left - x.R.Right) + Math.Abs(x.R.Top + x.R.Height / 2 - a.Top - a.Height / 2) * 0.5).C;
            return right && at.DataContext is Tile t ? all.FirstOrDefault(x => x.C.DataContext is Row r && r.Live.Contains(t)).C : null;           // behind the last cover of a row: "See all"
        }
        var up = go == FocusNavigationDirection.Up; double Far(Rect r) => up ? a.Top - r.Bottom : r.Top - a.Bottom;
        var ahead = all.Where(x => Far(x.R) >= -4 && x.R.Right > 0 && x.R.Left < wide && (x.C.DataContext is not Row || Shared(a.Left, a.Right, x.R.Left, x.R.Right) > 0)).ToList(); if (ahead.Count == 0) return null;
        var first = ahead.MinBy(x => Far(x.R)); var mine = ahead.Where(x => Shared(a.Left, a.Right, x.R.Left, x.R.Right) > 1).ToList();
        if (mine.Count > 0) { var near = mine.Min(x => Far(x.R)); var below = mine.Where(x => Far(x.R) < near + 12).MinBy(x => Off(x.R)); if (below.C == first.C || Line(below.R, first.R) || Far(below.R) <= Far(first.R) + 12) return below.C; }
        return ahead.Where(x => Line(x.R, first.R)).MinBy(x => Gap(x.R) * 1000 + Off(x.R)).C;
    }
    /// Everything on it that can be pressed.
    static List<Control> Under_(DependencyObject at)
    {
        var all = new List<Control>(); void Go(DependencyObject o)
        {
            if (o is UIElement { Visibility: Visibility.Collapsed }) return; if (o is Control { IsTabStop: true, IsEnabled: true } c && c is ButtonBase or TextBox or PasswordBox or ComboBox or ToggleSwitch or Slider or MenuFlyoutItemBase or ComboBoxItem) { all.Add((Control)o); return; }
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) Go(VisualTreeHelper.GetChild(o, i));
        }
        Go(at); return all;
    }

    /* ------------------------------------------------ what the buttons do here */
    Point mouse;
    /// The mouse is back in your hand: the signs of the controller go.
    void Moused(object sender, PointerRoutedEventArgs e)
    {
        var p = e.GetCurrentPoint(Root).Position; var far = Math.Abs(p.X - mouse.X) + Math.Abs(p.Y - mouse.Y) > 3; mouse = p; if (far && handed && Environment.TickCount64 - walked > 400) Unhand();
    }
    void Unhand() { handed = false; Letters.Close(); Look.Show(Signs, false); Toast.Margin = new(24, 0, 24, 28); }
    void Say_() => DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
    {
        if (!handed) return; if (Letters.Open) { Look.Show(Signs, false); return; } var at = FocusManager.GetFocusedElement(Root.XamlRoot);
        if (Inside(at as DependencyObject, Host)) under_ = at is FrameworkElement f ? new(f) : null;
        if (over is null && Told(at) is not null) Hints.Fill(Signs, ([Hand.A], "Open"), ([Hand.X], "Dismiss"), ([Hand.B], Front() is null ? "Back" : "Close"));
        else if (Front() is not null) Hints.Fill(Signs, ([Hand.A], "Choose"), ([Hand.B], "Close"));
        else if (over is Theatre) Hints.Fill(Signs, ([Hand.X], "Pause"), ([Hand.LT, Hand.RT], "10 seconds"), ([Hand.B], "Close"));
        else if (over is Story) Hints.Fill(Signs, ([Hand.A], "Choose"), ([Hand.LT, Hand.RT], "Back and on"), ([Hand.X], "Pause"), ([Hand.B], "Close"));
        else if (over is Crop) Hints.Fill(Signs, ([Hand.A], "Use it"), ([Hand.LT, Hand.RT], "Size"), ([Hand.B], "Close"));
        else if (over is not null) Hints.Fill(Signs, ([Hand.A], "Choose"), ([Hand.B], "Close"));
        else
        {
            var all = new List<(int[], string)> { ([Hand.A], at is Button { DataContext: Tile { IsTitle: true } } ? "Open" : at is TextBox or PasswordBox ? "Write" : "Choose") }; if (past.Count > 0) all.Add(([Hand.B], "Back"));
            if (at is Button { DataContext: Tile { IsTitle: true } t }) all.Add(([Hand.X], t.Seat is null ? "More" : "Move")); if (Bar.Visibility == Visibility.Visible) { all.Add(([Hand.Y], "Search")); all.Add(([Hand.Menu], "You")); }
            Hints.Fill(Signs, [.. all]);
        }
        if (Signs.Visibility != Visibility.Visible) { Look.Show(Signs, true); Motion.FadeIn(Signs, 200); Toast.Margin = new(24, 0, 24, 76); }
    });
}
