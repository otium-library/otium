using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.UI;

namespace Otium;

/// One site: a card with its logo, its name, one line that says how it stands, and at most one button. A click connects it, or shows what can be done with it.
public sealed partial class SiteCard : UserControl
{
    readonly StackPanel more = new() { Spacing = 14, Width = 480 }; readonly Flyout sheet; readonly ContentControl logo = new() { Width = 44, Height = 44, IsTabStop = false, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top }; string worn = "";
    readonly Border tick = new() { Width = 24, Height = 24, CornerRadius = new(12), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top }; readonly FontIcon sign = new() { FontSize = 12, IsTextScaleFactorEnabled = false };
    readonly ProgressRing ring = new() { Width = 24, Height = 24, MinWidth = 24, MinHeight = 24, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, IsActive = false };
    readonly TextBlock name = new() { FontSize = 17, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis }, line = new() { FontSize = 13.5, Opacity = Prefs.Soft, TextTrimming = TextTrimming.CharacterEllipsis };
    readonly Button card, act; readonly Grid face = new() { Height = 148, Padding = new(18, 18, 18, 16) };
    readonly AccountsView owner;
    Account a = new(); bool wide; string drawn = "";
    public string Key => a.Key;

    public SiteCard(AccountsView owner)
    {
        this.owner = owner; card = new Button { Style = Look.Of("Act"), Height = 148, CornerRadius = new(14), HorizontalAlignment = HorizontalAlignment.Stretch, Padding = new(0) }; card.Click += (_, _) => Press(); act = Look.Button("", "Lead", Act);
        (act.Height, act.FontSize, act.Padding, act.CornerRadius, act.HorizontalAlignment, act.VerticalAlignment) = (32, 13.5, new(14, 0, 14, 0), new(16), HorizontalAlignment.Right, VerticalAlignment.Top); tick.Child = sign;
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Spacing = 2, Children = { name, line } }; foreach (var e in new UIElement[] { logo, words, tick, ring }) { e.IsHitTestVisible = false; face.Children.Add(e); } face.Children.Add(act); face.Background = null;
        sheet = new Flyout { Content = more, FlyoutPresenterStyle = new Style(typeof(FlyoutPresenter)) { BasedOn = Look.Of("Sheet"), Setters = { new Setter(FrameworkElement.RequestedThemeProperty, Prefs.Theme), new Setter(MaxWidthProperty, 560.0), new Setter(PaddingProperty, new Thickness(22)) } }, Placement = Microsoft.UI.Xaml.Controls.Primitives.FlyoutPlacementMode.Bottom };
        sheet.Closed += (_, _) => wide = false; Content = new Grid { Children = { card, face } };
        AllowDrop = true;
        DragOver += (_, e) => { if (a.File) { e.AcceptedOperation = DataPackageOperation.Copy; e.DragUIOverride.Caption = $"Read it into {a.Name}"; } };
        Drop += async (_, e) => { if (a.File && e.DataView.Contains(StandardDataFormats.StorageItems)) foreach (var f in await e.DataView.GetStorageItemsAsync()) if (f is StorageFile s) await Take(s.Path); };
    }
    public void Fill(Account fresh) { a = fresh; Draw(false); }
    /// The small button lies on the card, where Windows does not find it with the arrows: it is to the right of the card, and the card to its left and under it.
    public Control? Way(Control at, Microsoft.UI.Xaml.Input.FocusNavigationDirection go) => at == card && go == Microsoft.UI.Xaml.Input.FocusNavigationDirection.Right && act.Visibility == Visibility.Visible && act.IsEnabled ? act
        : at == act && go is Microsoft.UI.Xaml.Input.FocusNavigationDirection.Left or Microsoft.UI.Xaml.Input.FocusNavigationDirection.Down ? card : null;
    /// One click where one is enough: a site that only asks for your yes opens at once, one that gives a file opens where the file is. Only what has to be typed or chosen is asked for.
    void Press()
    {
        if (a is { State: "todo", Mode: "code" or "signin" }) { Begin(); return; }
        if (a is { State: "todo", Found: not "" }) { Go("connect", a.Found); return; }
        if (a is { State: "todo", Mode: "auto", Ask: "" or not "", Options.Count: > 0 }) { Go("connect", a.Options[0].Value); return; }
        if (a is { State: "todo", Fetch: not "" }) Fetch(); Expand();
    }
    async void Begin() { var got = await owner.Post(a.Mode == "code" ? "connect" : "signin", new Ask { Service = a.Key }); if (got?.Url is { } u) Look.Browse(u); }
    async void Fetch() { var page = a.Fetch; if (await owner.Post("fetch", new Ask { Service = a.Key }) is { Error: null }) Look.Browse(page); }
    public void Expand() { wide = true; Draw(true); if (IsLoaded) sheet.ShowAt(card); }
    public void Shut() => sheet.Hide();

    /// The one button on the card.
    async void Act()
    {
        switch (a.Act)
        {
            case "send":
                if (!a.Sends && !await MainWindow.Now.Sure(a.Todo == 1 ? $"Send one title to {a.Name}?" : $"Send {a.Todo:N0} titles to {a.Name}?", $"{string.Join(", ", a.Names)}{(a.Todo > a.Names.Count ? $" and {a.Todo - a.Names.Count:N0} more" : "")}. They are added to your list there, with your rating. Nothing is deleted, and nothing you rated there is changed.", "Send")) return;
                await owner.Post("sites", new Ask { Op = "send", Service = a.Key }); break;
            case "stop": await owner.Post("sites", new Ask { Op = "stop", Service = a.Key }); break;
            case "bring":
                if (await owner.Post("outbox", new Ask { Op = "file", Kind = a.Kind }) is not { Ok: true, Path: { } path } got) return;
                Look.Folder(path, true); Look.Browse(got.Url); MainWindow.Now.Say(a.Kind == "watch" ? $"On {a.Name}, choose Import in your watchlist and give it this file" : $"Drop this file on the page of {a.Name}"); break;
            case "taken":
                var kind = a.Kind; if (await owner.Post("outbox", new Ask { Op = "imported", Kind = kind }) is { Ok: true }) MainWindow.Now.Say($"{a.Name} is up to date", async () => { await owner.Post("outbox", new Ask { Op = "again", Kind = kind }); }); break;
            case "walk": MainWindow.Now.Walk(); break;
            case "signin": Begin(); break;
        }
    }

    string opened = "";
    static TextBlock Soft(string t) => new() { Text = t, Style = Look.Of("Soft"), TextWrapping = TextWrapping.Wrap };
    void Draw(bool force)
    {
        if (worn != a.Key) { worn = a.Key; var tile = Look.Brand(a.Key, 44); if (owner.Start) tile.Background = Prefs.Lamp; logo.Content = tile; }
        name.Text = a.Name; line.Text = a.State == "busy" && a.CodeUrl != "" ? "Accept in your browser" : a.State == "busy" && a.Watching ? "Waiting for your file" : a.Short; ToolTipService.SetToolTip(card, a.State is "ok" or "bad" ? a.Line : null);
        var busy = a.State == "busy"; Look.Show(act, a.Do != ""); act.Content = a.Do; act.Style = Look.Of(a.Act == "stop" ? "Small" : "Lead"); act.Height = 32; Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(act, $"{a.Do}: {a.Name}, {a.Short}");
        ring.IsActive = busy && a.Do == ""; Look.Show(ring, ring.IsActive); Look.Show(tick, !busy && a.Do == "" && a.State is "ok" or "bad"); (sign.Glyph, tick.Background, sign.Foreground) = a.State == "bad" ? ("\uE7BA", Tone(240, 170, 90), new SolidColorBrush(Prefs.Dark)) : ("\uE73E", Tone(120, 214, 150), new SolidColorBrush(Prefs.Dark)); static SolidColorBrush Tone(byte r, byte g, byte b) => new(Color.FromArgb(255, r, g, b));
        var ink = a.State == "todo" ? (byte)0x10 : (byte)0x1E; card.Background = owner.Start ? new SolidColorBrush(Color.FromArgb(ink, 255, 255, 255)) : Look.Ink(ink); logo.Opacity = a.State == "todo" ? 0.85 : 1; card.BorderThickness = new(busy ? 2 : 0); card.BorderBrush = busy ? owner.Start ? Prefs.Lamp : Prefs.Brush : null;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(card, $"{(a.State == "todo" ? "Connect " : "")}{a.Name}, {line.Text}");
        if (wide && a.State == "ok" && opened == "busy") { sheet.Hide(); } opened = a.State;
        var stamp = $"{a.Key}{a.State}{a.Code}{a.Sends}{a.CanSend}{a.SignIn}{a.Problem}{a.Watching}{a.Got.Count}{string.Join(',', a.Options.Select(o => o.On))}{a.Value}{a.Act}";
        if (!wide || !force && stamp == drawn) return;          // while you are typing, an update never clears the box
        drawn = stamp; more.Children.Clear();
        more.Children.Add(new StackPanel { Spacing = 4, Children = { new TextBlock { Text = a.Name, Style = Look.Of("Head") }, Soft(a.State is "ok" or "bad" ? a.Line : a.Gives) } });
        if (a.Problem != "") more.Children.Add(new TextBlock { Text = a.Problem, FontSize = 14.5, TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(Prefs.On(Color.FromArgb(255, 246, 190, 120), 4.8)) });
        if (a.CodeUrl != "")
        {
            more.Children.Add(Soft(a.Code == "" ? $"{a.Name} is open in your browser. Accept there, and your lists come here by themselves." : $"{a.Name} is open in your browser with this code filled in. Accept there, and your lists come here by themselves. If the box is empty, type the code."));
            if (a.Code != "") more.Children.Add(new TextBlock { Text = a.Code, FontFamily = Look.Poster, FontSize = 72, CharacterSpacing = 120, IsTextSelectionEnabled = true });
            var row = new List<UIElement> { Look.Button("Open the page again", "Act", () => Look.Browse(a.CodeUrl)) };
            if (a.Code != "") row.Add(Look.Button("Copy the code", "Act", () => { var p = new DataPackage(); p.SetText(a.Code); Clipboard.SetContent(p); MainWindow.Now.Say("Code copied"); }));
            row.Add(Look.Button("Cancel", "Act", () => Go("cancel"))); more.Children.Add(Line([.. row]));
            return;
        }
        if (a.Watching)
        {
            Steps();
            more.Children.Add(Soft((a.Got.Count > 0 ? $"Got {string.Join(" and ", a.Got)}. " : "") + $"Waiting for {string.Join(" and ", a.Left)}. Only files from {a.Name} are taken, and they stay in your Downloads folder too."));
            more.Children.Add(Line(Look.Button(a.Got.Count > 0 ? "That was all" : "Cancel", "Act", () => Go("cancel")), Look.Button("Choose the file myself", "Act", Choose)));
            return;
        }
        if (a.State == "busy") { more.Children.Add(Soft(a.Line + ". This can take a minute. You can go on using the app.")); return; }
        if (a.Fetch != "") more.Children.Add(Line(Look.Button(a.State == "todo" ? $"Get my lists from {a.Name}" : "Get a newer file", "Act", Fetch), Soft(a.State == "todo" ? "Opens the right page. The file is taken by itself when you have downloaded it." : "Opens the right page and takes the file by itself.")));
        if (a.State != "ok") { if (a.Steps.Count == 1 && a.Steps[0].Url == "") more.Children.Add(Soft(a.Steps[0].Text)); else Steps(); }
        if (a.Mode == "code" && a.State != "ok") more.Children.Add(Line(Look.Button($"Connect {a.Name}", "Act", Begin)));
        if (a.Mode == "signin" && a.State != "ok") more.Children.Add(Line(Look.Button($"Connect {a.Name}", "Act", Begin), Soft(a.File ? "or use a file:" : "or, without signing in, type your name:")));
        if (a.SignIn && a.State == "ok") more.Children.Add(Line(Look.Button($"Sign in to {a.Name}", "Act", Begin), Soft("so your list stays up to date by itself, private ones come too, and what you add here can go there")));
        var inside = a.Mode == "signin" && a.CanSend;       // signed in: a name or a file would change nothing any more
        if (a.Found != "" && a.State != "ok") more.Children.Add(Line(Look.Button($"Connect {a.Name}", "Act", () => Go("connect", a.Found)), Soft("or paste the link to another profile:")));
        if (a.Options.Count > 1) { var pick = new List<UIElement> { Soft("Account on this PC:") }; foreach (var o in a.Options) { var b = new RadioButton { Content = o.Label, IsChecked = o.On, Style = Look.Of("Pill"), GroupName = "steam" }; b.Click += (_, _) => { if (!o.On) Go("connect", o.Value); }; pick.Add(b); } more.Children.Add(Line([.. pick])); }
        if (a.Ask != "" && !inside && !(a.Mode == "auto" && a.State != "ok" && a.Options.Count == 0))
        {
            var secret = new PasswordBox { PlaceholderText = a.Ask, Width = 340, Height = 42, FontSize = 15, Padding = new(16, 9, 12, 8), CornerRadius = new(21) }; var plain = new TextBox { Text = a.Value, PlaceholderText = a.Ask, Width = 340, Style = Look.Of("Field") };
            void Send() => Go("connect", a.Secret ? secret.Password : plain.Text);
            (a.Secret ? (UIElement)secret : plain).KeyDown += (_, e) => { if (e.Key == Windows.System.VirtualKey.Enter) Send(); };
            more.Children.Add(Line(a.Secret ? secret : plain, Look.Button(a.State == "ok" ? "Save" : a.Mode == "auto" || a.Key == "tmdb" ? "Save the key" : "Connect", "Act", Send)));
        }
        if (a.File && !inside) more.Children.Add(Line(Look.Button("Choose a file myself", a.Fetch != "" || a.Mode == "signin" ? "Small" : "Act", Choose), Soft("or drop it here")));
        if (a.State is "ok" or "bad")
        {
            if (a.CanSend)
            {
                var on = new ToggleSwitch { IsOn = a.Sends, OnContent = $"What I do here goes to {a.Name}", OffContent = $"What I do here goes to {a.Name}" };
                on.Toggled += async (_, _) => { if (on.IsOn == a.Sends) return; a.Sends = on.IsOn; await owner.Post("sending", new Ask { Service = a.Key, On = on.IsOn }); };
                more.Children.Add(on);
            }
            else if (a.Act == "taken") more.Children.Add(Line(Look.Button("Not yet, open the page again", "Small", () => { Look.Folder(a.Path, true); Look.Browse(a.Url); })));
            more.Children.Add(a.Key == "tmdb" ? Line(Look.Button("Forget the key", "Small", () => Go("disconnect"))) : Line(Look.Button("Update now", "Small", () => Go("refresh")), Look.Button("Disconnect", "Small", async () => { if (await MainWindow.Now.Sure($"Disconnect {a.Name}?", $"Titles that only came from {a.Name} leave this app. Nothing changes on {a.Name} itself, and you can connect it again whenever you like.", "Disconnect")) Go("disconnect"); })));
        }
    }
    void Steps()
    {
        // one grid for all steps, so the numbers stand level with their words and the buttons under each other
        var list = new Grid { ColumnSpacing = 14, RowSpacing = 10 }; var n = 0; foreach (var w in new[] { new GridLength(18), new(1, GridUnitType.Star), GridLength.Auto }) list.ColumnDefinitions.Add(new() { Width = w });
        void Put(FrameworkElement e, int column) { e.VerticalAlignment = VerticalAlignment.Center; Grid.SetRow(e, n); Grid.SetColumn(e, column); list.Children.Add(e); }
        foreach (var s in a.Steps)
        {
            list.RowDefinitions.Add(new() { Height = GridLength.Auto });
            var step = Look.Caps((n + 1).ToString(), 20); step.Opacity = 0.7; Put(step, 0); Put(new TextBlock { Text = s.Text, FontSize = 15, TextWrapping = TextWrapping.Wrap }, 1);
            if (s.Url != "") Put(Look.Button(s.Label, "Small", async () => { Look.Browse(s.Url); if (a.Fetch != "" && !a.Watching) await owner.Post("fetch", new Ask { Service = a.Key }); }), 2);      // whichever button they start with, the file is waited for
            n++;
        }
        more.Children.Add(list);
    }
    /// Things side by side. Words take the room that is left and go on in a second line, so nothing behind them is pushed out of the window.
    static Grid Line(params UIElement[] all)
    {
        var p = new Grid { ColumnSpacing = 10, HorizontalAlignment = HorizontalAlignment.Left };
        foreach (var e in all) { if (e is FrameworkElement f) { f.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(f, p.ColumnDefinitions.Count); } p.ColumnDefinitions.Add(new() { Width = e is TextBlock { Text.Length: > 24 } ? new(1, GridUnitType.Star) : GridLength.Auto }); p.Children.Add(e); }
        return p;
    }
    async void Go(string what, string? value = null) => await owner.Post(what, new Ask { Service = a.Key, Value = value });
    async Task Take(string path) => await owner.Post("file", new Ask { Service = a.Key, Path = path });
    async void Choose()
    {
        var pick = new Microsoft.Windows.Storage.Pickers.FileOpenPicker(MainWindow.Now.AppWindow.Id) { SuggestedStartLocation = Microsoft.Windows.Storage.Pickers.PickerLocationId.Downloads };
        foreach (var x in a.Accept.Split(',')) pick.FileTypeFilter.Add(x);
        if (await pick.PickSingleFileAsync() is { } f) await Take(f.Path);
    }
}

