using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using Astroport.Motion;
using Astroport.Scene;
using Astroport.Text;

namespace Astroport.Ui;

/// <summary>The window: the sky, the header, the page in use, the Moon's words and whatever floats above.</summary>
public sealed class Shell : Window
{
    public static Shell Current { get; private set; } = null!;
    /// <summary>Whoever is waiting for a key gets the next one, before anybody else.</summary>
    internal ICapture? Catch { get; set; }
    private readonly SkyView _sky = new();
    private readonly Deck _deck;
    private readonly PadHints _hints = new();
    private readonly Input.PadReader _pads = new();
    private readonly LayoutTransformControl _zoom;
    private readonly ScaleTransform _scale = new(1, 1);
    private Header _header;
    private readonly Panel _pages = new();
    private readonly MoonText _moon = new();
    private readonly Glass _glass;
    /// <summary>What is drawn over everything and cannot be touched.</summary>
    internal Panel Over { get; } = new() { IsHitTestVisible = false };
    private readonly Dictionary<Room, IPage> _built = [];
    private Room _room = Room.Home;
    private IPage? _page, _under;
    private bool _opened;
    // Below this the text would be hard to read. A screen that Windows already enlarges can go lower.
    private double _least = 0.84;

    /// <summary>A size that suits the screen: larger on a large one, and never larger than what the taskbar leaves free.</summary>
    private (double Width, double Height, double LeastWidth, double LeastHeight) Fitting()
    {
        if ((Screens.Primary ?? Screens.All.FirstOrDefault()) is not { Scaling: > 0 } screen) return (1320, 790, 1080, 640);
        var scaling = screen.Scaling;
        double wide = screen.WorkingArea.Width / scaling, high = screen.WorkingArea.Height / scaling;
        _least = Math.Clamp(0.84 / Math.Sqrt(scaling), 0.62, 0.84);
        return Fitting(wide, high);
    }

    /// <summary>The same, for a free area in the units of the window.</summary>
    internal static (double Width, double Height, double LeastWidth, double LeastHeight) Fitting(double wide, double high)
    {
        // Room for the edges, so that a new window does not look maximized.
        double height = Math.Clamp(high * 0.74, 790, 1060), width = height * 1.67;
        return (Math.Floor(Math.Min(width, wide * 0.97)), Math.Floor(Math.Min(height, high * 0.97)), Math.Min(1080, Math.Floor(wide * 0.97)), Math.Min(640, Math.Floor(high * 0.97)));
    }

