using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Astroport.Motion;
using Astroport.Text;

namespace Astroport.Ui;

/// <summary>What the page tells the Moon to explain.</summary>
public sealed record Lesson(string Title, string Text, string? Fps = null, string? Picture = null, string? Recommended = null, Action? Restore = null);

public interface IPage
{
    Control Body { get; }
    /// <summary>The parts that come in one after the other.</summary>
    IEnumerable<Control> Entrance { get; }
    void Arrive();
    event Action<Lesson>? Teach;
}

/// <summary>Lines under their headings. The one under the pointer or the focus is lit and explained on the Moon.</summary>
public class ListPage : Decorator, IPage
{
    private readonly List<Row> _rows = [];
    private readonly List<(TextBlock Title, List<Row> Rows)> _groups = [];
    private readonly StackPanel _list;
    private readonly Border _light;
    private readonly TranslateTransform _lightAt = new();
    private readonly Glide _lightY, _lightH, _lightOn;
    private readonly Panel _stage;
    private readonly bool _inside;
    private Row? _at;
    public Reel Reel { get; }
    public event Action<Lesson>? Teach;
    public Control Body => this;

    /// <param name="inside">A page opened from an option: it offers the way back.</param>
    public ListPage(string title, IEnumerable<(Say Name, IEnumerable<Row> Rows)> groups, Control? top = null, bool inside = false, Lesson? about = null)
    {
        _inside = inside;
        _about = about;
        _light = new Border
        {
            CornerRadius = new CornerRadius(14), RenderTransform = _lightAt, IsHitTestVisible = false,
            VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left, Background = Look.Fill(Look.Cream, 0.065),
        };
        _lightY = new Glide(0, 0.24, 0.92, v => _lightAt.Y = v, 0.05);
        _lightH = new Glide(60, 0.24, 1, v => _light.Height = Math.Max(0, v), 0.05);
        _lightOn = new Glide(0, 0.25, 1, v => _light.Opacity = v);

        _list = new StackPanel { Margin = new Thickness(0, inside ? 14 : 26, 20, 60) };
        if (inside)
        {
            var back = new TextLink(new Say("Back"), 14, Look.Warm, "left") { Margin = new Thickness(18, 0, 0, 4) };
            back.Clicked += () => Shell.Current.Rise();
            _list.Children.Add(back);
        }
        var heading = Look.Title(title, 34);
        heading.Margin = new Thickness(18, 0, 0, top is null ? 6 : 18);
        _list.Children.Add(heading);
        if (top is not null) _list.Children.Add(top);
        foreach (var (name, rows) in groups)
        {
            var words = Look.Title(name, 16.5);
            words.Margin = new Thickness(18, 30, 0, 8);
            if (!name.Empty) _list.Children.Add(words);
            var own = new List<Row>();
            foreach (var row in rows)
            {
                row.PointerEntered += (_, _) => { if (!Hands.OnKeys) Point(row); };
                row.PointerMoved += (_, _) => { if (_at != row) Point(row); };
                row.GotFocus += (_, _) => { Point(row); if (Hands.OnKeys) Reel!.Show(row, 90); };
                own.Add(row);
                _rows.Add(row);
                _list.Children.Add(row);
            }
            _groups.Add((words, own));
        }
        _stage = new Panel { Children = { _light, _list } };
        Reel = new Reel(_stage);
        Child = Reel;
        Refresh(false);
    }

    private readonly Lesson? _about;
    private bool _stale;
    private void Heard() { if (this.IsAttachedToVisualTree()) Refresh(true); else _stale = true; }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Session.Current.Changed -= Heard;
        Session.Current.Changed += Heard;
        if (_stale) Refresh(false);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        // A page opened from an option is made again every time; the others only miss what changes meanwhile.
        Session.Current.Changed -= Heard;
        _stale = true;
    }

    private void Point(Row row)
    {
        var first = _at is null;
        _at = row;
        if (row.TranslatePoint(default, _stage) is { } at)
        {
            _light.Width = row.Bounds.Width;
            if (first || _lightOn.Value < 0.05) { _lightY.Set(at.Y); _lightH.Set(row.Bounds.Height); }
            else { _lightY.To(at.Y); _lightH.To(row.Bounds.Height); }
            _lightOn.To(1);
        }
        Tell();
    }

    private void Tell() { if (_at?.Lesson is { } lesson) Teach?.Invoke(lesson); }

    public void Refresh(bool animate)
    {
        _stale = false;
        var changed = false;
        foreach (var (title, rows) in _groups)
        {
            foreach (var row in rows)
            {
                var shown = row.Shown;
                if (row.IsVisible != shown) { row.IsVisible = shown; changed = true; }
                if (shown) row.Refresh(animate);
            }
            title.IsVisible = rows.Any(r => r.IsVisible);
        }
        if (_at is { IsVisible: false }) { _at = null; _lightOn.To(0); }
        if (_at is null) return;
        // The lines may have moved or grown: the light follows once they are in place.
        if (changed || animate) Dispatcher.UIThread.Post(() => { if (_at is not null && this.IsAttachedToVisualTree()) Point(_at); }, DispatcherPriority.Loaded);
        Tell();
    }

    public IEnumerable<Control> Entrance => _list.Children;

    public void Arrive()
    {
        var first = _at ?? _rows.FirstOrDefault(r => r.IsVisible);
        if (_about is not null && (_at is null || first is null)) Teach?.Invoke(_about);
        if (first is null) return;
        Dispatcher.UIThread.Post(() =>
        {
            if (Hands.OnKeys) first.Focus();
            else if (_about is null) { _at = first; Tell(); }
        }, DispatcherPriority.Loaded);
    }

    public bool Find(string id)
    {
        var row = _rows.FirstOrDefault(r => r.Id == id && r.IsVisible);
        if (row is null) return false;
        Reel.Show(row, 160);
        Point(row);
        row.Focus();
        return true;
    }
}

/// <summary>A page made of options.</summary>
public sealed class OptionsPage(string title, IEnumerable<Option> options, Control? top = null, bool inside = false, Lesson? about = null)
    : ListPage(title, options.GroupBy(o => o.Group.English).Select(g => (g.First().Group, (IEnumerable<Row>)g.Select(o => new OptionRow(o)).ToArray())), top, inside, about);

/// <summary>A page to read: headings and paragraphs, with the way back.</summary>
public sealed class ReadPage : ListPage
{
    public ReadPage(string title, IEnumerable<(string Heading, string Text)> parts, Lesson? about = null) : base(title, [], Write(parts), true, about) { }

    private static StackPanel Write(IEnumerable<(string Heading, string Text)> parts)
    {
        var panel = new StackPanel { Margin = new Thickness(18, 0, 0, 0) };
        foreach (var (heading, text) in parts)
        {
            if (heading.Length > 0)
            {
                var title = Look.Title(heading, 16.5);
                title.Margin = new Thickness(0, 22, 0, 0);
                panel.Children.Add(title);
            }
            var words = Look.Words(text, 14.5, FontWeight.Medium, Look.Fill(Look.Cream, 0.80), true);
            words.LineHeight = 22;
            words.Margin = new Thickness(0, 8, 0, 0);
            words.HorizontalAlignment = HorizontalAlignment.Left;
            panel.Children.Add(words);
        }
        return panel;
    }
}
