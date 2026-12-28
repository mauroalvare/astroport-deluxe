using AstroHybrid.App.Services;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Astroport.Motion;
using Astroport.Text;

using Keyboard = AstroHybrid.App.Services.KeyBindings;

namespace Astroport.Ui;

/// <summary>Waits for one key or mouse button, wherever it is pressed.</summary>
public interface ICapture
{
    void Key(Key key);
    void Mouse(MouseButton button);
    void Cancel();
}

/// <summary>The keys of every action, two for each.</summary>
public static class KeysPage
{
    private static readonly Say Walk = new("Move"), Do = new("Actions"), Menus = new("Menus and D-pad"), Rest = new("Other buttons"), Look2 = new("Camera and tilt");

    private static readonly (string Control, Say Group, Say Name)[] Words =
    [
        ("LeftStickUp", Walk, new("Forward")), ("LeftStickDown", Walk, new("Back|walk")), ("LeftStickLeft", Walk, new("Left")), ("LeftStickRight", Walk, new("Right")),
        ("Cross", Do, new("Jump, hover and confirm  ✕")), ("Square", Do, new("Hit, spin and use  □")),
        ("L2", Do, new("Left hand  L2")), ("R2", Do, new("Right hand  R2")), ("Triangle", Do, new("Call the bots  △")),
        ("Options", Menus, new("Pause  Options")), ("Circle", Menus, new("Go back  ○")),
        ("Up", Menus, new("Up")), ("Down", Menus, new("Down, and dance")), ("Left", Menus, new("Left")), ("Right", Menus, new("Right")),
        ("L1", Rest, "L1"), ("R1", Rest, "R1"), ("L3", Rest, new("L3, pressing the left stick")), ("R3", Rest, new("R3, pressing the right stick")), ("TouchPad", Rest, new("Touchpad")),
        ("RightStickUp", Look2, new("Camera up")), ("RightStickDown", Look2, new("Camera down")), ("RightStickLeft", Look2, new("Camera to the left")), ("RightStickRight", Look2, new("Camera to the right")),
        ("GyroToggle", Look2, new("Tilt with the camera keys")),
    ];

    public static ListPage Make()
    {
        var groups = Words.GroupBy(w => w.Group.English).Select(g => (g.First().Group, (IEnumerable<Row>)g.Select(w => new KeyRow(w.Control, w.Name)).ToArray()));
        return new ListPage(new Say("Keys"), groups, new KeysTop(), true);
    }

    internal static string Name(string? key) => key switch
    {
        null => "", "Mouse:Left" => new Say("Left click"), "Mouse:Right" => new Say("Right click"), "Mouse:Middle" => new Say("Wheel"),
        "Mouse:X1" => new Say("Mouse, back"), "Mouse:X2" => new Say("Mouse, forward"), "Space" => new Say("Space"), "Backspace" => new Say("Backspace"),
        "Delete" => new Say("Delete"), "Home" => new Say("Home"), "End" => new Say("End"), "PageUp" => new Say("Page Up"), "PageDown" => new Say("Page Down"), "CapsLock" => new Say("Caps Lock"),
        _ when key.StartsWith("Keypad ", StringComparison.Ordinal) => new Say("Keypad ") + key[7..],
        _ => Keyboard.Display(key),
    };

    /// <summary>Saves the keys: nothing at all when they are the original ones.</summary>
    internal static void Put(string control, int slot, string? key)
    {
        Session.Current.Change(s =>
        {
            var keys = Keyboard.Effective(s);
            // One key does one thing: it leaves wherever it was.
            if (key is not null) foreach (var other in keys.Values) for (var i = 0; i < other.Length; i++) if (other[i] == key) other[i] = null;
            keys[control][slot] = key;
            var original = Keyboard.Actions.All(a => Same(keys[a.Control], a.Defaults));
            s.KeyBindings = original ? null : keys;
        });
    }

    internal static bool Same(string?[] keys, string[] defaults) => Enumerable.Range(0, 2).All(i => (i < keys.Length ? keys[i] : null) == (i < defaults.Length ? defaults[i] : null));

    private sealed class KeysTop : StackPanel
    {
        private readonly TextLink _all;
        public KeysTop()
        {
            Margin = new Thickness(18, 0, 0, 0);
            Spacing = 4;
            var text = Look.Words(new Say("Click a key and press the new one. With the right button, it is left empty."), 13.5, FontWeight.Medium, Look.Soft, true);
            text.HorizontalAlignment = HorizontalAlignment.Left;
            _all = new TextLink(new Say("Original keys"), 14, Look.Warm, "back");
            _all.Clicked += () => Session.Current.Change(s => s.KeyBindings = null);
            Children.AddRange([text, _all]);
            Refresh();
        }

        private static bool Original() { var keys = Keyboard.Effective(Session.Current.Settings); return Keyboard.Actions.All(a => Same(keys[a.Control], a.Defaults)); }

        private void Refresh() { _all.Opacity = Original() ? 0 : 1; _all.IsHitTestVisible = _all.Focusable = _all.Opacity > 0; }
        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) { base.OnAttachedToVisualTree(e); Session.Current.Changed += Refresh; Refresh(); }
        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) { base.OnDetachedFromVisualTree(e); Session.Current.Changed -= Refresh; }
    }
}

/// <summary>An action of the game and its two keys.</summary>
public sealed class KeyRow : Row
{
    private readonly string _control;
    private readonly Say _name;
    private readonly Keyboard.Action _action;
    private readonly Cap[] _caps;
    private int _slot;

