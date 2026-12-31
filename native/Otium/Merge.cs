using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace Otium;

/// What is on the screen takes over what changed. Whatever stays is not made anew, so nothing blinks, jumps or loses its place.
public static class Merge
{
    public static bool Same(Tile a, Tile b) => a.Theirs is not null || b.Theirs is not null ? a.Theirs == b.Theirs : a.Id is not null && a.Id == b.Id || a.Key is not null && a.Key == b.Key || (a.Id ?? a.Key ?? b.Id ?? b.Key) is null && a.Title == b.Title && a.Cover == b.Cover;
    static int Find(IList<Tile> all, Tile t) { for (var i = 0; i < all.Count; i++) if (Same(all[i], t)) return i; return -1; }

    /// Covers keep their order, so none runs away from under the mouse. One you have just added here stays as well, with its tick, although it is no longer a suggestion.
    public static void Tiles(IList<Tile> have, IReadOnlyList<Tile> want)
    {
        for (var i = have.Count - 1; i >= 0; i--)
            if (want.FirstOrDefault(w => Same(have[i], w)) is { } w) have[i].Take(w); else if (have[i] is not { Mine: true, AddedUid: not null }) have.RemoveAt(i);
        for (var n = 0; n < want.Count; n++)                 // what is new goes behind the one it follows
        {
            if (Find(have, want[n]) >= 0) continue;
            want[n].Shown = true; have.Insert(n == 0 ? 0 : Find(have, want[n - 1]) + 1, want[n]);
        }
    }
    public static void Rows(ObservableCollection<Row> have, IReadOnlyList<Row> want)
    {
        static bool Same(Row a, Row b) => a.Title == b.Title && a.Shape == b.Shape;
        for (var i = have.Count - 1; i >= 0; i--) if (!want.Any(w => Same(have[i], w))) have.RemoveAt(i);
        for (var n = 0; n < want.Count; n++)
        {
            var at = -1; for (var i = n; i < have.Count && at < 0; i++) if (Same(have[i], want[n])) at = i;
            if (at < 0) { have.Insert(n, want[n]); continue; }
            var row = have[at]; if (at != n) { have.RemoveAt(at); have.Insert(n, row); }
            row.Take(want[n]);
        }
    }
    /// The same for a panel: only what is missing or too much is touched.
    public static void Parts(Panel panel, params UIElement?[] want)
    {
        var all = want.OfType<UIElement>().ToList();
        for (var i = panel.Children.Count - 1; i >= 0; i--) if (!all.Contains(panel.Children[i])) panel.Children.RemoveAt(i);
        for (var n = 0; n < all.Count; n++) if (n >= panel.Children.Count || panel.Children[n] != all[n]) { panel.Children.Remove(all[n]); panel.Children.Insert(n, all[n]); }
    }
}

/// Makes the covers or the rows of one list, and keeps the used ones for that list alone. Given the bare template, Windows keeps one pool for all lists of the app, and a new page takes
/// covers out of a page that is just going. When that one was half gone already, Otium closed: "Element is already the child of another element". So every list needs a maker of its own.
public sealed partial class Maker : IElementFactory
{
    public string Of { get; set; } = "TileT"; readonly Stack<UIElement> used = new();
    public UIElement GetElement(ElementFactoryGetArgs e) => used.TryPop(out var one) ? one : (UIElement)((DataTemplate)Application.Current.Resources[Of]).LoadContent();
    public void RecycleElement(ElementFactoryRecycleArgs e) => used.Push(e.Element);
}

/// Rows under each other, each exactly as high as it says it is. Windows' own layout guesses the height of rows it has not drawn yet;
/// close to the end of a page that guess kept changing, the page changed its length with it, and the screen shook.
public sealed partial class Shelving : VirtualizingLayout
{
    static double High(VirtualizingLayoutContext all, int i) => all.GetItemAt(i) is Row r ? r.Height + Row.Around : 0;
    int from, to; readonly List<UIElement> held = [];       // the rows that are drawn
    // Windows may still ask a layout something when its page is gone for .NET. It is kept until the list it belongs to is gone too.
    static readonly List<Shelving> all_ = []; WeakReference<ItemsRepeater>? on; int gone;
    public Shelving() { all_.RemoveAll(s => s.on is null ? all_.Count > 200 : !s.on.TryGetTarget(out _) && ++s.gone > 3); all_.Add(this); }
    static partial void In(); static partial void Out();     // test builds: how often a layout began inside another
    protected override Size MeasureOverride(VirtualizingLayoutContext all, Size room)
    {
        In(); var (y, see) = (0.0, all.RealizationRect); (from, to) = (int.MaxValue, -1); held.Clear();
        for (var i = 0; i < all.ItemCount; i++)
        {
            var h = High(all, i); if (y + h > see.Top && y < see.Bottom) { var e = all.GetOrCreateElementAt(i); e.Measure(new(room.Width, h)); held.Add(e); if (on is null && VisualTreeHelper.GetParent(e) is ItemsRepeater r) on = new(r); from = Math.Min(from, i); to = i; }
            y += h;
        }
        Out(); return new(double.IsInfinity(room.Width) ? 0 : room.Width, y);
    }
    /// Another list altogether: Windows leaves it to the layout to give the old rows back. Without this they stay, and stand among the new ones.
    protected override void OnItemsChangedCore(VirtualizingLayoutContext all, object source, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Reset) { foreach (var x in held) if (VisualTreeHelper.GetParent(x) is ItemsRepeater r && r.GetElementIndex(x) >= 0) all.RecycleElement(x); held.Clear(); }
        base.OnItemsChangedCore(all, source, e);
    }
    protected override Size ArrangeOverride(VirtualizingLayoutContext all, Size room)
    {
        var y = 0.0; for (var i = 0; i < all.ItemCount && i <= to; i++) { var h = High(all, i); if (i >= from) all.GetOrCreateElementAt(i).Arrange(new(0, y, room.Width, h)); y += h; }
        return room;
    }
}