    public Shell()
    {
        Current = this;
        Title = "Astroport Deluxe";
        Icon = new WindowIcon(AssetLoader.Open(new Uri($"avares://AstroHybrid/Assets/Logo/astroport.{(OperatingSystem.IsWindows() ? "ico" : "png")}")));
        (Width, Height, MinWidth, MinHeight) = Fitting();
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Look.Fill(Look.Night);
        FontFamily = Look.Body;
        Foreground = Look.Text;
        if (OperatingSystem.IsWindows())
        {
            ExtendClientAreaToDecorationsHint = true;
            ExtendClientAreaChromeHints = ExtendClientAreaChromeHints.NoChrome;
            ExtendClientAreaTitleBarHeightHint = -1;
        }
        Template = new FuncControlTemplate<Shell>((_, scope) => new VisualLayerManager
        {
            Child = new ContentPresenter { Name = "PART_ContentPresenter", [!ContentPresenter.ContentProperty] = this[!ContentProperty] }.RegisterInNameScope(scope),
        });

        _header = new Header(this, Go);
        _glass = new Glass();
        _deck = new Deck(_header, _pages, _moon, _hints, _glass);
        _zoom = new LayoutTransformControl { LayoutTransform = _scale, Child = _deck };
        Content = new Panel { Children = { _sky, _zoom, Over } };

        Mover.Attach(this);
        AddHandler(KeyDownEvent, Keys, RoutingStrategies.Tunnel);
        AddHandler(PointerPressedEvent, (_, e) =>
        {
            if (Catch is not { } waiting) return;
            waiting.Mouse(e.GetCurrentPoint(this).Properties.PointerUpdateKind.GetMouseButton());
            e.Handled = true;
        }, RoutingStrategies.Tunnel);
        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DragOverEvent, (_, e) => e.DragEffects = Session.Current.Journey.Busy || !e.DataTransfer.Contains(DataFormat.File) ? DragDropEffects.None : DragDropEffects.Link);
        AddHandler(DragDrop.DropEvent, (_, e) =>
        {
            if (e.DataTransfer.TryGetFiles()?.FirstOrDefault() is { } item && Avalonia.Platform.Storage.StorageProviderExtensions.TryGetLocalPath(item) is { } path) Begin(() => Session.Current.Journey.Check(path));
        });
        AddHandler(PointerMovedEvent, (_, e) =>
        {
            var at = e.GetPosition(this);
            if (_lastAt is { } last && Math.Abs(last.X - at.X) + Math.Abs(last.Y - at.Y) < 2) return;
            _lastAt = at;
            Hands.Keys(false);
            _sky.Lean(at.X / Math.Max(1, Bounds.Width) * 2 - 1, at.Y / Math.Max(1, Bounds.Height) * 2 - 1);
        }, RoutingStrategies.Tunnel, true);
        Activated += (_, _) => Rest();
        Deactivated += (_, _) => Rest();
        Hands.Changed += () => _hints.Show(Hands.Pad);
        _pads.Pressed += (keys, sony) => Avalonia.Threading.Dispatcher.UIThread.Post(() => Press(keys, sony));
        Closed += (_, _) => _pads.Dispose();
        PropertyChanged += (_, e) => { if (e.Property == WindowStateProperty) { Rest(); _header.State(WindowState); } };
        Session.Current.Changed += Rest;
        Session.Current.Changed += Moon;
        Session.Current.Journey.Ticked += Moon;
        Say.Changed += () => Avalonia.Threading.Dispatcher.UIThread.Post(Retell);
        Opened += async (_, _) =>
        {
            _opened = true;
            Go(Room.Home);
            var s = Session.Current;
            await Task.WhenAll(s.LoadAsync(), s.FindPadsAsync(), s.Updates.StartAsync());
        };
        Closing += Leaving;
    }

    internal string Where => $"{_room} {_page?.GetType().Name} under {_under?.GetType().Name} pages {_pages.Children.Count}";
    private bool _sure;

    private void Leaving(object? sender, WindowClosingEventArgs e)
    {
        Session.Current.Save();
        if (_sure || !Session.Current.Journey.Fragile) return;
        e.Cancel = true;
        Ask.Open(new("Leave it half done?"), new("The game is being prepared. If the launcher closes now, it will have to start again."),
            new("Close anyway"), () => { _sure = true; Close(); }, new("Wait|button"));
    }

    /// <summary>Goes Home and starts something there.</summary>
    internal void Begin(Action act) { Go(Room.Home); act(); }

    /// <summary>The whole interface again, in the other language, where the player was.</summary>
    private void Retell()
    {
        var header = new Header(this, Go);
        _deck.Change(_header, header);
        _header = header;
        _header.State(WindowState);
        _hints.Show(Hands.Pad);
        foreach (var page in _built.Values) _pages.Children.Remove(page.Body);
        _pages.Children.Clear();
        _built.Clear();
        (_page, _under) = (null, null);
        _moon.Show(null);
        _quiet = true;
        Go(_room);
        _quiet = false;
        if (_room == Room.Game) Avalonia.Threading.Dispatcher.UIThread.Post(() => (_page as ListPage)?.Find("launcher-language"), Avalonia.Threading.DispatcherPriority.Background);
    }

    private bool _quiet;

    private Point? _lastAt;

    /// <summary>The sky stops when nobody is looking: minimised, or with the game in front.</summary>
    /// <summary>While the game runs, or out of sight, the launcher takes nothing from the PC.</summary>
    private void Rest()
    {
        _sky.Awake = WindowState != WindowState.Minimized && Session.Current.Journey.Stage != Stage.Playing;
        _pads.Listen(IsActive && !Session.Current.Playing);
    }

    /// <summary>A button of the controller does what its key does.</summary>
    internal void Press(Input.PadKeys pad, bool sony)
    {
        if (Session.Current.Playing || Catch is not null) return;
        Hands.OnPad(sony);
        Key? key = pad switch
        {
            Input.PadKeys.Up => Key.Up, Input.PadKeys.Down => Key.Down, Input.PadKeys.Left => Key.Left, Input.PadKeys.Right => Key.Right,
            Input.PadKeys.Accept => Key.Enter, Input.PadKeys.Back => Key.Escape, Input.PadKeys.Restore => Key.R,
            Input.PadKeys.Previous => Key.PageUp, Input.PadKeys.Next => Key.PageDown, _ => null,
        };
        if (key is { } one)
        {
            var target = FocusManager?.GetFocusedElement() as Interactive ?? this;
            _fromPad = true;
            target.RaiseEvent(new KeyEventArgs { RoutedEvent = KeyDownEvent, Key = one, Source = target });
            _fromPad = false;
        }
        else if (pad == Input.PadKeys.Start && !_glass.Busy) { if (_room == Room.Home) { if (Session.Current.Journey.Stage == Stage.Rest) _ = Session.Current.Journey.PlayAsync(); } else Go(Room.Home); }
    }

    private bool _fromPad;

    protected override Size ArrangeOverride(Size size)
    {
        var scale = Math.Round(Math.Clamp(Math.Min(size.Width / 1240, size.Height / 740), _least, 1.75) * 100) / 100;
        if (Math.Abs(scale - _scale.ScaleX) > 0.001) { _scale.ScaleX = _scale.ScaleY = scale; }
        var result = base.ArrangeOverride(size);
        if (_opened) Frame(true);
        return result;
    }

    private double _framedW, _framedH, _gap = -1;

    /// <summary>How far the Sun is from being covered: far while the game is not prepared, closing with the work, and a
    /// thread of light at the moment of playing.</summary>
    private static double Gap()
    {
        var s = Session.Current;
        var j = s.Journey;
        const double far = 1.55;
        return j.Stage switch
        {
            Stage.Working => far * (1 - j.Progress),
            Stage.Opening or Stage.Playing => 0.062,
            Stage.Choose or Stage.Checking or Stage.Found => far,
            _ => s.Loaded && !s.Install.IsInstalled ? far : 0,
        };
    }

    private void Moon()
    {
        if (_opened && _room == Room.Home && Math.Abs(Gap() - _gap) > 0.0005) Frame(false);
    }

    /// <summary>Points the camera at the page in use.</summary>
    private void Frame(bool resized)
    {
        double w = Bounds.Width, h = Bounds.Height;
        if (w < 1 || h < 1) return;
        if (resized && Math.Abs(w - _framedW) < 0.5 && Math.Abs(h - _framedH) < 0.5) return;
        (_framedW, _framedH) = (w, h);
        var k = _scale.ScaleX;
        var plan = Deck.Plan(w / k, h / k);
        Shot shot;
        if (_room == Room.Home)
        {
            double r = 0.300 * h, x = Math.Max((plan.Left + plan.Width * 0.755) * k, plan.ListX * k + 440 * k + r + 0.115 * h), y = 0.445 * h;
            _gap = Gap();
            shot = new Shot(x / w, 0.445, r / h, _gap * 0.87, _gap * 0.50, 1, (x - 0.150 * h) / w, (y + 0.150 * h) / h, 0.96, 1, Session.Current.Journey.Stage == Stage.Working ? 1.4 : 0.95);
        }
        else
        {
            // The camera goes past the station towards the Moon.
            shot = new Shot(plan.MoonX * k / w, plan.MoonY * k / h, plan.Radius * k / h, 0, 0, 0.30,
                plan.Left * k / w - 0.10, 1.42, 2.3, 0);
        }
        _sky.Fly(shot);
    }

    public void Go(Room room)
    {
        if (_page is not null && room == _room && _under is null) return;
        if (_under is not null && room == _room) { Rise(); return; }
        var forward = room > _room;
        _room = room;
        _under = null;
        _header.Mark(room);
        if (!_built.TryGetValue(room, out var page)) _built[room] = page = Build(room);
        Put(page, forward);
        Frame(false);
    }

    /// <summary>Opens a page that belongs to an option, inside the same place.</summary>
    internal void Dive(IPage page)
    {
        var again = _under is not null;
        _under ??= _page;
        Listen(page);
        _quiet = again;
        Put(page, true);
        _quiet = false;
    }

    /// <summary>Back to the page it was opened from, where it was.</summary>
    internal void Rise()
    {
        if (_under is not { } page) return;
        _under = null;
        Put(page, false);
    }

    private void Put(IPage page, bool forward)
    {
        Catch?.Cancel();
        var old = _page;
        _page = page;
        if (old is not null && old != page)
        {
            var body = old.Body;
            body.IsHitTestVisible = false;
            if (_quiet) _pages.Children.Remove(body);
            else new Glide(1, 0.16, 1, v => body.Opacity = v).To(0, 0, () => { if (_page?.Body != body) _pages.Children.Remove(body); });
        }
        page.Body.Opacity = 1;
        page.Body.IsHitTestVisible = true;
        if (!_pages.Children.Contains(page.Body)) _pages.Children.Add(page.Body);
        if (_room == Room.Home) _moon.Show(null);
        if (!_quiet) Enter(page, forward, old is null);
        page.Arrive();
    }

    /// <summary>The parts of a page arrive one after the other, a few hundredths apart.</summary>
    private static void Enter(IPage page, bool forward, bool birth)
    {
        var index = 0;
        foreach (var part in page.Entrance)
        {
            // The launcher opens with everything readable and the button ready to press: only the place still settles.
            var wait = birth ? 0 : 0.04 + Math.Min(index, 10) * 0.022;
            index++;
            var shift = new TranslateTransform();
            part.RenderTransform = shift;
            double from = birth ? 0 : forward ? 34 : -34, rise = birth ? 10 + 4 * Math.Min(index, 6) : 0;
            var glide = new Glide(0, birth ? 0.6 : 0.42, 1, v => { if (!birth) part.Opacity = v; shift.X = (1 - v) * from; shift.Y = (1 - v) * rise; });
            glide.To(1, wait);
        }
    }

    private IPage Build(Room room)
    {
        IPage page = room switch
        {
            Room.Home => new HomePage(Go),
            Room.Graphics => new OptionsPage(Header.Names[room], Options.In(room), new ProfileBar()),
            Room.Advanced => new OptionsPage(Header.Names[room], Options.In(room), Caution()),
            Room.About => new OptionsPage("Astroport Deluxe", Options.In(room), Words(About.Summary), about: new Lesson(new Say($"Version {Desktop.Version}"), new Say($"Based on AstroHybrid {Desktop.BasedOn}."))),
            _ => new OptionsPage(Header.Names[room], Options.In(room)),
        };
        Listen(page);
        return page;
    }

    private void Listen(IPage page) => page.Teach += lesson => { if (_page == page) _moon.Show(lesson); };

    private static TextBlock Words(string text)
    {
        var words = Look.Words(text, 14.5, FontWeight.Medium, Look.Soft, true);
        words.LineHeight = 22;
        words.Margin = new Thickness(18, 0, 0, 0);
        words.HorizontalAlignment = HorizontalAlignment.Left;
        return words;
    }

    private static Control Caution()
    {
        var words = Words(new Say("For looking into a problem or trying unfinished things. To play, nothing here has to be touched."));
        words.Foreground = Look.Warm;
        return words;
    }

    private void Keys(object? sender, KeyEventArgs e)
    {
        if (Catch is { } waiting) { waiting.Key(e.Key); e.Handled = true; return; }
        if (e.Key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift) return;
        var typing = FocusManager?.GetFocusedElement() is TextBox;
        if (e.Key is Key.Up or Key.Down or Key.Left or Key.Right or Key.Tab or Key.Enter && !typing && !_fromPad) { if (!_fromPad) Hands.Keys(true); }
        if (e.Key == Key.F && e.KeyModifiers == KeyModifiers.Control || e.Key == Key.F3 || e.Key == Key.Oem2 && !typing) { Search(); e.Handled = true; return; }
        if (_glass.Busy || typing) return;
        if (e.Key is Key.PageDown or Key.PageUp || e.Key is Key.Q or Key.E && e.KeyModifiers == KeyModifiers.None)
        {
            var next = (int)_room + (e.Key is Key.PageDown or Key.E ? 1 : -1);
            if (next >= 0 && next <= (int)Room.About) Go((Room)next);
            e.Handled = true;
        }
        else if (e.Key is Key.Up or Key.Down || e.Key is Key.Left or Key.Right && FocusManager?.GetFocusedElement() is not Row)
        {
            Compass.Move(this, e.Key);
            e.Handled = true;
        }
        else if (e.Key is Key.Escape or Key.Back)
        {
            if (_under is not null) Rise(); else if (_room != Room.Home) Go(Room.Home);
            e.Handled = true;
        }
    }

