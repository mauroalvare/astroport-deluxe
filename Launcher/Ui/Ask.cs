using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Astroport.Motion;
using Astroport.Text;

namespace Astroport.Ui;

/// <summary>A question or a notice over the page. It never opens another window.</summary>
public sealed class Ask : Panel, ILayer
{
    private readonly Glide _open;
    private readonly IInputElement? _before;
    private readonly List<Capsule> _buttons = [];
    private bool _closing;

    /// <summary>Asks before something that cannot be undone at once. Esc and a click outside say no.</summary>
    public static void Open(Say title, Say text, Say yes, Action act, Say no = default) =>
        Show(title, text, [(yes, act), (no.Empty ? new Say("Cancel") : no, null)]);

    public static void Tell(Say title, Say text, (Say Word, Action Act)? also = null) =>
        Show(title, text, also is { } a ? [(new Say("Done"), null), (a.Word, a.Act)] : [(new Say("Done"), null)]);

    public static void Show(Say title, Say text, (Say Word, Action? Act)[] buttons)
    {
        if (Glass.Current is not { } glass) return;
        glass.Add(new Ask(title, text, buttons));
    }

    private Ask(Say title, Say text, (Say Word, Action? Act)[] buttons)
    {
        _before = Shell.Current.FocusManager?.GetFocusedElement();
        Focusable = true;
        FocusAdorner = null;
        var heading = Look.Title(title, 21);
        var words = Look.Words(text, 14.5, FontWeight.Medium, Look.Fill(Look.Cream, 0.80), true);
        words.LineHeight = 22;
        words.Margin = new Thickness(0, 12, 0, 0);
        var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Margin = new Thickness(0, 26, 0, 0) };
        for (var i = 0; i < buttons.Length; i++)
        {
            var (word, act) = buttons[i];
            var button = new Capsule(word, i == 0, 42);
            button.Clicked += () => { Close(); act?.Invoke(); };
            _buttons.Add(button);
            line.Children.Add(button);
        }
        var scale = new ScaleTransform();
        var sheet = new Border
        {
            Width = 470, Padding = new Thickness(32, 30, 32, 30), CornerRadius = new CornerRadius(24), Background = Look.Sheet, RenderTransform = scale,
            BorderBrush = Look.Hair, BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            BoxShadow = new BoxShadows(new BoxShadow { OffsetY = 24, Blur = 80, Color = Color.FromArgb(170, 0, 0, 0) }),
            Child = new StackPanel { Children = { heading, words, line } },
        };
        Children.Add(sheet);
        _open = new Glide(0, 0.30, 0.84, v =>
        {
            scale.ScaleX = scale.ScaleY = 0.93 + 0.07 * v;
            sheet.Opacity = Math.Clamp(v * 1.5, 0, 1);
            Background = Look.Fill(Look.Night, 0.62 * Math.Clamp(v, 0, 1));
        });
        _open.To(1);
        sheet.PointerPressed += (_, e) => e.Handled = true;
        AttachedToVisualTree += (_, _) => Dispatcher.UIThread.Post(() => (Hands.OnKeys ? (Control)_buttons[0] : this).Focus(), DispatcherPriority.Loaded);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e) { base.OnPointerPressed(e); e.Handled = true; Close(); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled) return;
        e.Handled = true;
        var at = _buttons.FindIndex(b => b.IsFocused);
        if (e.Key is Key.Escape or Key.Back) Close();
        else if (e.Key is Key.Enter && at < 0) _buttons[0].Click();
        else if (e.Key is Key.Left or Key.Up) _buttons[Math.Max(0, at - 1)].Focus();
        else if (e.Key is Key.Right or Key.Down or Key.Tab) _buttons[(at + 1) % _buttons.Count].Focus();
    }

    public void Close()
    {
        if (_closing) return;
        _closing = true;
        IsHitTestVisible = false;
        (_before as Control)?.Focus();
        _open.Tune(0.17, 1).To(0, 0, () => Glass.Current?.Remove(this));
    }
}
