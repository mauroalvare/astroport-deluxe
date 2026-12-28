using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;
using Astroport.Motion;

namespace Astroport.Ui;

/// <summary>Scrolls with weight: the wheel sets where to go and a spring takes the page there. The edges fade out.</summary>
public sealed class Reel : Decorator
{
    private readonly Control _content;
    private readonly TranslateTransform _shift = new();
    private readonly Glide _place, _bar;
    private double _extent, _grab = double.NaN;
    private readonly bool _fade;
    public event Action? Moved;

    public Reel(Control content, bool fade = true)
    {
        _content = content;
        _fade = fade;
        ClipToBounds = true;
        content.RenderTransform = _shift;
        Child = content;
        _place = new Glide(0, 0.30, 1, Shift, 0.05);
        _bar = new Glide(0, 0.35, 1, _ => InvalidateVisual());
        AddHandler(RequestBringIntoViewEvent, (_, e) => e.Handled = true);
    }

    public double Offset => _place.Value;
    private double Limit => Math.Max(0, _extent - Bounds.Height);

    private void Shift(double value)
    {
        _shift.Y = -Math.Round(value * 4) / 4;
        if (_fade) Veil();
        InvalidateVisual();
        Moved?.Invoke();
    }

    /// <summary>Only the edge that hides something fades.</summary>
    private void Veil()
    {
        var h = Bounds.Height;
        if (h < 1) return;
        double top = Math.Clamp(_place.Value / 40, 0, 1), bottom = Math.Clamp((Limit - _place.Value) / 40, 0, 1);
        if (top < 0.01 && bottom < 0.01) { OpacityMask = null; return; }
        byte T(double t) => (byte)(255 * (1 - t));
        OpacityMask = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(Color.FromArgb(T(top), 0, 0, 0), 0), new GradientStop(Colors.Black, 34 / h),
                new GradientStop(Colors.Black, 1 - 44 / h), new GradientStop(Color.FromArgb(T(bottom), 0, 0, 0), 1),
            },
        };
    }

    protected override Size MeasureOverride(Size available)
    {
        _content.Measure(new Size(available.Width, double.PositiveInfinity));
        return new Size(_content.DesiredSize.Width, Math.Min(_content.DesiredSize.Height, available.Height));
    }

    protected override Size ArrangeOverride(Size size)
    {
        _extent = _content.DesiredSize.Height;
        _content.Arrange(new Rect(0, 0, size.Width, Math.Max(size.Height, _extent)));
        Avalonia.Threading.Dispatcher.UIThread.Post(() => { if (_place.Target > Limit) _place.To(Limit); if (_fade) Veil(); });
        return size;
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (Limit <= 0) return;
        To(_place.Target - e.Delta.Y * 96);
        e.Handled = true;
    }

    public void To(double offset, bool glide = true)
    {
        offset = Math.Clamp(offset, 0, Limit);
        if (glide) _place.To(offset); else _place.Set(offset);
        _bar.To(1);
        _bar.To(0, 0.9);
    }

    /// <summary>Brings a control into sight with some air around it.</summary>
    public void Show(Control inside, double air = 60)
    {
        if (inside.TranslatePoint(default, _content) is not { } at) return;
        double top = at.Y - air, bottom = at.Y + inside.Bounds.Height + air;
        if (top < _place.Target) To(top);
        else if (bottom > _place.Target + Bounds.Height) To(bottom - Bounds.Height);
    }

    private Rect Thumb()
    {
        double h = Bounds.Height, size = Math.Max(36, h * h / Math.Max(1, _extent)), y = Limit > 0 ? _place.Value / Limit * (h - size - 12) + 6 : 6;
        return new Rect(Bounds.Width - 7, y, 4, size);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (Limit <= 0) return;
        var at = e.GetPosition(this);
        if (!double.IsNaN(_grab)) { var thumb = Thumb(); To((at.Y - _grab - 6) / Math.Max(1, Bounds.Height - thumb.Height - 12) * Limit, false); return; }
        if (at.X > Bounds.Width - 16) { _bar.To(1); _bar.To(0, 0.9); }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var at = e.GetPosition(this);
        if (Limit <= 0 || !Thumb().Inflate(new Thickness(8, 4)).Contains(at)) return;
        _grab = at.Y - Thumb().Y;
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e) { base.OnPointerReleased(e); _grab = double.NaN; if (e.Pointer.Captured == this) e.Pointer.Capture(null); }

    public override void Render(DrawingContext context)
    {
        context.DrawRectangle(Brushes.Transparent, null, new Rect(Bounds.Size));
        if (Limit <= 4) return;
        context.DrawRectangle(Look.Fill(Look.Cream, 0.10 + 0.28 * _bar.Value), null, new RoundedRect(Thumb(), 2));
    }
}

