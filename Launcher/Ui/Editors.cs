using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Astroport.Motion;

namespace Astroport.Ui;

/// <summary>The control at the right of an option. The option's row owns the focus and hands it the keys.</summary>
public interface IEditor
{
    void Step(int direction);
    void Activate();
    void Refresh(bool animate);
}

/// <summary>On or off. The knob stretches while it is held, and flies to its side when it is let go.</summary>
public sealed class Switch : Touch, IEditor
{
    private readonly Func<bool> _get;
    private readonly Action<bool> _set;
    private readonly Glide _side;

    public Switch(Func<bool> get, Action<bool> set)
    {
        _get = get;
        _set = set;
        Focusable = false;
        Width = 48; Height = 28;
        CornerRadius = new CornerRadius(14);
        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
        _side = new Glide(get() ? 1 : 0, 0.32, 0.78, _ => InvalidateVisual());
    }

    public override void Click() { _set(!_get()); Refresh(true); }
    public void Activate() => Click();
    public void Step(int direction) { if (_get() != direction > 0) Click(); }
    public void Refresh(bool animate) { var side = _get() ? 1 : 0; if (animate) _side.To(side); else _side.Set(side); }

    public override void Render(DrawingContext context)
    {
        var on = Math.Clamp(_side.Value, 0, 1);
        var area = new Rect(Bounds.Size);
        var track = Look.Mix(Color.FromArgb(38, Look.Cream.R, Look.Cream.G, Look.Cream.B), Look.Vermilion, on);
        context.DrawRectangle(Look.Fill(track, track.A / 255.0), null, new RoundedRect(area, 14));
        double stretch = 5 * Press.Value + 3 * Math.Abs(_side.Value - _side.Target), size = 21;
        var x = 3.5 + _side.Value * (area.Width - 7 - size - stretch);
        context.DrawRectangle(Look.Fill(Look.Cream, 0.80 + 0.20 * on), null,
            new RoundedRect(new Rect(x, (area.Height - size) / 2, size + stretch, size), size / 2),
            new BoxShadows(new BoxShadow { OffsetY = 1, Blur = 5, Color = Color.FromArgb(90, 0, 0, 0) }));
    }
}

/// <summary>Two to five short choices side by side; one light capsule travels between them.</summary>
public sealed class Segments : Control, IEditor
{
    private readonly Func<int> _get;
    private readonly Action<int> _set;
    private readonly TextBlock[] _labels;
    private readonly Glide _left, _right, _press;
    private readonly double _height, _size, _padding;
    private double _ends;
    private bool _placed;

    public Segments(IReadOnlyList<string> labels, Func<int> get, Action<int> set, double height = 32, double size = 13.5, double padding = 14)
    {
        _get = get;
        _set = set;
        (_height, _size, _padding) = (height, size, padding);
        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
        HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
        _labels = labels.Select(text =>
        {
            var block = Look.Words(text, size, FontWeight.SemiBold);
            block.Margin = new Thickness(padding, 0);
            block.IsHitTestVisible = false;
            return block;
        }).ToArray();
        VisualChildren.AddRange(_labels);
        LogicalChildren.AddRange(_labels);
        // The two edges answer at different speeds, so the capsule stretches towards where it is going.
        _left = new Glide(0, 0.30, 0.86, _ => InvalidateVisual());
        _right = new Glide(0, 0.30, 0.86, _ => Shade());
        _press = new Glide(0, 0.2, 0.8, _ => InvalidateVisual());
    }

    protected override Size MeasureOverride(Size available)
    {
        // When the words of a language do not fit, first the space around them gives way and then their size.
        var width = Wide(_padding, _size);
        if (width > available.Width) width = Wide(Math.Max(7, _padding - (width - available.Width) / (2 * _labels.Length) - 0.5), _size);
        if (width > available.Width) width = Wide(7, Math.Max(11.5, _size * available.Width / width - 0.1));
        return new Size(width, _height);
    }

    private double Wide(double padding, double size)
    {
        double width = 6;
        foreach (var label in _labels)
        {
            label.Margin = new Thickness(padding, 0);
            label.FontSize = size;
            label.Measure(Size.Infinity);
            width += label.DesiredSize.Width;
        }
        return width;
    }

    protected override Size ArrangeOverride(Size size)
    {
        double x = 3;
        foreach (var label in _labels)
        {
            var h = label.DesiredSize.Height;
            label.Arrange(new Rect(x, (_height - h) / 2, label.DesiredSize.Width, h));
            x += label.DesiredSize.Width;
        }
        if (!_placed || Math.Abs(x - _ends) > 0.5) { _placed = true; Refresh(false); }
        _ends = x;
        return new Size(x + 3, _height);
    }

