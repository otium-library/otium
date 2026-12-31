using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using Windows.System;

namespace Otium;

/// A tier list as one picture: seen first, then saved or copied. What has no tier yet is not on it. Nothing leaves the PC by this.
public sealed partial class TierPicture : UserControl, IOver
{
    const double Wide = 1200, Label = 118; readonly string name; readonly Grid sheet; readonly Button save, copy; readonly TextBlock note; bool ready, busy, shut; int waiting;
    public TierPicture(string name, List<(string Name, IReadOnlyList<Tile> Tiles)> rows)
    {
        RequestedTheme = Prefs.Theme; this.name = name; sheet = Make(rows.Where(r => r.Name != Tiers.Loose).ToList()); note = new() { Text = "Getting the covers", FontSize = 14, Opacity = 0.8, VerticalAlignment = VerticalAlignment.Center, Margin = new(6, 0, 0, 0) };
        save = Look.Button("Save as a picture", "Lead", () => _ = Save()); copy = Look.Button("Copy", "Act", () => _ = Copy()); save.IsEnabled = copy.IsEnabled = false; ToolTipService.SetToolTip(copy, "Then paste it into a chat or a post");
        var room = new ScrollViewer { HorizontalScrollMode = ScrollMode.Disabled, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new(40, 0, 40, 10), Content = new Viewbox { Child = sheet, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, MaxWidth = 900, HorizontalAlignment = HorizontalAlignment.Center } }; Grid.SetRow(room, 1);
        var foot = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, HorizontalAlignment = HorizontalAlignment.Center, Margin = new(0, 14, 0, 28), Children = { save, copy, note } }; Grid.SetRow(foot, 2);
        var head = new TextBlock { Text = "Share this list", FontFamily = Look.Poster, FontSize = 36, HorizontalAlignment = HorizontalAlignment.Center, Margin = new(0, 50, 0, 16) }; AutomationProperties.SetHeadingLevel(head, Microsoft.UI.Xaml.Automation.Peers.AutomationHeadingLevel.Level1);
        Content = new Grid { Background = new SolidColorBrush(Prefs.Room), RowDefinitions = { new() { Height = GridLength.Auto }, new(), new() { Height = GridLength.Auto } }, Children = { head, room, foot, Theatre.Close() } };
        _ = Late();
    }
    /// A cover that does not come does not hold up the picture: its name stands there.
    async Task Late() { for (var i = 0; i < 100 && waiting > 0 && !shut; i++) await Task.Delay(100); await Task.Delay(150); if (shut) return; ready = true; save.IsEnabled = copy.IsEnabled = true; Look.Put(note, null); if (FocusState == FocusState.Unfocused) save.Focus(MainWindow.How); }

    Grid Make(List<(string Name, IReadOnlyList<Tile> Tiles)> rows)
    {
        var n = rows.Sum(r => r.Tiles.Count); double w = n > 140 ? 66 : n > 60 ? 84 : 102, h = Math.Round(w * 1.5); var board = new StackPanel { Spacing = 6 };
        foreach (var (row, tiles) in rows)
        {
            var covers = new Flow { Margin = new(12) }; foreach (var t in tiles) covers.Children.Add(Cover(t, w, h)); Grid.SetColumn(covers, 1); var letter = Look.Caps(row, 50); letter.HorizontalAlignment = HorizontalAlignment.Center; letter.Foreground = new SolidColorBrush(Prefs.Dark);
            board.Children.Add(new Grid { CornerRadius = new(10), Background = Look.Ink(0x12), MinHeight = tiles.Count > 0 ? 0 : 84, ColumnDefinitions = { new() { Width = new(Label) }, new() }, Children = { new Border { Background = new SolidColorBrush(Tiers.All.First(a => a.Name == row).Ground), Child = letter }, covers } });
        }
        var title = new TextBlock { Text = name, FontFamily = Look.Poster, FontSize = 54, TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new(2, 0, 0, 14) }; var by = new TextBlock { Text = "Otium", FontFamily = Look.Poster, FontSize = 22, Opacity = 0.6, HorizontalAlignment = HorizontalAlignment.Right, Margin = new(0, 12, 2, 0) };
        return new Grid { Width = Wide, Background = new SolidColorBrush(Prefs.Room), Padding = new(40, 30, 40, 24), Children = { new StackPanel { Children = { title, board, by } } } };
    }
    Grid Cover(Tile t, double w, double h)
    {
        var img = new Image { Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; var words = TiersView.Tag(t.Title, 13); waiting++; _ = Fill();
        return new() { Width = w, Height = h, CornerRadius = new(7), Background = new SolidColorBrush(Prefs.Light ? Prefs.Read("#DAD9E0") : Prefs.Read("#2B2B33")), Children = { words, img } };
        async Task Fill()
        {
            if (await Art.Load(t.Cover, (int)(w * 2), null, h * 2) is not { } pic) { waiting--; return; } var told = false; void Told() { if (told) return; told = true; waiting--; }
            pic.ImageOpened += (_, _) => Told(); pic.ImageFailed += (_, _) => { Look.Show(words, true); Told(); }; Look.Wear(img, words, pic, false);
        }
    }

    /// The picture as a file in memory, as sharp as the screen shows it and at least twice as large as it is drawn.
    internal Task<byte[]?> Bytes() => Bytes(sheet);
    internal static async Task<byte[]?> Bytes(UIElement of)
    {
        var t = new RenderTargetBitmap(); await t.RenderAsync(of); if (t.PixelWidth == 0) return null; var px = (await t.GetPixelsAsync()).ToArray();
        using var s = new InMemoryRandomAccessStream(); var e = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, s); e.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, (uint)t.PixelWidth, (uint)t.PixelHeight, 96, 96, px); await e.FlushAsync();
        var all = new byte[s.Size]; s.Seek(0); using var r = s.AsStreamForRead(); await r.ReadExactlyAsync(all); return all;
    }
    async Task Do(Func<byte[], Task<string?>> then)
    {
        if (!ready || busy) return; busy = true; string? said; try { said = await Bytes() is { } all ? await then(all) : "The picture could not be made. Try again."; } catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException) { said = "That did not work. Try another folder."; } busy = false; if (said is not null) Look.Put(note, said);
    }
    Task Save() => Do(all => Save(all, name));
    /// Asks where to. Null when nobody chose a place.
    internal static async Task<string?> Save(byte[] all, string name)
    {
        var pick = new Microsoft.Windows.Storage.Pickers.FileSavePicker(MainWindow.Now.AppWindow.Id) { SuggestedStartLocation = Microsoft.Windows.Storage.Pickers.PickerLocationId.PicturesLibrary, SuggestedFileName = File_(name), DefaultFileExtension = ".png" }; pick.FileTypeChoices.Add("Picture", new List<string> { ".png" });
        if (await pick.PickSaveFileAsync() is not { } f) return null; await File.WriteAllBytesAsync(f.Path, all); return "Saved";
    }
    Task Copy() => Do(Copy);
    internal static async Task<string?> Copy(byte[] all)
    {
        var s = new InMemoryRandomAccessStream(); await s.WriteAsync(all.AsBuffer()); s.Seek(0); var p = new DataPackage(); p.SetBitmap(RandomAccessStreamReference.CreateFromStream(s)); Clipboard.SetContent(p); Clipboard.Flush(); return "Copied. Paste it where you like.";
    }
    internal static string File_(string name) { var s = string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? ' ' : c)).Trim(' ', '.'); return s == "" ? "Tier list" : s; }
    internal bool Ready => ready;
    public void Land() { if (ready) save.Focus(MainWindow.How); }
    public bool Key(VirtualKey k) { if (k != VirtualKey.Escape) return false; MainWindow.Now.Shut(); return true; }
    public void Closing() => shut = true;
}
