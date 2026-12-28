using Astroport.Text;

namespace Astroport.Ui;

/// <summary>Every published version, to go back to an earlier one.</summary>
public static class VersionsPage
{
    private static bool _looking;

    public static async void Open()
    {
        if (_looking) return;
        _looking = true;
        try
        {
            var list = await Session.Current.Updates.HistoryAsync();
            if (list.Count == 0) { Ask.Tell(new("There are no others yet"), new($"{Desktop.Version} is the first one.")); return; }
            var options = list.Select((info, i) => new Option
            {
                Id = "version-" + i, Room = Room.Install, Group = default, Kind = Kind.Action, Name = info.Version,
                Line = info.Version == Desktop.Version ? new($"The one in use. {Text.Say.Size(info.FileSize)}.")
                    : new($"Published {Text.Say.When(info.PublishedAt.ToLocalTime())}. {Text.Say.Size(info.FileSize)}."),
                Detail = () => Updates.Notes(info), Button = new("Install"),
                Closed = s => info.Version == Desktop.Version ? new("It is the one in use.") : s.Journey.Busy ? new("Close the game first.") : default,
                Do = s => Ask.Open(new($"Install {info.Version}?"),
                    new("The launcher restarts with that version. Your progress stays, but an earlier version may not know all your settings. Keep a copy of the save first, in Game."),
                    new("Install"), () => { Shell.Current.Rise(); _ = s.Updates.InstallAsync(info); }),
            });
            Shell.Current.Dive(new OptionsPage(new Say("Earlier versions"), options, inside: true));
        }
        catch (Exception ex)
        {
            Log.Write("versions: " + ex.Message);
            if (ex.Message.Contains("404")) Ask.Tell(new("There are no others yet"), new($"{Desktop.Version} is the first one."));
            else Ask.Tell(new("GitHub did not answer"), new("Check the connection and try again."));
        }
        finally { _looking = false; }
    }
}