    private (double Left, double Right) Slot(int index)
    {
        if (index < 0 || index >= _labels.Length) return (3, 3);
        double x = 3;
        for (var i = 0; i < index; i++) x += _labels[i].DesiredSize.Width;
        return (x, x + _labels[index].DesiredSize.Width);
    }

    public void Refresh(bool animate)
    {
        if (!_placed) return;
        var index = _get();
        Opacity = 1;
        var (left, right) = Slot(index);
        if (!animate) { _left.Set(left); _right.Set(right); return; }
        var forward = left > _left.Target;
        _left.Tune(forward ? 0.36 : 0.26, 0.88).To(left);
        _right.Tune(forward ? 0.26 : 0.36, 0.88).To(right);
    }

    private void Shade()
    {
        InvalidateVisual();
        if (!_placed) return;
        for (var i = 0; i < _labels.Length; i++)
        {
            var (left, right) = Slot(i);
            var covered = Math.Max(0, Math.Min(right, _right.Value) - Math.Max(left, _left.Value)) / Math.Max(1, right - left);
            _labels[i].Foreground = Look.Fill(Look.Mix(Color.FromRgb(196, 178, 165), Look.Ink, Math.Clamp(covered * 1.4 - 0.2, 0, 1)));
        }
    }

    public void Step(int direction)
    {
        var next = Math.Clamp(_get() + direction, 0, _labels.Length - 1);
        if (next == _get()) { _left.Push(direction * 160); _right.Push(direction * 160); return; }
        _set(next);
        Refresh(true);
    }

    public void Activate() { _set((_get() + 1) % _labels.Length); Refresh(true); }

    private int At(PointerEventArgs e)
    {
        var x = e.GetPosition(this).X;
        for (var i = 0; i < _labels.Length; i++) if (x < Slot(i).Right || i == _labels.Length - 1) return i;
        return 0;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        _press.To(1);
        e.Handled = true;
        var index = At(e);
        if (index != _get()) { _set(index); Refresh(true); }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_press.Target < 1 || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        var index = At(e);
        if (index != _get()) { _set(index); Refresh(true); }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e) { base.OnPointerReleased(e); _press.To(0); e.Handled = true; }

    public override void Render(DrawingContext context)
    {
        context.DrawRectangle(Look.Veil, null, new RoundedRect(new Rect(Bounds.Size), _height / 2));
        if (_right.Value - _left.Value < 1) return;
        var inset = 3 + 1.2 * _press.Value;
        context.DrawRectangle(Look.Fill(Look.Cream, 0.94), null, new RoundedRect(
            new Rect(_left.Value + 1.2 * _press.Value, inset, _right.Value - _left.Value - 2.4 * _press.Value, _height - inset * 2), (_height - inset * 2) / 2));
    }
}

/// <summary>An amount. Dragging follows the hand exactly; keys and clicks glide.</summary>
public sealed class Slide : Control, IEditor
{
    private readonly Func<double> _get;
    private readonly Action<double> _set;
    private readonly Func<double, string> _say;
    private readonly double _from, _to, _step;
    private readonly Glide _place, _hold;
    private const double Track = 176, Gap = 14, Label = 64;

    public Slide(double from, double to, double step, Func<double> get, Action<double> set, Func<double, string> say)
    {
        (_from, _to, _step, _get, _set, _say) = (from, to, step, get, set, say);
        Width = Track + Gap + Label;
        Height = 30;
        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
        _place = new Glide(Part(get()), 0.26, 1, _ => InvalidateVisual(), 0.0005);
        _hold = new Glide(0, 0.22, 0.7, _ => InvalidateVisual());
    }

    private double Part(double value) => Math.Clamp((value - _from) / (_to - _from), 0, 1);

    public void Refresh(bool animate) { if (animate) _place.To(Part(_get())); else _place.Set(Part(_get())); InvalidateVisual(); }
    public void Step(int direction) { Put(_get() + direction * _step); _place.To(Part(_get())); }
    public void Activate() { }

    private void Put(double value)
    {
        value = Math.Clamp(Math.Round((value - _from) / _step) * _step + _from, _from, _to);
        if (Math.Abs(value - _get()) > 1e-6) _set(value);
        InvalidateVisual();
    }

    private void Drag(PointerEventArgs e, bool glide)
    {
        var part = Math.Clamp((e.GetPosition(this).X - Label - Gap - 9) / (Track - 18), 0, 1);
        Put(_from + part * (_to - _from));
        if (glide) _place.To(part); else _place.Set(part);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        e.Pointer.Capture(this);
        e.Handled = true;
        _hold.To(1);
        Drag(e, true);
    }

