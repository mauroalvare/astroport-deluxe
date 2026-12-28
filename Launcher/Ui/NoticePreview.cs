using System.Diagnostics;
using AstroHybrid.App.Services.Trophies;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Astroport.Text;

namespace Astroport.Ui;

/// <summary>The card the game shows for a trophy, over the launcher: same place, size, time and chime.</summary>
internal sealed class NoticePreview : Panel
{
    private const string Cup = "M6.75,18a.75.75,0,0,1,0-1.5H9s0-.007,0-.011V13.456A6.278,6.278,0,0,1,3.871,9.418,4.748,4.748,0,0,1,0,4.75v-2A.751.751,0,0,1,.75,2H3.087L3,.8A.75.75,0,0,1,3.75,0h12A.75.75,0,0,1,16.5.8L16.412,2H18.75a.75.75,0,0,1,.751.751v2a4.752,4.752,0,0,1-3.871,4.669A6.279,6.279,0,0,1,10.5,13.455v3.034s0,.007,0,.011h2.25a.75.75,0,0,1,0,1.5ZM4.989,7.567a4.774,4.774,0,0,0,9.523,0L14.944,1.5H4.556Zm11.019.106c0,.026,0,.052-.006.077a3.253,3.253,0,0,0,2-3V3.5H16.305ZM1.5,4.75A3.249,3.249,0,0,0,3.454,7.732L3.164,3.5H1.5Z";
    private static readonly Color Metal = Color.FromRgb(222, 176, 64);
    private static NoticePreview? _now;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly DispatcherTimer _timer;

    public static void Open(Session session)
    {
        _now?.Leave();
        var s = session.Settings;
        _now = new NoticePreview(TrophyNotificationOptions.NormalizePosition(s.TrophyNotificationPosition),
            TrophyNotificationOptions.NormalizeSize(s.TrophyNotificationSize) / 100.0, TrophyNoticeTimeline.TotalMs(TrophyNotificationOptions.NormalizeDuration(s.TrophyNotificationDuration)));
        Shell.Current.Over.Children.Add(_now);
        var volume = s.TrophyNotificationSound ? TrophyNotificationOptions.NormalizeVolume(s.TrophyNotificationVolume) : 0;
        _ = Task.Run(() => TrophySoundPlayer.Play(volume));
    }

    private NoticePreview(string place, double size, long total)
    {
        IsHitTestVisible = false;
        // The card is measured for a screen; over a window it is drawn a little larger, or it could not be read.
        double u = Math.Clamp(Shell.Current.Bounds.Height / 1080 * 1.35, 0.5, 1.4) * size;
        var metal = new SolidColorBrush(Metal);
        Shape Trophy(double side) => new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse(Cup), Fill = metal, Stretch = Stretch.Uniform, Width = side, Height = side };
        TextBlock Line(string text, double height, IBrush ink, FontWeight weight) => new() { Text = text, FontSize = height * u, Foreground = ink, FontWeight = weight };

        var words = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14 * u, 0, 18 * u, 0),
            Children =
            {
                Line(new Say("Trophy earned!"), 15, new SolidColorBrush(Color.FromRgb(176, 190, 214)), FontWeight.Medium),
                Line(new Say("This is how it looks"), 22, Brushes.White, FontWeight.SemiBold),
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 * u, Margin = new Thickness(0, 4 * u, 0, 0), Children = { Trophy(14 * u), Line(TrophiesPage.Grade(TrophyGrade.Gold), 15, metal, FontWeight.SemiBold) } },
            },
        };
        var picture = new Border
        {
            Width = 68 * u, Height = 68 * u, CornerRadius = new CornerRadius(7 * u), Background = new SolidColorBrush(Color.FromRgb(18, 24, 38)), BorderBrush = metal, BorderThickness = new Thickness(1.5 * u),
            Child = Trophy(34 * u),
        };
        var card = new Border
        {
            MinWidth = 340 * u, Height = 92 * u, Padding = new Thickness(12 * u, 0, 0, 0), CornerRadius = new CornerRadius(10 * u), Background = new SolidColorBrush(Color.FromArgb(235, 10, 13, 20)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)), BorderThickness = new Thickness(u),
            Child = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Children = { picture, words } },
        };
        var glow = new Border { CornerRadius = new CornerRadius(14 * u), BorderBrush = metal, BorderThickness = new Thickness(2.5 * u), Margin = new Thickness(-4 * u) };
        bool top = place.StartsWith("top", StringComparison.Ordinal), left = place.EndsWith("left", StringComparison.Ordinal), centre = place.EndsWith("center", StringComparison.Ordinal);
        var move = new TranslateTransform();
        Children.Add(new Panel
        {
            Margin = new Thickness(24 * u, 24 * u + (top ? 48 : 0), 24 * u, 24 * u), RenderTransform = move, Children = { glow, card },
            HorizontalAlignment = centre ? HorizontalAlignment.Center : left ? HorizontalAlignment.Left : HorizontalAlignment.Right,
            VerticalAlignment = top ? VerticalAlignment.Top : VerticalAlignment.Bottom,
        });
        Opacity = 0;
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(8), DispatcherPriority.Render, (_, _) =>
        {
            var frame = TrophyNoticeTimeline.At(_clock.ElapsedMilliseconds, total);
            if (frame.Phase == TrophyNoticePhase.Done) { Leave(); return; }
            Opacity = frame.Visibility;
            glow.Opacity = frame.Glow * 0.6;
            var hidden = (1 - frame.Visibility) * 46 * u;
            move.X = centre ? 0 : left ? -hidden : hidden;
            move.Y = !centre ? 0 : top ? -hidden : hidden;
        });
        _timer.Start();
    }

    private void Leave()
    {
        _timer.Stop();
        Shell.Current.Over.Children.Remove(this);
        if (_now == this) _now = null;
    }
}
