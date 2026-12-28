using AstroHybrid.App.Services.Trophies;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Astroport.Text;

namespace Astroport.Ui;

/// <summary>The trophies of the player's own copy: which ones are earned and what the others ask for.</summary>
public static class TrophiesPage
{
    private static int _filter;
    private static bool _opening;

    public static async void Open()
    {
        if (_opening) return;
        _opening = true;
        try
        {
            var s = Session.Current;
            var tongue = s.Settings.Language >= 0 ? s.Settings.Language : Say.Tongue.Game;
            var loaded = await Task.Run(() => TrophyLoader.Load(s.Root, s.Settings.GameDumpPath, tongue, TrophyArchive.ReadEntry));
            if (loaded.Catalog is not { } catalog || loaded.Package is not { } package)
            {
                Log.Write("trophies: " + loaded.Message);
                Ask.Tell(new("The trophies could not be read"), new("The list comes in your copy of the game. Check that it is where it was. What you have earned is not lost."));
                return;
            }
            Shell.Current.Dive(Make(catalog, package));
        }
        catch (Exception ex) { Log.Write("trophies: " + ex); }
        finally { _opening = false; }
    }

    private static ListPage Make(TrophyCatalog catalog, TrophyPackage package)
    {
        _filter = 0;
        var rows = catalog.Rows.Select(t => new TrophyLine(t, package)).ToArray();
        ListPage? page = null;
        var pick = new Segments([new Say($"All  {catalog.Summary.Total}"), new Say($"Earned  {catalog.Summary.Unlocked}"),
            new Say($"Left  {catalog.Summary.Total - catalog.Summary.Unlocked}")], () => _filter, i => { _filter = i; page!.Refresh(true); page.Reel.To(0); }, 38, 14, 16)
        { Margin = new Thickness(18, 0, 0, 8) };
        page = new ListPage(new Say("Trophies"), [(default(Say), rows)], pick, true);
        return page;
    }

    internal static bool Shows(TrophyRow row) => _filter == 0 || row.Unlocked == (_filter == 1);

    internal static Say Grade(TrophyGrade grade) => grade switch
    {
        TrophyGrade.Platinum => new("Platinum"), TrophyGrade.Gold => new("Gold"), TrophyGrade.Silver => new("Silver"), TrophyGrade.Bronze => new("Bronze"), _ => default,
    };
}

/// <summary>One trophy: its picture, what it asks for and when it was earned.</summary>
public sealed class TrophyLine : Row
{
    private readonly TrophyRow _trophy;
    private readonly TrophyPackage _package;
    private readonly Image _picture;
    private bool _asked;

    public TrophyLine(TrophyRow trophy, TrophyPackage package)
    {
        (_trophy, _package) = (trophy, package);
        Padding = new Thickness(18, 9, 16, 9);
        _picture = new Image { Width = 46, Height = 46, Stretch = Stretch.UniformToFill };
        var frame = new Border { Width = 46, Height = 46, CornerRadius = new CornerRadius(10), ClipToBounds = true, Background = Look.Fill(Look.Cream, 0.06), Opacity = trophy.Unlocked ? 1 : 0.42, VerticalAlignment = VerticalAlignment.Center,
            Child = trophy.Masked ? new Icon("lock", 20) { Ink = Look.Faint, HorizontalAlignment = HorizontalAlignment.Center } : _picture };
        var name = Look.Words(Name, 15, FontWeight.SemiBold, trophy.Unlocked ? Look.Text : Look.Fill(Look.Cream, 0.78));
        name.TextWrapping = TextWrapping.Wrap;
        var line = Look.Words(Detail, 13, FontWeight.Medium, Look.Soft, true);
        var words = new StackPanel { Spacing = 1, Margin = new Thickness(16, 0, 18, 0), VerticalAlignment = VerticalAlignment.Center, Children = { name, line } };
        var side = Look.Words(trophy.Unlocked ? TrophiesPage.Grade(trophy.Grade) : trophy.HasProgress ? $"{trophy.ProgressValue ?? 0} / {trophy.ProgressTarget}" : TrophiesPage.Grade(trophy.Grade), 13, FontWeight.SemiBold, trophy.Unlocked ? Look.Warm : Look.Faint);
        Grid.SetColumn(words, 1);
        Grid.SetColumn(side, 2);
        Child = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), Children = { frame, words, side } };
        Spoken = $"{Name}. {Detail}";
    }

    private new string Name => _trophy.Masked ? new Say("Hidden trophy") : _trophy.DisplayName;
    private string Detail => _trophy.Masked ? new Say("It is shown when you earn it.") : _trophy.DisplayDetail;
    public override bool Shown => TrophiesPage.Shows(_trophy);

    public override Lesson Lesson => new(Name, $"{Detail}\n\n{TrophiesPage.Grade(_trophy.Grade)}. " + (string)(_trophy.Unlocked
        ? _trophy.UnlockedAt is { } at ? new Say($"Earned {Say.When(at)}.") : new Say("Earned.")
        : _trophy.HasProgress ? new Say($"{(long)(_trophy.ProgressValue ?? 0)} of {(long)(_trophy.ProgressTarget ?? 0)} so far.") : new Say("Not earned yet.")));

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (_asked || _trophy.Masked) return;
        _asked = true;
        _ = Task.Run(() =>
        {
            try
            {
                if (_package.IconBytes(_trophy.Id) is not { } bytes) return;
                using var stream = new MemoryStream(bytes);
                var bitmap = Bitmap.DecodeToWidth(stream, 138);
                Dispatcher.UIThread.Post(() => _picture.Source = bitmap);
            }
            catch (Exception ex) { Log.Write($"trophy picture {_trophy.Id}: {ex.Message}"); }
        });
    }
}