#if DEBUGSHOTS
    internal Size MoonPlace => _moon.Bounds.Size;
#endif
    internal void Search() => Finder.Open(option => OpenOption(option.Room, option.Id));

    internal bool OpenOption(Room room, string id)
    {
        Go(room);
        if (_page is not ListPage page) return false;
        // The page may be new: its rows get their place in the next layout.
        Avalonia.Threading.Dispatcher.UIThread.Post(() => page.Find(id), Avalonia.Threading.DispatcherPriority.Background);
        return true;
    }
}

/// <summary>Moves the focus to the nearest control in a direction.</summary>
internal static class Compass
{
    public static void Move(TopLevel top, Key key)
    {
        var all = new List<(Control Control, Rect Area)>();
        Collect(top, top, all);
        if (all.Count == 0) return;
        if (top.FocusManager?.GetFocusedElement() is not Control from || all.All(a => a.Control != from)) { all[0].Control.Focus(NavigationMethod.Directional); return; }
        var here = all.First(a => a.Control == from).Area;
        Control? best = null;
        var least = double.MaxValue;
        foreach (var (control, area) in all)
        {
            if (control == from) continue;
            double ahead, aside;
            switch (key)
            {
                case Key.Up: ahead = here.Top - area.Bottom; aside = Gap(here.Left, here.Right, area.Left, area.Right); break;
                case Key.Down: ahead = area.Top - here.Bottom; aside = Gap(here.Left, here.Right, area.Left, area.Right); break;
                case Key.Left: ahead = here.Left - area.Right; aside = Gap(here.Top, here.Bottom, area.Top, area.Bottom); break;
                default: ahead = area.Left - here.Right; aside = Gap(here.Top, here.Bottom, area.Top, area.Bottom); break;
            }
            if (ahead < -6) continue;
            var distance = Math.Max(0, ahead) + aside * 2.5;
            if (distance < least) { least = distance; best = control; }
        }
        best?.Focus(NavigationMethod.Directional);
    }

