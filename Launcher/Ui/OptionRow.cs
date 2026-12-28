using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace Astroport.Ui;

/// <summary>One line of a page. The page moves one light between the lines and the Moon explains the one in use.</summary>
public abstract class Row : Touch
{
    public virtual string Id => "";
    public virtual bool Shown => true;
    public virtual void Refresh(bool animate) { }
    public abstract Lesson? Lesson { get; }

    protected Row()
    {
        Padding = new Thickness(18, 12, 16, 12);
        CornerRadius = new CornerRadius(14);
    }
}

/// <summary>One option: its name, what it changes and its control.</summary>
public sealed class OptionRow : Row
{
    public Option Option { get; }
    public IEditor Editor { get; }
    private readonly TextBlock _name, _line;
    private readonly Control _editor;
    private readonly Ellipse2 _mark = new();
    private bool _open = true;

    public OptionRow(Option option)
    {
        Option = option;
        Editor = option.Editor();
        _editor = (Control)Editor;
        _name = Look.Words(option.Name, 15.5, FontWeight.SemiBold);
        _name.TextWrapping = TextWrapping.Wrap;
        _line = Look.Words("", 13, FontWeight.Medium, Look.Soft, true);
        var words = new StackPanel
        {
            Spacing = 1, Margin = new Thickness(0, 0, 22, 0), VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            Children = { new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 8, Children = { _name, _mark } }, _line },
        };
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { words, _editor } };
        Grid.SetColumn(_editor, 1);
        Child = grid;
        Refresh(false);
    }

    public override string Id => Option.Id;
    public override bool Shown => Option.Shown(Session.Current);

    public override Lesson? Lesson
    {
        get
        {
            var o = Option;
            var best = o.Kind == Kind.Action ? null : o.Say(o.Recommended);
            var closed = o.Closed(Session.Current);
            var text = o.Detail is null ? o.Line : o.Detail();
            return new Lesson(o.Name, closed.Empty ? text : closed + "\n\n" + text, o.Fps.OrNull, o.Picture.OrNull, string.IsNullOrEmpty(best) ? null : best,
                o.AsRecommended || !closed.Empty ? null : o.Restore);
        }
    }

    /// <summary>A click on the words acts on the control only when it cannot surprise: switches and lists.</summary>
    public override void Click()
    {
        if (!_open) return;
        if (Option.Kind is Kind.Switch or Kind.Picker || Hands.OnKeys) Editor.Activate();
        base.Click();
    }

    public override void Refresh(bool animate)
    {
        var session = Session.Current;
        var closed = Option.Closed(session);
        var clash = Option.Clash(session);
        var now = Option.LineNow(session);
        _open = closed.Empty;
        _line.Text = !closed.Empty ? closed : !clash.Empty ? clash : !now.Empty ? now : Option.Line;
        _line.Foreground = !closed.Empty || clash.Empty ? Look.Soft : Look.Warm;
        _editor.Opacity = _open ? 1 : 0.38;
        _editor.IsHitTestVisible = _open;
        _name.Foreground = _open ? Look.Text : Look.Soft;
        _mark.Shown = _open && !Option.AsRecommended;
        Editor.Refresh(animate);
        Spoken = Option.Kind == Kind.Action ? $"{Option.Name}. {_line.Text}" : $"{Option.Name}: {Option.Say(Option.Value)}. {_line.Text}";
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (_open)
        {
            if (e.Key == Key.Left) { Editor.Step(-1); e.Handled = true; }
            else if (e.Key == Key.Right) { Editor.Step(1); e.Handled = true; }
            else if (e.Key is Key.R or Key.Delete && !Option.AsRecommended) { Option.Restore(); e.Handled = true; }
        }
        base.OnKeyDown(e);
    }

    /// <summary>A small sun beside the name: this one is not on its recommended value.</summary>
    private sealed class Ellipse2 : Control
    {
        private readonly Motion.Glide _size;
        public Ellipse2()
        {
            Width = Height = 7;
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
            _size = new Motion.Glide(0, 0.3, 0.6, _ => InvalidateVisual());
        }

        public bool Shown { set => _size.To(value ? 1 : 0); }
        public override void Render(DrawingContext context)
        {
            var r = 3.2 * Math.Max(0, _size.Value);
            if (r > 0.1) context.DrawEllipse(Look.Warm, null, new Point(3.5, 4), r, r);
        }
    }
}