/// <summary>The layer above the page: lists, sheets and the focus ring live here, inside the window.</summary>
public sealed class Glass : Panel
{
    public static Glass? Current { get; private set; }
    private readonly FocusRing _ring = new();

    public Glass()
    {
        Current = this;
        Children.Add(_ring);
    }

    public bool Busy => Children.Count > 1;
    public void Follow(bool animate) => _ring.Follow(animate);

    public void Add(Control layer) => Children.Insert(Children.Count - 1, layer);
    public void Remove(Control layer) { Children.Remove(layer); _ring.Follow(false); }
    public Control? Top => Children.Count > 1 ? Children[^2] as Control : null;

    public void CloseTop() { if (Top is ILayer layer) layer.Close(); }
}

public interface ILayer { void Close(); }

/// <summary>One ring that travels from control to control while the player uses keys or a controller.</summary>
public sealed class FocusRing : Control
{
    private readonly Glide _x, _y, _w, _h, _r, _on;
    private Control? _target;

    public FocusRing()
    {
        IsHitTestVisible = false;
        Glide Make() => new(0, 0.24, 0.86, _ => InvalidateVisual(), 0.02);
        (_x, _y, _w, _h, _r) = (Make(), Make(), Make(), Make(), Make());
        _on = new Glide(0, 0.2, 1, _ => InvalidateVisual());
        Hands.Changed += () => Follow(true);
        Mover.Stepped += Stay;
    }

    /// <summary>The control may still be arriving with its page: the ring goes where it goes.</summary>
    private void Stay()
    {
        if (_on.Target < 0.5 || _target is not Touch { IsFocused: true } border || border.TranslatePoint(default, this) is not { } at) return;
        var place = new Rect(at, border.Bounds.Size).Inflate(4);
        if (Math.Abs(place.X - _x.Target) + Math.Abs(place.Y - _y.Target) + Math.Abs(place.Width - _w.Target) > 0.5) Follow(true);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (TopLevel.GetTopLevel(this) is { } top)
            top.AddHandler(GotFocusEvent, (_, args) => { _target = args.Source as Control; Follow(true); }, RoutingStrategies.Bubble, true);
    }

    public void Follow(bool animate)
    {
        // Rows show the focus with their own light.
        var shown = Hands.OnKeys && _target is Touch and not Row && _target.IsEffectivelyVisible && _target.IsFocused;
        if (!shown || _target is not Touch border || border.TranslatePoint(default, this) is not { } at) { _on.To(0); return; }
        var place = new Rect(at, border.Bounds.Size).Inflate(4);
        var radius = Math.Min(place.Height / 2, border.CornerRadius.TopLeft + 4);
        if (!animate || _on.Value < 0.05)
        {
            _x.Set(place.X); _y.Set(place.Y); _w.Set(place.Width); _h.Set(place.Height); _r.Set(radius);
        }
        else { _x.To(place.X); _y.To(place.Y); _w.To(place.Width); _h.To(place.Height); _r.To(radius); }
        _on.To(1);
    }

    public override void Render(DrawingContext context)
    {
        if (_on.Value < 0.01) return;
        context.DrawRectangle(null, new Pen(Look.Fill(Look.Apricot, _on.Value), 2.2),
            new RoundedRect(new Rect(_x.Value, _y.Value, Math.Max(0, _w.Value), Math.Max(0, _h.Value)), Math.Max(0, _r.Value)));
    }
}

