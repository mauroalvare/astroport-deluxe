using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Astroport.Motion;

namespace Astroport.Ui;

/// <summary>Whether the player is moving around with keys or a controller; the focus is only shown then.</summary>
public static class Hands
{
    public static bool OnKeys { get; private set; }
    /// <summary>The controller in use: true for a PlayStation one, false for any other, null for none.</summary>
    public static bool? Pad { get; private set; }
    public static event Action? Changed;

    public static void OnPad(bool sony)
    {
        if (Pad == sony && OnKeys) return;
        (Pad, OnKeys) = (sony, true);
        Changed?.Invoke();
    }

    public static void Keys(bool on)
    {
        if (Pad is not null) { Pad = null; OnKeys = !on; }
        if (OnKeys == on) return;
        OnKeys = on;
        Changed?.Invoke();
    }
}

/// <summary>Anything that can be pressed: hover, press, click, keys, controller and screen readers in one place.</summary>
public abstract class Touch : Decorator
{
    public CornerRadius CornerRadius { get; set; }
    protected Glide Hover { get; }
    protected Glide Press { get; }
    public event Action? Clicked;
    /// <summary>What a screen reader says.</summary>
    public string Spoken { get => AutomationProperties.GetName(this) ?? ""; set => AutomationProperties.SetName(this, value); }

    protected Touch(double hoverResponse = 0.22, double pressResponse = 0.20)
    {
        Focusable = true;
        FocusAdorner = null;
        // A control paints itself once it is complete and on the screen, never from this constructor.
        Hover = new Glide(0, hoverResponse, 1, _ => { if (_born) Paint(); });
        Press = new Glide(0, pressResponse, 0.75, _ => { if (_born) Paint(); });
    }

    private bool _born;
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) { base.OnAttachedToVisualTree(e); _born = true; Paint(); }

    /// <summary>Called on every step of the hover and press springs.</summary>
    protected virtual void Paint() => InvalidateVisual();

    /// <summary>An invisible surface, so the whole control answers to the pointer and not only its letters.</summary>
    public override void Render(DrawingContext context) => context.DrawRectangle(Brushes.Transparent, null, new Rect(Bounds.Size));

    public virtual void Click() { if (IsEffectivelyEnabled) Clicked?.Invoke(); }

    protected override void OnPointerEntered(PointerEventArgs e) { base.OnPointerEntered(e); Hover.To(1); }
    protected override void OnPointerExited(PointerEventArgs e) { base.OnPointerExited(e); Hover.To(0); Press.To(0); }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        Press.To(1);
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (e.InitialPressMouseButton != MouseButton.Left) return;
        var inside = new Rect(Bounds.Size).Contains(e.GetPosition(this));
        Press.To(0);
        e.Handled = true;
        if (inside) Click();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || e.Key is not (Key.Enter or Key.Space)) return;
        Press.From(1);
        Press.To(0);
        Click();
        e.Handled = true;
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new TouchPeer(this);

    private sealed class TouchPeer(Touch owner) : ControlAutomationPeer(owner), IInvokeProvider
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Button;
        protected override bool IsContentElementCore() => true;
        protected override bool IsControlElementCore() => true;
        public void Invoke() => owner.Click();
    }

    protected static void Scale(Control control, double scale)
    {
        if (control.RenderTransform is not ScaleTransform transform) control.RenderTransform = transform = new ScaleTransform();
        transform.ScaleX = transform.ScaleY = scale;
    }
}

/// <summary>A capsule with a word: the main action is lit, the others are only outlined by their own surface.</summary>
public sealed class Capsule : Touch
{
    private readonly bool _main;
    private readonly TextBlock _text;

    public Capsule(string text, bool main = false, double height = 40, double size = 14.5)
    {
        _main = main;
        Height = height;
        Padding = new Thickness(height * 0.52, 0);
        CornerRadius = new CornerRadius(height / 2);
        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
        HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
        _text = main && height > 50 ? Look.Title(text, size) : Look.Words(text, size, FontWeight.SemiBold);
        _text.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
        _text.TextWrapping = TextWrapping.NoWrap;
        _text.Foreground = main ? Look.OnAccent : Look.Text;
        Child = _text;
        Spoken = text;
    }

    public string Words { get => _text.Text ?? ""; set { _text.Text = value; Spoken = value; } }

    protected override void Paint()
    {
        Scale(this, 1 + 0.018 * Hover.Value - 0.045 * Press.Value);
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        var area = new Rect(Bounds.Size);
        var radius = area.Height / 2;
        if (_main)
        {
            var glow = 0.20 + 0.28 * Hover.Value;
            var colour = Look.Mix(Look.Vermilion, Color.Parse("#ff7a52"), Hover.Value);
            context.DrawRectangle(Look.Fill(colour), null, new RoundedRect(area, radius), new BoxShadows(new BoxShadow
            {
                Blur = 34 + 22 * Hover.Value, Color = Color.FromArgb((byte)(glow * 255), Look.Vermilion.R, Look.Vermilion.G, Look.Vermilion.B),
            }));
        }
        else context.DrawRectangle(Look.Fill(Look.Cream, 0.09 + 0.07 * Hover.Value), null, new RoundedRect(area, radius));
    }
}

/// <summary>Words that act, with an underline that draws itself when the pointer arrives.</summary>
public sealed class TextLink : Touch
{
    private readonly TextBlock _text;

    public TextLink(string text, double size = 14, IBrush? colour = null, string? icon = null)
    {
        Padding = new Thickness(0, 6);
        CornerRadius = new CornerRadius(6);
        HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
        _text = Look.Words(text, size, FontWeight.SemiBold, colour ?? Look.Warm);
        Child = icon is null ? _text : new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 8,
            Children = { new Icon(icon, size + 3) { Ink = colour ?? Look.Warm }, _text },
        };
        Spoken = text;
    }

    public string Words { get => _text.Text ?? ""; set { _text.Text = value; Spoken = value; } }

    protected override void Paint() { Opacity = 1 - 0.35 * Press.Value; InvalidateVisual(); }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (Hover.Value < 0.01 || _text.TranslatePoint(default, this) is not { } at) return;
        var y = at.Y + _text.Bounds.Height - 1.5;
        context.DrawLine(new Pen(_text.Foreground, 1.4), new Point(at.X, y), new Point(at.X + _text.Bounds.Width * Hover.Value, y));
    }
}

/// <summary>A round button with only an icon.</summary>
public sealed class IconButton : Touch
{
    private readonly bool _danger;
    private Icon _icon;

    public void Draw(string icon) => Child = _icon = new Icon(icon, _icon.Width) { Ink = _icon.Ink, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center };

    public IconButton(string icon, string spoken, double size = 34, double glyph = 18, bool square = false, bool danger = false)
    {
        Width = square ? 46 : size;
        Height = size;
        CornerRadius = new CornerRadius(square ? 0 : size / 2);
        _danger = danger;
        Child = _icon = new Icon(icon, glyph) { Ink = Look.Soft, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center };
        Spoken = spoken;
    }

    public override void Render(DrawingContext context)
    {
        var colour = _danger ? Look.Fill(Color.Parse("#d8371d"), Hover.Value) : Look.Fill(Look.Cream, 0.10 * Hover.Value + 0.06 * Press.Value);
        context.DrawRectangle(colour, null, new RoundedRect(new Rect(Bounds.Size), CornerRadius));
        base.Render(context);
    }

    protected override void Paint() { _icon.Ink = Look.Fill(Look.Cream, 0.70 + 0.30 * Hover.Value); InvalidateVisual(); }
}
