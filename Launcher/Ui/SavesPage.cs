using Astroport.Text;

namespace Astroport.Ui;

/// <summary>The copies of the progress, told by what is in them.</summary>
public static class SavesPage
{
    private static readonly Say Now = new("In use"), Automatic = new("Made by themselves when you play"), Kept = new("Kept apart");

    public static ListPage Make()
    {
        var s = Session.Current;
        var options = new List<Option>
        {
            new()
            {
                Id = "save-now", Room = Room.Game, Group = Now, Kind = Kind.Action, Name = new("Your progress today"),
                Line = new("The game has not saved anything yet."), LineNow = SaveShelf.Now,
                Detail = () => new("Keep a copy before trying something you may regret. This one is never deleted by itself."),
                Button = new("Keep a copy"), Closed = x => SaveShelf.Image(x) is null ? new("The game has not saved anything yet.") : Busy(x),
                Do = x => { if (Try(() => SaveShelf.Keep(x))) Again(); },
            },
            new()
            {
                Id = "save-folder", Room = Room.Game, Group = Now, Kind = Kind.Action, Name = new("Folder"), Line = new("To take the progress to another PC, copy it whole."),
                Button = new("Open"), Do = x => Desktop.Open(Path.Combine(x.RunHybrid, "_sd_mem")),
            },
        };
        var index = 0;
        foreach (var copy in SaveShelf.Copies(s))
        {
            string when = Text.Say.When(copy.At);
            options.Add(new Option
            {
                Id = "save-" + index++, Room = Room.Game, Group = copy.Kept ? Kept : Automatic, Kind = Kind.Action,
                Name = char.ToUpper(when[0]) + when[1..], Line = SaveShelf.Describe(copy.Slots), Button = new("Go back to this"), Closed = Busy,
                Detail = () => new($"{SaveShelf.Describe(copy.Slots)} The progress in use is copied first, so you can always return."),
                Do = x => Ask.Open(new("Go back to this copy?"),
                    new($"{SaveShelf.Describe(copy.Slots)} What you have now is copied first."),
                    new("Go back"), () => { if (Try(() => SaveShelf.Restore(x, copy))) Again(); }),
            });
        }
        return new OptionsPage(new Say("Saved game"), options, inside: true);
    }

    private static Say Busy(Session s) => s.Journey.Busy ? new("Close the game first.") : default;
    private static void Again() { Session.Current.Raise(); Shell.Current.Dive(Make()); }

    private static bool Try(Action act)
    {
        try { act(); return true; }
        catch (Exception ex)
        {
            Log.Write("saves: " + ex);
            Ask.Tell(new("The copy could not be made"), new($"Nothing was changed. {ex.Message}"));
            return false;
        }
    }
}