    private static double Gap(double a0, double a1, double b0, double b1) => Math.Max(0, Math.Max(a0 - b1, b0 - a1));

    private static void Collect(Avalonia.Visual visual, Avalonia.Visual root, List<(Control, Rect)> found)
    {
        foreach (var child in Avalonia.VisualTree.VisualExtensions.GetVisualChildren(visual))
        {
            if (!child.IsVisible) continue;
            if (child is Control { Focusable: true, IsEffectivelyEnabled: true } control && child is Touch or TextBox && child.TranslatePoint(default, root) is { } at)
                found.Add((((Control)child), new Rect(at, child.Bounds.Size)));
            if (child is Control { IsHitTestVisible: false } and not Icon) continue;
            Collect(child, root, found);
        }
    }
}

/// <summary>Where everything goes, in the launcher's own units.</summary>
public sealed class Deck : Panel
{
    public readonly record struct Places(double Left, double Width, double ListX, double ListWidth, double MoonX, double MoonY, double Radius);
    private Control _header;
    private readonly Control _pages, _moon, _hints, _glass;
    public const double Top = 62;

    public void Change(Control old, Control header) { Children[Children.IndexOf(old)] = header; _header = header; }

    public Deck(Control header, Control pages, Control moon, Control hints, Control glass)
    {
        (_header, _pages, _moon, _hints, _glass) = (header, pages, moon, hints, glass);
        Children.AddRange([pages, moon, hints, header, glass]);
    }