    protected override void OnPointerMoved(PointerEventArgs e) { base.OnPointerMoved(e); if (e.Pointer.Captured == this) Drag(e, false); }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        e.Pointer.Capture(null);
        e.Handled = true;
        _hold.To(0);
        _place.To(Part(_get()));
    }

    public override void Render(DrawingContext context)
    {
        context.DrawRectangle(Brushes.Transparent, null, new Rect(Bounds.Size));
        var text = new FormattedText(_say(_get()), System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(Look.Body, FontStyle.Normal, FontWeight.SemiBold), 14, Look.Text);
        context.DrawText(text, new Point(Label - text.Width, (Height - text.Height) / 2));
        double y = Height / 2, left = Label + Gap, x = left + 9 + _place.Value * (Track - 18), thick = 4 + 1.5 * _hold.Value;
        context.DrawRectangle(Look.Fill(Look.Cream, 0.16), null, new RoundedRect(new Rect(left, y - thick / 2, Track, thick), thick / 2));
        context.DrawRectangle(Look.Accent, null, new RoundedRect(new Rect(left, y - thick / 2, Math.Max(thick, x - left), thick), thick / 2));
        var size = 9 + 2 * _hold.Value;
        context.DrawRectangle(Look.Text, null, new RoundedRect(new Rect(x - size, y - size, size * 2, size * 2), size),
            new BoxShadows(new BoxShadow { OffsetY = 1, Blur = 6, Color = Color.FromArgb(110, 0, 0, 0) }));
    }
}

/// <summary>Shows the choice in use and opens the list over itself.</summary>
public sealed class Picker : Touch, IEditor
{
    private readonly Func<IReadOnlyList<Choice>> _choices;
    private readonly Func<int> _get;
    private readonly Action<int> _set;
    private readonly TextBlock _text;

    public Picker(Func<IReadOnlyList<Choice>> choices, Func<int> get, Action<int> set)
    {
        (_choices, _get, _set) = (choices, get, set);
        Focusable = false;
        Height = 34;
        Padding = new Thickness(14, 0, 9, 0);
        CornerRadius = new CornerRadius(17);
        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
        _text = Look.Words("", 14, FontWeight.SemiBold);
        Child = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 5,
            Children = { _text, new Icon("updown", 17) { Ink = Look.Faint } },
        };
        Refresh(false);
    }

    public void Refresh(bool animate)
    {
        var choices = _choices();
        var index = _get();
        _text.Text = index >= 0 && index < choices.Count ? choices[index].Label : "";
    }

    public void Activate() => Click();

    public override void Click()
    {
        var choices = _choices();
        PopList.Open(this, choices, _get(), index => { _set(index); Refresh(true); });
    }

    public void Step(int direction)
    {
        var choices = _choices();
        var next = _get() + direction;
        while (next >= 0 && next < choices.Count && choices[next].Closed is not null) next += direction;
        if (next < 0 || next >= choices.Count) return;
        _set(next);
        Refresh(true);
    }

    public override void Render(DrawingContext context) =>
        context.DrawRectangle(Look.Fill(Look.Cream, 0.07 + 0.06 * Hover.Value + 0.03 * Press.Value), null, new RoundedRect(new Rect(Bounds.Size), 17));
}

/// <param name="Closed">Why it cannot be chosen now; null when it can.</param>
public sealed record Choice(string Label, string Line = "", bool Recommended = false, string? Closed = null)
{
    /// <summary>An empty reason is no reason.</summary>
    public string? Closed { get; init; } = string.IsNullOrEmpty(Closed) ? null : Closed;
}

/// <summary>An option that does something instead of holding a value.</summary>
public sealed class ActionButton : Touch, IEditor
{
    private readonly Func<string> _words;
    private readonly TextBlock _text;

    public ActionButton(Func<string> words)
    {
        _words = words;
        Focusable = false;
        Height = 34;
        Padding = new Thickness(16, 0);
        CornerRadius = new CornerRadius(17);
        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
        Child = _text = Look.Words(words(), 14, FontWeight.SemiBold);
        Spoken = _text.Text!;
    }

    public void Step(int direction) { }
    public void Activate() { Press.From(1); Press.To(0); Click(); }
    public void Refresh(bool animate) { if (_text.Text != _words()) Spoken = _text.Text = _words(); }

    public override void Render(DrawingContext context) =>
        context.DrawRectangle(Look.Fill(Look.Cream, 0.10 + 0.07 * Hover.Value + 0.04 * Press.Value), null, new RoundedRect(new Rect(Bounds.Size), 17));
}
