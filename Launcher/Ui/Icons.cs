using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Astroport.Ui;

/// <summary>The mark of Astroport Deluxe without its tile. Same shapes as Tools/launcher/logo.</summary>
public sealed class Emblem : Control
{
    private static readonly Geometry s_gate = Geometry.Parse("M0 174V86A86 86 0 0 1 172 86V174H139V86A53 53 0 0 0 33 86V174Z");
    private static readonly IBrush s_light = new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
        GradientStops = { new GradientStop(Look.Apricot, 0), new GradientStop(Look.Vermilion, 1) },
    }.ToImmutable();

    public Emblem(double size = 24)
    {
        (Width, Height) = (size * 172 / 174, size);
        IsHitTestVisible = false;
    }

    public override void Render(DrawingContext context)
    {
        using (context.PushTransform(Matrix.CreateScale(Height / 174, Height / 174)))
        {
            context.DrawGeometry(s_light, null, s_gate);
            context.DrawEllipse(Look.Fill(Look.Cream), null, new Point(86, 86), 35, 35);
        }
    }
}

/// <summary>The launcher's own drawings, on a 24-unit grid with one line weight. Solid parts are lit, lines are not.</summary>
public sealed class Icon : Control
{
    public static readonly StyledProperty<IBrush> InkProperty = AvaloniaProperty.Register<Icon, IBrush>(nameof(Ink), Look.Text);
    public IBrush Ink { get => GetValue(InkProperty); set => SetValue(InkProperty, value); }

    private readonly Geometry? _line, _solid;

    static Icon() => AffectsRender<Icon>(InkProperty);

    public Icon(string name, double size = 20)
    {
        Width = Height = size;
        IsHitTestVisible = false;
        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
        var (line, solid) = Drawings[name];
        if (line.Length > 0) _line = Geometry.Parse(line);
        if (solid.Length > 0) _solid = Geometry.Parse(solid);
    }

    public override void Render(DrawingContext context)
    {
        var scale = Width / 24;
        using (context.PushTransform(Matrix.CreateScale(scale, scale)))
        {
            if (_solid is not null) context.DrawGeometry(Ink, null, _solid);
            if (_line is not null) context.DrawGeometry(null, new Pen(Ink, 1.7, null, PenLineCap.Round, PenLineJoin.Round), _line);
        }
    }