    public static Places Plan(double w, double h)
    {
        double width = Math.Min(w, 1420), left = (w - width) / 2;
        var r = Math.Min(0.425 * h, width * 0.262);
        // On an ordinary window the Moon runs off the right edge; on a very wide screen there is room for all of it.
        var x = left + width - r * (0.80 + 0.20 * Math.Clamp((w - 1420) / 200, 0, 1));
        double listX = left + 40, list = Math.Min(660, x - r - listX - 18);
        return new Places(left, width, listX, list, x, 0.545 * h, r);
    }

    private static Rect Words(Places plan, double w)
    {
        double left = plan.MoonX - plan.Radius * 0.70, right = Math.Min(plan.MoonX + plan.Radius * 0.70, w - 34);
        return new Rect(left, plan.MoonY - plan.Radius * 0.72, right - left, plan.Radius * 1.44);
    }

    protected override Size MeasureOverride(Size size)
    {
        var plan = Plan(size.Width, size.Height);
        _header.Measure(new Size(size.Width, Top));
        _pages.Measure(new Size(plan.ListWidth, Math.Max(0, size.Height - Top)));
        _moon.Measure(Words(plan, size.Width).Size);
        _hints.Measure(new Size(size.Width, 40));
        _glass.Measure(size);
        return size;
    }