/// <summary>
/// The list of a picker. It opens with the chosen line exactly over the control that opened it, so nothing jumps, and
/// it grows from there.
/// </summary>
public sealed class PopList : Panel, ILayer
{
    private readonly Action<int> _pick;
    private readonly IReadOnlyList<Choice> _choices;
    private readonly Border _sheet;
    private readonly Canvas _rows;
    private readonly Reel _reel;
    private readonly List<(double Y, double Height)> _slots = [];
    private readonly Border _light;
    private readonly TranslateTransform _lightAt = new();
    private readonly Glide _lightY, _lightH, _open;
    private readonly IInputElement? _before;
    private readonly ScaleTransform _scale = new();
    private int _at;
    private bool _closing;

    public static void Open(Control anchor, IReadOnlyList<Choice> choices, int chosen, Action<int> pick)
    {
        if (Glass.Current is not { } glass) return;
        var list = new PopList(glass, anchor, choices, chosen, pick);
        glass.Add(list);
        list.Focus();
    }

    private PopList(Glass glass, Control anchor, IReadOnlyList<Choice> choices, int chosen, Action<int> pick)
    {
        (_choices, _pick, _at) = (choices, pick, Math.Max(0, chosen));
        _before = TopLevel.GetTopLevel(anchor)?.FocusManager?.GetFocusedElement();
        Background = Brushes.Transparent;
        Focusable = true;
        FocusAdorner = null;

        _light = new Border { Background = Look.Fill(Look.Cream, 0.10), CornerRadius = new CornerRadius(9), RenderTransform = _lightAt, IsHitTestVisible = false };
        _rows = new Canvas { Children = { _light } };
        double width = 210, y = 6;
        var described = choices.Any(c => c.Line.Length > 0 || c.Closed is not null);
        if (described) width = 390;
        var lines = new List<Control>();
        for (var i = 0; i < choices.Count; i++)
        {
            var choice = choices[i];
            var title = Look.Words(choice.Label, 14.5, FontWeight.SemiBold, choice.Closed is null ? Look.Text : Look.Faint);
            var words = new StackPanel { Spacing = 1, Margin = new Thickness(38, 8, 16, 8) };
            if (choice.Recommended)
                words.Children.Add(new StackPanel
                {
                    Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 9,
                    Children = { title, Look.Words(new Text.Say("Recommended"), 12.5, FontWeight.SemiBold, Look.Warm) },
                });
            else words.Children.Add(title);
            var line = choice.Closed ?? choice.Line;
            if (line.Length > 0) words.Children.Add(Look.Words(line, 12.8, FontWeight.Medium, Look.Soft, true));
            words.Measure(new Size(described ? width : double.PositiveInfinity, double.PositiveInfinity));
            if (!described) width = Math.Max(width, words.DesiredSize.Width + 22);
            lines.Add(words);
        }
        for (var i = 0; i < lines.Count; i++)
        {
            lines[i].Width = width;
            lines[i].Measure(new Size(width, double.PositiveInfinity));
            var height = lines[i].DesiredSize.Height;
            _slots.Add((y, height));
            Canvas.SetTop(lines[i], y);
            _rows.Children.Add(lines[i]);
            if (i == chosen)
            {
                var check = new Icon("check", 17) { Ink = Look.Accent };
                Canvas.SetLeft(check, 13);
                Canvas.SetTop(check, y + 10);
                _rows.Children.Add(check);
            }
            y += height;
        }
        _rows.Width = width;
        _rows.Height = y + 6;
        _reel = new Reel(_rows, false);
        _sheet = new Border
        {
            Width = width, CornerRadius = new CornerRadius(15), Background = Look.Sheet, ClipToBounds = true,
            BorderBrush = Look.Hair, BorderThickness = new Thickness(1), Child = _reel,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top,
        };
        var shade = new Border
        {
            CornerRadius = new CornerRadius(15), BoxShadow = new BoxShadows(new BoxShadow { OffsetY = 14, Blur = 44, Color = Color.FromArgb(150, 0, 0, 0) }),
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top, Child = _sheet,
            RenderTransform = _scale,
        };
        Children.Add(shade);

        var start = anchor.TranslatePoint(default, glass) ?? default;
        double max = Math.Min(_rows.Height + 2, glass.Bounds.Height - 32), height0 = max;
        var slot = _slots[Math.Clamp(_at, 0, _slots.Count - 1)];
        double x = Math.Clamp(start.X + anchor.Bounds.Width - width, 16, Math.Max(16, glass.Bounds.Width - width - 16));
        double top = Math.Clamp(start.Y + anchor.Bounds.Height / 2 - slot.Y - Math.Min(slot.Height, 40) / 2, 16, Math.Max(16, glass.Bounds.Height - height0 - 16));
        _sheet.Height = height0;
        shade.Margin = new Thickness(x, top, 0, 0);
        shade.RenderTransformOrigin = new RelativePoint(
            Math.Clamp((start.X + anchor.Bounds.Width - 40 - x) / width, 0, 1), Math.Clamp((start.Y + anchor.Bounds.Height / 2 - top) / height0, 0, 1), RelativeUnit.Relative);

        _light.Width = width - 14;
        _lightAt.X = 6;
        _lightY = new Glide(slot.Y, 0.18, 1, v => _lightAt.Y = v, 0.05);
        _lightH = new Glide(slot.Height, 0.18, 1, v => _light.Height = Math.Max(0, v), 0.05);
        _open = new Glide(0, 0.26, 0.90, v =>
        {
            _scale.ScaleX = _scale.ScaleY = 0.90 + 0.10 * v;
            shade.Opacity = Math.Clamp(v * 1.6, 0, 1);
        });
        _open.To(1);
        AttachedToVisualTree += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(() => Move(_at, false));
    }