    public KeyRow(string control, Say name)
    {
        (_control, _name) = (control, name);
        _action = Keyboard.Actions.First(a => a.Control == control);
        Padding = new Thickness(18, 7, 14, 7);
        var words = Look.Words(name, 15, FontWeight.SemiBold);
        words.TextWrapping = TextWrapping.Wrap;
        _caps = [new Cap(this, 0), new Cap(this, 1)];
        var caps = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _caps[0], _caps[1] } };
        Grid.SetColumn(caps, 1);
        Child = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { words, caps } };
        Hands.Changed += Mark;
        GotFocus += (_, _) => Mark();
        LostFocus += (_, _) => Mark();
        Refresh(false);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) { base.OnDetachedFromVisualTree(e); Hands.Changed -= Mark; Shell.Current.Catch?.Cancel(); }
    private void Mark() { for (var i = 0; i < 2; i++) _caps[i].Chosen = Hands.OnKeys && IsFocused && i == _slot; }
    private string?[] Keys => Keyboard.Effective(Session.Current.Settings)[_control];
    private bool Original => KeysPage.Same(Keys, _action.Defaults);

    public override Lesson Lesson => new(_name, new Say("Each action can have two keys. A key does one thing only: if it was in another action, it leaves it."),
        Recommended: _action.Defaults.Length == 0 ? new Say("None") : string.Join(", ", _action.Defaults.Select(KeysPage.Name)), Restore: Original ? null : Restore);

    private void Restore()
    {
        Session.Current.Change(s =>
        {
            var keys = Keyboard.Effective(s);
            foreach (var key in _action.Defaults) foreach (var other in keys.Values) for (var i = 0; i < other.Length; i++) if (other[i] == key) other[i] = null;
            keys[_control] = [_action.Defaults.ElementAtOrDefault(0), _action.Defaults.ElementAtOrDefault(1)];
            s.KeyBindings = Keyboard.Actions.All(a => KeysPage.Same(keys[a.Control], a.Defaults)) ? null : keys;
        });
    }

    public override void Refresh(bool animate)
    {
        var keys = Keys;
        for (var i = 0; i < 2; i++) _caps[i].Show(keys[i]);
        Spoken = $"{_name}: {string.Join(", ", keys.Where(k => k is not null).Select(KeysPage.Name))}";
    }

    public override void Click() { if (Hands.OnKeys) _caps[_slot].Listen(); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key is Key.Left or Key.Right) { _slot = e.Key == Key.Left ? 0 : 1; Mark(); e.Handled = true; }
        else if (e.Key == Key.Delete) { KeysPage.Put(_control, _slot, null); e.Handled = true; }
        else if (e.Key == Key.R && !Original) { Restore(); e.Handled = true; }
        base.OnKeyDown(e);
    }

    /// <summary>The key itself. While it waits it breathes, and gives up after five seconds.</summary>
    private sealed class Cap : Touch, ICapture
    {
        private readonly KeyRow _row;
        private readonly int _slot;
        private readonly TextBlock _text;
        private readonly Glide _wait;
        private readonly DispatcherTimer _patience = new() { Interval = TimeSpan.FromSeconds(5) };
        private string? _key;
        private bool _chosen;

        public Cap(KeyRow row, int slot)
        {
            (_row, _slot) = (row, slot);
            Focusable = false;
            Height = 34;
            MinWidth = 92;
            Padding = new Thickness(14, 0);
            CornerRadius = new CornerRadius(10);
            _text = Look.Words("", 13.5, FontWeight.SemiBold);
            _text.HorizontalAlignment = HorizontalAlignment.Center;
            Child = _text;
            _wait = new Glide(0, 0.3, 0.8, _ => InvalidateVisual());
            _patience.Tick += (_, _) => Cancel();
        }

        public bool Chosen { set { _chosen = value; InvalidateVisual(); } }
        public void Show(string? key) { _key = key; if (Shell.Current?.Catch != this) _text.Text = KeysPage.Name(key); InvalidateVisual(); }
        public override void Click() => Listen();

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            if (e.GetCurrentPoint(this).Properties.IsRightButtonPressed && Shell.Current.Catch is null) { KeysPage.Put(_row._control, _slot, null); e.Handled = true; return; }
            base.OnPointerPressed(e);
        }

        public void Listen()
        {
            Shell.Current.Catch?.Cancel();
            Shell.Current.Catch = this;
            _text.Text = new Say("Press…");
            _wait.To(1);
            _patience.Start();
        }

        public void Key(Key key)
        {
            if (Keyboard.FromKey(key) is { } name) Take(name); // a key the game cannot use is simply not taken
        }

        public void Mouse(MouseButton button) { if (Keyboard.FromMouse(button) is { } name) Take(name); }

        private void Take(string name) { Cancel(); KeysPage.Put(_row._control, _slot, name); }

        public void Cancel()
        {
            if (Shell.Current.Catch == this) Shell.Current.Catch = null;
            _patience.Stop();
            _wait.To(0);
            _text.Text = KeysPage.Name(_key);
        }

        public override void Render(DrawingContext context)
        {
            var area = new Rect(Bounds.Size);
            var fill = _key is null ? 0.045 : 0.10;
            context.DrawRectangle(Look.Fill(Look.Mix(Look.Cream, Look.Vermilion, _wait.Value), fill + 0.07 * Hover.Value + 0.16 * _wait.Value), null, new RoundedRect(area, 10));
            if (_chosen || _wait.Value > 0.01)
                context.DrawRectangle(null, new Pen(Look.Fill(_chosen ? Look.Apricot : Look.Vermilion, _chosen ? 1 : _wait.Value), 1.8), new RoundedRect(area.Deflate(0.9), 9.2));
        }
    }
}