    protected override Size ArrangeOverride(Size size)
    {
        var plan = Plan(size.Width, size.Height);
        _header.Arrange(new Rect(0, 0, size.Width, Top));
        _pages.Arrange(new Rect(plan.ListX, Top, plan.ListWidth, Math.Max(0, size.Height - Top)));
        _moon.Arrange(Words(plan, size.Width));
        _hints.Arrange(new Rect(plan.Left + plan.Width - _hints.DesiredSize.Width - 22, size.Height - 50, _hints.DesiredSize.Width, 38));
        _glass.Arrange(new Rect(size));
        return size;
    }
}

/// <summary>The menu, with a word and a drawing for each place, and the window's own buttons.</summary>
public sealed class Header : Panel
{
    public static readonly Dictionary<Room, Say> Names = new()
    {
        [Room.Home] = new("Home"), [Room.Graphics] = new("Graphics"), [Room.Controls] = new("Controls"),
        [Room.Game] = new("Game"), [Room.Install] = new("Installation"), [Room.Advanced] = new("Advanced"), [Room.About] = new("About"),
    };

    private static readonly Dictionary<Room, string> Drawings = new()
    {
        [Room.Home] = "home", [Room.Graphics] = "graphics", [Room.Controls] = "controls", [Room.Game] = "game",
        [Room.Install] = "install", [Room.Advanced] = "advanced", [Room.About] = "about",
    };

    private readonly Dictionary<Room, NavItem> _items = [];
    private readonly NavLight _light = new();
    private readonly StackPanel _nav;
    private readonly IconButton? _max;
    private readonly Shell _shell;

