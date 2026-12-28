using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Astroport.Motion;
using Astroport.Text;

namespace Astroport.Ui;

/// <summary>The explanation of the option in use, written on the dark side of the Moon.</summary>
public sealed class MoonText : Panel
{
    private StackPanel? _now;
    private Lesson? _lesson;

    public void Show(Lesson? lesson)
    {
        if (lesson is null)
        {
            _lesson = null;
            Leave();
            return;
        }
        // The same option with another value: the words change in place.
        var same = _lesson is not null && _lesson.Title == lesson.Title;
        if (same && _lesson! with { Restore = null } == lesson with { Restore = null } && (_lesson!.Restore is null) == (lesson.Restore is null)) return;
        _lesson = lesson;
        if (same && _now is not null) { Children.Remove(_now); _now = Write(lesson); Children.Add(_now); return; }
        Leave();
        var next = _now = Write(lesson);
        next.Opacity = 0;
        var shift = new TranslateTransform();
        next.RenderTransform = shift;
        Children.Add(next);
        new Glide(0, 0.34, 1, v => { next.Opacity = v; shift.Y = (1 - v) * 10; }).To(1, 0.05);
    }

    private void Leave()
    {
        if (_now is not { } old) return;
        _now = null;
        old.IsHitTestVisible = false;
        new Glide(old.Opacity, 0.14, 1, v => old.Opacity = v).To(0, 0, () => Children.Remove(old));
    }

    private static StackPanel Write(Lesson lesson)
    {
        var panel = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 0 };
        var title = Look.Title(lesson.Title, 23);
        panel.Children.Add(title);
        var text = Look.Words(lesson.Text, 14.5, FontWeight.Medium, Look.Fill(Look.Cream, 0.80), true);
        text.LineHeight = 22;
        text.Margin = new Thickness(0, 12, 0, 0);
        panel.Children.Add(text);

        var facts = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Margin = new Thickness(0, 18, 0, 0) };
        void Fact(Say name, string? value)
        {
            if (string.IsNullOrEmpty(value)) return;
            var row = facts.RowDefinitions.Count;
            facts.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var left = Look.Words(name, 13.5, FontWeight.Medium, Look.Faint);
            left.Margin = new Thickness(0, 2, 18, 2);
            left.VerticalAlignment = VerticalAlignment.Top;
            var right = Look.Words(value, 13.5, FontWeight.SemiBold, Look.Text, true);
            right.Margin = new Thickness(0, 2);
            Grid.SetRow(left, row); Grid.SetRow(right, row); Grid.SetColumn(right, 1);
            facts.Children.Add(left); facts.Children.Add(right);
        }
        Fact("FPS", lesson.Fps);
        Fact(new("Picture"), lesson.Picture);
        Fact(new("Recommended"), lesson.Recommended);
        if (facts.Children.Count > 0) panel.Children.Add(facts);
        if (lesson.Restore is { } restore)
        {
            var link = new TextLink(new Say("Back to recommended"), 14, Look.Warm, "back") { Margin = new Thickness(0, 10, 0, 0) };
            link.Clicked += restore;
            panel.Children.Add(link);
        }
        return panel;
    }
}