    private static readonly Dictionary<string, (string Line, string Solid)> Drawings = new()
    {
        // The Moon halfway across the Sun.
        ["home"] = ("M12 3.2 A8.8 8.8 0 1 0 12 20.8 A8.8 8.8 0 1 0 12 3.2", "M14.4 6.1 A6.4 6.4 0 1 1 6.4 15.0 A6.9 6.9 0 0 0 14.4 6.1 Z"),
        // A picture of a sunrise.
        ["graphics"] = ("M5.4 4 H18.6 A2.4 2.4 0 0 1 21 6.4 V17.6 A2.4 2.4 0 0 1 18.6 20 H5.4 A2.4 2.4 0 0 1 3 17.6 V6.4 A2.4 2.4 0 0 1 5.4 4 Z M3 15.2 H21", "M7.6 15.2 A4.4 4.4 0 0 1 16.4 15.2 Z"),
        ["controls"] = ("M8 7 H16 C19 7 20.3 9.2 21 12.6 C21.5 15.2 21.4 18 19.4 18 C17.6 18 17 15.4 15 15.4 H9 C7 15.4 6.4 18 4.6 18 C2.6 18 2.5 15.2 3 12.6 C3.7 9.2 5 7 8 7 Z M8.4 9.6 V12.8 M6.8 11.2 H10", "M15.9 9.1 A1.05 1.05 0 1 1 15.9 11.2 A1.05 1.05 0 1 1 15.9 9.1 Z M17.6 11.3 A1.05 1.05 0 1 1 17.6 13.4 A1.05 1.05 0 1 1 17.6 11.3 Z"),
        // The flag at the end of a level.
        ["game"] = ("M6 3.4 V20.6", "M7.8 4.6 C10.2 3.4 12.6 3.6 14.4 4.6 C16 5.5 17.8 5.7 19.6 5 V13 C17.8 13.8 16 13.6 14.4 12.7 C12.6 11.7 10.2 11.6 7.8 12.8 Z"),
        ["install"] = ("M12 3.4 V13.4 M7.8 9.6 L12 13.8 L16.2 9.6 M3.6 14.6 V17.8 A2.4 2.4 0 0 0 6 20.2 H18 A2.4 2.4 0 0 0 20.4 17.8 V14.6", ""),
        ["advanced"] = ("M3.4 8 H11.2 M17.2 8 H20.6 M3.4 16 H6.8 M12.8 16 H20.6", "M14.2 5.2 A2.8 2.8 0 1 1 14.2 10.8 A2.8 2.8 0 1 1 14.2 5.2 Z M9.8 13.2 A2.8 2.8 0 1 1 9.8 18.8 A2.8 2.8 0 1 1 9.8 13.2 Z"),
        ["about"] = ("M12 3.2 A8.8 8.8 0 1 0 12 20.8 A8.8 8.8 0 1 0 12 3.2 M12 11.4 V16.2", "M12 6.9 A1.15 1.15 0 1 1 12 9.2 A1.15 1.15 0 1 1 12 6.9 Z"),
        ["search"] = ("M10.6 4.2 A6.4 6.4 0 1 0 10.6 17 A6.4 6.4 0 1 0 10.6 4.2 M15.4 15.4 L20 20", ""),
        ["check"] = ("M5 12.6 L10 17.4 L19.2 7", ""),
        ["down"] = ("M7 10 L12 15 L17 10", ""),
        ["updown"] = ("M8 9.6 L12 5.6 L16 9.6 M8 14.4 L12 18.4 L16 14.4", ""),
        ["right"] = ("M9.6 6.6 L15 12 L9.6 17.4", ""),
        ["left"] = ("M14.4 6.6 L9 12 L14.4 17.4", ""),
        ["back"] = ("M9 5.6 L4.6 10 L9 14.4 M4.8 10 H14 A5 5 0 0 1 14 20 H10.6", ""),
        ["warning"] = ("M12 4.2 L21 19.4 H3 Z M12 10 V14", "M12 15.6 A0.95 0.95 0 1 1 12 17.5 A0.95 0.95 0 1 1 12 15.6 Z"),
        ["close"] = ("M7 7 L17 17 M17 7 L7 17", ""),
        ["minimise"] = ("M7 12 H17", ""),
        ["maximise"] = ("M7.4 7.4 H16.6 V16.6 H7.4 Z", ""),
        ["restore"] = ("M7 9.4 H14.6 V17 H7 Z M9.6 9.2 V7 H17 V14.4 H14.8", ""),
        ["cup"] = ("M7.4 4 H16.6 V9.6 A4.6 4.6 0 0 1 7.4 9.6 Z M7.4 5.8 H4.4 V7.4 A3 3 0 0 0 7.6 10.4 M16.6 5.8 H19.6 V7.4 A3 3 0 0 1 16.4 10.4 M12 14.2 V17 M8.6 20 H15.4 M9.6 20 A2.4 3 0 0 1 14.4 20", ""),
        ["lock"] = ("M6.6 11 H17.4 V19.6 H6.6 Z M8.6 11 V8 A3.4 3.4 0 0 1 15.4 8 V11", ""),
        ["folder"] = ("M3.4 7 A1.8 1.8 0 0 1 5.2 5.2 H9 L11 7.6 H18.8 A1.8 1.8 0 0 1 20.6 9.4 V17 A1.8 1.8 0 0 1 18.8 18.8 H5.2 A1.8 1.8 0 0 1 3.4 17 Z", ""),
        ["link"] = ("M9.6 6 H6.4 A2 2 0 0 0 4.4 8 V17.6 A2 2 0 0 0 6.4 19.6 H16 A2 2 0 0 0 18 17.6 V14.4 M13.4 4.4 H19.6 V10.6 M19.2 4.8 L11.4 12.6", ""),
    };
}
