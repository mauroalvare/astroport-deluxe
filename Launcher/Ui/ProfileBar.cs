using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Astroport.Text;

namespace Astroport.Ui;

/// <summary>The profiles at the top of Graphics.</summary>
public sealed class ProfileBar : StackPanel
{
    private readonly Profile[] _open;
    private readonly Segments _segments;
    private readonly TextBlock _line;

    public ProfileBar()
    {
        var session = Session.Current;
        Margin = new Thickness(18, 0, 0, 0);
        Spacing = 10;
        _open = Profiles.All.Where(p => p.Closed(session).Empty).ToArray();
        _segments = new Segments(_open.Select(p => p.Name.ToString()).ToArray(), () => Array.IndexOf(_open, Profiles.InUse(session)),
            i => session.Change(s => _open[i].Apply(s, session)), 40, 14.5, 17);
        _line = Look.Words("", 13.5, FontWeight.Medium, Look.Soft, true);
        _line.MaxWidth = 520;
        _line.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
        Children.Add(_segments);
        Children.Add(_line);
        session.Changed += Refresh;
        Refresh();
    }

    private void Refresh()
    {
        var session = Session.Current;
        var used = Profiles.InUse(session);
        var best = Profiles.Recommended(session);
        _segments.Refresh(true);
        _line.Text = used is null
            ? new Say($"Custom. For this PC, {best.Name} is recommended.")
            : used == best ? used.Line + new Say("Recommended for this PC.")
            : used.Line;
    }
}