    private void Move(int index, bool glide)
    {
        _at = Math.Clamp(index, 0, _slots.Count - 1);
        var (y, height) = _slots[_at];
        if (glide) { _lightY.To(y); _lightH.To(height); } else { _lightY.Set(y); _lightH.Set(height); }
        if (y < _reel.Offset) _reel.To(y - 6);
        else if (y + height > _reel.Offset + _reel.Bounds.Height) _reel.To(y + height + 6 - _reel.Bounds.Height);
    }

    private int Under(PointerEventArgs e)
    {
        var at = e.GetPosition(_rows);
        if (at.X < 0 || at.X > _rows.Width || !new Rect(_sheet.Bounds.Size).Contains(e.GetPosition(_sheet))) return -1;
        return _slots.FindIndex(s => at.Y >= s.Y && at.Y < s.Y + s.Height);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var index = Under(e);
        if (index >= 0 && index != _at)
        {
            _at = index;
            _lightY.To(_slots[index].Y);
            _lightH.To(_slots[index].Height);
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        e.Handled = true;
        var index = Under(e);
        if (index >= 0) Choose(index);
        else if (!new Rect(_sheet.Bounds.Size).Contains(e.GetPosition(_sheet))) Close();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e) { base.OnPointerPressed(e); e.Handled = true; }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        e.Handled = true;
        switch (e.Key)
        {
            case Key.Up: Move(_at - 1, true); break;
            case Key.Down: Move(_at + 1, true); break;
            case Key.Home: Move(0, true); break;
            case Key.End: Move(_slots.Count - 1, true); break;
            case Key.Enter or Key.Space: Choose(_at); break;
            case Key.Escape or Key.Back or Key.Left: Close(); break;
        }
    }

    private void Choose(int index)
    {
        if (_choices[index].Closed is not null) { _lightAt.X = 6; return; }
        Close();
        _pick(index);
    }

    public void Close()
    {
        if (_closing) return;
        _closing = true;
        IsHitTestVisible = false;
        (_before as Control)?.Focus();
        _open.Tune(0.16, 1).To(0, 0, () => Glass.Current?.Remove(this));
    }
}
