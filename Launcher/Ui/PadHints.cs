using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Astroport.Motion;
using Astroport.Text;

namespace Astroport.Ui;

/// <summary>What each button does, along the bottom, only while the launcher is used with a controller.</summary>
public sealed class PadHints : Border
{
    private readonly Glide _show;
    private readonly StackPanel _hints = new() { Orientation = Orientation.Horizontal, Spacing = 22, VerticalAlignment = VerticalAlignment.Center };
    private bool? _sony;
    private Tongue? _tongue;

    public PadHints()
    {
        Background = Look.Fill(Look.Night, 0.66);
        CornerRadius = new CornerRadius(19);
        Padding = new Thickness(16, 0);
        Child = _hints;
        IsHitTestVisible = false;
        IsVisible = false;
        _show = new Glide(0, 0.4, 1, v => { Opacity = v; IsVisible = v > 0.01; });
    }

    public void Show(bool? sony)
    {
        if (sony is { } kind && (kind != _sony || _tongue != Say.Tongue)) Fill(kind);
        _show.To(sony is null ? 0 : 1);
    }

    private void Fill(bool sony)
    {
        (_sony, _tongue) = (sony, Say.Tongue);
        _hints.Children.Clear();
        _hints.Children.Add(Hint(sony ? "cross" : "A", new Say("Choose|pad")));
        _hints.Children.Add(Hint(sony ? "circle" : "B", new Say("Back|pad")));
        _hints.Children.Add(Hint(sony ? "square" : "X", new Say("Recommended|pad")));
        _hints.Children.Add(Hint(sony ? "L1  R1" : "LB  RB", new Say("Section|pad")));
    }

    private static StackPanel Hint(string button, string words) => new()
    {
        Orientation = Orientation.Horizontal, Spacing = 8,
        Children = { new Button(button), Look.Words(words, 13, FontWeight.SemiBold, Look.Soft) },
    };

    /// <summary>The button drawn: a ring with its shape or its letter.</summary>
    private sealed class Button : Control
    {
        private readonly string _what;
        private readonly FormattedText? _letters;

        public Button(string what)
        {
            _what = what;
            VerticalAlignment = VerticalAlignment.Center;
            Height = 22;
            if (what is not ("cross" or "circle" or "square"))
                _letters = new FormattedText(what, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(Look.Body, FontStyle.Normal, FontWeight.Bold), 11, Look.Text);
            Width = Math.Max(22, (_letters?.Width ?? 0) + 12);
        }

        public override void Render(DrawingContext context)
        {
            var area = new Rect(Bounds.Size);
            context.DrawRectangle(Look.Fill(Look.Night, 0.72), new Pen(Look.Fill(Look.Cream, 0.42), 1.2), new RoundedRect(area.Deflate(0.6), 10.4));
            var pen = new Pen(Look.Text, 1.7, lineCap: PenLineCap.Round);
            var (c, r) = (area.Center, 4.0);
            switch (_what)
            {
                case "cross":
                    context.DrawLine(pen, c + new Vector(-r, -r), c + new Vector(r, r));
                    context.DrawLine(pen, c + new Vector(r, -r), c + new Vector(-r, r));
                    break;
                case "circle": context.DrawEllipse(null, pen, c, r + 0.7, r + 0.7); break;
                case "square": context.DrawRectangle(null, pen, new Rect(c.X - r, c.Y - r, 2 * r, 2 * r)); break;
                default: context.DrawText(_letters!, new Point(c.X - _letters!.Width / 2, c.Y - _letters.Height / 2)); break;
            }
        }
    }
}