    public Header(Shell shell, Action<Room> go)
    {
        _shell = shell;
        Background = Brushes.Transparent;
        _nav = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        foreach (var (room, name) in Names)
        {
            var item = new NavItem(name, Drawings[room]);
            item.Clicked += () => go(room);
            _items[room] = item;
            _nav.Children.Add(item);
        }
        var middle = new Panel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Children = { _light, _nav } };
        Children.Add(new Emblem { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(26, 0, 0, 0) });
        Children.Add(middle);
        var find = new IconButton("search", new Say("Find an option (Ctrl + F)"), 36, 19) { Margin = new Thickness(6, 0, 0, 0) };
        find.Clicked += shell.Search;
        _nav.Children.Add(find);
        if (OperatingSystem.IsWindows())
        {
            var minimise = new IconButton("minimise", new Say("Minimise"), 34, 18, true) { Focusable = false };
            _max = new IconButton("maximise", new Say("Maximise"), 34, 18, true) { Focusable = false };
            var close = new IconButton("close", new Say("Close"), 34, 18, true, true) { Focusable = false };
            minimise.Clicked += () => shell.WindowState = WindowState.Minimized;
            _max.Clicked += Toggle;
            close.Clicked += shell.Close;
            Children.Add(new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Children = { minimise, _max, close } });
        }
        _nav.LayoutUpdated += (_, _) => { if (_marked is { } room && _items[room].Bounds.Width > 0 && !_placed) { _placed = true; _light.Go(_items[room].Bounds, false); } };
    }

    private Room? _marked;
    private bool _placed;

    public void Mark(Room room)
    {
        _marked = room;
        foreach (var (key, item) in _items) item.Lit(key == room);
        if (_items[room].Bounds.Width > 0) { _placed = true; _light.Go(_items[room].Bounds, true); }
    }

    public void State(WindowState state) => _max?.Draw(state == WindowState.Maximized ? "restore" : "maximise");

    private void Toggle() => _shell.WindowState = _shell.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (e.Handled || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        if (e.ClickCount == 2) Toggle();
        else _shell.BeginMoveDrag(e);
    }

    private sealed class NavLight : Control
    {
        private readonly Glide _left, _right;
        private double _height = 36;
        public NavLight()
        {
            IsHitTestVisible = false;
            _left = new Glide(0, 0.34, 0.86, _ => InvalidateVisual(), 0.05);
            _right = new Glide(0, 0.34, 0.86, _ => InvalidateVisual(), 0.05);
        }

        public void Go(Rect to, bool glide)
        {
            _height = to.Height;
            if (!glide) { _left.Set(to.Left); _right.Set(to.Right); return; }
            var forward = to.Left > _left.Target;
            _left.Tune(forward ? 0.42 : 0.28, 0.88).To(to.Left);
            _right.Tune(forward ? 0.28 : 0.42, 0.88).To(to.Right);
        }

        public override void Render(DrawingContext context)
        {
            if (_right.Value - _left.Value < 2) return;
            context.DrawRectangle(Look.Fill(Look.Cream, 0.12), null, new RoundedRect(new Rect(_left.Value, (Bounds.Height - _height) / 2, _right.Value - _left.Value, _height), _height / 2));
        }
    }

    private sealed class NavItem : Touch
    {
        private readonly Icon _icon;
        private readonly TextBlock _text;
        private readonly Glide _lit;

        public NavItem(string name, string drawing)
        {
            Height = 36;
            Padding = new Thickness(13, 0, 15, 0);
            CornerRadius = new CornerRadius(18);
            _icon = new Icon(drawing, 18);
            _text = Look.Words(name, 13.8, FontWeight.SemiBold);
            Child = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7, Children = { _icon, _text } };
            Spoken = name;
            _lit = new Glide(0, 0.25, 1, _ => Paint());
        }

        public void Lit(bool on) => _lit.To(on ? 1 : 0);

        protected override void Paint()
        {
            if (_icon is null) return;
            var ink = Look.Fill(Look.Cream, 0.66 + 0.34 * Math.Max(_lit?.Value ?? 0, Hover?.Value ?? 0));
            _icon.Ink = ink;
            _text.Foreground = ink;
            Opacity = 1 - 0.3 * (Press?.Value ?? 0);
        }
    }
}