/// Every site as a card, one button that brings all of them up to date, and one switch. Your sites shows it, and so do Settings and the first evening.
public sealed partial class AccountsView : UserControl
{
    readonly Grid cards = new() { ColumnSpacing = 14, RowSpacing = 14 }; readonly List<SiteCard> all = []; string order = ""; int across; readonly DispatcherTimer poll = new() { Interval = TimeSpan.FromSeconds(1.6) };
    readonly TextBlock says = new() { FontSize = 15, Opacity = 0.8, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap }; readonly Button sync; readonly ToggleSwitch keep = new() { OnContent = "", OffContent = "", MinWidth = 0, VerticalAlignment = VerticalAlignment.Center };
    readonly Grid head = new() { ColumnSpacing = 16, Margin = new(0, 0, 0, 18) }, step = new() { ColumnSpacing = 14, Margin = new(0, 22, 0, 0) }; readonly Button key; Account? tmdb; readonly SiteCard keyCard; bool filling;
    public int Connected { get; private set; }
    /// On the first evening, whose page is dark in both themes.
    public bool Start { get; }

    public AccountsView(bool start = false)
    {
        Start = start;
        sync = Look.Button("Sync everything", "Lead", Sync); foreach (var w in new[] { new GridLength(1, GridUnitType.Star), GridLength.Auto }) head.ColumnDefinitions.Add(new() { Width = w }); Grid.SetColumn(sync, 1); head.Children.Add(says); head.Children.Add(sync); if (start) head.Visibility = Visibility.Collapsed;
        foreach (var w in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star) }) step.ColumnDefinitions.Add(new() { Width = w }); Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(keep, "Keep my sites in step");
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { new TextBlock { Text = "Keep my sites in step", FontSize = 15, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold }, new TextBlock { Text = "What I add, rate or finish here also goes to the sites I sign in to. Nothing is ever deleted there.", Style = Look.Of("Soft"), FontSize = 13.5 } } }; Grid.SetColumn(words, 1); step.Children.Add(keep); step.Children.Add(words);
        keep.Toggled += async (_, _) => { if (filling) return; var on = keep.IsOn; await Post("sites", new Ask { Op = "keep", On = on }); if (on && Missing() is { Length: > 0 } m) MainWindow.Now.Say($"Sign in to {m} once. Until then nothing can go there."); };
        keyCard = new(this) { Height = 0, Opacity = 0, IsHitTestVisible = false }; key = Look.Button("Use a TMDB key of your own", "Link", () => keyCard.Expand()); key.Margin = new(-8, 0, 0, 0);
        var small = new TextBlock { Text = "The logos belong to their owners and only show which service is meant. Otium is not made or endorsed by any of them.", Style = Look.Of("Soft"), FontSize = 12.5, Margin = new(0, 18, 0, 0) };
        Content = new StackPanel { Children = { head, cards, step, small, new Grid { Height = 32, Margin = new(0, 6, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, Children = { keyCard, key } } } }; if (start) Look.Show(key, false);
        poll.Tick += (_, _) => _ = Load(); Loaded += (_, _) => _ = Load(); Unloaded += (_, _) => poll.Stop(); SizeChanged += (_, _) => Lay();
    }
    /// As many beside each other as there is room for, all of one width.
    void Lay(bool anew = false)
    {
        var n = Math.Clamp((int)((ActualWidth + 14) / 214), 1, 5); if (n == across && !anew || ActualWidth < 1) return; across = n; cards.ColumnDefinitions.Clear(); cards.RowDefinitions.Clear();
        for (var i = 0; i < n; i++) cards.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) }); for (var i = 0; i <= (all.Count - 1) / n; i++) cards.RowDefinitions.Add(new() { Height = GridLength.Auto });
        for (var i = 0; i < all.Count; i++) { Grid.SetColumn(all[i], i % n); Grid.SetRow(all[i], i / n); }
    }
    /// Reads every list, and takes what is missing to your sites. A site you do not keep in step gets it only when you say so, each time.
    async void Sync()
    {
        var ask = now.Where(a => a is { Act: "send", Sends: false }).ToList(); List<string>? keys = null;
        if (ask.Count > 0 && await MainWindow.Now.Sure("Send what is missing, too?", $"{string.Join(" and ", ask.Select(a => $"{a.Todo:N0} {(a.Todo == 1 ? "title" : "titles")} to {a.Name}"))}. They are added to your list there, with your rating. Nothing is deleted, and nothing you rated there is changed.", "Yes, send them", "Only read my lists")) keys = [.. ask.Select(a => a.Key)];
        if (await Post("sites", new Ask { Op = "sync", Keys = keys }) is { Error: null }) _ = MainWindow.Now.Watch(false);
    }
    List<Account> now = [];
    /// Sites whose list is here, but where nothing can go until you sign in.
    string Missing() => string.Join(" and ", now.Where(a => a.Act == "signin").Select(a => a.Name));
    public async Task Load()
    {
        var got = await Engine.Get("sites", Wire.Default.SitesData);
        if (got is not { Error: null }) return;
        var list = got.Sites.Where(a => a.Key != "tmdb").ToList(); tmdb = got.Sites.FirstOrDefault(a => a.Key == "tmdb"); if (tmdb is not null) { keyCard.Fill(tmdb); key.Content = tmdb.State == "ok" ? "Your TMDB key" : "Use a TMDB key of your own"; }
        now = list; var row = string.Join(',', list.Select(a => a.Key));
        if (row != order) { order = row; all.Clear(); cards.Children.Clear(); foreach (var a in list) { var c = new SiteCard(this); all.Add(c); cards.Children.Add(c); } Lay(true); if (!seen) Motion.Cascade(cards.Children, 0, 16, 28); }
        for (var i = 0; i < list.Count; i++) all[i].Fill(list[i]);
        var on = list.Count(a => a.State is "ok" or "bad"); filling = true; keep.IsOn = got.Keep || got.Senders.Count > 0 && list.Where(a => a.CanSend).All(a => a.Sends); filling = false; Look.Show(step, got.Senders.Count > 0 || Missing() != "");
        var moving = list.Where(a => a.State == "busy" && a.Act == "stop").Select(a => a.Name).ToList(); var reading = got.Busy; sync.Content = reading ? "Reading your lists" : moving.Count > 0 ? "Sending" : "Sync everything"; sync.IsEnabled = !reading && moving.Count == 0; Look.Show(sync, on > 0);
        says.Text = on == 0 ? "Click the ones you use. Accept there, and you are done." : moving.Count > 0 ? $"Sending to {string.Join(" and ", moving)}. You can go on using the app." : reading ? "This takes a minute or two. You can go on using the app." : Missing() is { Length: > 0 } m ? $"Sign in to {m}, so your ratings can go there." : got.Todo > 0 ? "Some titles are not on all of your sites yet." : "Everything is up to date.";
        var done = got.Sites.Count(a => a.State == "ok"); if (done != Connected) { var had = Connected; Connected = done; if (seen) { MainWindow.Now.Changed(this); if (done > had) _ = MainWindow.Now.Watch(false); } } seen = true;
        if (got.Busy || list.Any(a => a.State == "busy") || waitForSite > Environment.TickCount64) poll.Start(); else poll.Stop();
    }
    long waitForSite; bool seen;
    public async Task<Answer?> Post(string what, Ask body)
    {
        var a = await Engine.Post(what, body);
        if (a is null) MainWindow.Now.Say("The app's engine did not answer. Try again."); else if (a.Error is { Length: > 0 }) MainWindow.Now.Say(char.ToUpper(a.Error[0]) + a.Error[1..]);
        if (what == "signin") waitForSite = Environment.TickCount64 + 600_000;
        await Load(); return a;
    }
    public IReadOnlyList<SiteCard> Cards => all;
    /// The seven switches, also used on the first evening.
    public static UIElement Kinds(Action<List<string>> changed)
    {
        var on = MainWindow.Now.State.Kinds.ToHashSet(); var g = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        foreach (var (k, l) in MainWindow.Sections)
        {
            var b = new Microsoft.UI.Xaml.Controls.Primitives.ToggleButton { Content = l, IsChecked = on.Contains(k), Style = Look.Of("Chip") };
            void Turn() { if (on.Contains(k) == (b.IsChecked == true)) return; if (b.IsChecked == true) on.Add(k); else on.Remove(k); if (on.Count == 0) { on.Add(k); b.IsChecked = true; } changed([.. MainWindow.Sections.Select(s => s.Key).Where(on.Contains)]); }
            b.Checked += (_, _) => Turn(); b.Unchecked += (_, _) => Turn(); g.Children.Add(b);
        }
        return g;
    }
}
